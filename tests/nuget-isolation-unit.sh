# The unit checks of tests/nuget-isolation.sh, in a shell of their own.
# Sourced by tests/suite.sh: uses its pass, bad, $out and $here.

if sh "$here/tests/nuget-isolation.test.sh" > "$out/nuget-isolation-unit.log" 2>&1; then pass "nuget isolation: the unit checks pass"
else bad "nuget isolation: the unit checks (see $out/nuget-isolation-unit.log)"; grep "^FAIL" "$out/nuget-isolation-unit.log" || tail -n 5 "$out/nuget-isolation-unit.log"; fi
