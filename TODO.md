# WeNe development

**Phase 2 is in verification.** The editor and read-only HTTP view share
a local board. The next step is to try the new controls in FS-UAE.

Run `./build.sh test` to repeat the vamos checks on 68000, 68020 and 68040.
See [README.md](README.md) for the controls and build instructions.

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

## 3. WeKan interoperability

- [ ] Define how WeNe boards, lists, swimlanes and cards map to WeKan IDs.
- [ ] Implement and test WeKan REST API compatibility, including permissions.

## 4. Hardware checks

- [ ] Test on a physical Amiga and document memory and display requirements.
