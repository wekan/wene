# WeNe

WeNe is a WeKan prototype for classic Amiga computers. It uses VB.NET and
[CopperSharp](https://github.com/ilehtoranta/CopperSharp68k) to build native
MC68000 HUNK executables. The Amiga runs them without a .NET installation.

![WeNe Intuition board with Product and Release swimlanes](docs/kanban.png)

## Run the Intuition board

Extract `WeNe-Amiga.zip` to a writable directory and open it in AmigaShell.
Use a Workbench screen of at least 640 × 200 with an 8-pixel font.

    Stack 32768
    KanbanVB.hunk

Drag a card with the left mouse button. The dark tile previews its new
position. Release over a list to move it, or over the header to cancel.
You can reorder cards and move them between swimlanes. All six cards fit
in a single cell. Close the window with the Workbench close gadget.

WeNe saves each move to `KanbanVB.dat` in the current directory. Run one
instance per directory. To reset, close the window and rename the data file.
The prototype uses fixed card titles, lists and swimlanes.

## Try the HTTP demo

The separate web demo requires a working TCP/IP stack with
`bsdsocket.library`. Run `HttpVB.hunk` and open
<http://127.0.0.1:18087/> in IBrowse, or run `ClientVB.hunk` in another
Shell. The server handles one connection at a time and stays up for reloads.
It listens only on the local machine.

Run `FileVB.hunk` in the same directory to advance the Test HTTP card,
then reload the page. `WindowVB.hunk` displays that state for five seconds.
These three programs share `vb-demo.stage`. The drag-and-drop board uses
its own file. Neither demo connects to a WeKan server.

## Build on the host

Install the .NET 10 SDK and Bash. The first build restores CopperSharp
1.1.0 from NuGet. Run `./build.sh` for the menu, or use these commands.

| Command | Result |
| --- | --- |
| `./build.sh all` | Build all eight programs under `dist/` |
| `./build.sh KanbanVB` | Build just the interactive board |
| `./build.sh HttpVB ClientVB` | Build the HTTP pair |
| `./build.sh package` | Build and check `dist/WeNe-Amiga.zip` with zip and unzip |
| `./build.sh test` | Build and run the emulator tests |
| `./build.sh serve` | Run the HTTP demo locally under vamos |

The script uses dotnet on PATH or a local SDK in `.tools/dotnet/`.
It keeps its NuGet cache and temporary files under `.tools/`.

### Emulator tests

Use Python 3.12 and [vamos](https://github.com/cnvogelg/amitools/blob/main/docs/vamos/index.rst).
The tests map guest port 18087 to a temporary host port.

    python3.12 -m venv .tools/venv
    .tools/venv/bin/python3 -m pip install -r requirements-test.txt
    ./build.sh test

Tests run in temporary volumes on emulated 68000, 68020 and 68040 CPUs.
They check drag and drop, cancellation, persisted order, malformed files,
the console examples and repeated HTTP requests. PNG captures go to
`dist/`. The server helper supplies listen and accept in its own Python
process because amitools 0.11.0 lacks these calls. The Amiga binaries use
the native socket API directly.

### Source layout

Each directory in `src/` contains a VB.NET project. The HTTP pair shares
`Network.vb`, and the file, window and server demos share `Stage.vb`.
`HelloVB` prints a greeting. `CardVB` checks twelve example permission
combinations. `BoardVB` exercises objects, arrays, strings and garbage
collection using a 32 KiB managed pool. The build invokes the CopperSharp
CLI for this last program. Projects with `RemoveIntegerChecks` enabled
omit checked integer arithmetic to avoid unsupported CIL instructions.

The programs were built with .NET SDK 10.0.405 on macOS ARM64. The
Intuition board and HTTP page have also been tried in FS-UAE on an
emulated Amiga 1200. Physical hardware remains untested.

See [CHANGELOG.md](CHANGELOG.md) and [LICENSE](LICENSE).
