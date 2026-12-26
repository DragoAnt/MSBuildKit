# Modules: template/kit.modules is the one list of modules. The kit's own copy imports each module's files from
# Sdk.props / Sdk.targets behind its switch (Core has none), and tools/docs-check.sh holds every module to one
# folder with at most <name>.props, <name>.targets and res/, the imports kit.modules names, and a doc page whose
# heading names it; here a broken copy of the repository proves that each of those rules fails. The import order
# itself is tested by the tool's tests (tool/DragoAnt.Build.Sdk.Tool.Tests).
# Sourced by tests/suite.sh after tests/sdk.sh: uses its pass, bad, $out, $here and $kit (the generated Sdk/).

md_ungated=$(cat "$kit/Sdk.props" "$kit/Sdk.targets" | grep 'MSBuildThisFileDirectory)DragoAnt\.Build\.[^/]*/' | awk '
  { d = $0; sub(/.*MSBuildThisFileDirectory\)DragoAnt\.Build\./, "", d); sub(/\/.*/, "", d)
    if (d != "Core" && d != "ImplicitPackages" && index($0, "'"'"'$(_DASDK_Module_" d ")'"'"'=='"'"'true'"'"'") == 0) print d }' | sort -u | tr '\n' ' ')
[ -z "$md_ungated" ] && pass "modules: every module import in Sdk.props / Sdk.targets is gated by its switch" \
  || bad "modules: imports without their module's switch: $md_ungated"
md_core=$(grep -c 'DragoAnt.Build.Core/Core\.\(props\|targets\)" />' "$kit/Sdk.props" "$kit/Sdk.targets" | awk -F: '{ s += $2 } END { print s }')
[ "$md_core" = 2 ] && pass "modules: Core.props and Core.targets are imported whatever the switches say" \
  || bad "modules: Core is not imported unconditionally by both entry points"
md_listed=$(tr -d '\r' < "$here/template/kit.modules" | sed 's/#.*//' | awk 'NF && $1 != "feature" { print $1 }' | sort | tr '\n' ' ')
md_folders=$(cd "$here/template" && find . -mindepth 1 -maxdepth 1 -type d -name '__N__.*' | sed 's#^\./__N__\.##' | sort | tr '\n' ' ')
[ "$md_listed" = "$md_folders" ] && pass "modules: kit.modules lists the $(echo $md_listed | wc -w | tr -d ' ') module folders ($md_listed)" \
  || bad "modules: kit.modules lists '$md_listed', the folders are '$md_folders'"
[ ! -e "$kit/init.props" ] && [ ! -e "$kit/init.company.props" ] \
  && pass "modules: the copy has no intermediate entry points; Sdk.props and Sdk.targets list every import" \
  || bad "modules: the copy still has init.props or init.company.props"

# docs-check on a copy of the repository, broken one rule at a time.
md_root="$out/modules-check"
md_fresh() {
  rm -rf "$md_root"; mkdir -p "$md_root"
  (cd "$here" && { git ls-files -co --exclude-standard; } | grep -v '^dist/' | tar -cf - -T -) | tar -xf - -C "$md_root"
}
# md_expect <label> <needle>: docs-check fails on the copy and names the needle.
md_expect() {
  if sh "$md_root/tools/docs-check.sh" > "$md_root.log" 2>&1; then bad "modules: docs-check passed $1"
  elif grep -qF "$2" "$md_root.log"; then pass "modules: docs-check fails $1"
  else bad "modules: docs-check failed $1 without '$2' (see $md_root.log)"; fi
}
md_fresh
if sh "$md_root/tools/docs-check.sh" > "$md_root.log" 2>&1; then pass "modules: docs-check passes on a copy of the repository"
else bad "modules: docs-check fails on an unchanged copy (see $md_root.log)"; fi
echo '<Project />' > "$md_root/template/__N__.Testing/extra.targets"
md_expect "on a module with a file of other name" "__N__.Testing/extra.targets: a module holds only Testing.props, Testing.targets and res/"
rm "$md_root/template/__N__.Testing/extra.targets"
mkdir -p "$md_root/template/__N__.Stray" && echo '<Project />' > "$md_root/template/__N__.Stray/Stray.props"
md_expect "on a module folder kit.modules does not list" "template/__N__.Stray: a module folder template/kit.modules does not list"
rm -rf "$md_root/template/__N__.Stray"
rm "$md_root/docs/how-tos/ef.md"
md_expect "on a module without its doc page" "module EF has no doc page"
md_fresh
sed 's/^## EF scripts$/## Entity Framework scripts/' "$here/docs/how-tos/ef.md" > "$md_root/docs/how-tos/ef.md"
md_expect "on a doc page without a heading that starts with its module's name" "docs/how-tos/ef.md: no heading starts with the name of module EF"
md_fresh
sed 's#^EF optional docs/how-tos/ef.md props$#EF optional docs/how-tos/ef.md props+targets#' "$here/template/kit.modules" > "$md_root/template/kit.modules"
md_expect "on imports a module does not have" "module EF imports targets, but template/__N__.EF has no EF.targets"
md_fresh
echo '<Project />' > "$md_root/template/stray.props"
md_expect "on a file beside the module folders" "template/stray.props: template/ holds Sdk.props, Sdk.targets, kit.modules, kit.checks, kit-names, tool-version and the module folders only"
md_fresh
printf '<Project>\n  <PropertyGroup>\n    <%sProbe>x</%sProbe>\n  </PropertyGroup>\n</Project>\n' "$kit_property_prefix" "$kit_property_prefix" > "$md_root/template/__N__.EF/EF.props"
md_expect "on a real prefix in the kit's source" "template/__N__.EF/EF.props:3: a real name in the kit's source; write it as a marker"
rm -rf "$md_root" "$md_root.log"
