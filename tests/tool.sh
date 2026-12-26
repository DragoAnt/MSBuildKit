# The da-sdk tool: builds tool/da-sdk.slnx and runs its tests (tool/DragoAnt.Build.Sdk.Tool.Tests, xunit.v3): the
# generator, the lock, the company files, test, docs and migrate, on the kit of this checkout.
# Sourced by tests/suite.sh, once for each of its two groups ($1, from part): uses its pass, bad, $out and $here.

# These classes build most and take half of the time: group toolbuilds. The group tool runs every other class, a new one too.
tl_builds="CompanyFilesTests LayoutTests PackedVersionTests RepositoryWinsTests RequiredValueTests ReviewTests Round11Tests TestCommandTests"
if [ "$1" = toolbuilds ]; then tl_filter=-class; else tl_filter=-class-; fi
tl_args=""; for tl_c in $tl_builds; do tl_args="$tl_args $tl_filter DragoAnt.Build.Sdk.Tool.Tests.$tl_c"; done

tl_log="$out/$1.log"
if dotnet build "$here/tool/da-sdk.slnx" -nologo -c Release > "$out/tool-build.log" 2>&1; then
  tl_dll="$here/dist/tool/bin/DragoAnt.Build.Sdk.Tool.Tests/Release/net10.0/DragoAnt.Build.Sdk.Tool.Tests.dll"
  ! command -v cygpath > /dev/null 2>&1 || tl_dll=$(cygpath -m "$tl_dll")
  # shellcheck disable=SC2086
  if dotnet "$tl_dll" $tl_args > "$tl_log" 2>&1; then
    pass "$1: $(grep -o 'Total: [0-9]*, Errors: [0-9]*, Failed: [0-9]*' "$tl_log" | tail -n 1)"
  else
    bad "$1: the tests of da-sdk failed (see $tl_log)"; grep -A3 '\[FAIL\]' "$tl_log" | sed -n '1,20p'
  fi
else
  bad "$1: tool/da-sdk.slnx did not build (see $out/tool-build.log)"; grep -m 5 ' error ' "$out/tool-build.log"
fi
