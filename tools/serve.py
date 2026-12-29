"""Supply just the two missing calls for HttpVB in this vamos process."""
from pathlib import Path
import sys
from amitools.tools.vamos import main
from amitools.vamos.lib.BsdSocketLibrary import BsdSocketLibrary, REG_D0, REG_D1, REG_A0, REG_A1

def listen(self, ctx):
    sock = self.socks.get(ctx.cpu.r_reg(REG_D0))
    if sock is None or sock.getsockname()[0] != '127.0.0.1':
        return self._fail(ctx, 'EACCES')
    try:
        sock.listen(ctx.cpu.r_reg(REG_D1))
        print('READY', sock.getsockname()[1], flush=True)
        return 0
    except OSError as error:
        return self._fail(ctx, error)

def accept(self, ctx):
    sock = self.socks.get(ctx.cpu.r_reg(REG_D0))
    if sock is None or ctx.cpu.r_reg(REG_A0) or ctx.cpu.r_reg(REG_A1):
        return self._fail(ctx, 'EINVAL')
    try:
        conn, _ = sock.accept()
        conn.settimeout(5)
        number = self.putSock(conn)
        if number < 0:
            conn.close()
            return self._fail(ctx, 'EMFILE')
        return number
    except OSError as error:
        return self._fail(ctx, error)

if __name__ == '__main__':
    BsdSocketLibrary.listen = listen
    BsdSocketLibrary.accept = accept
    volume = Path(__file__).resolve().parents[1] / "dist-demos"
    sys.argv = ["vamos", "-S", "-C", "68000", "-V", "work:" + str(volume),
                "--cwd", "work:", "work:HttpVB.hunk"]
    sys.exit(main())
