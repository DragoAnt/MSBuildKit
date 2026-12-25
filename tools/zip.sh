# Reads zip and .nupkg files: with unzip when it is installed, else with a tar that reads zip (bsdtar:
# macOS' tar, Windows' own tar.exe). Linux has unzip and GNU tar, which cannot read zip.
# Sourced: zip_list <zip> prints the file entries, one per line; zip_cat <zip> <entry or glob> writes the
# matching entries to stdout; zip_extract <zip> <dir> unpacks the whole archive into <dir>.
# zip_reader prints the reader it picks, or fails; set zip_tool beforehand to choose one. zip_bsdtar prints
# the first tar that reads zip, or fails.

zip_bsdtar() {
  for zr_t in bsdtar tar /c/Windows/System32/tar.exe; do
    command -v "$zr_t" > /dev/null 2>&1 && "$zr_t" --version 2> /dev/null | grep bsdtar > /dev/null && { printf '%s\n' "$zr_t"; return 0; }
  done
  return 1
}

zip_reader() {
  if [ -n "${zip_tool:-}" ]; then printf '%s\n' "$zip_tool"; return 0; fi
  if command -v unzip > /dev/null 2>&1; then echo unzip; return 0; fi
  zip_bsdtar && return 0
  echo "zip.sh: no zip reader: install unzip" >&2
  return 1
}

zr_path() {
  case "$zr" in *.exe) command -v cygpath > /dev/null 2>&1 && { cygpath -w "$1"; return; } ;; esac
  printf '%s\n' "$1"
}

zip_list() {
  zr=$(zip_reader) || return 1
  if [ "$zr" = unzip ]; then unzip -Z1 "$1"; else "$zr" -tf "$(zr_path "$1")"; fi | tr -d '\r' | grep -v '/$'
}

zip_cat() {
  zr=$(zip_reader) || return 1
  if [ "$zr" = unzip ]; then unzip -p "$1" "$2"; else "$zr" -xOf "$(zr_path "$1")" "$2"; fi
}

zip_extract() {
  zr=$(zip_reader) || return 1
  mkdir -p "$2"
  if [ "$zr" = unzip ]; then unzip -q -o "$1" -d "$2"; else "$zr" -xf "$(zr_path "$1")" -C "$(zr_path "$2")"; fi
}
