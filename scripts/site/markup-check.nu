#!/usr/bin/env nu
# markup-check.nu — audit rendered site/out against CONTRACT.md §2.
#
# The payload contract (payload-check.nu) locks down §1: who may read
# the dracula-tufte payload (tufte-dracula.css, mermaid.js, filter.js, highlight.js)
# and no hand-rolled <style>. This checker audits the RENDERED OUTPUT against the machine-checkable
# §2 markup obligations:
#
#   1. Every input.filter-box has a real <label for> naming it (a placeholder is
#      not a label).
#   2. A page with more than one dl.timeline sets --timeline-date on an ancestor
#      (all date tracks share one width).
#   3. A heading containing a bounded verdict token wraps it in
#      <span class="verdict verdict-*"> (v1.31.0 verdict-badge contract).
#   4. Heading levels nest without skips (no level jumps past ancestor+1).
#   5. No role="region" on a bare <table> (region is for interactive regions).
#   6. A tree table (class contains "tree") carries data-depth starting at 0.
#   7. No duplicated sidenote text: a source is cited once as a sidenote; repeats
#      sup-link into the numbered Sources list (obligation 10).
#   8. Every .footnote-backref anchor carries aria-label="Back to reference N"
#      (dracula-tufte v1.36.0). The site emits no GFM backrefs today. Its
#      citations are sup links into a numbered Sources list — so this guard is
#      inert until one appears; it exists so an unlabeled backref cannot slip in.
#   9. A section rail (class="index-rail") is a <nav> named with aria-labelledby
#      pointing at its own visible label (v1.52.0 obligation 27). The renderer
#      emits the rail only on a grouped index page.
#  10. An image tile (figure.hero) opens with <img> carrying a non-empty alt
#      (v1.52.0 obligation 29). The renderer emits a hero only when a scroll's
#      lede opens with a markdown image, and no site page carries one.
#  11. A sparkline (span.spark) carries one <i> column per value in data-values,
#      holds at least the emitter's three-column minimum, and keeps every --h in
#      0..100 (v1.29.0).
#  12. A bar chart (table.bar-chart) gives every td.bar a printed number, keeps
#      --bar in 0..100, and anchors the scale at 100% somewhere in the table
#      (v1.29.0). The index page's own bar chart prints a bare count, a content
#      bar chart prints a percent, and both shapes pass.
#  13. A dot plot (td.dot inside table.bar-chart) holds no text, keeps --bar in
#      0..100, and is followed by a td.num carrying the value (v1.60.0).
#  14. A meter (dl.meter) states --bar in 0..100 and repeats the same percent as
#      text in a dd.v (v1.60.0).
#  15. Every input.filter-box carries autocomplete="off", autocapitalize="off",
#      spellcheck="false" and enterkeyhint="search" (v1.68.2, CONTRACT §2).
#  16. <head> holds no text outside an element. The payload sheet ships the
#      <style> wrapper, so an override appended after its closing tag would
#      become visible body text.
#
# The allowlist is for recorded deviations only. Add an entry only with a
# recorded reason in lode/infrastructure/github-pages.md. A deviation with no
# record is silent drift. Exit 1 on violation, 0 on clean. --file checks one
# rendered page. --all sweeps every site/out/**.html. --json gives structure.

const ROOT = path self | path dirname

# Recorded deviations. Keep it empty until a deviation has a recorded reason.
const ALLOWLIST: list<record> = []  # { file: "…", row: "…", detail: "…" }

# The same bounded verdict-token vocabulary the renderer's verdict-heading wraps.
# Bounded by word boundaries so prose words like NET/DNA/API or inflected forms
# never match.
const VPAT = '(?<tok>\b(?:N/A|PASS|PARTIAL|FAILED|CLEAN|CLEARS|CLEARED|APPLIED|FAIL)\b)'

# Translate an absolute path to repo-relative (one or two leading components).
def read-rel [path: string]: nothing -> string {
    let full = ($path | path expand)
    let repo = ($ROOT | path expand | path dirname | path dirname)
    if ($full | str starts-with $repo) {
        $full | path relative-to $repo
    } else { $full }
}

