# The da-sdk-gen tool: builds tool/da-sdk-gen.slnx and runs its tests (tool/DragoAnt.Build.Sdk.Gen.Tests, xunit.v3): the
# generator, the upgrade report, the custom-file rules, rename and scan, on the kit of this checkout.
# Sourced by tests/suite.sh: uses its pass, bad, $out and $here.

tl_log="$out/tool.log"
if dotnet build "$here/tool/da-sdk-gen.slnx" -nologo -c Release > "$out/tool-build.log" 2>&1; then
  tl_dll="$here/dist/tool/bin/DragoAnt.Build.Sdk.Gen.Tests/Release/net10.0/DragoAnt.Build.Sdk.Gen.Tests.dll"
  ! command -v cygpath > /dev/null 2>&1 || tl_dll=$(cygpath -m "$tl_dll")
  if dotnet "$tl_dll" > "$tl_log" 2>&1; then
    pass "tool: $(grep -o 'Total: [0-9]*, Errors: [0-9]*, Failed: [0-9]*' "$tl_log" | tail -n 1)"
  else
    bad "tool: the tests of da-sdk-gen failed (see $tl_log)"; grep -A3 '\[FAIL\]' "$tl_log" | sed -n '1,20p'
  fi
else
  bad "tool: tool/da-sdk-gen.slnx did not build (see $out/tool-build.log)"; grep -m 5 ' error ' "$out/tool-build.log"
fi
