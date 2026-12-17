# update.sh / update.ps1 replace themselves during an update: the run that does it must still finish.
# Sourced by tests/run.sh: uses its pass, bad, $out and $kit.

us_consumer() {
  dir="$out/update-self/$1"
  rm -rf "$dir"; mkdir -p "$dir/.toolkit"
  printf '{\n  "repository": "DragoAnt/MSBuildKit",\n  "version": "0.0.1",\n  "sha256": "",\n  "parts": []\n}\n' > "$dir/.toolkit/kit.json"
}
# The installed copy differs in length from the new one, as an older release or a CRLF checkout does.
us_pad() {
  head -n 1 "$1"
  i=0; while [ $i -lt 80 ]; do echo "# padding that moves every later line of the installed copy away from the new one"; i=$((i+1)); done
  tail -n +2 "$1"
}
us_check() {
  name="$1"; log="$2"; status="$3"
  version=$(sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$dir/.toolkit/kit.json")
  [ "$status" -eq 0 ] && [ "$version" = "9.9.9" ] && grep -q "done: DragoAnt.MSBuildKit 9.9.9" "$log" \
    && pass "update $name finishes in one run (kit.json 9.9.9)" \
    || { bad "update $name: exit $status, kit.json '$version' (see $log)"; tail -n 5 "$log"; }
  cmp -s "$dir/.toolkit/$4" "$kit/.toolkit/$4" && pass "update $name replaced $4" || bad "update $name left the old $4"
}

us_consumer sh-longer
us_pad "$kit/.toolkit/update.sh" > "$dir/.toolkit/update.sh"
status=0; (cd "$dir" && sh .toolkit/update.sh --source "$kit" --version 9.9.9) > "$dir.log" 2>&1 || status=$?
us_check sh-longer "$dir.log" "$status" update.sh

printf 'true\r\n' > "$out/update-self-cr.sh"
if sh "$out/update-self-cr.sh" > /dev/null 2>&1; then
  us_consumer sh-crlf
  sed 's/$/\r/' "$kit/.toolkit/update.sh" > "$dir/.toolkit/update.sh"
  status=0; (cd "$dir" && sh .toolkit/update.sh --source "$kit" --version 9.9.9) > "$dir.log" 2>&1 || status=$?
  us_check sh-crlf "$dir.log" "$status" update.sh
else
  pass "update sh-crlf skipped: this sh does not run CRLF scripts"
fi

if command -v pwsh > /dev/null 2>&1; then
  us_consumer ps1-longer
  us_pad "$kit/.toolkit/update.ps1" > "$dir/.toolkit/update.ps1"
  status=0; (cd "$dir" && pwsh -NoProfile -NonInteractive -File .toolkit/update.ps1 -Source "$kit" -Version 9.9.9) > "$dir.log" 2>&1 || status=$?
  us_check ps1-longer "$dir.log" "$status" update.ps1
else
  pass "update ps1-longer skipped: no pwsh"
fi

# Optional parts: adding one installs the parts it requires; removing it keeps them; a default part stays.
up_parts() { sed -n 's/.*"parts"[[:space:]]*:[[:space:]]*\[\(.*\)\].*/\1/p' "$1/.toolkit/kit.json" | tr -d '" ' | tr ',' '\n' | sort | tr '\n' ' ' | sed 's/ $//'; }
up_check() {
  name="$1"; dir="$2"; status="$3"; want="$4"; have="$5"; lack="${6:-}"
  ok=1; [ "$status" -eq 0 ] && [ "$(up_parts "$dir")" = "$want" ] || ok=0
  for p in $have; do [ -d "$dir/.toolkit/msbuild/DragoAnt.MSBuildKit.$p" ] || ok=0; done
  for p in $lack; do [ ! -d "$dir/.toolkit/msbuild/DragoAnt.MSBuildKit.$p" ] || ok=0; done
  [ "$ok" -eq 1 ] && pass "parts $name -> [$want]" || { bad "parts $name: exit $status, kit.json [$(up_parts "$dir")] (see $dir.log)"; tail -n 5 "$dir.log"; }
}
up_run() {
  dir="$1"; shift
  status=0; (cd "$dir" && "$@") > "$dir.log" 2>&1 || status=$?
}

for shell in sh ps1; do
  dir="$out/update-parts-$shell"; rm -rf "$dir"; mkdir -p "$dir"
  if [ "$shell" = sh ]; then
    add() { up_run "$dir" sh "$kit/.toolkit/update.sh" --source "$kit" --add "$1"; }
    remove() { up_run "$dir" sh "$kit/.toolkit/update.sh" --source "$kit" --remove "$1"; }
  elif command -v pwsh > /dev/null 2>&1; then
    add() { up_run "$dir" pwsh -NoProfile -NonInteractive -File "$kit/.toolkit/update.ps1" -Source "$kit" -Add "$1"; }
    remove() { up_run "$dir" pwsh -NoProfile -NonInteractive -File "$kit/.toolkit/update.ps1" -Source "$kit" -Remove "$1"; }
  else
    pass "parts ps1 skipped: no pwsh"; continue
  fi
  add Project.CodeAnalyzer
  up_check "$shell add Project.CodeAnalyzer" "$dir" "$status" "Project.CodeAnalyzer Project.RoslynComponent" "Project.CodeAnalyzer Project.RoslynComponent Core"
  remove Project.CodeAnalyzer
  up_check "$shell remove Project.CodeAnalyzer" "$dir" "$status" "Project.RoslynComponent" "Project.RoslynComponent" "Project.CodeAnalyzer"
  remove Core
  [ "$status" -ne 0 ] && [ -d "$dir/.toolkit/msbuild/DragoAnt.MSBuildKit.Core" ] \
    && pass "parts $shell remove Core is refused" || bad "parts $shell remove Core: exit $status (see $dir.log)"
done
