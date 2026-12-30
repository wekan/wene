"""Drive the compiled Intuition menus and use real loopback sockets in vamos."""
import socket
import sys
from pathlib import Path
from amitools.vamos.lib.BsdSocketLibrary import BsdSocketLibrary, REG_D0, REG_D1, REG_A0

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'tools'))
from serve import listen, accept


class Desktop:
    def __init__(self):
        self.replies = []
        self.browser = None
        with socket.socket() as sock:
            sock.bind(('127.0.0.1',0))
            self.port = sock.getsockname()[1]
        old_close = BsdSocketLibrary.CloseSocket

        test = self
        def nonblocking(self,ctx):
            assert ctx.cpu.r_reg(REG_D1) == 0x8004667e
            assert ctx.mem.r32(ctx.cpu.r_reg(REG_A0)) == 1
            self.socks[ctx.cpu.r_reg(REG_D0)].setblocking(False)
            return 0

        def started(self,ctx):
            assert listen(self,ctx) == 0
            test.listener = ctx.cpu.r_reg(REG_D0)
            sock = self.socks[ctx.cpu.r_reg(REG_D0)]
            assert sock.getsockname() == ('127.0.0.1',test.port)
            test.browser = socket.create_connection(sock.getsockname(),timeout=3)
            test.browser.sendall(b'GET / HTTP/1.0\r\n\r\n')
            return 0

        def closed(self,ctx):
            fd = ctx.cpu.r_reg(REG_D0)
            is_peer = fd != test.listener
            result = old_close(self,ctx)
            if is_peer:
                with test.browser as conn:
                    data = bytearray()
                    while chunk := conn.recv(4096):
                        data.extend(chunk)
                assert data.startswith(b'HTTP/1.0 200 OK') and data.endswith(b'</table>'), data[:150]
                assert b'Test HTTP' in data or b'\xc4\xe4' in data, data[:300]
                test.replies.append(data)
                if len(test.replies)==1:
                    test.click(ctx,300,23)  # back to settings
                    test.click(ctx,145,67)  # restart
                else:
                    test.click(ctx,50,67)  # stop
                    test.click(ctx,30,23)
                    test.ui.queue_idcmp(ctx,test.win,512)
            return result
        BsdSocketLibrary.listen = started
        BsdSocketLibrary.accept = accept
        BsdSocketLibrary.IoctlSocket = nonblocking
        BsdSocketLibrary.CloseSocket = closed

    def click(self,ctx,x,y):
        self.ui.queue_idcmp(ctx,self.win,8,x,y,104)
        self.ui.queue_idcmp(ctx,self.win,8,x,y,232)

    def opened(self,ctx,ui,win):
        self.ui,self.win = ui,win
        self.click(ctx,300,23)
        self.ui.queue_idcmp(ctx,win,2097152,0,0,48)
        self.click(ctx,55,67)  # refuse port zero
        self.click(ctx,205,45)
        for digit in str(self.port):
            ui.queue_idcmp(ctx,win,2097152,0,0,ord(digit))
        self.click(ctx,50,67)
        self.click(ctx,35,23)  # serve with the board visible

    def check(self):
        assert len(self.replies)==2 and self.replies[0]==self.replies[1]
        with socket.socket() as sock:
            assert sock.connect_ex(('127.0.0.1',self.port))!=0
        print('Desktop HTTP OK')
