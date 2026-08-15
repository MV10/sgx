#!/usr/bin/env bash
#
# Builds self-contained, single-file release builds of sgx for Linux and
# Windows, then packages them into /tmp/sgx for sharing with end users.
#
# The builds are self-contained: they bundle the .NET runtime and the Avalonia
# and Skia native libraries into one executable, so end users install nothing.
# Native AOT is not used; it cannot cross-compile to Windows from Linux and it
# would add a clang toolchain dependency.
#

set -euo pipefail

# Work from the repository root (the directory holding this script) so the
# script can be run from anywhere.
cd "$(dirname "$0")"

PROJECT="sgx/sgx.csproj"
OUTDIR="publish"
STAGE="/tmp/sgx"

# Files that make up a release: the executable plus the sample configurations.
LINUX_FILES=(sgx sample.sgx sample_winpaths.sgx)
WIN_FILES=(sgx.exe sample.sgx sample_winpaths.sgx)

publish() {
    local rid="$1" dir="$2"
    echo ">> Publishing $rid"
    rm -rf "$OUTDIR/$dir"
    dotnet publish "$PROJECT" -c Release -r "$rid" --self-contained true \
        -p:PublishSingleFile=true \
        -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:DebugType=none -p:DebugSymbols=false \
        -o "$OUTDIR/$dir" -nologo
    # Native dependencies ship their own debug symbols; drop them from releases.
    rm -f "$OUTDIR/$dir"/*.pdb
}

publish linux-x64 linux-x64
publish win-x64 win-x64

echo ">> Packaging into $STAGE"
mkdir -p "$STAGE"
rm -f "$STAGE/sgx-linux.tar.gz" "$STAGE/sgx-windows.zip"

tar -czf "$STAGE/sgx-linux.tar.gz" -C "$OUTDIR/linux-x64" "${LINUX_FILES[@]}"
( cd "$OUTDIR/win-x64" && zip -rq "$STAGE/sgx-windows.zip" "${WIN_FILES[@]}" )

echo
echo "Release packages:"
ls -lh "$STAGE/sgx-linux.tar.gz" "$STAGE/sgx-windows.zip"