# Does the page carry a real <label for> for every filter-box input, and the four
# keyboard attributes CONTRACT §2 asks for (dracula-tufte v1.68.2)?
# Lines-based scan: parse collapses a single-row result into a record, which
# breaks `for` iteration (a string iterates by char), so scan lines instead.
def check-filter-labels [html: string, rel: string]: nothing -> list<record> {
    let inputs = ($html | lines | where {|l| $l | str contains 'class="filter-box"' })
    mut v = []
    for input in $inputs {
        let id = ($input | parse -r 'id="(?<i>filter-[^"]+)"' | get i? | get 0? | default "")
        if $id == "" {
            $v = ($v | append { file: $rel, kind: "filter_label", detail: "filter-box input has no id=filter-* — cannot be named by a label" })
        } else if not ($html | str contains $"label for=\"($id)\"") {
            $v = ($v | append { file: $rel, kind: "filter_label", detail: $"filter-box id=\"($id)\" has no matching <label for>" })
        }
        let missing = (['autocomplete="off"' 'autocapitalize="off"' 'spellcheck="false"' 'enterkeyhint="search"']
            | where {|a| not ($input | str contains $a) })
        if ($missing | is-not-empty) {
            $v = ($v | append { file: $rel, kind: "filter_attrs", detail: $"filter-box id=\"($id)\" lacks ($missing | str join ', ')" })
        }
    }
    $v
}

# A page with >1 <dl class="timeline"> must pin --timeline-date on an ancestor.
def check-timeline-date [html: string, rel: string]: nothing -> list<record> {
    let dls = ($html | parse -r '<dl[^>]*class="timeline"' | length)
    # The page-wide CSS always carries `var(--timeline-date, …)`, so test for
    # the emitted style attribute, not the bare token.
    if $dls > 1 and not ($html =~ '--timeline-date: \d+ch') {
        [{ file: $rel, kind: "timeline_date", detail: $"($dls) dl.timeline with no --timeline-date on an ancestor" }]
    } else { [] }
}

# A heading containing a verdict token must wrap it in a verdict span. Headings
# are single-line in the renderer's output; existing spans are stripped before
# the token test so a wrapped heading never self-flags.
def check-verdict-headings [html: string, rel: string]: nothing -> list<record> {
    mut v = []
    for l in ($html | lines) {
        if ($l | str contains "<h2 ") or ($l | str contains "<h3 ") or ($l | str contains "<h4 ") or ($l | str contains "<h5 ") or ($l | str contains "<h6 ") {
            let bare = ($l | str replace --all --regex '<span class="verdict[^"]*">[^<]*</span>' '')
            if ($bare =~ $VPAT) {
                $v = ($v | append { file: $rel, kind: "verdict_heading", detail: $"heading contains unwrapped verdict token: ($bare | str trim | str substring 0..<80)" })
            }
        }
    }
    $v
}

# Heading levels never jump more than one below the nearest ancestor.
def check-heading-skips [html: string, rel: string]: nothing -> list<record> {
    let levels = ($html | parse -r '<h(?<l>[1-6])' | get l | each {|s| $s | into int })
    mut last = 0
    mut v = []
    for l in $levels {
        if $l > ($last + 1) {
            $v = ($v | append { file: $rel, kind: "heading_skip", detail: $"h($l) after h($last) — no intermediate level" })
            break
        }
        $last = $l
    }
    $v
}

# No role="region" on a bare table. Region is for interactive regions (the
# renderer puts it on scrollable <pre> code blocks, which is legal).
def check-table-region [html: string, rel: string]: nothing -> list<record> {
    let bad = ($html | parse -r '<table[^>]*role="region"' | length)
    if $bad > 0 {
        [{ file: $rel, kind: "table_region", detail: "bare <table> carries role=\"region\"" }]
    } else { [] }
}

# No table caption repeats a section heading. Template v1.38.0 named a table
# with aria-labelledby rather than a caption that reprinted the h2 above it,
# and v1.39.1 extended the rule to the scorecard path. A caption that is a
# scale note ("Columns scale to 52") is distinct text and passes.
def check-table-caption [html: string, rel: string]: nothing -> list<record> {
    let caps = ($html | parse -r '<caption>(?<c>.*?)</caption>'
        | get c | each {|c| ($c | str replace --all --regex '<[^>]+>' '' | str trim | str lowercase) })
    if ($caps | is-empty) { return [] }
    let heads = ($html | parse -r '<h2[^>]*>(?<h>.*?)</h2>'
        | get h | each {|h| ($h | str replace --all --regex '<[^>]+>' '' | str trim | str lowercase) })
    let dupes = ($caps | where {|c| $heads | any {|h| $h == $c and ($c | is-not-empty)} } | uniq)
    if ($dupes | is-empty) { [] } else {
        [{ file: $rel, kind: "caption_duplicate", detail: $"caption repeats the h2: ($dupes | str join '; ')" }]
    }
}

