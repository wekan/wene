"""Run the actual CopperSharp policy in vamos on all supported test CPUs."""
import hashlib
from pathlib import Path
import runpy
import subprocess
import sys

root = Path(__file__).resolve().parents[1]
comparison = root.parent / 'welite/comparisons/security-core'
reference = comparison / 'python/secvec.py'
# WeLite secvec.py in action, role, mask order. Standalone clones use this
# checksum so building a native test needs no other repository or compiler.
digest = '7fed2cb6b2e7adc0db2128efde1d2158c2ddcffa4fe7dcfdcc13ba42ea28ec6f'
if reference.exists():
    policy = runpy.run_path(str(reference))
    expected = bytes(48 + policy['expected'](action, role, mask)
                     for action in policy['ACTIONS'] for role in policy['ROLES']
                     for mask in range(1024))
    assert hashlib.sha256(expected).hexdigest() == digest
    mirror = comparison / 'vbnet/SecurityCore.vb'
    if mirror.exists():
        assert mirror.read_bytes() == (root / 'src/SecurityCore.vb').read_bytes()

folder = Path(sys.argv[1]).resolve()
for cpu in (68000, 68020, 68040):
    output = subprocess.check_output(
        [sys.executable, '-m', 'amitools.tools.vamos', '-S', '-C', str(cpu),
         '-V', 'work:' + str(folder), '--cwd', 'work:', 'work:SecurityVB.hunk'],
        cwd=folder, timeout=60)
    assert len(output) == 67584 and hashlib.sha256(output).hexdigest() == digest, cpu
    print(cpu, 'all 67584 Security Core decisions match the WeLite reference')
