"""Inject real Intuition messages in vamos and check the resulting Amiga file."""
import subprocess, sys, tempfile, shutil
from pathlib import Path

root = Path(__file__).resolve().parents[1]
dist = root / "dist-demos"
if len(sys.argv) > 1:
    from amitools.vamos.lib.IntuitionLibrary import IntuitionLibrary, REG_D0
    from amitools.tools.vamos import main
    from amitools.vamos.lib.ExecLibrary import ExecLibrary
    from functools import wraps
    old_wait = ExecLibrary.WaitPort
    @wraps(old_wait)
    def wait(self, ctx, msg_port):
        if pending:
            ui, window = pending.pop()
            assert ui._resize_window(ctx, window, 420, 128)
        return old_wait(self, ctx, msg_port)
    pending = []
    ExecLibrary.WaitPort = wait
    old_open = IntuitionLibrary.OpenWindow
    def opened(self, ctx):
        old_open(self, ctx)
        win = ctx.cpu.r_reg(REG_D0)
        if desktop:
            desktop.opened(ctx,self,win)
            return
        if events and events[0] == "small":
            events.pop(0)
            pending.append((self, win))
        for event in events:
            self.queue_idcmp(ctx, win, *map(int, event.split(',')))
        self.queue_idcmp(ctx, win, 512)
    IntuitionLibrary.OpenWindow = opened
    cpu, path, *events = sys.argv[1:]
    desktop = None
    if events == ['desktop']:
        from desktop import Desktop
        desktop = Desktop()
    stale = events[:1] == ['stale']
    if stale:
        events.pop(0)
    injected = ['vamos', '-S', '-m', '8192', '-s', '128', '-C', cpu, '-V', 'work:'+path, '--cwd', 'work:', '-g', 'png',
                '--display-output', path, 'work:KanbanVB.hunk']
    sys.argv = injected
    from amitools.vamos.lib.DosLibrary import DosLibrary
    if events[:1] == ['leap']:
        events.pop(0)
        original_stamp = DosLibrary.DateStamp
        @wraps(original_stamp)
        def leap_stamp(self,ctx,ds_ptr):
            result = original_stamp(self,ctx,ds_ptr)
            ctx.mem.w32(ds_ptr,18321)  # 29 February 2028
            return result
        DosLibrary.DateStamp = leap_stamp
    original_run = DosLibrary.RunCommand
    @wraps(original_run)
    def capture(self, ctx, b_addr, stack, args, length):
        task = ctx.mem.r32(ctx.mem.r32(4)+276)
        packet = ctx.mem.r32(task+88)
        assert ctx.mem.r32(packet) == 0x574e4531
        action = ctx.mem.r8(packet+4+10)
        status = original_run(self,ctx,b_addr,stack,args,length)
        if status == 0:
            assert ctx.mem.r32(packet) == 0x574e4f4b
        if status == 0 and action == 4:
            counts = packet+4+160*128
            print('LEAP_DUE',ctx.mem.r16(counts+2*(31+28)))
        if action in (1, 2):
            print('WRITE_STATUS', status)
        if stale and status == 0 and action == 0:
            # Simulate cached list permissions that no longer match disk.
            for index in (145, 146):
                ctx.mem.w8(packet+4+128*index+121, 1)
        if status == 0 and ctx.mem.r8(packet+4+10) == 3:
            data = bytes(ctx.mem.r_block(packet+4+160*128,33*128))
            for i in range(128,128*(1+data[0]),128):
                print("DETAIL",data[i+2:i+2+data[i+1]].decode('latin1'))
        return status
    DosLibrary.RunCommand = capture
    original_read = DosLibrary.Read
    bytes_read = 0
    def counted_read(self, ctx, fh_b_addr, buf_ptr, size):
        global bytes_read
        n = original_read(self, ctx, fh_b_addr, buf_ptr, size)
        bytes_read += max(n, 0)
        return n
    DosLibrary.Read = counted_read
    result = main()
    if desktop:
        desktop.check()
    print("DOS_BYTES", bytes_read)
    sys.exit(result)

