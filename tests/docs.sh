# Docs: the reference pages cover the kit, and tools/docs-check.sh catches what they miss.
# Sourced by tests/suite.sh: uses its pass, bad, $out and $here.

dc_log="$out/docs-check.log"
if sh "$here/tools/docs-check.sh" > "$dc_log" 2>&1; then pass "docs: $(tail -n 1 "$dc_log" | sed 's/^docs-check: //')"
else bad "docs: tools/docs-check.sh found problems (see $dc_log)"; cat "$dc_log"; fi

# A copy with one property row, one code section, one name, one link, one anchor, two HelpLinks, the
# old code spelling in four places and a retired name in a page and in the kit broken must fail on each.
dc_copy() {
  rm -rf "$1"; mkdir -p "$1/kit" "$1/samples/MinimalLibrary"
  cp -R "$here/kit/." "$1/kit/"; cp "$here/sdk.conf" "$1/"
  cp -R "$here/docs" "$1/docs"
  for f in README.md CONTRIBUTING.md SECURITY.md CHANGELOG.md LICENSE; do cp "$here/$f" "$1/$f"; done
  mkdir -p "$1/tools"; cp "$here/tools/docs-check.sh" "$here/tools/kit-names" "$1/tools/"
}
u=_
dc_bad="$out/docs-check-broken"
dc_copy "$dc_bad"
dc_kit="$dc_bad/kit/msbuild/__N__.Core"
grep -v '^| `DASDK_ReleasesUrl` |' "$here/docs/reference/properties.md" > "$dc_bad/docs/reference/properties.md"
sed "s/^### DASDKVER004\$/### Gone/; s/^### DASDKRES002\$/### DASDK${u}RES002/" "$here/docs/reference/codes.md" > "$dc_bad/docs/reference/codes.md"
printf '\nSee `DASDK_NoSuchProperty`, `DASDKVER099`, formerly `DASDK%sVER006`, [gone](./no-such-page.md), [anchor](./reference/build.md#no-such-heading) and [bare](build.md).\n' "$u" >> "$dc_bad/docs/troubleshooting.md"
sed "s/^## \[Unreleased\]\$/&\n\n- The DASDK${u}PKG checks./" "$here/CHANGELOG.md" > "$dc_bad/CHANGELOG.md"
sed 's/ HelpLink="$(__P__CodesHelpBaseUrl)#__c__ver006"//; s/#__c__ver007"/#__c__ver001"/' "$here/kit/msbuild/__N__.Core/Core.targets" > "$dc_kit/Core.targets"
sed "s/Code=\"__C__RES002\"/Code=\"__C__${u}RES002\"/" "$here/kit/msbuild/__N__.Core/Core.props" > "$dc_kit/Core.props"
printf '<Project>\n  <Target Name="X">\n    <Warning Code="DASDK%sRES002" Text="x" />\n  </Target>\n</Project>\n' "$u" > "$dc_bad/kit/msbuild/__N__.Testing/Testing.targets.probe"
printf 'An example: `retired-prefix &#77;Kit_`.\n' >> "$dc_bad/docs/concepts/sdk.md"
printf 'Set `%sBranch` and `%sPKG001` as before (`%s` is the bare prefix).\n' "$retired_property_prefix" "$retired_code_prefix" "$retired_property_prefix" >> "$dc_bad/docs/reference/build.md"
printf '<Project>\n  <PropertyGroup>\n    <A Condition="\047$(%sBranch)\047 != \047\047">x</A>\n  </PropertyGroup>\n</Project>\n' "$retired_property_prefix" > "$dc_kit/retired.probe.targets"
mkdir -p "$dc_bad/.github/workflows"
printf 'jobs:\n  a:\n    steps:\n      - run: |\n          echo one\n' > "$dc_bad/.github/workflows/probe.yml"
printf 'x=$(printf a | grep -%s a)\ny=$(ls | %s -n 1)\n' q head > "$dc_bad/tools/probe.sh"
sh "$dc_bad/tools/docs-check.sh" > "$out/docs-check-broken.log" 2>&1 && bad "docs: the check passed a broken copy (see $out/docs-check-broken.log)"
for needle in "property DASDK_ReleasesUrl" "code DASDKVER004" "write the heading as DASDKRES002" "mentions DASDK_NoSuchProperty" \
    "mentions DASDKVER099" "no-such-page.md points at a missing file" "no-such-heading names a heading" "build.md must start with ./" \
    "DASDKVER006 has no HelpLink" "DASDKVER007 has HelpLink=" "HelpLink anchor #dasdkver004 has no heading" \
    "docs/troubleshooting.md:|DASDK${u}VER006 is a retired or old spelling" "CHANGELOG.md:|DASDK${u}PKG is a retired or old spelling" \
    "Testing.targets.probe:|a module holds only" "docs/reference/codes.md:|DASDK${u}RES002 is a retired or old spelling" \
    "docs/reference/build.md:|${retired_property_prefix}Branch is a retired or old spelling" "docs/reference/build.md:|${retired_code_prefix}PKG001 is a retired or old spelling" \
    "retired.probe.targets:|${retired_property_prefix}Branch is a retired or old spelling" "Testing.targets.probe:|a real name in the kit's source" "the example|decodes to MKit_" \
    "probe.yml:4:|a multi-line run: block" "tools/probe.sh:1:|a pipe into grep -q or head" "tools/probe.sh:2:|a pipe into grep -q or head"; do
  where=${needle%%|*}; what=${needle#*|}
  grep -F "$where" "$out/docs-check-broken.log" | grep -F "$what" > /dev/null && pass "docs: the check reports '$needle'" || bad "docs: the check missed '$needle' (see $out/docs-check-broken.log)"
done

