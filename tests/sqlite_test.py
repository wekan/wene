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
            'lists':[dict(_id='todo',title='TODO'),dict(_id='done',title='DONE')],
            'swimlanes':[dict(_id='s',title='Lane')],
            'cards':[dict(_id='c',title='Ää',listId='todo',swimlaneId='s',
                          createdAt=DateMs(1700000000000),description='日本語',
                          nested=[True,Long(123456789012)]),
                     dict(_id='d',title='Other',listId='done',swimlaneId='s')]
        }.items():
            for i, doc in enumerate(docs):
                if name != 'boards':
                    doc.update(boardId='b',sort=float(i),archived=False)
            client.command({'insert':name,'documents':docs})
    with sqlite3.connect(folder/'wekan.sqlite') as src, sqlite3.connect(work/'wekan.sqlite') as dest:
        src.backup(dest)
        dest.execute('PRAGMA journal_mode=delete')
    (work/'Board.id').write_text('b\n')

def exercise(work, cpu):
    import shutil
    for name in ('ReadVB','WriteVB','WeSQLite','KanbanVB'):
        shutil.copy(root/'dist'/(name+'.hunk'),work)
    def run(name,status=0,folder="work:"):
        proc=subprocess.run([sys.executable,'-m','amitools.tools.vamos','-S','-m','8192',
            '-s','128','-C',str(cpu),'-V','work:'+str(work),'--cwd',folder,'work:'+name+'.hunk'],
            cwd=work,timeout=60,capture_output=True)
        assert proc.returncode==status,(name,proc.returncode,proc.stdout,proc.stderr)
        return proc.stdout
    def gui(*events):
        subprocess.run([sys.executable,root/'tests/drag_test.py',str(cpu),work,*events],
                       cwd=work,timeout=30,check=True)
    source=work/'wekan.sqlite'
    before=source.read_bytes()
    # Launch from the parent, with only the snapshot in the working directory.
    child=work/'2'
    child.mkdir()
    shutil.copy(source,child)
    assert b'Missing Board.id' in run('ReadVB',20,'work:2')
    assert b'Run ReadVB.hunk' in run('WriteVB',20,'work:2')
    shutil.copy(work/'Board.id',child)
    assert b'KanbanVB.hunk' in run('ReadVB',0,'work:2')
    assert b'Edited.sqlite' in run('WriteVB',0,'work:2')
    assert (child/'Edited.sqlite').exists() and not (work/'KanbanVB.dat').exists()
    help_text=run('WeSQLite',20)
    assert b'ReadVB.hunk' in help_text and b'WriteVB.hunk' in help_text
    assert not (work/'Board.map').exists()
    target=work/'Edited.sqlite'
    dat=work/'KanbanVB.dat'
    # Unsupported characters must never be silently replaced or truncated.
    with sqlite3.connect(source) as db:
        table=db.execute("SELECT table_name FROM _ferretdb_collections WHERE name='cards'").fetchone()[0]
        db.execute(f"""UPDATE "{table}" SET _ferretdb_sjson=jsonb_set(_ferretdb_sjson,'$.title','日本語')""")
    run('ReadVB',20)
    assert not dat.exists() and not (work/'Board.map').exists()
    source.write_bytes(before)
    assert b'KanbanVB.hunk' in run('ReadVB')
    assert dat.read_bytes()[864:867]==b'\x02\xc4\xe4'
    assert b'fresh directory' in run('ReadVB',20)
    # In a mapped board a delete or creation could silently reassign an ID.
    gui('8,110,52,104','8,110,52,232','2097152,0,0,127','2097152,0,0,13',
        '8,110,70,104','8,110,70,232','2097152,0,0,65','2097152,0,0,13')
    assert dat.read_bytes()[:2]==bytes([1,0]) and dat.read_bytes()[864:867]==b'\x02\xc4\xe4'
    gui('8,110,52,104','8,110,52,232','2097152,0,0,21','2097152,0,0,196',
        '2097152,0,0,65','2097152,0,0,13','8,110,52,104','16,400,72,0','8,400,72,232')
    # The second card update conflicts only after the first one succeeds.
    with sqlite3.connect(source) as db:
        table=db.execute("SELECT table_name FROM _ferretdb_collections WHERE name='cards'").fetchone()[0]
        db.execute(f"""CREATE UNIQUE INDEX fail_second ON "{table}"(
            CASE WHEN json_extract(_ferretdb_sjson,'$._id')='d'
             AND json_extract(_ferretdb_sjson,'$.sort')=0 THEN 'ÄA'
             ELSE json_extract(_ferretdb_sjson,'$.title') END)""")
    snapshot=source.read_bytes()
    run('WriteVB',20)
    assert not target.exists() and source.read_bytes()==snapshot
    source.write_bytes(before)
    assert b'Edited.sqlite' in run('WriteVB')
    assert source.read_bytes()==before
    saved=target.read_bytes()
    run('WriteVB',20)
    assert target.read_bytes()==saved
    folder=work/'result'
    folder.mkdir()
    target.rename(folder/'wekan.sqlite')
    with sqlite3.connect(folder/'wekan.sqlite') as db:
        assert db.execute('PRAGMA integrity_check').fetchall()==[('ok',)]
    with server(folder) as client:
        card=client.find('cards','c')[0]
        assert card['title']=='ÄA' and card['listId']=='done' and card['sort']==1,card
        assert type(card['sort']) is float
        assert card['description']=='日本語' and type(card['createdAt']) is DateMs
        assert card['nested']==[True,123456789012] and type(card['nested'][1]) is Long
        assert client.find('cards','d')[0]['sort']==0
        client.command({'update':'cards','updates':[{'q':{'_id':'c'},'u':{'$set':{'title':'New'}}}]})
    with sqlite3.connect(folder/'wekan.sqlite') as src, sqlite3.connect(source) as dest:
        src.backup(dest)
        dest.execute('PRAGMA journal_mode=delete')
    run('WriteVB',20)
    assert not target.exists()
    dat.unlink()
    (work/'KanbanVB.bak').unlink(missing_ok=True)
    (work/'Board.map').unlink()
    run('ReadVB')
    assert b'\x03New' in dat.read_bytes()
    print(cpu,'FerretDB -> Amiga -> FerretDB -> Amiga OK',flush=True)

if __name__=='__main__':
    for cpu in [68000,68020,68040]:
        with tempfile.TemporaryDirectory(dir=os.environ['TMPDIR']) as path:
            work=Path(path)
            fixture(work)
            if cpu==68000:
                sample={name:(work/name).read_bytes() for name in ('wekan.sqlite','Board.id')}
            exercise(work,cpu)
    # Only seed a clean workspace. Never mix sample IDs with an existing board.
    out=root/'dist'
    if all(p.name in ('ReadVB.hunk','WriteVB.hunk','WeSQLite.hunk','KanbanVB.hunk','.DS_Store')
           for p in out.iterdir()):
        for name,data in sample.items():
            with (out/name).open('xb') as f:
                f.write(data)
        print('SQLite sample ready in dist/')
    else:
        print('Kept existing data in dist/')
