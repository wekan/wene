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

- Drag a card to reorder it or move it between lists and swimlanes.
  Release over a header to cancel. Drag near an edge to scroll.
- Click **+ Card**, **+ LIST** or **+ SWIMLANE** to add an item.
  Click a card or header to edit its title in the bottom bar.
- Backspace removes a character and Ctrl-U clears the title. Return or
  **OK** saves the edit. Escape cancels it.
- Press Delete or click **DEL**, then press Return to confirm. Only empty
  lists and swimlanes can be removed. Keep at least one of each.
- Resize the window from the lower right. Drag a scrollbar or click its
  track to page through the board.

A board holds 24 cards, six lists and six swimlanes. Titles can contain
up to 31 printable Latin-1 characters. Click a clipped title to see it in full.

Run one editor per directory. Each saved change writes `KanbanVB.dat` in
the current directory. The first edit upgrades a six-card save automatically.
`KanbanVB.bak` holds the previous save and is read if the main file is
missing. To reset, close the editor and move both files elsewhere.
If saving fails, changes remain in memory. Check the disk and save again
before closing the window.

## Try the HTTP demo

The separate web demo requires a working TCP/IP stack with
`bsdsocket.library`. Run `HttpVB.hunk` and open
<http://127.0.0.1:18087/> in IBrowse, or run `ClientVB.hunk` in another
Shell. The server handles one connection at a time and stays up for reloads.
It listens only on the local machine.

Start `KanbanVB.hunk` and `HttpVB.hunk` in the same directory. Reload the
browser to see the last saved board. The page is read-only. A malformed
board returns HTTP 503 until the file is repaired or restored.

`FileVB.hunk` and `WindowVB.hunk` are separate examples that share
`vb-demo.stage`. WeNe does not yet connect to a WeKan server.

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
They check editing, drag and drop, resizing, scrolling, migration, bad saves,
the console examples and repeated HTTP requests. PNG captures go to
`dist/`. The server helper supplies listen and accept in its own Python
process because amitools 0.11.0 lacks these calls. The Amiga binaries use
the native socket API directly.

### Source layout

Each directory in `src/` contains a VB.NET project. The HTTP pair shares
`Network.vb`. The editor and server share `Board.vb`. The file and window
demos share `Stage.vb`.
`HelloVB` prints a greeting. `CardVB` checks twelve example permission
combinations. `BoardVB` exercises objects, arrays, strings and garbage
collection using a 32 KiB managed pool. The build invokes the CopperSharp
CLI for this last program. Projects with `RemoveIntegerChecks` enabled
omit checked integer arithmetic to avoid unsupported CIL instructions.

The programs were built with .NET SDK 10.0.405 on macOS ARM64. The original
Intuition board and HTTP page have also been tried in FS-UAE on an
emulated Amiga 1200. Physical hardware remains untested.

See [development phases and current status](TODO.md), [CHANGELOG.md](CHANGELOG.md) and [LICENSE](LICENSE).
