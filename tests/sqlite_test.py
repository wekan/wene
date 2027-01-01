"""Generate a private WeKan fixture through the real FerretDB Mongo protocol."""
import os, socket, sqlite3, subprocess, sys, tempfile, time
from pathlib import Path
from contextlib import contextmanager

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root.parent / 'welite/tests'))
from wire import Client, DateMs, Long

def port():
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', 0))
        return sock.getsockname()[1]

@contextmanager
def server(folder):
    folder.mkdir(exist_ok=True)
    state = folder / 'state'
    state.mkdir(exist_ok=True)
    listen = port()
    binary = os.environ.get('FERRETDB', root.parent/'FerretDB/bin/ferretdb-sqlite')
    proc = subprocess.Popen([binary, '--handler=sqlite', '--sqlite-url='+folder.as_uri()+'/',
        '--state-dir='+str(state), '--listen-addr=127.0.0.1:'+str(listen),
        '--debug-addr=127.0.0.1:'+str(port()), '--log-level=ERROR', '--telemetry=disable'],cwd=folder)
    try:
        client = Client(listen)
        for _ in range(120):
            try:
                client.command({'ping':1})
                break
            except (OSError, EOFError):
                assert proc.poll() is None
                time.sleep(.05)
        else:
            raise TimeoutError('FerretDB')
        yield client
    finally:
        proc.terminate()
        proc.wait(timeout=15)

def fixture(work):
    folder = work/'source'
    with server(folder) as client:
        for name, docs in {
            'boards':[dict(_id='b',title='Test')],
            'checklists':[dict(_id='cl',cardId='c',title='Release')],
            'checklistItems':[dict(_id='ci',checklistId='cl',isFinished=True,title='Build')],
            'card_comments':[dict(_id='cm',cardId='c',text='Ready')],
            'users':[dict(_id='u',username='Lauri')],
            'lists':[dict(_id='todo',title='TODO'),dict(_id='done',title='DONE')],
            'swimlanes':[dict(_id='s',title='Lane')],
            'cards':[dict(_id='c',title='Ää',listId='todo',swimlaneId='s',
                          requesters=['u'],createdAt=DateMs(1700000000000),description='日本語',
                          nested=[True,Long(123456789012)]),
                     dict(_id='d',title='Other',listId='done',swimlaneId='s',dueAt=DateMs(1835395200000))]
        }.items():
            for i, doc in enumerate(docs):
                if name != 'boards':
                    doc.update(boardId='b',sort=float(i),archived=False)
            client.command({'insert':name,'documents':docs})
    with sqlite3.connect(folder/'wekan.sqlite') as src, sqlite3.connect(work/'wekan.sqlite') as dest:
        src.backup(dest)
        dest.execute('PRAGMA journal_mode=delete')
    (work/'Board.id').write_text('b\n')

sys.path.insert(0,str(root/'tools'))
from index_board import prepare

