# The promise between tool and content (tools/compat.sh), offline: this checkout's two packages stand in a folder as
# released ones, and a dotnet that changes a generated file stands for a tool that generates something else.
# Sourced by tests/suite.sh after tests/sdk.sh: uses its pass, bad, $out, $here, $sdk_nupkg, $sdk_version.

cp_out="$out/compat"; rm -rf "$cp_out"; mkdir -p "$cp_out/none" "$cp_out/feed" "$cp_out/bin" "$cp_out/next/tools" "$cp_out/next/template"
cp_check() { # <label> <exit code> <text> <checkout> <feed> <tool|content>
  cp_rc=0; sh "$4/tools/compat.sh" "$6" "$5" > "$cp_out/log" 2>&1 || cp_rc=$?
  if [ "$cp_rc" -eq "$2" ] && grep -qF "$3" "$cp_out/log"; then pass "compat: $1"; else bad "compat: $1: exit $cp_rc"; cat "$cp_out/log"; fi
}
cp_tool=$(sh "$here/tools/pack-sdk.sh" "1.0.0-$(printf '%s' "$sdk_version" | cut -d- -f2)" "$cp_out" --tool 2> "$cp_out/pack.log") || bad "compat: the tool does not pack (see $cp_out/pack.log)"
cp "$cp_tool" "$cp_out/none/DragoAnt.Build.Sdk.Tool.1.0.0-beta.1.nupkg"; cp "$sdk_nupkg" "$cp_out/none/DragoAnt.Build.Sdk.11.0.0-beta.5.nupkg"
cp "$cp_tool" "$cp_out/feed/DragoAnt.Build.Sdk.Tool.1.0.0.nupkg"; cp "$sdk_nupkg" "$cp_out/feed/DragoAnt.Build.Sdk.11.0.0.nupkg"
cp_check "before the first released tool the check says so and passes" 0 "no tool from 1.0 on is released yet" "$here" "$cp_out/none" tool
cp_check "before the first released content the check says so and passes" 0 "no content with a template/tool-version is released yet" "$here" "$cp_out/none" content
cp_check "the released tool generates the same files from this content" 0 "the released tool 1.0.0 generates the same files" "$here" "$cp_out/feed" tool
cp_check "this tool generates what the released content holds" 0 "this tool generates the Sdk/ of the released 11.0.0" "$here" "$cp_out/feed" content

cat > "$cp_out/bin/dotnet" <<EOF
#!/bin/sh
"$(command -v dotnet)" "\$@" || exit
case "\$*" in *"\$CP_OTHER"*) for a; do case "\$a" in *.yml) echo '<!-- other -->' >> "\${a%/*}/gen/Sdk.props" ;; esac; done ;; esac
EOF
chmod +x "$cp_out/bin/dotnet"
cp_path=$PATH; PATH="$cp_out/bin:$PATH"
CP_OTHER=/any/da-sdk.dll; export CP_OTHER
cp_check "a released tool that generates other files stops a change that does not raise tool-version" 1 "generate other files from this content (own sample)" "$here" "$cp_out/feed" tool
CP_OTHER=copy-11.0.0
cp_check "a tool that reads a released content differently is stopped" 1 "it has to read every older content" "$here" "$cp_out/feed" content
PATH=$cp_path; unset CP_OTHER

cp "$here/tools/compat.sh" "$here/tools/zip.sh" "$cp_out/next/tools/"; echo 1.1 > "$cp_out/next/template/tool-version"
cp_check "a content that needs a newer tool than the released one is a structure change" 0 "needs the tool 1.1, newer than the released 1.0.0" "$cp_out/next" "$cp_out/feed" tool
