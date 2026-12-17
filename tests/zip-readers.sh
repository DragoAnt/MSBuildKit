# Zip readers: tools/zip.sh reads with unzip, or else with a tar that reads zip. Where both are installed,
# the sample's package must list, print and unpack the same through either.
# Sourced by tests/run.sh after the sample suite: uses its pass, bad, $out and tools/zip.sh.

zr_pkg="$out/packages/DragoAnt.Samples.MinimalLibrary.0.1.0.nupkg"
zr_bsd=$(zip_bsdtar || true)
if [ ! -f "$zr_pkg" ]; then
  bad "zip readers: no sample package at $zr_pkg"
elif ! command -v unzip > /dev/null 2>&1 || [ -z "$zr_bsd" ]; then
  echo "SKIP  zip readers: unzip and a tar that reads zip are not both installed; the reader here is $(zip_reader)"
else
  zr_out="$out/zip-readers"; rm -rf "$zr_out"; mkdir -p "$zr_out"
  zr_saved=${zip_tool:-}
  for zr_r in unzip "$zr_bsd"; do
    zr_d="$zr_out/$(basename "$zr_r")"; mkdir -p "$zr_d"
    zip_tool=$zr_r
    zip_list "$zr_pkg" > "$zr_d/list"
    zip_cat "$zr_pkg" '*.nuspec' > "$zr_d/nuspec"
    zip_cat "$zr_pkg" icon.png > "$zr_d/icon.png"
    zip_extract "$zr_pkg" "$zr_d/tree"
  done
  zip_tool=$zr_saved
  zr_u="$zr_out/unzip" zr_t="$zr_out/$(basename "$zr_bsd")"
  grep -qx 'icon.png' "$zr_u/list" && cmp -s "$zr_u/list" "$zr_t/list" && cmp -s "$zr_u/nuspec" "$zr_t/nuspec" \
    && cmp -s "$zr_u/icon.png" "$zr_t/icon.png" && cmp -s "$zr_u/icon.png" "$zr_u/tree/icon.png" && diff -r "$zr_u/tree" "$zr_t/tree" > /dev/null \
    && pass "zip readers: unzip and $zr_bsd list, print and unpack the sample package the same" \
    || bad "zip readers: unzip and $zr_bsd differ (see $zr_out)"
  rm -rf "$zr_out"
fi