def exercise(work,cpu):
    import shutil
    for name in ('WeSQLite','KanbanVB'):
        shutil.copy(root/'dist'/(name+'.hunk'),work)
    source=work/'wekan.sqlite'
    def gui(*events,status=0):
        proc=subprocess.run([sys.executable,root/'tests/drag_test.py',str(cpu),work,*events],
                            cwd=work,timeout=90,capture_output=True)
        assert proc.returncode==status,(proc.returncode,proc.stdout,proc.stderr)
        assert (b'SQLite board ready.' in proc.stdout) == (status == 0), proc.stdout
        assert not any((work/n).exists() for n in ('Board.map','Board.edit','KanbanVB.dat',
            'Edited.sqlite','WeNe.tmp','WeNe.lock','wekan.sqlite-journal'))
        gui.due=[int(line.split()[1]) for line in proc.stdout.splitlines() if line.startswith(b'LEAP_DUE ')]
        gui.writes=[int(line.split()[1]) for line in proc.stdout.splitlines() if line.startswith(b'WRITE_STATUS ')]
        gui.lines=[line[7:] for line in proc.stdout.decode().splitlines() if line.startswith("DETAIL ")]
        return int(proc.stdout.split(b'DOS_BYTES ')[-1].strip())
    def edit(x,y,title):
        return [f'8,{x},{y},104',f'8,{x},{y},232',
                *(['2097152,0,0,69'] if x>=92 and y>=46 else []),
                *(f'2097152,0,0,{n}' for n in (21,*map(ord,title),13))]
    def drag(x,y,u,v):
        return [f'8,{x},{y},104',f'16,{u},{v},0',f'8,{u},{v},232']
    before=source.read_bytes()
    (work/'Board.id').rename(work/'missing')
    gui(status=20)
    (work/'missing').rename(work/'Board.id')
    gui()
    gui("desktop")
    gui("leap", "2097152,0,0,67", "2097152,0,0,89", "2097152,0,0,78", "2097152,0,0,27")
    assert gui.due == [1,0] and not gui.writes,gui.due
    assert source.read_bytes()==before
    click=['8,110,52,104','8,110,52,232']
    gui(*click,'2097152,0,0,110','2097152,0,0,27')
    assert gui.lines[:5]==['Labels','-','Stickers: -','Location: -','Date'],gui.lines
    assert 'Assignee: -' in gui.lines
    # Full card view stays readable. Neither the UI nor the transaction
    # accepts a title change or a drop through a locked list.
    for locked in ('todo','done'):
        with sqlite3.connect(source) as db:
            lists=db.execute("SELECT table_name FROM _ferretdb_collections WHERE name='lists'").fetchone()[0]
            db.execute(f"""UPDATE "{lists}" SET _ferretdb_sjson=jsonb_set(_ferretdb_sjson,
                '$.roleExceptions',jsonb('{{"normal":{{"write":false}}}}'))
                WHERE json_extract(_ferretdb_sjson,'$._id')=?""",(locked,))
        saved=source.read_bytes()
        gui(*drag(110,52,400,72))
        assert not gui.writes and source.read_bytes()==saved,locked
        if locked=='todo':
            gui(*edit(110,52,'Blocked'))
            assert not gui.writes and source.read_bytes()==saved
            gui(*edit(110,36,'Blocked'))
            assert not gui.writes and source.read_bytes()==saved
        if cpu==68000:
            gui('stale',*drag(110,52,400,72))
            assert gui.writes==[20] and source.read_bytes()==saved,gui.writes
            if locked=='todo':
                gui('stale',*edit(110,52,'Blocked'))
                assert gui.writes==[20] and source.read_bytes()==saved,gui.writes
        source.write_bytes(before)
    if cpu==68000:
        with sqlite3.connect(source) as db:
            db.execute(f"""UPDATE "{lists}" SET _ferretdb_sjson=jsonb_set(_ferretdb_sjson,
                '$.roleExceptions',jsonb('{{"normal":{{"write":"true"}}}}'))
                WHERE json_extract(_ferretdb_sjson,'$._id')='done'""")
        saved=source.read_bytes()
        gui(*drag(110,52,400,72))
        assert not gui.writes and source.read_bytes()==saved
        source.write_bytes(before)
        with sqlite3.connect(source) as db:
            boards=db.execute("SELECT table_name FROM _ferretdb_collections WHERE name='boards'").fetchone()[0]
            db.execute(f"""UPDATE "{boards}" SET _ferretdb_sjson=jsonb_set(_ferretdb_sjson,'$.deletedAt',1234)""")
        gui(status=20)
        source.write_bytes(before)
    print(cpu,'source and destination list locks OK',flush=True)
    with sqlite3.connect(source) as db:
        boards=db.execute("SELECT table_name FROM _ferretdb_collections WHERE name='boards'").fetchone()[0]
        db.execute(f"""UPDATE "{boards}" SET _ferretdb_sjson=jsonb_set(_ferretdb_sjson,
            '$.cardSettingsSectionOrder',jsonb('["description","date"]'),
            '$.cardFieldOrder',jsonb('["dueDate","receivedDate"]'),
            '$.cardSettingsHiddenOnCard',jsonb('["labels"]'),'$.allowsStartDate',0)""")
    gui(*click)
    assert gui.lines[:6]==['Description','???','Date','Due: -','Received: -','End: -'],gui.lines
    assert 'Labels' not in gui.lines and 'Start: -' not in gui.lines
    with sqlite3.connect(source) as db:
        db.execute(f"""UPDATE "{boards}" SET _ferretdb_sjson=jsonb_set(_ferretdb_sjson,
            '$.cardSettingsSectionOrder',jsonb('["checklists","comments","members","description"]'),
            '$.allowsDescriptionText',0)""")
    gui(*click)
    assert gui.lines[:5]==['Checklists','Release','[x] Build','Comments','Ready'],gui.lines
    assert 'Requested By: Lauri' in gui.lines and '???' not in gui.lines,gui.lines
    source.write_bytes(before)
    with sqlite3.connect(source) as db:
        table=db.execute("SELECT table_name FROM _ferretdb_collections WHERE name='cards'").fetchone()[0]
        db.execute(f"""CREATE UNIQUE INDEX fail_title ON "{table}"(json_extract(_ferretdb_sjson,'$.title'))""")
    gui(*edit(110,52,'Other'))
    with sqlite3.connect(source) as db:
        assert db.execute(f"""SELECT json_extract(_ferretdb_sjson,'$.title') FROM "{table}" ORDER BY rowid""").fetchall()==[('Ää',),('Other',)]
        db.execute('DROP INDEX fail_title')
    gui(*edit(110,52,'ÄA'),*drag(110,52,400,72))
    with sqlite3.connect(source) as db:
        assert db.execute('PRAGMA integrity_check').fetchall()==[('ok',)]
    with server(work) as client:
        card=client.find('cards','c')[0]
        assert card['title']=='ÄA' and card['listId']=='done' and card['sort']>1,card
        assert type(card['sort']) is float
        assert card['description']=='日本語' and type(card['createdAt']) is DateMs
        assert card['nested']==[True,123456789012] and type(card['nested'][1]) is Long
        client.command({'update':'cards','updates':[{'q':{'_id':'c'},'u':{'$set':{'title':'New'}}}]})
    with sqlite3.connect(source) as db:
        db.execute('PRAGMA journal_mode=delete')
    gui('8,400,72,104','8,400,72,232','2097152,0,0,69','2097152,0,0,33','2097152,0,0,13')
    with sqlite3.connect(source) as db:
        assert db.execute(f"""SELECT json_extract(_ferretdb_sjson,'$.title') FROM "{table}" WHERE json_extract(_ferretdb_sjson,'$._id')='c'""").fetchone()==('New!',)
    print(cpu,'direct updates and FerretDB round trip OK',flush=True)
    if cpu!=68000:
        return
    with sqlite3.connect(source) as db:
        # A board larger than the emulator's 8 MiB RAM. Keep the payload in
        # offscreen records so projecting all documents would fail the I/O test.
        for i in range(384):
            db.execute(f"""INSERT INTO "{table}" SELECT jsonb_set(_ferretdb_sjson,
                '$._id',?,'$.title',?,'$.sort',?,'$.listId','todo','$.description',?)
                FROM "{table}" WHERE rowid=1""",(f'item{i}',f'Card{i}',i,'x'*32768))
        prepare(db)
    size=source.stat().st_size
    assert size>8*1024*1024
    first=gui()
    assert first<1024*1024,(first,size)
    # Jump to the last row, rename it and check the exact offscreen ID.
    moved=gui(*drag(610,49,610,150),*edit(110,137,'Last'))
    with sqlite3.connect(source) as db:
        changed=db.execute(f"""SELECT json_extract(_ferretdb_sjson,'$._id') FROM "{table}"
            WHERE json_extract(_ferretdb_sjson,'$.title')='Last'""").fetchall()
        assert changed==[('item383',)],changed
        assert db.execute('PRAGMA integrity_check').fetchone()==('ok',)
    with sqlite3.connect(source) as db:
        for name in ('lists','swimlanes'):
            axis=db.execute("SELECT table_name FROM _ferretdb_collections WHERE name=?",(name,)).fetchone()[0]
            for i in range(10):
                db.execute(f"""INSERT INTO "{axis}" SELECT jsonb_set(_ferretdb_sjson,
                    '$._id',?,'$.title',?,'$.sort',?) FROM "{axis}" WHERE rowid=1""",
                    (name+str(i),name+str(i),i+10))
    gui(*drag(110,153,590,153),*edit(460,36,'Right'),*drag(610,49,610,150),*edit(20,120,'Bottom'))
    with sqlite3.connect(source) as db:
        for name,title in [('lists','Right'),('swimlanes','Bottom')]:
            axis=db.execute("SELECT table_name FROM _ferretdb_collections WHERE name=?",(name,)).fetchone()[0]
            assert db.execute(f"""SELECT json_extract(_ferretdb_sjson,'$._id') FROM "{axis}"
                WHERE json_extract(_ferretdb_sjson,'$.title')=?""",(title,)).fetchall()==[(name+'9',)]
    assert moved<3*1024*1024,moved
    print('Database bytes',size,'initial DOS read bytes',first,'scroll and edit run bytes',moved,flush=True)

if __name__=='__main__':
    for cpu in [68000,68020,68040]:
        with tempfile.TemporaryDirectory(dir=os.environ['TMPDIR']) as path:
            work=Path(path)
            fixture(work)
            if cpu==68000:
                sample={name:(work/name).read_bytes() for name in ('wekan.sqlite','Board.id')}
            exercise(work,cpu)
    out=root/'dist'
    if all(p.name in ('WeSQLite.hunk','KanbanVB.hunk','.DS_Store') for p in out.iterdir()):
        for name,data in sample.items():
            with (out/name).open('xb') as f:
                f.write(data)
        print('SQLite sample ready in dist/')
    else:
        print('Kept existing data in dist/')
