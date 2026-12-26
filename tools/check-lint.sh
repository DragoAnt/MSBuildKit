#!/bin/sh
# The check lint: every check of the kit has the one shape (template/kit.checks). A check is an item
# <___P__Error or ___P__Warning Include="__C__<AREA><nnn>" [Condition=".."] Text="__CHECK[:<variant>]__" />, which a report
# (an <Error> or <Warning> with the code %(___P__<Kind>.Identity)) raises. Any other <Error> or <Warning> of the kit's
# MSBuild files is <Kind [Condition=".."] Code="__C__<AREA><nnn>" HelpLink="$(__P__CodesHelpBaseUrl)#__c__<code>"
# File="$(MSBuildProjectFullPath)" (ParityFile where Parity reports, or the file at fault, %(___P__<item>.<..>File)) [ContinueOnError=".."] Text="__CHECK[:<variant>]__" />, its code (and variant) a
# block of template/kit.checks of that severity; a script error is Write-Error/WriteErrorLine of "__CHECK:<code>__"; every
# block names its fix with the line to write, the file or the command, and the shape of its silence; every block is
# used. tools/docs-check.sh runs it; alone: sh tools/check-lint.sh [--root DIR]; exit 1 when it prints a problem.
set -eu

cl_root=.
[ "${1:-}" = --root ] && cl_root=$2
cl_out=$(mktemp)
trap 'rm -f "$cl_out"' EXIT INT TERM

(cd "$cl_root" && awk '
  FILENAME == "template/kit.checks" {
    if ($0 ~ /^\[/) { head = substr($0, 2, length($0) - 2); if (head ~ /^family /) head = ""; else { n = split(head, h, " "); code = h[1]; variant = (n > 1 ? h[2] : ""); key = code "|" variant; known[key] = 1; byCode[code] = 1; at[key] = FNR }; next }
    if (head == "" || $0 ~ /^#/ || $0 !~ / = /) next
    k = substr($0, 1, index($0, " = ") - 1); v = substr($0, index($0, " = ") + 3)
    if (k == "severity") sev[key] = v
    if (k == "silence") sil[key] = v
    if (k == "fix") fix[key] = v
    if (k == "text") txt[key] = v
    next
  }
  FILENAME ~ /\.ps1$/ {
    if ($0 ~ /(Write-Error|WriteErrorLine)/) {
      if (match($0, /__CHECK:[A-Z]+[0-9][0-9][0-9]__/)) { c = substr($0, RSTART + 8, RLENGTH - 10); used[c "|"] = 1; if (!((c "|") in known)) print FILENAME ":" FNR ": script error " c " is no block of template/kit.checks"; else if (sev[c "|"] != "script") print FILENAME ":" FNR ": " c " is a script error, but template/kit.checks gives it severity " sev[c "|"] }
      else print FILENAME ":" FNR ": a script error with no __CHECK:<code>__ message: " $0
    }
    next
  }
  {
    line = $0
    if (inel) { if (line ~ /^<!--#/) next; el = el " " line } else if (match(line, /<(___P__)?(Error|Warning)[ \t]/)) { el = substr(line, RSTART); elAt = FILENAME ":" FNR; inel = 1 } else next
    if (el !~ /\/>/) next
    inel = 0
    gsub(/[ \t]+/, " ", el); sub(/ \/>.*/, " />", el)
    kind = (el ~ /^<(___P__)?Error/) ? "error" : "warning"
    if (el ~ /^<___P__/) {
      if (el ~ /^<___P__(Error|Warning) Remove="/) next
      if (el !~ /^<___P__(Error|Warning) Include="__C__[A-Z]+[0-9][0-9][0-9]"( Condition="[^"]*")? Text="__CHECK(:[a-z-]+)?__" \/>$/) { print elAt ": a check item not in the one shape (Include, Condition, Text=\"__CHECK__\"): " substr(el, 1, 160); next }
      match(el, /Include="__C__[A-Z]+[0-9][0-9][0-9]"/); c = substr(el, RSTART + 14, RLENGTH - 15)
      use(c, el, kind, elAt); next
    }
    if (el ~ /Code="%\(___P__(Error|Warning)\.Identity\)"/) next
    shape = "^<(Error|Warning)( Condition=\"[^\"]*\")? Code=\"__C__[A-Z]+[0-9][0-9][0-9]\" HelpLink=\"\\$\\(__P__CodesHelpBaseUrl\\)#__c__[a-z]+[0-9][0-9][0-9]\" File=\"(\\$\\((MSBuildProjectFullPath|ParityFile)\\)|%\\(___P__[A-Za-z.]+File\\))\"( ContinueOnError=\"[^\"]*\")? Text=\"__CHECK(:[a-z-]+)?__\" />$"
    if (el !~ shape) { print elAt ": a check not in the one shape (Condition, Code, HelpLink, File, ContinueOnError, Text=\"__CHECK__\"): " substr(el, 1, 160); next }
    match(el, /Code="__C__[A-Z]+[0-9][0-9][0-9]"/); c = substr(el, RSTART + 11, RLENGTH - 12)
    match(el, /#__c__[a-z]+[0-9][0-9][0-9]/); a = substr(el, RSTART + 6, RLENGTH - 6)
    if (a != tolower(c)) print elAt ": " c " has the HelpLink anchor of " a
    use(c, el, kind, elAt)
  }
  function use(c, el, kind, at,   v, key) {
    v = ""; if (match(el, /__CHECK:[a-z-]+__/)) v = substr(el, RSTART + 8, RLENGTH - 10)
    key = c "|" v; used[key] = 1
    if (!(key in known)) print at ": " c (v != "" ? " " v : "") " is no block of template/kit.checks"
    else if (sev[key] != kind) print at ": " c " is a " kind ", but template/kit.checks gives it severity " sev[key]
  }
  END {
    for (key in known) {
      split(key, p, "|"); c = p[1]
      if (sev[key] !~ /^(error|warning|script)$/) print "template/kit.checks:" at[key] ": " c ": severity is error, warning or script"
      if (sev[key] == "warning" && sil[key] != "nowarn") print "template/kit.checks:" at[key] ": " c ": a warning is silenced with NoWarn (silence = nowarn)"
      if (sev[key] != "warning" && sil[key] != "none" && sil[key] != "skip __P__SkipErrors") print "template/kit.checks:" at[key] ": " c ": an error cannot be switched off (silence = none) or is skipped by its code (silence = skip __P__SkipErrors)"
      if (fix[key] !~ /<[A-Za-z_]/ && fix[key] !~ /(git|dotnet|pwsh) / && fix[key] !~ /(\.props|\.targets|csproj|global\.json|\.ps1)/) print "template/kit.checks:" at[key] ": " c ": the fix names no line to write, file or command"
      if (txt[key] == "") print "template/kit.checks:" at[key] ": " c ": no text"
      if (!(key in used)) print "template/kit.checks:" at[key] ": " c (p[2] != "" ? " " p[2] : "") " is used by no check of the kit"
    }
  }' template/kit.checks $(find template -type f \( -name '*.props' -o -name '*.targets' -o -name '*.ps1' \) | LC_ALL=C sort)) > "$cl_out"

cat "$cl_out"
[ ! -s "$cl_out" ]