tmp = root/'.tools/tmp'
tmp.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory(dir=tmp) as path:
    work = Path(path)
    shutil.copy(dist/'KanbanVB.hunk', work)
    state = work/'KanbanVB.dat'
    def run(cpu, *events, status=0):
        shot = work/'window-0001.png'
        shot.unlink(missing_ok=True)
        cmd = [sys.executable, str(Path(__file__).resolve()),str(cpu),path,*events]
        result = subprocess.run(cmd, cwd=work, timeout=40)
        assert result.returncode == status, result.returncode
        if status == 0:
            return shot.read_bytes()
    def drag(x,y,u,v):
        return [f'8,{x},{y},104',f'16,{u},{v},0',f'8,{u},{v},232']
    def click(x, y):
        return [f'8,{x},{y},104', f'8,{x},{y},232']
    def keys(*codes):
        return [f'2097152,0,0,{code}' for code in codes]
    def edit(x, y, text):
        return click(x, y) + keys(21, *map(ord, text), 13)
    def title(i):
        start = 864 + (i-1)*32
        data = state.read_bytes()
        return data[start+1:start+1+data[start]]
    def cell(i):
        return list(state.read_bytes()[i*24:i*24+24].rstrip(bytes(1)))

    backup = work/'KanbanVB.bak'
    for cpu in [68000,68020,68040]:
        state.unlink(missing_ok=True)
        backup.unlink(missing_ok=True)
        run(cpu,"desktop")
        before = run(cpu)
        if cpu == 68000:
            month = run(cpu,'leap',*click(430,21))
            year = run(cpu,'leap',*keys(67,89))
            assert before != month and month != year
            assert year != run(cpu,'leap',*keys(67,89,78))
            assert month == run(cpu,'leap',*keys(67,89,78,84),*click(15,56))
            assert before == run(cpu,'leap',*keys(67,89,27))
        assert not state.exists()
        (dist/'Kanban-before.png').write_bytes(before)
        after = run(cpu, *drag(108,52,478,116))
        (dist/'Kanban-after.png').write_bytes(after)
        saved = state.read_bytes()
        assert len(saved) == 2016 and cell(0) == [2] and cell(8) == [1]
        reopened = run(cpu)
        assert before != reopened and state.read_bytes() == saved
        assert run(cpu, *drag(460,110,40,77),
                   '8,105,52,104','16,288,122,0','524288,0,0,0') == reopened
        assert state.read_bytes() == saved
        run(cpu, *drag(460,110,120,52), *drag(120,52,120,70))
        assert cell(0) == [2,1] and not cell(8)
        run(cpu, *drag(300,52,120,88), *drag(475,52,120,106),
            *drag(120,136,120,120), *drag(610,60,610,72), *drag(300,136,120,120))
        assert cell(0) == [2,1,3,4,5,6], cell(0)
        run(cpu, *drag(610,60,610,150), *edit(120,52,'Z'))
        assert title(5) == b'Z', title(5)
        print(cpu, 'drag, reorder and scroll OK', flush=True)
        legacy = b'120000300000400000500000600000000000'
        state.write_bytes(legacy)
        assert run(cpu) == before
        run(cpu, *edit(120,88,'A'))
        assert backup.read_bytes() == legacy
        assert cell(0) == [1,2,7] and title(7) == b'A'
        run(cpu, *edit(120,88,'B'), *edit(120,37,'C'), *edit(30,52,'D'))
        assert [title(i) for i in [7,25,31]] == [b'B',b'C',b'D']
        run(cpu, *click(120,88), *keys(127,13), *click(120,37), *keys(127,13))
        assert not title(7) and cell(0) == [1,2] and title(25) == b'C'
        run(cpu, *edit(105,20,'L'), *edit(190,20,'S'))
        assert title(28) == b'L' and title(33) == b'S'
        run(cpu, *click(590,153), *click(480,37), *keys(127,13),
            *click(610,144), *click(30,110), *keys(127,13))
        assert not title(28) and not title(33)
        run(cpu, 'small','2,0,0,0', *drag(100,96,400,96), *edit(300,37,'X'))
        assert title(27) == b'X'
        saved = state.read_bytes()
        run(cpu, *click(120,52), *keys(21,13,27))
        assert state.read_bytes() == saved
        for bad in (b'1'*36, saved + b'x', b'\x02'+saved[1:]):
            state.write_bytes(bad)
            run(cpu, status=20)
            assert state.read_bytes() == bad
        print(cpu, 'migration, edits, resize and invalid files OK', flush=True)
