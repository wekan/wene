#!/usr/bin/env bash
# Build the Amiga binaries on a .NET host. Compatible with macOS Bash 3.
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p .tools/tmp
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export DOTNET_CLI_HOME="$PWD/.tools/dotnet-home"
export NUGET_PACKAGES="$PWD/.tools/packages"
export PYTHONDONTWRITEBYTECODE=1
if [[ -x .tools/dotnet/dotnet ]]; then
    export DOTNET_ROOT="$PWD/.tools/dotnet"
    export PATH="$DOTNET_ROOT:$PATH"
fi
if [[ -x .tools/venv/bin/python3 ]]; then
    export PATH="$PWD/.tools/venv/bin:$PATH"
fi
tmp=$(mktemp -d "$PWD/.tools/tmp/build.XXXXXX")
trap 'rm -rf "$tmp"' EXIT
export TMPDIR="$tmp"

projects=(KanbanVB HttpVB ClientVB FileVB WindowVB BoardVB HelloVB CardVB)

build_one() {
    local name="$1" path="src/$1" target="bin/Release/net10.0/amiga-m68k"
    if [[ $name == KanbanVB && $out == dist ]]; then path=src/SQLiteVB; fi
    local project found=no
    for project in "${projects[@]}"; do
        if [[ "$name" == "$project" ]]; then found=yes; break; fi
    done
    if [[ "$found" != yes ]]; then
        echo "Unknown project: $name" >&2
        return 2
    fi
    if [[ "$name" == BoardVB ]]; then
        # GC.Collect needs a managed pool, configured through the compiler CLI.
        dotnet build "$path/$name.vbproj" -c Release
        dotnet "$NUGET_PACKAGES/coppersharp.sdk/1.1.0/tools/net10.0/any/CopperSharp.Compiler.Cli.dll" \
            "$path/$target/$name.dll" --entry BoardVB.Program::Main \
            --platform amiga --cpu 68000 --format hunk --runtime application \
            --memory managed-pool --heap-size 32768 --output "$tmp/$name.hunk"
    else
        dotnet publish "$path/${path##*/}.vbproj" -c Release -r amiga-m68k
        cp "$path/$target/publish/${path##*/}.hunk" "$tmp/$name.hunk"
    fi
    # Amiga UnZip uses the Unix execute bit to set AmigaDOS protection.
    chmod 755 "$tmp/$name.hunk"
    local destination="$out"
    mkdir -p "$destination"
    mv "$tmp/$name.hunk" "$destination/$name.hunk"
}

build_all() {
    local name
    for name in "${projects[@]}"; do build_one "$name"; done
}

test_security() {
    local out="$tmp/policy"
    local projects=(SecurityVB)
    build_one SecurityVB
    unset PYTHONOPTIMIZE
    python3 tests/security_test.py "$out"
}

if [[ $# == 0 && -t 0 ]]; then
    printf '%s\n' 'WeNe | Amiga 68000' '1) Build all' '2) Build Intuition Kanban' \
        '3) Build HTTP server and client' '4) Build and test in vamos' \
        '5) Build Amiga ZIP' '6) Run the local HTTP demo in vamos' \
        '7) Build Amiga SQLite ZIP' '8) Test SQLite and prepare unpacked dist/' '0) Exit'
    read -r -p 'Selection: ' choice
    case "$choice" in
        0) exit 0 ;; 1) set -- all ;; 2) set -- KanbanVB ;;
        3) set -- HttpVB ClientVB ;; 4) set -- test ;;
        5) set -- package ;; 6) set -- serve ;; 7) set -- sqlite ;; 8) set -- sqlite-test ;; *) exit 2 ;;
    esac
fi
out=dist-demos
if [[ ${1:-} == sqlite || ${1:-} == sqlite-test ]]; then
    out=dist
    projects=(KanbanVB)
    # Retire old import/export programs without touching snapshots or edits.
    for old in dist/ReadVB.hunk dist/WriteVB.hunk; do
        if [[ -f $old ]]; then
            mkdir -p .tools/legacy
            mv "$old" .tools/legacy/
        fi
    done
fi
case "${1:-all}" in
    all) build_all ;;
    security-test)
        test_security ;;
    test)
        build_all
        test_security
        python3 tests/drag_test.py
        python3 tests/test.py ;;
    sqlite-test)
        build_all
        bash tools/sqlite.sh
        unset PYTHONOPTIMIZE
        python3 tests/sqlite_test.py ;;
    package|sqlite)
        mkdir -p packages
        build_all
        archive=WeNe-Amiga.zip
        files=(README.md LICENSE CHANGELOG.md TODO.md)
        for name in "${projects[@]}"; do files+=("$out/$name.hunk"); done
        if [[ $1 == sqlite ]]; then
            bash tools/sqlite.sh
            files+=(dist/WeSQLite.hunk)
            archive=WeNe-SQLite-Amiga.zip
        fi
        zip -j "$tmp/$archive" "${files[@]}"
        zip "$tmp/$archive" docs/kanban.png docs/sqlite-card.png docs/desktop.png
        unzip -q "$tmp/$archive" -d "$tmp/unpacked"
        for file in "${files[@]}"; do
            if [[ $file == *.hunk && ! -x "$tmp/unpacked/${file##*/}" ]]; then
                echo "Missing execute permission in $archive for $file" >&2
                exit 1
            fi
        done
        mv "$tmp/$archive" packages/ ;;
    serve)
        build_one HttpVB
        python3 tools/serve.py ;;
    --help|-h)
        echo "Usage: ./build.sh [all | test | security-test | package | sqlite | sqlite-test | serve | PROJECT ...]"
        echo "Projects: ${projects[*]}" ;;
    *) for name in "$@"; do build_one "$name"; done ;;
esac
