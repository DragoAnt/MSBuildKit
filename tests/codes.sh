# Codes: every code is spelled DASDK<FAMILY><nnn>, and every diagnostic links to its section of
# docs/reference/codes.md through DASDK_CodesHelpBaseUrl. The terminal logger prints the HelpLink as
# an OSC 8 hyperlink on the code, which is how the link is read back here.
# Sourced by tests/suite.sh: uses its pass, bad, $out, $here, $kit, $sample, $lib, $clean_env and $ci_env.

if grep -rnE "(${kit_code_prefix}|${retired_code_prefix})_[A-Z]+([0-9]{3})?([^A-Za-z0-9_]|\$)" "$kit" > "$out/codes-old-spelling.log"; then
  bad "codes: the kit spells a code with an underscore (see $out/codes-old-spelling.log)"; head -n 5 "$out/codes-old-spelling.log"
else
  pass "codes: no code in the kit is spelled with an underscore"
fi

codes_url="https://github.com/DragoAnt/MSBuildKit/blob/main/docs/reference/codes.md"
$clean_env $ci_env GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=release-x GITHUB_REF=refs/tags/release-x \
  dotnet restore "$lib" -nologo -tl:on > "$out/codes-helplink-ver006.log" 2>&1 || true
grep -qF "]8;;$codes_url#dasdkver006" "$out/codes-helplink-ver006.log" \
  && pass "codes: DASDKVER006 links to $codes_url#dasdkver006" || bad "codes: DASDKVER006 has no HelpLink to its section (see $out/codes-helplink-ver006.log)"

$clean_env $ci_env GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=release-x GITHUB_REF=refs/tags/release-x \
  dotnet restore "$lib" -nologo -tl:on -p:DASDK_CodesHelpBaseUrl=https://codes.example/kit.md > "$out/codes-helplink-moved.log" 2>&1 || true
grep -qF "]8;;https://codes.example/kit.md#dasdkver006" "$out/codes-helplink-moved.log" \
  && pass "codes: DASDK_CodesHelpBaseUrl moves the dasdkver006 link" || bad "codes: the dasdkver006 link ignores DASDK_CodesHelpBaseUrl (see $out/codes-helplink-moved.log)"
