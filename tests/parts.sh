# Parts: kit.parts is the one list of parts. Every part has its DASDK_Part_<name> switch in
# init.parts.props, defaulted from kit.parts, and every import of a part's file in the entry points is
# gated by the internal copy of that switch.
# Sourced by tests/suite.sh: uses its pass, bad, $out and $kit.

pt_msbuild="$kit/msbuild"
tr -d '\r' < "$kit/kit.parts" | grep -v '^[[:space:]]*#' | grep -v '^[[:space:]]*$' > "$out/parts.list"
pt_prop() { printf '%s\n' "$1" | tr . _; }
pt_dir() { if [ "$1" = Trunk ]; then echo DragoAnt.MSBuildKit; else echo "DragoAnt.MSBuildKit.$1"; fi; }

pt_missing=""
while read -r pt_name pt_kind pt_rest; do
  pt_p=$(pt_prop "$pt_name"); pt_d=$(pt_dir "$pt_name")
  pt_default=true; [ "$pt_kind" = optional ] && pt_default=false
  grep -qF "<_DASDK_Part_$pt_p>\$(DASDK_Part_$pt_p)</_DASDK_Part_$pt_p>" "$pt_msbuild/init.parts.props" \
    || pt_missing="$pt_missing $pt_name(sdk-internal)"
  grep -qF "<DASDK_Part_$pt_p Condition=\"'\$(DASDK_Part_$pt_p)'==''\">$pt_default</DASDK_Part_$pt_p>" "$pt_msbuild/init.parts.props" \
    || pt_missing="$pt_missing $pt_name(sdk-default)"
  for pt_req in $pt_rest; do
    pt_r=$(pt_prop "$pt_req")
    grep -qF "<DASDK_Part_$pt_r Condition=\"'\$(DASDK_Part_$pt_p)'=='true'\">true</DASDK_Part_$pt_r>" "$pt_msbuild/init.parts.props" \
      || pt_missing="$pt_missing $pt_name(requires-$pt_req)"
  done
done < "$out/parts.list"
[ -z "$pt_missing" ] && pass "parts: every part in kit.parts has its DASDK_Part_ switch, default and requirements" \
  || bad "parts: init.parts.props lacks switches for:$pt_missing"

awk '{print $1}' "$out/parts.list" | while read -r pt_name; do echo "DASDK_Part_$(pt_prop "$pt_name")"; done | sort -u > "$out/parts.known"
grep -hoE 'DASDK_Part_[A-Za-z0-9_]+' "$pt_msbuild"/*.props "$pt_msbuild"/*.targets | sort -u > "$out/parts.used"
pt_unknown=$(comm -13 "$out/parts.known" "$out/parts.used" | tr '\n' ' ')
[ -z "$pt_unknown" ] && pass "parts: every DASDK_Part_ switch in the entry points names a part in kit.parts" \
  || bad "parts: switches for parts kit.parts does not list: $pt_unknown"

# Each line of init.props / init.targets that imports from a part folder carries that part's switch,
# except the guards that report Core or Trunk switched off and an unsupported .NET SDK.
pt_ungated=$(cat "$pt_msbuild/init.props" "$pt_msbuild/init.targets" | grep -vE '(required\.(parts|sdk)|renamed\.properties)\.targets' | grep -o 'MSBuildThisFileDirectory)DragoAnt\.MSBuildKit[^/]*/.*' | awk '
  { d = $0; sub(/^MSBuildThisFileDirectory\)/, "", d); sub(/\/.*/, "", d)
    p = d; if (p == "DragoAnt.MSBuildKit") p = "Trunk"; else sub(/^DragoAnt\.MSBuildKit\./, "", p); gsub(/\./, "_", p)
    if (index($0, "'"'"'$(_DASDK_Part_" p ")'"'"'=='"'"'true'"'"'") == 0) print d }' | sort -u | tr '\n' ' ')
[ -z "$pt_ungated" ] && pass "parts: every part import in init.props / init.targets is gated by its DASDK_Part_ switch" \
  || bad "parts: imports without their part's switch: $pt_ungated"

pt_audit_missing=""
for pt_a in "$pt_msbuild"/*/audit; do
  pt_d=$(basename "$(dirname "$pt_a")")
  grep -qF "\$(MSBuildThisFileDirectory)$pt_d/audit/*.targets\" Condition=" "$pt_msbuild/init.targets" \
    || pt_audit_missing="$pt_audit_missing $pt_d"
done
[ -z "$pt_audit_missing" ] && pass "parts: every part's audit folder is imported" \
  || bad "parts: init.targets has no import of audit/ for:$pt_audit_missing"

for pt_g in required.parts required.sdk renamed.properties; do
  grep -qF "<Import Project=\"\$(MSBuildThisFileDirectory)DragoAnt.MSBuildKit.Core/$pt_g.targets\" />" "$pt_msbuild/init.targets" \
    && pass "parts: the $pt_g guard is imported whatever DASDK_Part_Core says" \
    || bad "parts: init.targets does not import DragoAnt.MSBuildKit.Core/$pt_g.targets unconditionally"
done
