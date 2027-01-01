# Upcoming WeNe release

- [Open Month and Year from the native board](https://github.com/wekan/wene/commit/164e1c41b0eb38b885ec82f07ac3499fc4cdc4c5).
  Press C for Calendar and select a month row in Year to open it. SQLite
  boards show due dates across the board. The DAT demo shows dates only.
  Update both SQLite HUNK files together. Thanks to xet7.

- [Open WeKan Desktop from the native board](https://github.com/wekan/wene/commit/df1aac2eb35f9e4ef0ca825d53606f7d45559184).
  Choose a local port, start or stop the read-only HTTP view and switch back
  to Kanban. Both DAT and SQLite builds support these controls. Thanks to xet7.

- [Generate offline card fields from WeKan Core](https://github.com/wekan/wene/commit/84483b9d08810f3d5dbb374ae76a2d93346d39d8).
  The generator shares WeKan's field mappings and defaults. The 40 fields
  in the SQLite editor remain unchanged. Thanks to xet7.

- [Use WeKan Security Core in the Amiga SQLite editor](https://github.com/wekan/wene/commit/d05ee03672274beacff2a54f2ef00020288de25b).
  Offline title edits and moves respect normal editor list locks. Install
  both HUNK files together and rerun the index tool on large backups.
  The editor still assumes a trusted local operator. Thanks to xet7.

- Fix "Missing SQLite result." on opening the board. Exchange the visible
  page and card details through a shared buffer during RunCommand. Replace
  both KanbanVB.hunk and WeSQLite.hunk together. Thanks to xet7.

- Open minicards in a paged text view following Meteor 3 board section and
  field settings. Keep dragging for moves. Thanks to xet7.

- Read the viewport from disk and commit title and position changes directly
  to an offline SQLite snapshot. Replace ReadVB and WriteVB with one editor
  and test a database larger than emulated RAM. Thanks to xet7.

- Reserve `dist/` for the SQLite test board and its two executables. Keep
  demos in `dist-demos/` and archives in `packages/`. Locate the SQLite helper
  beside the commands and report missing input files. Thanks to xet7.

- Preserve execute permissions in both Amiga ZIPs and verify them after
  extraction. Show the SQLite import and export commands when the helper
  is launched directly. Thanks to xet7.

- Import a small offline FerretDB SQLite board, rename items and move cards
  in Intuition, then export a separate database. Add a native MC68000 SQLite
  worker, build menu entries and round-trip tests. Thanks to xet7.

- Create, rename and delete cards, lists and swimlanes. Resize and scroll
  the Intuition window. Support 24 cards, six lists and six swimlanes.
  Thanks to xet7.
- Read the same board in the editor and local HTTP view. Upgrade six-card
  saves on edit and keep the previous save as a backup. Thanks to xet7.
- Drag and reorder cards across lists and swimlanes in an
  Amiga Intuition window. Save moves in `KanbanVB.dat` and restore them
  when the board opens. Thanks to xet7.
- Serve a local board page across repeated browser reloads and
  include an Amiga HTTP client and
  examples for file storage, graphics, managed objects and card permissions.
  Thanks to xet7.
- Build native MC68000 executables with VB.NET and CopperSharp, test them
  in vamos and package the Amiga binaries as a ZIP. Thanks to xet7.