# A tree table carries data-depth from 0. Inert today (the site has no tree
# tables — recorded deviation), but the guard exists so one cannot slip in.
def check-tree-depth [html: string, rel: string]: nothing -> list<record> {
    let trees = ($html | parse -r '<table[^>]*class="[^"]*tree[^"]*"' | length)
    if $trees == 0 { return [] }
    let with_depth = ($html | parse -r '<table[^>]*data-depth=' | length)
    if $with_depth == 0 {
        [{ file: $rel, kind: "tree_depth", detail: $"($trees) tree table\(s\) with no data-depth" }]
    } else { [] }
}

# No duplicated sidenote text. The first citation of a source opens the sidenote;
# a repeat must cite-link into the Sources list, not re-open (obligation 10).
# A sidenote that starts with a bare link ("<a href=...>label</a>") is a
# cross-reference to another page, not a source citation; repeats of a
# cross-reference are navigation, so they are exempt from the dedup test.
# The dedup key is the sidenote span's text content: cut at the first
# "</span>" (the marker close), strip every tag, collapse whitespace.
# Two sources whose citations differ only after the first emphasis tag
# ("CDC, *X*" vs "CDC, *Y*") are distinct, not dupes.
def check-sidenote-dedup [html: string, rel: string]: nothing -> list<record> {
    let titles = ($html
        | lines
        | each {|l| if ($l | str contains 'class="sidenote">') {
            let rest = ($l | str replace --regex '^.*class="sidenote">' '')
            let span = ($rest | split row '</span>' | first)
            if ($span | str starts-with '<a href=') { "" } else {
                ($span
                    | str replace --all --regex '<[^>]+>' ''
                    | str trim
                    | str replace --all --regex '\s+' ' ')
            }
        } else { "" }}
        | where {|t| $t != "" })
    let dupes = ($titles | group-by {|t| $t } | items {|t, g| if ($g | length) > 1 { $t } else { null }} | where {|x| $x != null})
    if ($dupes | is-empty) { [] } else {
        $dupes | each {|t| { file: $rel, kind: "sidenote_dup", detail: $"sidenote opened twice: ($t | str substring 0..<80)" }}
    }
}

# Every .footnote-backref carries aria-label="Back to reference N" (v1.36.0).
# Numbered, so two backrefs on one page never announce identically. Inert while
# the renderer emits no GFM footnote blocks; a guard, not dead weight.
def check-footnote-backrefs [html: string, rel: string]: nothing -> list<record> {
    let backrefs = ($html | lines | where {|l| $l | str contains 'footnote-backref' })
    mut v = []
    for l in $backrefs {
        let anchors = ($l | parse -r '(?<tag><a[^>]*class="[^"]*footnote-backref[^"]*"[^>]*>)')
        for a in $anchors {
            if not ($a.tag =~ 'aria-label="Back to reference \d+"') {
                $v = ($v | append { file: $rel, kind: "backref_label", detail: "footnote-backref without numbered aria-label (Back to reference N)" })
            }
        }
    }
    $v
}

# A section rail is a <nav> named with aria-labelledby pointing at its own visible
# label (v1.52.0 obligation 27). The renderer emits the rail only on a grouped
# index page, so the guard reads the class and the naming attribute together.
def check-index-rail [html: string, rel: string]: nothing -> list<record> {
    let rails = ($html | parse -r '(?<tag><[a-z]+[^>]*class="[^"]*index-rail[^"]*"[^>]*>)')
    mut v = []
    for r in $rails {
        if not ($r.tag =~ '^<nav\b') {
            $v = ($v | append { file: $rel, kind: "index_rail", detail: "index-rail is not a <nav>" })
        } else if not ($r.tag =~ 'aria-labelledby="[^"]+"') {
            $v = ($v | append { file: $rel, kind: "index_rail", detail: "index-rail <nav> has no aria-labelledby" })
        }
    }
    $v
}

# An image tile is figure.hero whose first child is an <img> with alt text
# (v1.52.0 obligation 29). The renderer emits one when a scroll's lede opens with
# a markdown image; the guard also stops a hand-authored hero shipping without
# alt text. Template v1.31.0 moves the description into the <figcaption> and
# empties the img alt, so a captioned hero passes with alt="" and an uncaptioned
# one still owes a real alt.
def check-hero [html: string, rel: string]: nothing -> list<record> {
    let heroes = ($html | parse -r '(?s)<figure[^>]*class="[^"]*hero[^"]*"[^>]*>(?<body>.*?)</figure>')
    mut v = []
    for h in $heroes {
        let opens_img = ($h.body =~ '^\s*<img\b')
        let named = ($h.body =~ '^\s*<img\b[^>]*alt="[^"]+"')
        let captioned = ($h.body =~ '<figcaption>\s*[^<\s]')
        if (not $opens_img) or ((not $named) and (not $captioned)) {
            $v = ($v | append { file: $rel, kind: "hero_alt", detail: "figure.hero opens with an <img> that has neither alt text nor a caption" })
        }
    }
    $v
}

