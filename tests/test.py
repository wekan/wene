"""Run prebuilt hunks in a fresh volume, without touching saved demo state."""
from pathlib import Path
import subprocess as sp
import sys
import socket
import select
import shutil
import tempfile

root = Path(__file__).resolve().parents[1]
dist = root / "dist"
tmp = root / ".tools/tmp"
tmp.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory(dir=tmp) as path:
    work = Path(path)
    for binary in dist.glob("*.hunk"):
        shutil.copy(binary, work)
    def run(name, cpu=68000, args=(), status=0):
        if name == "ClientVB":
            cmd = [sys.executable, root/"tests/http_vamos.py", str(cpu), str(port)]
        else:
            cmd = [sys.executable, "-m", "amitools.tools.vamos", "-S", "-C", str(cpu),
                   "-V", "work:"+path, "--cwd", "work:", *args, "work:"+name+".hunk"]
        r = sp.run(cmd, cwd=work, capture_output=True, timeout=15)
        assert r.returncode == status and not r.stderr, (name, r.returncode, r.stderr, r.stdout)
        return r.stdout
    state = work/"vb-demo.stage"
    state.write_bytes(b"bad")
    run("FileVB", status=20)
    assert state.read_bytes() == b"bad"
    state.unlink()
    for i, cpu in enumerate([68000, 68020, 68040]):
        assert run("HelloVB", cpu) == b"Hello from VB.NET on Amiga!\n"
        assert run("CardVB", cpu) == b"000000101010\n"
        assert run("BoardVB", cpu) == b"TODO  Read card\nDOING Build card\nDONE  Test card\n"
        label = [b"TODO", b"DOING", b"DONE"][i]+b": Test HTTP"
        assert run("FileVB", cpu) == label+b"\n"
        assert state.read_text() == str(i)
        images = work/"png"
        images.mkdir(exist_ok=True)
        run("WindowVB", cpu, ["-g","png","--display-output",str(images)])
        shot = images/"window-0001.png"
        assert shot.read_bytes().startswith(b"\x89PNG")
        shutil.copy(shot, dist/f"Board-{cpu}.png")
        shot.unlink()
        with sp.Popen([sys.executable, root/"tests/http_vamos.py", str(cpu), "0"], cwd=work, stdout=sp.PIPE) as server:
            try:
                assert select.select([server.stdout], [], [], 10)[0], "Server startup timeout"
                ready = server.stdout.readline()
                assert ready.startswith(b"READY "), ready
                port = int(ready.split()[1])
                page = run("ClientVB", cpu)
                assert page.startswith(b"HTTP/1.0 200 OK\r\n")
                assert page.endswith(b"<p>"+label+b"</p>"), page
                # A disconnected browser, reloads and a bad save must not stop accept.
                with socket.create_connection(("127.0.0.1", port), timeout=3):
                    pass
                for _ in range(3):
                    assert run("ClientVB", cpu) == page
                state.write_bytes(b"bad")
                assert run("ClientVB", cpu).startswith(b"HTTP/1.0 503 ")
                state.write_text(str((i+1) % 3))
                next_label = [b"DOING", b"DONE", b"TODO"][i]
                assert run("ClientVB", cpu).endswith(next_label + b": Test HTTP</p>")
                state.write_text(str(i))
                assert server.poll() is None
            finally:
                if server.poll() is None:
                    server.kill()
        print(cpu, label.decode(), "OK", flush=True)
    assert run("FileVB") == b"TODO: Test HTTP\n"
