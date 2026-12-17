# EF scripts: which ef-scripts-init.ps1 init.ps1 sources, in each delivery. Each init file only records its
# name and exits, so neither dotnet build nor dotnet-ef runs. Needs pwsh.
# Sourced by tests/run.sh after tests/sdk.sh: uses pass, bad, $out, $kit, $sdk_nupkg and sdk_native.

ef_out="$out/ef-init"
ef_probe="$ef_out/probe.txt"
ef_init() { mkdir -p "$1"; printf 'Set-Content -LiteralPath $env:MSKIT_EF_PROBE -Value "%s"\nexit 0\n' "$2" > "$1/ef-scripts-init.ps1"; }
# ef_case <name> <expected> <scripts-dir> <cwd> [script args...]
ef_case() {
  ec_name="$1"; ec_expected="$2"; ec_scripts="$3"; ec_cwd="$4"; shift 4
  rm -f "$ef_probe"
  (cd "$ec_cwd" && MSKIT_EF_PROBE=$(sdk_native "$ef_probe") pwsh -NoProfile -NonInteractive -File "$(sdk_native "$ec_scripts/init.ps1")" "$@") > "$ef_out/$ec_name.log" 2>&1 || true
  ec_actual=$(tr -d '\r' < "$ef_probe" 2> /dev/null || true)
  [ "$ec_actual" = "$ec_expected" ] && pass "ef-init: $ec_name sources the $ec_expected init file" \
    || bad "ef-init: $ec_name sourced '${ec_actual:-nothing}', expected $ec_expected (see $ef_out/$ec_name.log)"
}

if ! command -v pwsh > /dev/null 2>&1; then
  pass "ef-init skipped: no pwsh"
elif [ ! -f "${sdk_nupkg:-}" ]; then
  bad "ef-init: no SDK package to unpack"
else
  rm -rf "$ef_out"; mkdir -p "$ef_out"

  mkdir -p "$ef_out/files/.toolkit" "$ef_out/files/src/app"
  cp -R "$kit/.toolkit/msbuild" "$ef_out/files/.toolkit/msbuild"
  ef_init "$ef_out/files" files-root
  ef_files_scripts="$ef_out/files/.toolkit/msbuild/DragoAnt.MSBuildKit.EF/scripts"
  ef_case files-default files-root "$ef_files_scripts" "$ef_out/files/src/app"
  ef_init "$ef_out/files/.toolkit/msbuild/DragoAnt.MSBuildKit.EF" files-relative
  ef_case files-relative-initFile files-relative "$ef_files_scripts" "$ef_out/files/src/app" -initFile ../ef-scripts-init.ps1

  mkdir -p "$ef_out/package"
  (cd "$ef_out/package" && unzip -q "$(sdk_native "$sdk_nupkg")")
  ef_sdk_scripts="$ef_out/package/Sdk/msbuild/DragoAnt.MSBuildKit.EF/scripts"
  mkdir -p "$ef_out/repo/src/app" "$ef_out/repo/nested/app" "$ef_out/other" "$ef_out/dbp/src/app"
  printf '{}\n' > "$ef_out/repo/global.json"; ef_init "$ef_out/repo" repo-root
  printf '{}\n' > "$ef_out/repo/nested/global.json"; ef_init "$ef_out/repo/nested" nested-root
  ef_init "$ef_out/other" other-root
  printf '<Project />\n' > "$ef_out/dbp/Directory.Build.props"; ef_init "$ef_out/dbp" dbp-root
  ef_case sdk-default repo-root "$ef_sdk_scripts" "$ef_out/repo/src/app"
  ef_case sdk-nested-global-json nested-root "$ef_sdk_scripts" "$ef_out/repo/nested/app"
  ef_case sdk-directory-build-props dbp-root "$ef_sdk_scripts" "$ef_out/dbp/src/app"
  MSKit_SlnFileDirectory=$(sdk_native "$ef_out/other"); export MSKit_SlnFileDirectory
  ef_case sdk-MSKit_SlnFileDirectory other-root "$ef_sdk_scripts" "$ef_out/repo/src/app"
  unset MSKit_SlnFileDirectory
  ef_case sdk-absolute-initFile other-root "$ef_sdk_scripts" "$ef_out/repo/src/app" -initFile "$(sdk_native "$ef_out/other/ef-scripts-init.ps1")"
fi