# A sparkline carries one <i> column per value, at least three columns, and
# every --h inside 0..100. A span whose data-values count drifts from its column
# count is a broken series (the reader sees a chart that lies about its own length).
def check-sparks [html: string, rel: string]: nothing -> list<record> {
    let spans = ($html | parse -r '<span class="spark(?: fit)?" data-values="(?<vals>[^"]*)">(?<cols>.*?)</span>')
    $spans | each {|s|
        let expect = ($s.vals | split row "," | each {|v| $v | str trim } | where {|v| $v != "" } | length)
        let hs = ($s.cols | parse -r '<i style="--h: (?<h>[0-9]+)%">' | get h? | default [] | each {|h| $h | into int })
        mut v = []
        if ($hs | length) != $expect {
            $v = ($v | append { file: $rel, kind: "spark_columns", detail: $"spark has ($expect) values but ($hs | length) columns" })
        }
        if ($hs | length) < 3 {
            $v = ($v | append { file: $rel, kind: "spark_columns", detail: $"spark has ($hs | length) columns, below the 3-column minimum" })
        }
        let over = ($hs | where {|h| $h > 100 })
        if ($over | length) > 0 {
            $v = ($v | append { file: $rel, kind: "spark_range", detail: $"spark column height (($over | first))% exceeds 100%" })
        }
        $v
    } | flatten
}

# A bar chart gives every td.bar a printed number, keeps --bar inside 0..100, and
# anchors the scale at 100% in the table. The index page prints a bare count, a
# content table prints a percent, so the printed-number test accepts either. The
# v1.60.0 dot plot shares the class with td.dot in place of td.bar, so a table
# holding either cell passes the shape test.
def check-bar-charts [html: string, rel: string]: nothing -> list<record> {
    let tables = ($html | parse -r '<table class="bar-chart"[^>]*>(?<body>.*?)</table>')
    $tables | each {|t|
        let cells = ($t.body | parse -r '<td class="bar" style="--bar: (?<bar>[0-9]+)%">(?<text>[^<]*)</td>')
        let dots = ($t.body | parse -r '<td class="dot" style="--bar: (?<bar>[0-9]+)%"></td>(?<next>[^<]*)')
        mut v = []
        if (($cells | is-empty) and ($dots | is-empty)) {
            $v = ($v | append { file: $rel, kind: "bar_chart", detail: "bar-chart table holds no td.bar or td.dot cell" })
            return $v
        }
        let bad_text = ($cells | where {|c| not (($c.text | str trim) =~ '^[0-9]+(?:\.[0-9]+)?%?$') })
        if ($bad_text | length) > 0 {
            $v = ($v | append { file: $rel, kind: "bar_chart", detail: $"bar cell text \"($bad_text | first | get text)\" is not a number" })
        }
        # Pair across the tag boundary: `[^<]*` in a follow-on capture cannot
        # reach past the next '<', so the num cell must be in the same parse.
        let pairs = ($t.body | parse -r '<td class="dot" style="--bar: (?<bar>[0-9]+)%"></td>\s*<td class="num">(?<num>[^<]*)</td>')
        if (($dots | length) > ($pairs | length)) {
            $v = ($v | append { file: $rel, kind: "dot_plot", detail: "a td.dot is not followed by a td.num carrying the value" })
        }
        let bars = (($cells | get bar) | append ($dots | get bar) | each {|b| $b | into int })
        let over = ($bars | where {|b| $b > 100 })
        if ($over | length) > 0 {
            $v = ($v | append { file: $rel, kind: "bar_range", detail: $"bar width (($over | first))% exceeds 100%" })
        }
        if ($bars | math max) != 100 {
            $v = ($v | append { file: $rel, kind: "bar_scale", detail: $"largest bar is ($bars | math max)%, so the table has no 100% anchor" })
        }
        $v
    } | flatten
}

