# Renames the kit's names in text files from one pair of prefixes to another; the engine of
# tools/rename-consumer.sh and tools/rename-kit.sh. Arguments (awk -v):
#   fp, tp   property prefix from / to (each ends with '_'; empty fp: properties are left alone)
#   fc, tc   code prefix from / to (empty fc: codes are left alone)
#   fsdk, tsdk  an SDK package id from / to (optional): replaced in global.json and in Sdk="..." / <Sdk Name="...">
#   bare     a file of "<before>\t<after>" pairs: names that carry the property prefix without its '_'
#            inside them, <before><stem><after> (consumer mode)
#   kit      1: the kit's own sources, where every spelling is renamed except the history (see below)
#   review   a file listing paths whose changes are reported but never written
#   list     the file listing the paths to read, one per line; all of them are read by this one process
#   sizes    `wc -c` output for those paths: a file without a final newline is written without one
#   out      a folder; the new content of file number N goes to out/N
# Run with LC_ALL=C, BINMODE=3 (Windows awk keeps CR) and no file operands. Prints "W\t<N>\t<path>" for each
# file to write and "C\t<path>:<line>: <old> -> <new>[\treview]" per change.
function word(c) { return c ~ /[A-Za-z0-9_]/ }
function note(a, b) { if (a != b) changes = changes "C\t" path ":" FNR ": " a " -> " b (isreview ? "\treview" : "") "\n" }
function insdk(pre) {
  return pre ~ /(^|[^A-Za-z0-9_])Sdk[ \t]*=[ \t]*["'][^"']*$/ || pre ~ /<Sdk[ \t][^>]*Name[ \t]*=[ \t]*["'][^"']*$/
}
function conv(s,   o, i, n, p, q, m, w, k, pre, suf) {
  o = ""; i = 1; n = length(s)
  while (i <= n) {
    p = i > 1 ? substr(s, i - 1, 1) : ""; q = i > 2 ? substr(s, i - 2, 1) : ""
    if (fp != "" && substr(s, i, length(fp)) == fp && (kit || !word(p) || (p == "_" && !word(q)))) {
      m = substr(s, i + length(fp)); match(m, /^[A-Za-z0-9_]*/); w = substr(m, 1, RLENGTH)
      note((p == "_" ? "_" : "") fp w, (p == "_" ? "_" : "") tp w)
      o = o tp w; i += length(fp) + length(w); continue
    }
    if (fc != "" && substr(s, i, length(fc)) == fc && (kit || !word(p))) {
      m = substr(s, i + length(fc))
      if (kit && substr(m, 1, 1) != "_") {
        match(m, /^[A-Z]*[0-9]*/); w = substr(m, 1, RLENGTH)
        note(fc w, tc w); o = o tc w; i += length(fc) + length(w); continue
      }
      if (!kit && match(m, /^[A-Z]+[0-9][0-9][0-9]/) && substr(m, RLENGTH + 1, 1) !~ /[A-Za-z0-9]/) {
        w = substr(m, 1, RLENGTH); note(fc w, tc w); o = o tc w; i += length(fc) + length(w); continue
      }
    }
    if (fc != "" && substr(s, i, length(fc)) == lfc && !word(p)) {
      m = substr(s, i + length(fc))
      if (match(m, /^[a-z]+[0-9][0-9][0-9]/) && substr(m, RLENGTH + 1, 1) !~ /[a-z0-9]/) {
        w = substr(m, 1, RLENGTH); note(lfc w, ltc w); o = o ltc w; i += length(fc) + length(w); continue
      }
    }
    if (fs != "" && substr(s, i, length(fs)) == fs) {
      if (kit) {
        match(substr(s, i + length(fs)), /^[A-Za-z0-9_]*/); w = substr(s, i + length(fs), RLENGTH)
        note(fs w, ts w); o = o ts; i += length(fs); continue
      }
      for (k = 1; k <= nbare; k++) {
        pre = bpre[k]; suf = bsuf[k]
        if (i > length(pre) && substr(s, i - length(pre), length(pre)) == pre && substr(s, i + length(fs), length(suf)) == suf \
            && substr(s, i - length(pre) - 1, 1) !~ /[A-Za-z0-9_-]/ && i - length(pre) - 1 >= 0 \
            && !word(substr(s, i + length(fs) + length(suf), 1))) {
          note(pre fs suf, pre ts suf); o = o ts suf; i += length(fs) + length(suf); k = -1; break
        }
      }
      if (k == -1) continue
    }
    if (fsdk != "" && substr(s, i, length(fsdk)) == fsdk && p !~ /[A-Za-z0-9_.]/ && substr(s, i + length(fsdk), 1) !~ /[A-Za-z0-9_.]/ \
        && (isglobal || insdk(substr(s, 1, i - 1)))) {
      note(fsdk, tsdk); o = o tsdk; i += length(fsdk); continue
    }
    o = o substr(s, i, 1); i++
  }
  return o
}
# In the code reference, a section's lead line keeps the code it replaces in its "(formerly ...)" list.
function lead(s,   code, rest, e, was) {
  match(s, /^`[A-Z0-9]+` /); code = substr(s, 2, RLENGTH - 3); rest = substr(s, RLENGTH + 1)
  if (substr(code, 1, length(fc)) != fc) return conv(s)
  was = "`" code "`"
  if (substr(rest, 1, 10) == "(formerly ") { e = index(rest, ") "); was = was ", " substr(rest, 11, e - 11); rest = substr(rest, e + 2) }
  return "`" conv(code) "` (formerly " was ") " conv(rest)
}
BEGIN {
  fs = fp; sub(/_$/, "", fs); ts = tp; sub(/_$/, "", ts)
  lfc = tolower(fc); ltc = tolower(tc)
  if (bare != "") while ((getline l < bare) > 0) { split(l, a, "\t"); nbare++; bpre[nbare] = a[1]; bsuf[nbare] = a[2] }
  if (review != "") while ((getline l < review) > 0) inreview[l] = 1
  if (sizes != "") while ((getline l < sizes) > 0) { n = l; sub(/^[ \t]*[0-9]+ /, "", l); if (!(l in size)) size[l] = n + 0 }
  while ((getline l < list) > 0) ARGV[ARGC++] = "./" l
}
FNR == 1 {
  flush(); nfile++; path = substr(FILENAME, 3); isreview = (path in inreview); isglobal = (path ~ /(^|\/)global\.json$/)
  body = ""; changed = 0; history = 0; changes = ""; nbytes = 0
}
{
  nbytes += length($0) + 1
  line = $0; cr = sub(/\r$/, "", line)
  if (kit && path == "CHANGELOG.md" && line ~ /^## \[[0-9]/) history = 1
  if (history) new = line
  else if (kit && path == "docs/reference/codes.md" && line ~ /^`[A-Z0-9]+` /) new = lead(line)
  else new = conv(line)
  if (new != line) changed = 1
  body = body new (cr ? "\r" : "") "\n"
}
function flush() {
  if (nfile == 0) return
  printf "%s", changes
  if (prev in size && size[prev] == nbytes - 1) body = substr(body, 1, length(body) - 1)
  if (changed && !isreview) { printf "%s", body > (out "/" nfile); close(out "/" nfile); print "W\t" nfile "\t" prev }
}
FNR == 1 { prev = path }
END { flush() }
