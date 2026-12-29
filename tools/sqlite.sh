#!/usr/bin/env bash
# Called by build.sh with a private TMPDIR. Keep the DAT-only build offline.
set -euo pipefail
cache="$PWD/.tools/sql"
mkdir -p "$cache"
download() {
    local url="$1" file="$2" sha="$3"
    curl -fsSL --retry 2 "$url" -o "$TMPDIR/download"
    printf '%s  %s\n' "$sha" "$TMPDIR/download" | shasum -a 256 -c -
    mv "$TMPDIR/download" "$file"
}
if ! command -v m68k-amigaos-gcc >/dev/null; then
    export PATH="$cache/m68k-amigaos-gcc-16.2/bin:$PATH"
    if ! command -v m68k-amigaos-gcc >/dev/null; then
        case "$(uname -s)-$(uname -m)" in
            Darwin-arm64) host=arm64-darwin
                hash=332626fd012d3a128065092df4342e40d12d4248eda0f0d7bc8095f8ca75d7d2 ;;
            Linux-x86_64) host=x86_64-linux
                hash=8dfc9510f01e52cc020a5a86a86a52090ff94fe2484f70113f8b813819d78bc9 ;;
            *) echo "Install m68k-amigaos-gcc on PATH" >&2; exit 1 ;;
        esac
        download "https://github.com/AmigaPorts/m68k-amigaos-gcc/releases/download/v16.2-rc29/m68k-amigaos-gcc-16.2-rc29-$host.tar.xz" "$cache/gcc.tar.xz" "$hash"
        tar -C "$cache" -xf "$cache/gcc.tar.xz"
    fi
fi
src="$cache/sqlite-amalgamation-3500400"
if [[ ! -f "$src/sqlite3.c" || ! -f "$src/sqlite3.h" ]]; then
    download https://sqlite.org/2025/sqlite-amalgamation-3500400.zip "$cache/sql.zip" \
        1d3049dd0f830a025a53105fc79fd2ab9431aea99e137809d064d8ee8356b032
    unzip -oq "$cache/sql.zip" -d "$cache"
fi
flags=(-m68000 -Os -DSQLITE_THREADSAFE=0 -DSQLITE_OS_OTHER=1 -DSQLITE_OMIT_LOAD_EXTENSION
       -DSQLITE_OMIT_WAL -DSQLITE_OMIT_LOCALTIME -DSQLITE_DEFAULT_MEMSTATUS=0 -DSQLITE_TEMP_STORE=1 -DSQLITE_DEFAULT_CACHE_SIZE=-256 -DSQLITE_OMIT_DESERIALIZE)
if [[ ! -f "$cache/sqlite.o" || "$src/sqlite3.c" -nt "$cache/sqlite.o" ||
      "$0" -nt "$cache/sqlite.o" || "$(command -v m68k-amigaos-gcc)" -nt "$cache/sqlite.o" ]]; then
    m68k-amigaos-gcc "${flags[@]}" -c "$src/sqlite3.c" -o "$TMPDIR/sqlite.o"
    mv "$TMPDIR/sqlite.o" "$cache/sqlite.o"
fi
m68k-amigaos-gcc "${flags[@]}" -I"$src" src/SQLiteVB/worker.c src/SQLiteVB/disk.c "$cache/sqlite.o" -lm -o "$TMPDIR/WeSQLite.hunk"
chmod 755 "$TMPDIR/WeSQLite.hunk"
mv "$TMPDIR/WeSQLite.hunk" dist/