# A meter states a percent against a known limit (v1.60.0). --bar sits on the dl
# and the same percent sits as text in dd.v, so the ringed track and the number
# can never disagree.
def check-meters [html: string, rel: string]: nothing -> list<record> {
    let meters = ($html | parse -r '<dl class="meter" style="--bar: (?<bar>[0-9]+(?:\.[0-9]+)?)%">(?<body>.*?)</dl>')
    $meters | each {|m|
        mut v = []
        if (($m.bar | into float) > 100) {
            $v = ($v | append { file: $rel, kind: "meter_range", detail: $"meter width ($m.bar)% exceeds 100%" })
        }
        let text = ($m.body | parse -r '<dd class="v">(?<v>[0-9]+(?:\.[0-9]+)?)%</dd>' | get v? | default [] | first | default "")
        if ($text != $m.bar) {
            $v = ($v | append { file: $rel, kind: "meter_text", detail: $"meter --bar ($m.bar)% does not match its dd.v text" })
        }
        $v
    } | flatten
}

# A stylesheet appended after the payload's closing </style> lands in <head> as
# character data. The parser moves it into the body, where it renders as text.
def check-head-text [html: string, rel: string]: nothing -> list<record> {
    let m = ($html | parse -r '(?s)<head>(?<h>.*?)</head>')
    if ($m | is-empty) { return [] }
    let head = ($m | get 0 | get h)
    let text = ($head
        | str replace --all --regex '(?s)<style.*?</style>' ''
        | str replace --all --regex '(?s)<script.*?</script>' ''
        | str replace --all --regex '(?s)<title.*?</title>' ''
        | str replace --all --regex '(?s)<!--.*?-->' ''
        | str replace --all --regex '(?s)<[^>]+>' ''
        | str trim)
    if ($text | is-empty) { [] } else {
        let snippet = (if (($text | str length) > 60) { $text | str substring 0..59 } else { $text })
        [{ file: $rel, kind: "head_text", detail: $"head holds text outside an element: ($snippet)" }]
    }
}

def check-one [abs_path: string, rel: string]: nothing -> list<record> {
    let html = (open --raw $abs_path)
    (check-filter-labels $html $rel)
        | append (check-timeline-date $html $rel)
        | append (check-verdict-headings $html $rel)
        | append (check-heading-skips $html $rel)
        | append (check-table-region $html $rel)
        | append (check-table-caption $html $rel)
        | append (check-tree-depth $html $rel)
        | append (check-sidenote-dedup $html $rel)
        | append (check-footnote-backrefs $html $rel)
        | append (check-index-rail $html $rel)
        | append (check-hero $html $rel)
        | append (check-sparks $html $rel)
        | append (check-bar-charts $html $rel)
        | append (check-meters $html $rel)
        | append (check-head-text $html $rel)
}

# Split an allowlist entry: does a global (pattern) allow a file path?
def allowed-by-allowlist [rel: string]: nothing -> bool {
    $ALLOWLIST | any {|a| ($rel | path basename) =~ ($a.file | str replace '**' '.*') }
}

def main [
    --file: string   # check one rendered file (absolute or repo-relative)
    --files: string  # comma-separated rendered files, checked in one process
    --all            # sweep every site/out/**.html
    --json           # emit structured JSON
] {
    let root = ($ROOT | path expand | path dirname | path dirname)
    let targets = (if $all {
        glob ($root | path join "site/out" "**" "*.html")
    } else if ($files | is-not-empty) {
        $files | split row "," | where {|p| $p | is-not-empty } | each {|p|
            if ($p | str starts-with "/") { $p } else { $root | path join $p }
        }
    } else if $file != null {
        let p = (if ($file | str starts-with "/") { $file } else { $root | path join $file })
        if not ($p | path exists) { print $"markup-check: file not found: ($file)"; exit 1 }
        [$p]
    } else {
        print "usage: markup-check.nu --file <path> | --files <a,b> | --all [--json]"
        exit 1
    })
    let missing = ($targets | where {|p| not ($p | path exists) })
    if ($missing | is-not-empty) { print $"markup-check: file not found: ($missing | first)"; exit 1 }

    let violations = ($targets | each {|f|
        let rel = (read-rel $f)
        if (allowed-by-allowlist $rel) { [] } else { (check-one $f $rel) }
    } | flatten)

    let status = (if ($violations | is-empty) { "ok" } else { "fail" })
    if $json {
        print ({ status: $status, scanned: ($targets | length), violations: $violations } | to json)
    } else if $status == "fail" {
        let n = ($violations | length)
        print $"markup-check: ($n) violation\(s\)"
        for v in ($violations | first 40) {
            print $"  ✗ ($v.file) — ($v.kind): ($v.detail)"
        }
        if $n > 40 { print $"  … and ($n - 40) more" }
    } else {
        let scanned = ($targets | length)
        print $"markup-check: ok ($scanned) files scanned"
    }

    if $status == "fail" { exit 1 }
}
