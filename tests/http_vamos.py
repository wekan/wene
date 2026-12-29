"""Keep tests isolated while a local WeNe demo is using the normal port."""
import sys
from pathlib import Path
from amitools.tools.vamos import main
from amitools.vamos.lib.BsdSocketLibrary import BsdSocketLibrary

cpu, port_arg = sys.argv[1:]
port = int(port_arg)
original_address = BsdSocketLibrary._address

def test_address(self, ctx):
    # Check the real sockaddr emitted by the VB program before redirecting it.
    assert original_address(self, ctx) == ("127.0.0.1", 18087)
    return "127.0.0.1", port

BsdSocketLibrary._address = test_address
if port == 0:
    sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
    from serve import listen, accept
    BsdSocketLibrary.listen = listen
    BsdSocketLibrary.accept = accept
    binary = "HttpVB"
else:
    binary = "ClientVB"

sys.argv = ["vamos", "-S", "-C", cpu, "-V", "work:" + str(Path.cwd()),
            "--cwd", "work:", "work:" + binary + ".hunk"]
sys.exit(main())
