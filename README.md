# WeNe

WeNe is a WeKan prototype for classic Amiga computers. It uses VB.NET and
[CopperSharp](https://github.com/ilehtoranta/CopperSharp68k) to build native
MC68000 HUNK executables. The Amiga runs them without a .NET installation.

![WeNe Intuition board with Product and Release swimlanes](docs/kanban.png)

## Open an offline SQLite board

Run `./build.sh sqlite-test` on the host. Open the writable `dist/` directory
in AmigaShell on a Workbench screen of at least 640 × 200 with an 8-pixel font.
The directory contains `KanbanVB.hunk`, its helper `WeSQLite.hunk`,
`Board.id` and `wekan.sqlite`. Replace both HUNK files together when updating.
Start only the editor. It prints `SQLite board ready.` after the first page
has been drawn.

```
Stack 131072
KanbanVB.hunk
```

- Click a minicard to open the full card. Click Next or Prev, or use N
  (also Space) and P. Click Board or press Escape to return.
- Press E or Return on the open card to edit its title. Click a list or
  swimlane heading to rename it. Return saves and Escape cancels.
- Drag a minicard to move it. Scroll or resize to fetch another viewport.
  Renames and drops commit immediately to **the same wekan.sqlite**.

### Calendar

Click **Calendar** on the board or press **C**. Use **Month** (M) or
**Year** (Y), **Prev** (P), **Next** (N) and **Today** (T). Click any
month row in Year to see that month. **Board** or Escape returns to Kanban.
Use a 640 × 200 or larger screen for the two-letter weekdays and full dates.

Weekends are shaded and today is highlighted. On SQLite boards, an underline
marks days with due cards in Year. Month shows the number due on each day,
up to 9999, using UTC like the full card. Calendar reads the whole board,
including cards outside the visible rows. Install both updated HUNK files
together. The standalone DAT demo has no due dates and shows dates only.

### WeKan Desktop

![Local HTTP controls in the Amiga board window](docs/desktop.png)

Click **WeKan Desktop** on the top bar or press **D** in the board view.
The panel replaces the board in the same window. The listener starts off.

1. Type a port from 1 to 65535 or keep 18087. Click the port to start
   replacing it. Backspace removes one digit.
2. Click **Start** or press **S**. Open the displayed URL in a browser on
   the same Amiga. A running TCP/IP stack with `bsdsocket.library` is required.
3. Click **Kanban** or press **Esc** to return without stopping the server.
   Reload the browser after editing or scrolling to see the current data.
4. **R** restarts the server. **S** stops it so you can change the port.
   Closing the editor also closes the listener. Port changes last until exit.

The listener serves a read-only HTML table on 127.0.0.1. Any local process
can read it while it runs. Enable it only on a trusted machine. The SQLite
editor serves the loaded page of list, lane and card titles. The DAT editor
serves the in-memory board. Both use the editor's existing data and leave
the standalone HttpVB demo independent.

### WeKan Security Core

The editor treats the operator as a local editor. It honors the
`roleExceptions.normal.write` lock for card and list titles and checks
both lists for a move. A locked list remains readable. A missing rule
allows the default write, and a malformed rule refuses it. Archived and
soft-deleted items are excluded. The SQLite worker reads permissions again
inside the write transaction, including the original list after scrolling.
Update both executables together. Run the index tool again on previously
indexed large copies to add the filtered page indexes.

Use a private, disposable backup. There is no login, per-user permission
lookup, activity creation or synchronization. Anyone who controls the file
can read or change it outside the editor. The HTTP demo reads a separate
DAT board and provides no authenticated API. Never open a live server file
or share the copy with another writer. The Amiga directory lock protects
one worker call at a time and other SQLite clients do not honor it.
Use SQLite's backup API on the host, set the copy to
`PRAGMA journal_mode=DELETE`, close it and put the board's string ID on
one line in `Board.id`. WAL snapshots are refused. Writes reject triggers.
Keep space free for a rollback journal and disk sorting.

For large copies, run `python3 tools/index_board.py path/to/wekan.sqlite`
on the host before transfer. This adds indexes to the copy for paging,
counts and related records. Without indexes SQLite may scan entire tables.
WeNe counts rows for scrollbars and fetches titles and IDs for at most six
columns by 24 visible rows. Opening a card reads its document and fetches
related records for the requested page. The cache target is 256 KiB and
SQLite's heap limit is 2 MiB. An oversized individual document or query
can exceed that limit. Classic AmigaDOS file offsets limit files to under
2 GiB and vertical scrolling supports up to one million rows.

The editor expects FerretDB SJSON with string IDs up to 47 bytes, explicit
list and swimlane IDs and numeric sort values. A move needs a representable
sort value between neighbors. Editable titles fit 31 printable Latin-1
characters. Other titles display as `...` on the board and cannot be renamed.

![Open SQLite card in the Intuition window](docs/sqlite-card.png)

The text view follows Meteor 3 WeKan's card sections, board section and
field order, hidden sections and display flags. It uses English labels,
UTC dates and up to 256 pages. Unsupported characters appear as `?`.
Some structured values appear as IDs or JSON. Attachments are listed by
name. Interactive widgets, server-computed values and permission-dependent
visibility are incomplete. Only titles and card positions can be edited.
Refresh the checked-in defaults from WeKan's portable Card Fields catalog.
Install the WeKan development dependencies for the generator. Check the
table with `node tools/card_fields.cjs ../../.. --check` and regenerate with
`node tools/card_fields.cjs ../../.. > src/SQLiteVB/fields.inc`.

## Separate standalone DAT demo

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
| `./build.sh all` | Build all eight programs under `dist-demos/` |
| `./build.sh KanbanVB` | Build just the standalone DAT demo |
| `./build.sh HttpVB ClientVB` | Build the HTTP pair |
| `./build.sh package` | Build and check `packages/WeNe-Amiga.zip` with zip and unzip |
| `./build.sh sqlite` | Build `packages/WeNe-SQLite-Amiga.zip` with the optional SQLite tools |
| `./build.sh sqlite-test` | Test both directions and prepare the unpacked SQLite demo in `dist/` |
| `./build.sh test` | Build and run the emulator tests |
| `./build.sh security-test` | Compare native Security Core decisions on three emulated CPUs |
| `./build.sh serve` | Run the HTTP demo locally under vamos |

`dist/` is reserved for SQLite testing. It contains the two SQLite workflow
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

`src/SQLiteVB/` builds the Intuition editor with SQLite storage using
the shared `src/KanbanVB/` sources. The C worker uses the AmigaDOS VFS in
`disk.c` and renders card fields in `details.inc`.
Other directories contain VB.NET projects. The HTTP pair shares
`Network.vb`. The editor and server share `Board.vb`. The file and window
demos share `Stage.vb`.
`HelloVB` prints a greeting. `CardVB` checks twelve example permission
combinations using the same VB.NET policy as the SQLite editor.
`SecurityVB` is a test-only HUNK. It emits all 67,584 decisions for eleven
actions including unknown, six roles and ten Boolean facts. The host checks
the result against a pinned digest and, when available, the WeLite Python
reference and its VB.NET source copy under `comparisons/security-core/`.
`BoardVB` exercises objects, arrays, strings and garbage
collection using a 32 KiB managed pool. The build invokes the CopperSharp
CLI for this last program. Projects with `RemoveIntegerChecks` enabled
omit checked integer arithmetic to avoid unsupported CIL instructions.

The programs were built with .NET SDK 10.0.405 on macOS ARM64. The original
Intuition board and HTTP page have also been tried in FS-UAE on an
emulated Amiga 1200. Physical hardware remains untested.

See [development phases and current status](TODO.md), [CHANGELOG.md](CHANGELOG.md) and [LICENSE](LICENSE).
