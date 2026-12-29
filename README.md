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

## Try a FerretDB SQLite copy on Amiga

This experimental transfer works offline. Use a private, writable directory
and a trusted, disposable database backup. The database can contain accounts
and private data for every board. The transfer bypasses the application's
permissions, activity log and synchronization. Never replace a live database
with the output.

1. Run `./build.sh sqlite-test` and open `dist/` directly on the Amiga.
   It contains the four executables, `Board.id` and `wekan.sqlite`.
   No archive extraction is needed.
2. In AmigaShell, change to that directory, run `Stack 131072` and
   `ReadVB.hunk`. It reads `Board.id` and `wekan.sqlite`, writes `Board.map`
   with the original IDs and creates `KanbanVB.dat`.
3. Run `KanbanVB.hunk`. Rename a card, list or swimlane, or drag cards.
   The presence of `Board.map` disables creation and deletion to keep IDs
   stable. The optional HTTP view reads the same DAT file.
4. Close the editor. Run `WriteVB.hunk` to create `Edited.sqlite`. Compare
   that file with the input in a separate test environment. Move the output
   away before another export. Start each new import in a fresh directory.

The editor displays **SQLite copy** after import. If you see **+ LIST**,
you are editing a standalone DAT board. Keep the existing DAT files in
their original folder and use a separate directory for the import.
`WeSQLite.hunk` is a helper called by the two VB.NET programs.

If AmigaShell reports `file is not executable` after extraction, run
`Protect #?.hunk +e` inside the extracted program directory to restore
the execute flag. You can also use `Protect ReadVB.hunk +e` for one file.

Keep `WeSQLite.hunk` beside `ReadVB.hunk` and `WriteVB.hunk`. The data files
stay in the current directory. For example, with the programs in the parent
directory and both `Board.id` and `wekan.sqlite` in the current directory,
run `/ReadVB.hunk`, `/KanbanVB.hunk` and `/WriteVB.hunk` in AmigaShell.
The two transfer commands
use AmigaDOS 2.0+ and call the worker with a 128 KiB stack. The worker
deserializes the entire backup into RAM. Allow memory for the database,
its changes, SQLite and Workbench. The test uses 8 MiB of emulated RAM
for a small fixture. The input file size limit is 64 MiB.

For a separate test backup use SQLite's backup API, then set the **copy**
to `PRAGMA journal_mode=DELETE` and close it. Do not copy a running server's
main file alone. Put the board's string ID on one line in `Board.id`.
Keep the data files together. Do not mix maps or DAT files between transfers.

The worker discovers physical tables through `_ferretdb_collections`,
projects active objects in sort order and checks the SJSON types. It
requires string IDs up to 47 bytes, explicit list and swimlane references
and a numeric card sort field. The DAT limits above apply. Unsupported
titles fail the import. The worker checks the projected IDs, titles and
positions again before export. It preserves unrelated fields and updates
the order in affected cells using consecutive ranks starting at zero.
It rejects databases with triggers on export. It does not update external
attachments, maintain application-specific side tables or merge concurrent
edits. Only test snapshots produced by the maintained FerretDB fork have
been verified. Full WeKan, Weddy and WeLite deployments remain unverified.

## Build on the host

Install the .NET 10 SDK and Bash. The first build restores CopperSharp
1.1.0 from NuGet. Run `./build.sh` for the menu, or use these commands.

| Command | Result |
| --- | --- |
| `./build.sh all` | Build all eight programs under `dist-demos/` |
| `./build.sh KanbanVB` | Build just the interactive board |
| `./build.sh HttpVB ClientVB` | Build the HTTP pair |
| `./build.sh package` | Build and check `packages/WeNe-Amiga.zip` with zip and unzip |
| `./build.sh sqlite` | Build `packages/WeNe-SQLite-Amiga.zip` with the optional SQLite tools |
| `./build.sh sqlite-test` | Test both directions and prepare the unpacked SQLite demo in `dist/` |
| `./build.sh test` | Build and run the emulator tests |
| `./build.sh serve` | Run the HTTP demo locally under vamos |

`dist/` is reserved for SQLite testing. It contains the four SQLite workflow
programs. After successful tests, `sqlite-test` also places `Board.id` and
`wekan.sqlite` there if the directory contains no other data. It leaves
existing boards untouched. The DAT demos and HTTP server use `dist-demos/`.

The script uses dotnet on PATH or a local SDK in `.tools/dotnet/`.
It keeps its NuGet cache and temporary files under `.tools/`.

The SQLite build uses `m68k-amigaos-gcc` on PATH or downloads the pinned
[AmigaPorts toolchain](https://github.com/AmigaPorts/m68k-amigaos-gcc)
on Apple Silicon macOS and x86-64 Linux. It fetches the SQLite 3.50.4
amalgamation from sqlite.org and verifies the downloads with SHA-256.
Install curl, shasum, tar, zip and unzip. The default DAT build needs
neither GCC nor SQLite.

### Emulator tests

Use Python 3.12 and [vamos](https://github.com/cnvogelg/amitools/blob/main/docs/vamos/index.rst).
The tests map guest port 18087 to a temporary host port.

    python3.12 -m venv .tools/venv
    .tools/venv/bin/python3 -m pip install -r requirements-test.txt
    ./build.sh test

For `./build.sh sqlite-test`, Python needs SQLite 3.45+ with JSONB,
`../welite/tests/wire.py` and a native build of the maintained FerretDB
fork at `../FerretDB/bin/ferretdb-sqlite` (or set `FERRETDB` to its absolute
path). The test starts isolated loopback servers with disposable databases.

Tests run in temporary volumes on emulated 68000, 68020 and 68040 CPUs.
They check editing, drag and drop, resizing, scrolling, migration, bad saves,
the console examples and repeated HTTP requests. PNG captures go to
`dist-demos/`. The server helper supplies listen and accept in its own Python
process because amitools 0.11.0 lacks these calls. The Amiga binaries use
the native socket API directly.

### Source layout

`src/SQLiteVB/` contains the C worker and the VB.NET sources shared by
`ReadVB` and `WriteVB`. Other directories contain VB.NET projects. The HTTP pair shares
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
