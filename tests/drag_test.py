"""Inject real Intuition messages in vamos and check the resulting Amiga file."""
import subprocess, sys, tempfile, shutil
from pathlib import Path

root = Path(__file__).resolve().parents[1]
dist = root / "dist"
if len(sys.argv) > 1:
    from amitools.vamos.lib.IntuitionLibrary import IntuitionLibrary, REG_D0
    from amitools.tools.vamos import main
    old_open = IntuitionLibrary.OpenWindow
    def opened(self, ctx):
        old_open(self, ctx)
        win = ctx.cpu.r_reg(REG_D0)
        for event in events:
            self.queue_idcmp(ctx, win, *map(int, event.split(',')))
        self.queue_idcmp(ctx, win, 512)
    IntuitionLibrary.OpenWindow = opened
    cpu, path, *events = sys.argv[1:]
    injected = ['vamos', '-S', '-C', cpu, '-V', 'work:'+path, '--cwd', 'work:', '-g', 'png',
                '--display-output', path, 'work:KanbanVB.hunk']
    sys.argv = injected
    sys.exit(main())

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
        result = subprocess.run(cmd, cwd=work, timeout=15)
        assert result.returncode == status, result.returncode
        if status == 0:
            return shot.read_bytes()
    def drag(x,y,u,v):
        return [f'8,{x},{y},104',f'16,{u},{v},0',f'8,{u},{v},232']
    for cpu in [68000,68020,68040]:
        state.unlink(missing_ok=True)
        before = run(cpu)
        assert not state.exists()
        (dist/'Kanban-before.png').write_bytes(before)
        after = run(cpu, *drag(108,38,478,116))
        (dist/'Kanban-after.png').write_bytes(after)
        print(cpu,state.read_text(),flush=True)
        assert state.read_text()=='200000300000400000500000600000100000'
        saved = state.read_text()
        reopened = run(cpu)
        assert before != reopened and state.read_text() == saved
        # Invalid drops, clicks in a gap, and losing focus cancel the preview.
        assert run(cpu, *drag(460,110,40,77), *drag(100,54,480,135),
                   '8,105,38,104','16,288,122,0','524288,0,0,0') == reopened
        assert state.read_text() == saved
        # Restore the original first card, then reorder in the same list.
        run(cpu, *drag(460,110,120,38), *drag(120,38,120,64))
        assert state.read_text() == '210000300000400000500000600000000000'
        # Pack every card into one cell, then move the last one back out.
        run(cpu, *drag(300,38,120,90), *drag(475,38,120,98),
            *drag(120,110,120,98), *drag(300,110,120,98))
        assert state.read_text() == '213456'+'0'*30, state.read_text()
        run(cpu, *drag(120,93,305,120))
        assert state.read_text() == '213450'+'0'*18+'600000'+'0'*6
        state.write_text('1'*36)
        run(cpu, status=20)
        assert state.read_text() == '1'*36
        print(cpu, 'reopen, cancel, reorder, stack, invalid file OK', flush=True)
