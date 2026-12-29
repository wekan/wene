"""Run prebuilt hunks in a fresh volume, without touching saved demo state."""
from pathlib import Path
import subprocess as sp
import sys
import socket
import select
import shutil
import tempfile

root = Path(__file__).resolve().parents[1]
dist = root / "dist-demos"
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
                assert b"<th>PRODUCT</th>" in page and b"<th>TO DO</th>" in page, page
                assert b"<p>Test HTTP</p><p>Add search</p>" in page, page
                assert page.endswith(b"</tr></table>"), page
                # A disconnected browser, reloads and a bad save must not stop accept.
                with socket.create_connection(("127.0.0.1", port), timeout=3):
                    pass
                for _ in range(3):
                    assert run("ClientVB", cpu) == page
                board = work/"KanbanVB.dat"
                keys = [f"2097152,0,0,{code}" for code in (21, 60, 38, 62, 228, 13)]
                sp.run([sys.executable, root/"tests/drag_test.py", str(cpu), path,
                        "8,108,52,104", "8,108,52,232", *keys], cwd=work, check=True, timeout=20)
                # Read raw bytes before vamos converts console output to UTF-8.
                with socket.create_connection(("127.0.0.1", port), timeout=5) as conn:
                    conn.sendall(b"GET / HTTP/1.0\r\n\r\n")
                    with conn.makefile("rb") as stream:
                        edited = stream.read()
                assert b"<p>&lt;&amp;&gt;\xe4</p>" in edited, edited
                assert b"Test HTTP" not in edited
                board.write_bytes(b"bad")
                assert run("ClientVB", cpu).startswith(b"HTTP/1.0 503 ")
                board.unlink()
                assert run("ClientVB", cpu) == page
                assert server.poll() is None
            finally:
                if server.poll() is None:
                    server.kill()
        print(cpu, label.decode(), "OK", flush=True)
    assert run("FileVB") == b"TODO: Test HTTP\n"
