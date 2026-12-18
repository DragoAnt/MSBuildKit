# Docs: the reference pages cover the kit, and tools/docs-check.sh catches what they miss.
# Sourced by tests/suite.sh: uses its pass, bad, $out and $here.

dc_log="$out/docs-check.log"
if sh "$here/tools/docs-check.sh" > "$dc_log" 2>&1; then pass "docs: $(tail -n 1 "$dc_log" | sed 's/^docs-check: //')"
else bad "docs: tools/docs-check.sh found problems (see $dc_log)"; cat "$dc_log"; fi

# A copy with one property row, one code section, one name, one link, one anchor, two HelpLinks, the
# old code spelling in four places and a retired name in a page and in the kit broken must fail on each.
dc_copy() {
  rm -rf "$1"; mkdir -p "$1/kit" "$1/samples/MinimalLibrary"
  cp -R "$here/kit/msbuild" "$1/kit/msbuild"
  cp -R "$here/docs" "$1/docs"
  for f in README.md CONTRIBUTING.md SECURITY.md CHANGELOG.md LICENSE; do cp "$here/$f" "$1/$f"; done
  mkdir -p "$1/tools"; cp "$here/tools/docs-check.sh" "$here/tools/kit-names" "$1/tools/"
}
u=_
dc_bad="$out/docs-check-broken"
dc_copy "$dc_bad"
dc_kit="$dc_bad/kit/msbuild/DragoAnt.MSBuildKit/audit"
grep -v '^| `DASDK_SemVerRegex` |' "$here/docs/reference/properties.md" > "$dc_bad/docs/reference/properties.md"
sed "s/^### DASDKVER004\$/### Gone/; s/^### DASDKPAP002\$/### DASDK${u}PAP002/" "$here/docs/reference/codes.md" > "$dc_bad/docs/reference/codes.md"
printf '\nSee `DASDK_NoSuchProperty`, `DASDKVER099`, formerly `DASDK%sVER006`, [gone](./no-such-page.md), [anchor](./build.md#no-such-heading) and [bare](build.md).\n' "$u" >> "$dc_bad/docs/troubleshooting.md"
sed "s/^## \[Unreleased\]\$/&\n\n- The DASDK${u}PKG checks./" "$here/CHANGELOG.md" > "$dc_bad/CHANGELOG.md"
sed 's/ HelpLink="$(DASDK_CodesHelpBaseUrl)#dasdkver006"//; s/#dasdkver007"/#dasdkver001"/' "$here/kit/msbuild/DragoAnt.MSBuildKit/audit/audit.version.targets" > "$dc_kit/audit.version.targets"
sed "s/Code=\"DASDKRES002\"/Code=\"DASDK${u}RES002\"/" "$here/kit/msbuild/DragoAnt.MSBuildKit/audit/audit.restrict.packages.targets" > "$dc_kit/audit.restrict.packages.targets"
printf 'Set `%sBranch` and `%sPKG001` as before (`%s` is the bare prefix).\n' "$retired_property_prefix" "$retired_code_prefix" "$retired_property_prefix" >> "$dc_bad/docs/build.md"
printf '<Project>\n  <PropertyGroup>\n    <A Condition="\047$(%sBranch)\047 != \047\047">x</A>\n  </PropertyGroup>\n</Project>\n' "$retired_property_prefix" > "$dc_kit/retired.probe.targets"
sh "$dc_bad/tools/docs-check.sh" > "$out/docs-check-broken.log" 2>&1 && bad "docs: the check passed a broken copy (see $out/docs-check-broken.log)"
for needle in "property DASDK_SemVerRegex" "code DASDKVER004" "write the heading as DASDKPAP002" "mentions DASDK_NoSuchProperty" \
    "mentions DASDKVER099" "no-such-page.md points at a missing file" "no-such-heading names a heading" "build.md must start with ./" \
    "DASDKVER006 has no HelpLink" "DASDKVER007 has HelpLink=" "HelpLink anchor #dasdkver004 has no heading" \
    "docs/troubleshooting.md:|DASDK${u}VER006 is a retired or old spelling" "CHANGELOG.md:|DASDK${u}PKG is a retired or old spelling" \
    "audit.restrict.packages.targets:|DASDK${u}RES002 is a retired or old spelling" "docs/reference/codes.md:|DASDK${u}PAP002 is a retired or old spelling" \
    "docs/build.md:|${retired_property_prefix}Branch is a retired or old spelling" "docs/build.md:|${retired_code_prefix}PKG001 is a retired or old spelling" \
    "retired.probe.targets:|${retired_property_prefix}Branch is a retired or old spelling"; do
  where=${needle%%|*}; what=${needle#*|}
  grep -F "$where" "$out/docs-check-broken.log" | grep -qF "$what" && pass "docs: the check reports '$needle'" || bad "docs: the check missed '$needle' (see $out/docs-check-broken.log)"
done

# The diagnostic catalog: a copy with one descriptor missing, doubled, orphaned, in the wrong part,
# in the wrong file and unimported, and with each piece of metadata wrong, must fail on each.
dc_cat="$out/docs-check-catalog"
dc_copy "$dc_cat"
dc_parts="$dc_cat/kit/msbuild"
dc_item() { sed "/Include=\"$2\"/,/\/>/ $3" "$dc_parts/$1/diagnostic.descriptors.props" > "$dc_cat/item.tmp" && mv "$dc_cat/item.tmp" "$dc_parts/$1/diagnostic.descriptors.props"; }
dc_fake() { printf '    <BuildDiagnosticDescriptor Include="%s" Title="Fake" MessageFormat="Fake." Description="Fake." Category="Versioning" DefaultSeverity="Error" HelpLink="$(DASDK_CodesHelpBaseUrl)#%s" />' "$1" "$2"; }
if [ -f "$dc_parts/DragoAnt.MSBuildKit/diagnostic.descriptors.props" ]; then
  dc_item DragoAnt.MSBuildKit.Testing DASDKTEST031 d
  dc_item DragoAnt.MSBuildKit.Packaging DASDKPKG019 d
  dc_item DragoAnt.MSBuildKit.Testing.XUnit.v3 DASDKTEST005 d
  sed "s|^</Project>|  <ItemGroup>\n$(dc_fake DASDKVER003 dasdkver003)\n$(dc_fake DASDKVER007 dasdkver007)\n$(dc_fake DASDKTEST005 dasdktest005)\n  </ItemGroup>\n&|" \
    "$here/kit/msbuild/DragoAnt.MSBuildKit/diagnostic.descriptors.props" > "$dc_parts/DragoAnt.MSBuildKit/diagnostic.descriptors.props"
  sed "s|^</Project>|  <ItemGroup>\n$(dc_fake DASDKVER098 dasdkver098)\n  </ItemGroup>\n&|" \
    "$here/kit/msbuild/DragoAnt.MSBuildKit/audit/audit.version.targets" > "$dc_parts/DragoAnt.MSBuildKit/audit/audit.version.targets"
  grep -v 'diagnostic.descriptors.props' "$here/kit/msbuild/DragoAnt.MSBuildKit.Core/init.props" > "$dc_parts/DragoAnt.MSBuildKit.Core/init.props"
  grep -v 'DragoAnt.MSBuildKit.PackageAsProj/init.props' "$here/kit/msbuild/init.props" > "$dc_parts/init.props"
  dc_item DragoAnt.MSBuildKit.Core DASDKCORE001 's/#dasdkcore001"/#dasdkroslyn001"/'
  dc_item DragoAnt.MSBuildKit.Core DASDKROSLYN001 's/DefaultSeverity="Error"/DefaultSeverity="Warning"/'
  dc_item DragoAnt.MSBuildKit.Core DASDKROSLYN002 's/DefaultSeverity="Error"/DefaultSeverity="Info"/'
  dc_item DragoAnt.MSBuildKit DASDKPRE001 's/DefaultSeverity="Warning"/DefaultSeverity="Error"/'
  dc_item DragoAnt.MSBuildKit DASDKRES001 's/Category="[^"]*"/Category="Versioning"/'
  dc_item DragoAnt.MSBuildKit DASDKDUP001 's/Description="/Description="In short: /'
  dc_item DragoAnt.MSBuildKit DASDKVER004 's/MessageFormat="/MessageFormat="Oops. /'
  dc_item DragoAnt.MSBuildKit.Packaging DASDKPKG004 's/MessageFormat="/MessageFormat="Oops. /'
  dc_item DragoAnt.MSBuildKit.Packaging DASDKPKG003 's/ Title="[^"]*"/ Title=""/'
  dc_item DragoAnt.MSBuildKit.PackageAsProj DASDKPAP002 's/Title="/Title="Not /'
  dc_item DragoAnt.MSBuildKit.Testing DASDKTEST010 's/%24(/$(/'
fi
sh "$dc_cat/tools/docs-check.sh" > "$out/docs-check-catalog.log" 2>&1 && bad "docs: the check passed a broken catalog (see $out/docs-check-catalog.log)"
for needle in "code DASDKTEST031 (|has no BuildDiagnosticDescriptor item; add one to kit/msbuild/DragoAnt.MSBuildKit.Testing/diagnostic.descriptors.props" \
    "code DASDKPKG019 (|has no BuildDiagnosticDescriptor item" "DASDKVER007 already has a BuildDiagnosticDescriptor" \
    "DASDKVER003 has a BuildDiagnosticDescriptor, but no <Warning> or <Error> reports it" \
    "DASDKTEST005 is described in part DragoAnt.MSBuildKit, but reported by DragoAnt.MSBuildKit.Testing.XUnit.v3" \
    "audit.version.targets:|declare DASDKVER098 in its part folder, in diagnostic.descriptors.props" \
    "diagnostic.descriptors.props is not imported by kit/msbuild/DragoAnt.MSBuildKit.Core/init.props" \
    "does not import DragoAnt.MSBuildKit.PackageAsProj/init.props" \
    "DASDKCORE001 has HelpLink=" "DASDKROSLYN001 has DefaultSeverity=\"Warning\", but no <Warning> reports it" \
    "DASDKROSLYN002 has DefaultSeverity=\"Info\"; use Warning or Error" \
    "DASDKPRE001 has DefaultSeverity=\"Error\", but its section in docs/reference/codes.md says (warning)" \
    "DASDKRES001 has Category=\"Versioning\", but its section in docs/reference/codes.md is under \"References\"" \
    "the Description of DASDKDUP001 is not the opening sentence(s)" "the MessageFormat of DASDKVER004 is not the text its task reports" \
    "the MessageFormat of DASDKPKG004 is not the text its task reports" "DASDKPKG003 has no Title" "DASDKPAP002 has Title=\"Not " \
    "DASDKTEST010 has metadata MSBuild would expand"; do
  where=${needle%%|*}; what=${needle#*|}
  grep -F "$where" "$out/docs-check-catalog.log" | grep -qF "$what" && pass "docs: the check reports '$needle'" || bad "docs: the check missed '$needle' (see $out/docs-check-catalog.log)"
done
