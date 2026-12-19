# tools/rename-consumer.sh on a repository whose file list is too long for one command
# line: every file must get its own renamed content, compared byte for byte with the expected tree.
# Sourced by tests/suite.sh: uses pass, bad, $out and $here.

rbt_dir="$out/rename-batches"
rm -rf "$rbt_dir"; mkdir -p "$rbt_dir"
# rbt_tree <dir> <property prefix> <code prefix>: 1200 files in 10 folders with long names, each naming its own index.
rbt_tree() {
  awk -v root="$1" -v p="$2" -v c="$3" 'BEGIN {
    for (d = 1; d <= 10; d++) printf "%s/src/Company.Product.Platform.Integration.Module%02d\n", root, d
  }' | while IFS= read -r rt_d; do mkdir -p "$rt_d"; done
  awk -v root="$1" -v p="$2" -v c="$3" 'BEGIN {
    for (i = 1; i <= 1200; i++) {
      d = sprintf("Company.Product.Platform.Integration.Module%02d", (i - 1) % 10 + 1)
      f = sprintf("%s/src/%s/%s.Feature%04d.Configuration.Settings.xml", root, d, d, i)
      printf "<Settings>\n  <%sVersionTemplate>v%d</%sVersionTemplate>\n  <NoWarn>%sPKG001</NoWarn>\n</Settings>\n", p, i, p, c > f
      close(f)
    }
  }'
}
# rbt_batches <dir>: how many runs xargs splits the tree's file list into.
rbt_batches() { (cd "$1" && find src -type f | tr '\n' '\0' | xargs -0 sh -c 'echo run' sh | wc -l | tr -d ' '); }

rbt_tree "$rbt_dir/consumer" "$retired_property_prefix" "$retired_code_prefix"
rbt_tree "$rbt_dir/consumer-want" "$kit_property_prefix" "$kit_code_prefix"
rbt_n=$(rbt_batches "$rbt_dir/consumer")
if [ "$rbt_n" -lt 2 ]; then
  bad "rename batches: the fixture fits one xargs run here; it must span several"
elif sh "$here/tools/rename-consumer.sh" --repo "$rbt_dir/consumer" > "$rbt_dir/consumer.log" 2>&1 \
    && diff -r "$rbt_dir/consumer-want" "$rbt_dir/consumer" > "$rbt_dir/consumer.diff" 2>&1; then
  pass "rename batches: rename-consumer renames 1200 files ($rbt_n xargs runs) each to its own content"
else
  bad "rename batches: rename-consumer: $(grep -c '^diff ' "$rbt_dir/consumer.diff" 2> /dev/null || echo ?) of 1200 files wrong (see $rbt_dir/consumer.diff)"
fi

rm -rf "$rbt_dir"
