# WeNe development

**Phase 3 is in verification.** The Intuition editor reads and updates an
offline SQLite copy directly. Next, compare cards from a sanitized deployment
with the same cards in Meteor 3 and test interactive edits in FS-UAE.

Run `./build.sh sqlite-test` for the board and `./build.sh test` for the demos.
See [README.md](README.md) for the controls and build instructions.

## WeKan Desktop

- [x] Open local HTTP controls from the top bar. Verify port selection,
  serving while Kanban is visible, restart and shutdown in both editors on
  68000, 68020 and 68040 in vamos.
- [ ] Check the same controls with a native TCP/IP stack on Amiga hardware.

## WeKan Security Core

- [x] Compile the VB.NET policy into native MC68000 code and check every
  decision against the WeLite model on 68000, 68020 and 68040 in vamos.
- [x] Apply normal editor list locks to offline renames and card moves.
  Recheck both lists inside the SQLite transaction.
- [ ] Derive identity, roles, active membership and assignments from trusted
  account data before exposing private boards through a network API.
- [ ] Test per-user visibility and revocation as part of that integration.

## Shared WeKan Core

- [x] Generate the offline field table from Card Fields and Settings.
  Check the mappings with `node tools/card_fields.cjs ../../.. --check`.
- [ ] Verify Board and UI order for saved layouts and compare Date Time
  formatting with Meteor for non-UTC profiles.
- [ ] Apply Validation and Import/Export fixtures to additional editable
  fields before allowing offline writes. Keep Compatibility API, Rules
  and Activity processing on the server until supported on the Amiga.

## 1. Native Amiga prototype

- [x] Compile VB.NET to MC68000 HUNK files and test in vamos.
- [x] Drag cards between lists and swimlanes and restore their order.
- [x] Serve repeated HTTP requests on localhost.
- [x] Package the demos for Amiga and try the original GUI and web page in FS-UAE.

## 2. Editable boards

- [x] Create, rename and delete cards, lists and swimlanes.
- [x] Resize the Intuition window and scroll both axes.
- [x] Share saved boards with the HTTP view and preserve old board files.
- [x] Test edits, persistence, resizing and HTTP reloads in vamos.
- [ ] In FS-UAE, enter a title with accented letters, cancel an edit and
  confirm a deletion with the keyboard.
- [ ] Resize the Workbench window, drag both scrollbars and move a card
  to a list or swimlane that was initially out of view.
- [ ] Reload in IBrowse and reopen the editor to verify the saved order.

## 3. Offline FerretDB SQLite boards

- [x] Compile SQLite 3.50.4 with JSONB support for the MC68000.
- [x] Call the native worker from CopperSharp VB.NET using AmigaDOS RunCommand.
- [x] Verify first paint in FS-UAE on A1200 with the internal AROS ROM and
  8 MiB Fast RAM. Check the startup message and compare the snapshot byte for byte.
- [x] Map board, list, swimlane and card IDs in `FerretDB.vb` and the worker.
  Convert projected strings in `SJson.vb`. Preserve the existing SJSON type
  metadata when changing titles and positions, following WeLite's shared model.
- [x] Page visible lists, lanes and cards directly from disk. Verify with a
  database larger than the emulated 8 MiB RAM and count DOS reads.
- [x] Commit renames and moves to the same snapshot. Verify rollback and
  FerretDB round trips on 68000, 68020 and 68040 in vamos.
- [x] Open a text detail view on click and follow board field order and
  visibility. Test reordered sections, members, checklists and comments.
- [ ] Match computed fields, rich content, linked data and per-user visibility
  against Meteor 3. Add editing beyond titles and positions.
- [x] Keep the standalone DAT editor available for low-memory systems.
- [ ] Verify a sanitized copy of a deployed WeKan database with its actual
  indexes, board settings and attachments. Cross-check in Weddy and WeLite.
- [ ] Measure memory and speed with larger boards in FS-UAE and on hardware.
- [ ] Support more title encodings, board sizes and missing legacy fields.
- [ ] Define how to create and delete documents with new IDs and typed
  metadata, including activity records, indexes and permission checks.

## 4. WeKan interoperability

- [ ] Implement and test WeKan REST API compatibility, including permissions.

## 5. Hardware checks

- [ ] Test on a physical Amiga and document memory and display requirements.
