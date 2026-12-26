#!/usr/bin/env nu

use site-config.nu [SITE_ROOT TEMPLATE_VERSION REPO_URL NUGET_URL payload-asset]

# ── HTML escaping ─────────────────────────────────────────────────────────────
# Escape & first so we never double-escape the entities we introduce.
export def esc [text: string]: nothing -> string {
    $text
    | str replace --all "&" "&amp;"
    | str replace --all "<" "&lt;"
    | str replace --all ">" "&gt;"
}

# Make a value safe inside a double-quoted attribute. Pass text that esc already
# handled. The quote and the characters that the later link, emphasis, and code
# passes scan for become entities, so those passes cannot read across the
# attribute or rewrite its value. A browser decodes the entities.
def attr-quote [text: string]: nothing -> string {
    $text
    | str replace --all '"' "&quot;"
    | str replace --all '[' "&#91;"
    | str replace --all ']' "&#93;"
    | str replace --all '(' "&#40;"
    | str replace --all ')' "&#41;"
    | str replace --all '*' "&#42;"
    | str replace --all '`' "&#96;"
}

# Replace a target that carries a script scheme with "#". A relative target, an
# anchor, http, https, and mailto pass through. A browser ignores whitespace and
# control characters inside a scheme, so the check removes them first.
def safe-url [url: string]: nothing -> string {
    let compact = ($url | str replace --all --regex '[\x00-\x20]' '')
    if ($compact =~ '(?i)^[a-z][a-z0-9+.-]*:') and not ($compact =~ '(?i)^(https?|mailto):') {
        "#"
    } else {
        $url
    }
}

# ── Typographic quotes ────────────────────────────────────────────────────────
# Curly quotes for PROSE TEXT NODES only. Callers apply this to escaped
# markdown text BEFORE any emitter wraps fragments in attributes, so emitted
# href/class/datetime values are never touched; code spans are shielded for the
# duration (their bytes stay verbatim); code fences and mermaid bypass this
# entirely (render-code / render-mermaid call esc only).
def smart-quotes [text: string]: nothing -> string {
    mut s = $text
    mut shields = []
    let codes = ($s | parse --regex '`(?<code>[^`]+)`' | uniq)
    for c in $codes {
        let span = $"`($c.code)`"
        let tok = $"@@SQCODE($shields | length)@@"
        $shields = ($shields | append $span)
        $s = ($s | str replace --all $span $tok)
    }
    $s = ($s | str replace --all '\$' '$')
    # ponytail: also shield quote-bearing parenthesized targets. Curly quotes
    let quoted_targets = ($s | parse --regex '\((?<target>[^()]*[\x27\x22][^()]*)\)' | uniq | get target)
    for t in $quoted_targets {
        let tok = $"@@SQCODE($shields | length)@@"
        $shields = ($shields | append $t)
        $s = ($s | str replace --all $t $tok)
    }
    $s = ($s
        | str replace --all --regex '(\w)\x27(\w)' '${1}’${2}'
        | str replace --all --regex '(^|[\s(\[{—–])\x27' '${1}‘'
        | str replace --all --regex '\x27' '’'
        | str replace --all --regex '(^|[\s(\[{—–])"' '${1}“'
        | str replace --all '"' '”')
    for i in 0..<(($shields | length)) {
        $s = ($s | str replace --all $"@@SQCODE($i)@@" ($shields | get $i))
    }
    $s
}

# ── Heading slugs ──────────────────────────────────────────────────────────────
# GitHub-style heading slug for in-page anchors: lowercase, drop punctuation,
# spaces to hyphens. Matches the `#anchor` links the scrolls write (e.g.
# `## Strongest Defense + Win-Condition` → `#strongest-defense--win-condition`).
def slugify [text: string]: nothing -> string {
    $text
    | str lowercase
    | str replace -a -r '[^\w\s-]' ''
    | str replace -a ' ' '-'
}

# The visible heading permalink dracula-tufte v1.74.0 requires: a chain-link
# icon inside an `a.headerlink` that points at the heading's own id. The icon
# is decorative (`aria-hidden`, `focusable="false"`), the anchor carries the
# name, and `stroke="currentColor"` keeps it on the heading's label color.
def headerlink [id: string]: nothing -> string {
    let svg = '<svg aria-hidden="true" focusable="false" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71"/><path d="M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71"/></svg>'
    $" <a class=\"headerlink\" href=\"#($id)\" aria-label=\"Permalink to this heading\">($svg)</a>"
}

# Dedupe slugs GitHub-style: first occurrence keeps the bare slug, repeats get
# `-1`, `-2`. Duplicate `## ` headings exist in the corpus (e.g. lingonberry.md
# has two `## Antecedents`), so ids must not collide. `seed` pre-loads the
# namespace with ids already claimed elsewhere (the h2 ids, when numbering the
# `### `+ sub-headings), so a sub-heading never steals an existing h2 id.
def dedupe-slugs [slugs: list<string>, seed: list<string> = []]: nothing -> list<string> {
    $slugs | reduce --fold { out: [], seen: $seed } {|s, acc|
        let n = ($acc.seen | where $in == $s | length)
        let id = (if $n == 0 { $s } else { $"($s)-($n)" })
        { out: ($acc.out | append $id), seen: ($acc.seen | append $s) }
    } | get out
}

# On-this-page TOC for content pages. Built from the parsed ## sections.
# Rendered when a page has 3 to 12 sections. A release log has one section per
# version, so an unbounded index there fills the first screen before the content.
def render-toc [sections: list<any>, slugs: list<string>]: nothing -> string {
    let items = ($sections | enumerate | each {|e|
        let h2 = (inline-heading ($e.item.heading | str trim))
        $"          <li><a href=\"#($slugs | get $e.index)\">($h2)</a></li>"
    } | str join "\n")
    $"        <nav class=\"toc\" aria-labelledby=\"toc-label\">\n          <p class=\"toc-label\" id=\"toc-label\">On this page</p>\n          <ol>\n($items)\n          </ol>\n        </nav>"
}

# ── Emphasis / code ───────────────────────────────────────────────────────────
# **bold** before *em* so the double-star isn't consumed as two singles.
def apply-emphasis [text: string]: nothing -> string {
    if not (($text | str contains "*") or ($text | str contains "`")) { return $text }
    $text
    | str replace --all --regex '(`[^`]+`)' {|m| $"<code translate=\"no\">($m | str substring 1..<-1 | str replace --all "*" "&#42;")</code>" }
    | str replace --all --regex '\*\*\*([^*]+)\*\*\*' '<strong><em>${1}</em></strong>'
    | str replace --all --regex '\*\*([^*]+)\*([^*]+)\*\*\*' '<strong>${1}<em>${2}</em></strong>'
    | str replace --all --regex '\*([^*]+)\*\*([^*]+)\*\*\*' '<em>${1}<strong>${2}</strong></em>'
    | str replace --all --regex '(\*\*[^*]+(?:\*[^*]+\*[^*]*)*\*\*)' {|m|
        let core = ($m | str substring 2..<-2)
        $"<strong>($core | str replace --all --regex '\*([^*]+)\*' '<em>${1}</em>')</strong>"
    }
    | str replace --all --regex '(\*\*[^*]+(?:\*[^*]+\*[^*]*)*[^*]*\*[^*]+\*\*)' {|m|
        let core = ($m | str substring 2..<-2)   # trailing * is the em opener
        let parts = ($core | split row "*")
        let tail = ($parts | last)
        let head = ($parts | drop 1 | str join "*")
        $"<strong>($head | str replace --all --regex '\*([^*]+)\*' '<em>${1}</em>')<em>($tail)</em></strong>"
    }
    | str replace --all --regex '\*([^*]+)\*' '<em>${1}</em>'
}

# Heading text carries inline code and emphasis in the source README. Apply
# them after escaping, so a rule title shows `in` as code and not as backticks.
def inline-heading [text: string]: nothing -> string {
    apply-emphasis (smart-quotes (esc $text))
}

# ── Inline transforms ─────────────────────────────────────────────────────────
# Order is load-bearing (red-team): escape → rewrite [text](url) links →
# convert [N] citations to @@CITE:N@@ placeholders → emphasis/code. Doing links
# before citations keeps [text](url.md) from being mis-read as a citation; doing
# citations before emphasis keeps the bracketed digits intact. The placeholders
# are renumbered into sequential sidenotes in a final document-order pass.
# Markdown image → inline <img> (dracula-tufte v1.52.0 hero support). Runs
# before every link pass, because that pass's `[text](url)` pattern matches the
# `[alt](src)` tail of an image and leaves a stray "!" in the prose. The src
# passes through verbatim: it is the consumer's own asset path, written as it
# must appear in the HTML file.
def inline-images [s: string]: nothing -> string {
    let matches = ($s | parse --regex '!\[(?<alt>[^\]]*)\]\((?<url>[^)\s]+)(?:\s+"(?<title>[^"]*)")?\)')
    mut out = $s
    for m in ($matches | uniq) {
        let title = ($m.title? | default "")
        let tail = (if $title == "" { "" } else { " \"" + $title + "\"" })
        let full = ("![" + $m.alt + "](" + $m.url + $tail + ")")
        let t = (if $title == "" { "" } else { " title=\"" + (attr-quote $title) + "\"" })
        let img = ("<img src=\"" + (attr-quote (safe-url $m.url)) + "\" alt=\"" + (attr-quote $m.alt) + "\"" + $t + "/>")
        $out = ($out | str replace --all $full $img)
    }
    $out
}

const SPARK_MIN = 3
const SPARK_RE = '@@SPARK:(?<payload>[0-9.,]+:[01]:[01])@@'

# A number a reader reads: an integer when the value carries no fraction, else
# the value as written. The scale sentence uses it, never a raw float.

def shield-code-spans [text: string]: nothing -> record {
    mut s = $text
    mut map = []
    for span in ($text | parse --regex '(?<span>`[^`]+`)' | get span | uniq) {
        let key = $"\u{1}CS($map | length)\u{1}"
        $s = ($s | str replace --all $span $key)
        $map = ($map | append { key: $key, span: $span })
    }
    { text: $s, map: $map }
}

def unshield-code-spans [text: string, map: list<any>]: nothing -> string {
    mut s = $text
    for e in $map { $s = ($s | str replace --all $e.key $e.span) }
    $s
}


# ── Block grouping ────────────────────────────────────────────────────────────
# Group section-body lines into blocks separated by blank lines. Fences and
# blockquotes may interrupt a paragraph (CommonMark), so a ``` or "> " line
# starts a new block even when the previous line was paragraph text; once inside
# a fence, blank lines stay in the block (a code block with internal blank
# lines must not split). Added for the v1.13.0 code-fence/blockquote grammar —
# before it, a fence that interrupted a paragraph merged into the paragraph and
# rendered as literal ``` text. Pipe-table headers (header row + separator row)
# interrupt a paragraph the same way: a header-shaped `|...|` line whose next
# line is a `:---` separator starts a new block. Prose never matches the
# header+separator pair, so the split cannot false-fire. (List markers do NOT
# interrupt here: the corpus house style runs `- ` items directly after
# paragraph text in hundreds of index/weave files, and splitting those would
# reflow the whole tree. A list after a paragraph needs its blank line.)
def group-blocks [lines: list<string>]: nothing -> list<any> {
    mut blocks = []
    mut cur = []
    mut in_fence = false
    for e in ($lines | enumerate) {
        let line = $e.item
        let t = ($line | str trim)
        if $in_fence {
            $cur = ($cur | append $line)
            if ($t | str starts-with "```") { $in_fence = false }
            continue
        }
        if ($t | str starts-with "```") {
            if ($cur | is-not-empty) {
                $blocks = ($blocks | append { lines: $cur })
                $cur = []
            }
            $cur = ($cur | append $line)
            $in_fence = true
            continue
        }
        if (($t | str starts-with ">") and ($cur | is-not-empty) and not (($cur | first | str trim | str starts-with ">"))) {
            $blocks = ($blocks | append { lines: $cur })
            $cur = []
        }
        # ponytail: table interruption needs one-line lookahead — the header
        if (($t | str starts-with "|") and ($cur | is-not-empty) and not (($cur | first | str trim | str starts-with "|"))) {
            let nxt = ($lines | skip ($e.index + 1) | first | default "" | str trim)
            if ($nxt | str starts-with "|") {
                let cells = ($nxt | str trim --char "|" | split row "|" | each {|c| $c | str trim })
                if (($cells | is-not-empty) and ($cells | all {|c| $c =~ '^:?-+:?$' })) {
                    $blocks = ($blocks | append { lines: $cur })
                    $cur = []
                }
            }
        }
        if (($cur | is-not-empty)
            and ($t =~ '^(?:[-*+]|\d+\.)\s')
            and not (($cur | first | str trim) =~ '^(?:[-*+]|\d+\.)\s')) {
            $blocks = ($blocks | append { lines: $cur })
            $cur = []
        }
        if ($t | is-empty) {
            if ($cur | is-not-empty) {
                $blocks = ($blocks | append { lines: $cur })
                $cur = []
            }
        } else {
            $cur = ($cur | append $line)
        }
    }
    if ($cur | is-not-empty) { $blocks = ($blocks | append { lines: $cur }) }
    $blocks
}

# ── Cell splitting for tables ─────────────────────────────────────────────────
def split-cells [row: string]: nothing -> list<string> {
    $row | str trim | str trim --char "|" | split row "|" | each {|c| $c | str trim }
}

# Map a pipe-table alignment separator cell (:---, ---:, :---:) to an HTML
# align attribute. The sheet styles :is(th, td)[align] — the cmark-gfm shape.
# Left is the default text-align: start, so only center/right emit an attribute.
def align-attr [cell: string]: nothing -> string {
    let c = ($cell | str trim)
    if ($c | str starts-with ":") and ($c | str ends-with ":") {
        " align=\"center\""
    } else if ($c | str ends-with ":") {
        " align=\"right\""
    } else {
        ""
    }
}

# Coverage matrix (dracula-tufte v1.58.0, CONTRACT.md §2): a pipe table whose
# header opens with an empty corner cell and whose body is bare integer counts
# is a coverage grid: how much each row shares with each column. A zero is
# `td.none` holding a middot, never a blank cell, since a blank reads as missing
# data. The emitter never shades a cell by its count, because a shade reads as a
# score, and the values are never summed across a row.

def join-list-continuations [lines: list<string>]: nothing -> list<string> {
    mut out = []
    for l in $lines {
        let t = ($l | str trim)
        let is_marker = (($t | str starts-with "- ") or ($t =~ '^\d+\.\s+'))
        let is_block = (($t | str starts-with "→") or ($t | str starts-with "**Arm")
            or ($t | str starts-with "#") or ($t | str starts-with "|") or ($t | str starts-with ">"))
        if ($out | is-empty) or $is_marker or $is_block {
            $out = ($out | append $l)
        } else {
            let prev = ($out | last)
            $out = (($out | drop 1) | append $"($prev | str trim --right) ($t | str trim)")
        }
    }
    $out
}

# Inner HTML for one list item: plain text/inline transform, or GFM task list
# ("- [ ] / - [x]" → disabled checkbox; the sheet styles
# li:has(input[type="checkbox"]:first-child)).
def render-li-inner [txt: string, sources: list<any>, up_chain: string, src_dir: string, output_path: string]: nothing -> string {
    let tm = ($txt | parse --regex '^\[(?<m>[ xX])\]\s+(?<rest>.*)$')
    if ($tm | is-empty) {
        transform-inline $txt $sources $up_chain $src_dir $output_path
    } else {
        let r = ($tm | first)
        let checked = (if (($r.m | str lowercase) == "x") { " checked" } else { "" })
        let box = $"<input type=\"checkbox\"($checked) disabled/>"
        $"($box) (transform-inline $r.rest $sources $up_chain $src_dir $output_path)"
    }
}

const WYNTK_LABEL_PAT = '^<strong>(?<label>[^<]+?):</strong>\s*(?<rest>.*)$'
const WYNTK_TOKEN_PAT = '^(?<body>.*?)<strong>(?<tok>N/A|PASS|PARTIAL|FAILED|FAIL|CLEAN|CLEARS|CLEARED|APPLIED)\b(?<inline>[^<]*)</strong>(?<after>.*)$'
const WYNTK_TIER_PAT = '\(Tier\s+(?<tier>[0-9]+)(?<suffix>[^)]*)\)'

# Upcase a leading ASCII letter. A claim hoisted out of a colon reads "leaves
# to about 2 in …" in the source, which starts a sentence once it moves to its
# own line. An entity or tag opener is left alone.

def normalize-heading-levels [html: string]: nothing -> string {
    let parts = ($html | split row "<h")
    if ($parts | length) <= 1 { return $html }
    mut last = 1
    mut out = ($parts | get 0)
    for p in ($parts | skip 1) {
        let first = ($p | str substring 0..<1)
        if ($first =~ '^[1-6]$') {
            let clamped = ([($first | into int) ($last + 1)] | math min)
            $last = $clamped
            $out = ($out + "<h" + ($clamped | into string) + ($p | str substring 1..))
        } else {
            $out = ($out + "<h" + $p)
        }
    }
    $out
}

# The --timeline-date value a page-wide set of timeline metrics calls for:
# 0 when the page has ≤1 dl.timeline (no shared date track to pin), else
# ceil(widest_chars * 0.62) + 1, rounded up per the CONTRACT's no-backstop
# warning. Page-wide: all timelines on one page share one track width, so the
# widest label across every section sets the value.

def render-mermaid [lines: list<string>]: nothing -> string {
    let no_open = ($lines | skip 1)
    let inner = (if (($no_open | last | default "") | str starts-with "```") {
        $no_open | drop 1
    } else {
        $no_open
    } | str join "\n")
    $"      <pre class=\"mermaid\">(esc $inner)</pre>"
}

# Research-mode non-mermaid fence: strip the ```lang opener and the closing ```,
# emit the source inside a keyboard-reachable <pre> with a named region (WCAG
# 2.1.1) and the language class. The sheet styles pre/code; token coloring needs
# a highlighter the renderer does not ship — the sheet's hljs/pygments/prism
# rules (v1.20.0) stay ready for a source that carries the classes.
def render-code [lines: list<string>]: nothing -> string {
    let first = ($lines | first)
    let lang = ($first | str replace --regex '^```' '' | str trim)
    let inner = (if (($lines | last | default "") | str starts-with "```") {
        $lines | skip 1 | drop 1
    } else {
        $lines | skip 1
    } | str join "\n")
    let cls = (if ($lang =~ '^[A-Za-z0-9_+.#-]+$') { $" class=\"language-($lang)\"" } else { "" })
    $"      <pre tabindex=\"0\" role=\"region\" aria-label=\"Code block\" translate=\"no\"><code($cls) translate=\"no\">(esc $inner)</code></pre>"
}

# Research-mode blockquote. A GFM alert (> [!NOTE] etc., v1.20.0) emits the
# GitHub class pair the sheet styles (.markdown-alert + type hue on the title
# line); a plain quote emits a bare blockquote (the sheet's accent-bar register).
# A trailing "> — Author" attribution line stays inside the blockquote.
def render-quote [lines: list<string>, sources: list<any>, up_chain: string, src_dir: string, output_path: string]: nothing -> string {
    let first = (($lines | first) | str trim)
    let am = ($first | parse --regex '^> \[!(?<t>NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]$')
    let quoted = ($lines | each {|l| $l | str replace --regex '^>\s?' '' })
    if ($am | is-not-empty) {
        let t = (($am | first).t | str lowercase)
        let title = ($quoted | first | str trim)
        let body = ($quoted | skip 1 | str join " ")
        let body_p = (if ($body | str trim | is-empty) { "" } else {
            $"\n        <p>(transform-inline $body $sources $up_chain $src_dir $output_path)</p>"
        })
        $"      <blockquote class=\"markdown-alert markdown-alert-($t)\">\n        <p class=\"markdown-alert-title\">(smart-quotes (esc $title))</p>($body_p)\n      </blockquote>"
    } else {
        let blocks = (group-blocks $quoted)
        mut inner = []
        for b in $blocks {
            let f = (($b.lines | first) | str trim)
            if ($f | str starts-with "- ") {
                $inner = ($inner | append (render-ul $b.lines $sources $up_chain $src_dir $output_path))
            } else if ($f =~ '^\d+\.\s') {
                $inner = ($inner | append (render-ol $b.lines $sources $up_chain $src_dir $output_path))
            } else if ($f | str starts-with "```") {
                $inner = ($inner | append (render-code $b.lines))
            } else {
                let body_html = ($b.lines | str join ' ')
                $inner = ($inner | append $"        <p>(transform-inline $body_html $sources $up_chain $src_dir $output_path)</p>")
            }
        }
        let joined = ($inner | str join "\n")
        $"      <blockquote>\n($joined)\n      </blockquote>"
    }
}


# `sub_ids` carries this section's pre-deduped `### `+ heading ids, in document
# order, so a sub-heading gets a real anchor target (template v1.25.0).
# Is this whole line one markdown image? The block path needs the answer before
# inline rendering turns the line into an <img>.
def is-image-line [l: string]: nothing -> bool {
    ($l | str trim) =~ '^!\[[^\]]*\]\([^)\s]+(\s+"[^"]*")?\)$'
}

# An image block becomes a <figure> (CONTRACT.md §2 obligation 29,
# dracula-tufte v1.52.0). The lede's leading image takes the hero tile, every
# other image takes a plain <figure>. The alt text is the caption, so a figure
# never ships uncaptioned; the title falls back to the caption when the alt is
# empty. An image carrying both puts the title in a span.byline under the
# caption line, the second caption tier the sheet styles (dracula-tufte
# v1.49.0). Inert for an untitled image, which is every scroll outside a
# dossier. The image is the figure's first child, and a hero supplies the real
# alt the contract asks for.
def render-figure [line: string, hero: bool]: nothing -> string {
    let m = (($line | str trim | parse --regex '^!\[(?<alt>[^\]]*)\]\((?<url>[^)\s]+)(?:\s+"(?<title>[^"]*)")?\)$') | get 0? | default {alt: "", url: ""})
    let alt = (smart-quotes (esc ($m.alt | default "")))
    let title = ($m.title? | default "")
    let cap = (if $alt == "" { smart-quotes (esc $title) } else { $alt })
    let cls = (if $hero { " class=\"hero\"" } else { "" })
    let cred = (if ($title == "") or ($alt == "") {
        ""
    } else {
        "<span class=\"byline\">" + (smart-quotes (esc $title)) + "</span>"
    })
    let cap_html = (if $cap == "" { "" } else { "\n        <figcaption>" + $cap + $cred + "</figcaption>" })
    "      <figure" + $cls + ">\n        <img src=\"" + (attr-quote (esc (safe-url $m.url))) + "\" alt=\"\"/>" + $cap_html + "\n      </figure>"
}

# A dossier lede pairs its photo with the key-facts block: the block sits left
# and the portrait upper right, so the reader meets the name, the face, and the
# gist in one view. The photo may open the lede or follow the block; either way
# the block renders first in the DOM so the grid places it in column one. The
# layout CSS lives in the corpus override stylesheet. A dossier with no photo,
# or one whose photo is not an image line, falls through to the plain lede.

def render-lede-blocks [body: list<string>, sources: list<any>, up_chain: string, src_dir: string, output_path: string, caption: string]: nothing -> string {
    if ($body | is-empty) { return "" }
    if not (is-image-line ($body | first)) {
        return (render-blocks $body $sources $up_chain $src_dir $output_path $caption)
    }
    let rest = ($body | skip 1)
    let tail = (if ($rest | is-empty) { "" } else { render-blocks $rest $sources $up_chain $src_dir $output_path $caption })
    ([ (render-figure ($body | first) true) $tail ] | where {|x| $x != "" } | str join "\n\n")
}


def md-content-hash [md_content: string] {
    $md_content | lines | where { |l| not ($l | str trim | str starts-with "*Updated:") } | str join "\n" | hash sha256
}

# render-file — single-file markdown → HTML render. In-process, deterministic,
# writes to disk and `git add`s. Same exit semantics as before: returns the
# result record on success, prints JSON when --json, prints human-readable
# status otherwise. Used by both `main` (single-file path) and `regenerate-batch`
# (in-process loop replacing the prior `^nu` subprocess spawn).

def payload-path [asset: string]: nothing -> path {
    payload-asset $asset
}

def override-css []: nothing -> string {
    let css_path = ($SITE_ROOT | path expand | path join "site/site.css")
    if ($css_path | path exists) { open --raw $css_path | str trim --right } else { "" }
}

# The payload sheet ships its own <style> wrapper, so the override sheet must
# land before the final closing tag. Appending after it turns the CSS into
# visible body text.
def inline-style-payload [css: string = ""]: nothing -> string {
    if not ($css | is-empty) { return $css }
    let css_path = (payload-path "tufte-dracula.css")
    let base = (open --raw $css_path | str trim --right)
    let override = (override-css)
    if ($override | is-empty) { return $base }
    if not ($base | str contains "</style>") { return $"($base)\n($override)" }
    let parts = ($base | split row "</style>")
    let head = ($parts | take (($parts | length) - 1) | str join "</style>")
    $"($head)\n($override)\n  </style>"
}

# The Mermaid init/zoom <script> block (research/connections only). Sourced from
# the payload checkout/mermaid.js, the single source of truth for the script body and
# the mermaid@12.3.0 CDN pin (the html-template.md spec defers to it). str trim
# --right drops a trailing newline while preserving the 2-space leading indent, so
# the rendered output stays byte-equivalent to the prior inline literal. See the
# `inline-style` comment block above on why this is not cached.
def mermaid-script []: nothing -> string {
    open --raw (payload-path "mermaid.js") | str trim --right
}

# The highlight.js module block (dracula-tufte v1.55.0 payload). Sourced from
# the payload checkout/highlight.js, the single source of truth for the script body
# and the @highlightjs/cdn-assets@11.12.0 CDN pin. CONTRACT.md §1 inlines it only on a page
# that holds a <pre><code class="language-NAME">, which is the predicate `has_hljs` reads.
# The script also injects the copy button (v1.56.0) on every <pre> but pre.mermaid, so a
# code-bearing page gains both from one payload. A code block whose language is absent from
# highlight.js's common bundle (kusto, http, mermaid, nu, rego, cedar, dockerfile) is skipped
# by the script and renders plain, which is the contract's own fallback.
def hljs-script []: nothing -> string {
    open --raw (payload-path "highlight.js") | str trim --right
}

# The static <head>-opening boilerplate shared by every emitter: DOCTYPE, the
# <html lang> wrapper, the <head> tag, and the charset/viewport meta. Both the
# single-file render and the --index nav builder source this identical block, so it
# has one home. Dynamic <meta> (title, provenance, generated time) and the stylesheet
# stay per-emitter and are appended after this.
def html-boilerplate-head []: nothing -> string {
    [
        "<!DOCTYPE html>"
        "<html lang=\"en\">"
        "<head>"
        "  <meta charset=\"utf-8\"/>"
        "  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1, viewport-fit=cover\">"
        (season-snippet)
    ] | str join "\n"
}

# dracula-tufte CONTRACT.md §1 Seasonal Theme, copied verbatim from v1.75.0 and
# probed upstream by .github/season-probe.py. The sheet carries eleven seasonal
# palettes behind data-season and never sets that attribute, so the page opens
# the season itself from the reader's local calendar: Bois Jacques runs 29
# December through 13 January, Aurora 14 January through 28 February, St Patrick
# 1 to 17 March, Chartreuse 1 to 16 May, Independence Day 28 June to 4 July,
# Birthday 25 to 27 August, Oktoberfest 20 September to 5 October, Halloween 24
# to 31 October, Thanksgiving 1 November through the fourth Thursday, and
# Christmas from the fourth Friday of November through 28 December. Bois Jacques
# crosses the year boundary, so it takes two rows. The four Poland rows come
# first and override single days inside those ranges: 3 May, 15 August, 11
# November, and 6 December. nthWeekday resolves both Thursdays and Fridays in the
# visitor's own year, so the windows track the calendar. Rows are checked in
# order and the first match wins, which keeps the Poland days and Thanksgiving
# ahead of Christmas where the ranges overlap. The snippet must be classic and
# first: mermaid.js reads --mermaid-scheme once when its module evaluates, so a
# deferred or later script draws diagrams in the base palette on a seasonal page.
# Each season's dark and light blocks sit behind it, gated on prefers-contrast:
# no-preference and on screen media, so one snippet serves both schemes.
def season-snippet []: nothing -> string {
    [
        "  <script>"
        "    (function () {"
        "      var now = new Date(), year = now.getFullYear(), month = now.getMonth(), day = now.getDate(), r;"
        "      function nthWeekday(y, m, w, n) {"
        "        var d = new Date(y, m, 1);"
        "        return new Date(y, m, 1 + ((w - d.getDay() + 7) % 7) + (n - 1) * 7).getDate();"
        "      }"
        "      var ranges = ["
        "        [4, 3, 4, 3, 'poland'],"
        "        [7, 15, 7, 15, 'poland'],"
        "        [10, 11, 10, 11, 'poland'],"
        "        [11, 6, 11, 6, 'poland'],"
        "        [0, 1, 0, 13, 'bois-jacques'],"
        "        [0, 14, 1, 28, 'aurora'],"
        "        [2, 1, 2, 17, 'st-patrick'],"
        "        [4, 1, 4, 16, 'chartreuse'],"
        "        [5, 28, 6, 4, 'independence-day'],"
        "        [7, 25, 7, 27, 'birthday'],"
        "        [8, 20, 9, 5, 'oktoberfest'],"
        "        [9, 24, 9, 31, 'halloween'],"
        "        [10, 1, 10, nthWeekday(year, 10, 4, 4), 'thanksgiving'],"
        "        [10, nthWeekday(year, 10, 5, 4), 11, 28, 'christmas'],"
        "        [11, 29, 11, 31, 'bois-jacques'],"
        "      ];"
        "      for (var i = 0; i < ranges.length; i++) {"
        "        r = ranges[i];"
        "        if ((month > r[0] || (month === r[0] && day >= r[1])) && (month < r[2] || (month === r[2] && day <= r[3]))) {"
        "          document.documentElement.setAttribute('data-season', r[4]);"
        "          break;"
        "        }"
        "      }"
        "    })();"
        "  </script>"
    ] | str join "\n"
}

# The click-to-zoom overlay dialog. Emitted only where Mermaid runs (research/
# connections renders place it in <body> before <article>, gated on the page
# carrying a mermaid fence — a dialog with no script is dead markup); nav
# pages and weaves (source-only mermaid, no script) omit it.
# Kept as its own def so the literal has one home, but placement stays per-emitter.
def mermaid-overlay []: nothing -> string {
    "  <dialog class=\"mermaid-overlay\" id=\"mermaid-zoom\"></dialog>"
}


# ── Inline transform ─────────────────────────────────────────────────────────
# Escapes, shields code spans, resolves links, and applies emphasis. Citation
# numbering and sparklines were corpus-only and are not part of the site.
def transform-inline [text: string, sources: list<any>, up_chain: string, src_dir: string, output_path: string, expand: bool = true]: nothing -> string {
    if not (($text | str contains "*") or ($text | str contains "[") or ($text | str contains "`")) {
        return (smart-quotes (esc $text))
    }
    mut s = (inline-images (smart-quotes (esc $text)))
    let shield = (shield-code-spans $s)
    $s = $shield.text
    let link_matches = ($s | parse --regex '\[(?<text>[^\]]+)\]\((?<url>[^)]+)\)')
    for lm in ($link_matches | uniq) {
        let href = (attr-quote (safe-url (unshield-code-spans $lm.url $shield.map)))
        let full = ("[" + $lm.text + "](" + $lm.url + ")")
        let inner = ($lm.text
            | str replace --all --regex '\*\*\*([^*]+)\*\*\*' '<em>${1}</em>'
            | str replace --all --regex '\*\*([^*]+)\*\*' '<em>${1}</em>'
            | str replace --all --regex '\*([^*]+)\*' '<em>${1}</em>')
        $s = ($s | str replace --all $full $"<a href=\"($href)\">($inner)</a>")
    }
    $s = (unshield-code-spans $s $shield.map)
    apply-emphasis $s
}

# ── Table renderer ───────────────────────────────────────────────────────────
# Scope columns, honor alignment, and render every cell through the inline
# transform. Coverage matrices, heatmaps, meters, sparklines, and verdict chips
# were corpus-only shapes and are not part of the site.
def render-table [lines: list<string>, sources: list<any>, up_chain: string, src_dir: string, output_path: string, caption: string = "", section_id: string = ""]: nothing -> string {
    let header = ($lines | first)
    let body = ($lines | skip 2)
    let aligns = (if (($lines | get 1? | default "") | str contains "-") {
        split-cells ($lines | get 1) | each {|c| (align-attr $c) }
    } else { [] })
    let head_cells = (split-cells $header)
    let head_html = ($head_cells | enumerate | each {|e|
        let attr = (if ($e.index < ($aligns | length)) { $aligns | get $e.index } else { "" })
        $"<th scope=\"col\"($attr)>(transform-inline $e.item $sources $up_chain $src_dir $output_path)</th>"
    } | str join "")
    let rows = ($body | each {|row|
        let cells = (split-cells $row)
        let tds = ($cells | enumerate | each {|e|
            let attr = (if ($e.index < ($aligns | length)) { $aligns | get $e.index } else { "" })
            $"<td($attr)>(transform-inline $e.item $sources $up_chain $src_dir $output_path)</td>"
        } | str join "")
        $"          <tr>($tds)</tr>"
    } | str join "\n")
    let label_attr = (if (($caption | is-empty) and ($section_id | is-not-empty)) {
        $" aria-labelledby=\"($section_id)\""
    } else { "" })
    let cap = (if ($caption | is-empty) { [] } else { [$"        <caption>(smart-quotes (esc $caption))</caption>"] })
    ([$"      <table tabindex=\"0\"($label_attr)>"] | append $cap | append [
        "        <thead>"
        $"          <tr>($head_html)</tr>"
        "        </thead>"
        "        <tbody>"
        $rows
        "        </tbody>"
        "      </table>"
    ]) | str join "\n"
}

# ── Paragraph and list renderers ─────────────────────────────────────────────
def render-paragraph [para: string, use_nt: bool, sources: list<any>, up_chain: string, src_dir: string, output_path: string]: nothing -> string {
    $"      <p>(transform-inline $para $sources $up_chain $src_dir $output_path)</p>"
}

def render-ul [lines: list<string>, sources: list<any>, up_chain: string, src_dir: string, output_path: string, section_id: string = ""]: nothing -> string {
    let items = (join-list-continuations $lines)
    mut html = []
    mut children: list<string> = []
    for l in ($items | reverse) {
        let indented = ($l | str starts-with " ")
        let txt = ($l | str replace --regex '^\s*-\s+' '')
        let inner = (render-li-inner $txt $sources $up_chain $src_dir $output_path)
        if $indented {
            $children = ($children | append $inner)
        } else if ($children | is-empty) {
            $html = ([$"        <li>($inner)</li>"] | append $html)
        } else {
            let subs = ($children | reverse | each {|c| $"          <li>($c)</li>" } | str join "\n")
            $html = ([$"        <li>($inner)\n          <ul>\n($subs)\n          </ul>\n        </li>"] | append $html)
            $children = []
        }
    }
    let joined = ($html | str join "\n")
    $"      <ul>\n($joined)\n      </ul>"
}

def render-ol [lines: list<string>, sources: list<any>, up_chain: string, src_dir: string, output_path: string]: nothing -> string {
    let items = (join-list-continuations $lines)
    mut html = []
    mut children: list<string> = []
    for l in ($items | reverse) {
        if ($l | str starts-with " ") {
            let txt = ($l | str replace --regex '^\s*-\s+' '')
            $children = ($children | append (render-li-inner $txt $sources $up_chain $src_dir $output_path))
        } else {
            let txt = ($l | str replace --regex '^\d+\.\s+' '')
            let inner = (render-li-inner $txt $sources $up_chain $src_dir $output_path)
            if ($children | is-empty) {
                $html = ([$"        <li>($inner)</li>"] | append $html)
            } else {
                let subs = ($children | reverse | each {|c| $"          <li>($c)</li>" } | str join "\n")
                $html = ([$"        <li>($inner)\n          <ul>\n($subs)\n          </ul>\n        </li>"] | append $html)
                $children = []
            }
        }
    }
    let joined = ($html | str join "\n")
    $"      <ol>\n($joined)\n      </ol>"
}

# ── Block renderer ───────────────────────────────────────────────────────────
def render-blocks [body: list<string>, sources: list<any>, up_chain: string, src_dir: string, output_path: string, caption: string = "", sub_ids: list<string> = [], section_id: string = ""]: nothing -> string {
    let blocks = (group-blocks $body)
    mut out = []
    mut sub_i = 0
    for row in ($blocks | enumerate) {
        let b = $row.item
        let first = ($b.lines | first)
        if ($first | str starts-with "|") {
            $out = ($out | append (render-table $b.lines $sources $up_chain $src_dir $output_path "" $section_id))
        } else if ($first | str starts-with "```mermaid") {
            $out = ($out | append (render-mermaid $b.lines))
        } else if ($first | str starts-with "```") {
            $out = ($out | append (render-code $b.lines))
        } else if ($first | str starts-with ">") {
            $out = ($out | append (render-quote $b.lines $sources $up_chain $src_dir $output_path))
        } else if ($first | str starts-with "- ") {
            $out = ($out | append (render-ul $b.lines $sources $up_chain $src_dir $output_path $section_id))
        } else if ($first =~ '^\d+\.\s') {
            $out = ($out | append (render-ol $b.lines $sources $up_chain $src_dir $output_path))
        } else if (($first | str trim) in ["---", "***", "___"]) {
            $out = ($out | append "      <hr/>")
        } else if (($b.lines | length) == 1) and (is-image-line $first) {
            $out = ($out | append (render-figure $first false))
        } else if ($first =~ '^#{3,6} ') {
            let m = ($first | parse --regex '^(?<hashes>#{3,6}) (?<text>.*)$' | first)
            let level = ($m.hashes | str length)
            let heading = ($m.text | str trim)
            let sub_id = (if ($sub_i < ($sub_ids | length)) { $sub_ids | get $sub_i } else { slugify $heading })
            $sub_i = $sub_i + 1
            let hx = (inline-heading $heading)
            $out = ($out | append $"      <h($level) id=\"($sub_id)\">($hx)</h($level)>")
            if ($b.lines | length) > 1 {
                let rest = ($b.lines | skip 1 | str join " ")
                $out = ($out | append (render-paragraph $rest false $sources $up_chain $src_dir $output_path))
            }
        } else {
            let para = ($b.lines | str join " ")
            $out = ($out | append (render-paragraph $para false $sources $up_chain $src_dir $output_path))
        }
    }
    $out | str join "\n\n"
}

# ── Site chrome ──────────────────────────────────────────────────────────────
def site-page-rel [output_path: string]: nothing -> string {
    $output_path | str replace --regex '^site/out/' ''
}

def site-up [rel: string]: nothing -> string {
    let n = (($rel | split row "/" | length) - 1)
    if $n <= 0 { "" } else { (1..$n | each { "../" } | str join "") }
}

def site-nav-item [label: string, href: string, key: string, current: string, up: string]: nothing -> string {
    let is_current = ($current == $key) or (($key == "rules/index.html") and ($current | str starts-with "rules/"))
    let attr = (if $is_current { " aria-current=\"page\"" } else { "" })
    $"        <a href=\"($up)($href)\"($attr)>($label)</a>"
}

def site-nav [output_path: string]: nothing -> string {
    let rel = (site-page-rel $output_path)
    let up = (site-up $rel)
    let items = ([
        (site-nav-item "Home" "index.html" "index.html" $rel $up)
        (site-nav-item "Install" "install.html" "install.html" $rel $up)
        (site-nav-item "Rules" "rules/index.html" "rules/index.html" $rel $up)
        (site-nav-item "Code fixes" "fixers.html" "fixers.html" $rel $up)
        (site-nav-item "Configuration" "configuration.html" "configuration.html" $rel $up)
        (site-nav-item "Changelog" "changelog.html" "changelog.html" $rel $up)
    ] | str join "\n")
    $"  <header class=\"site-header\">\n    <nav aria-label=\"Site\">\n($items)\n    </nav>\n  </header>"
}

def site-footer [output_path: string]: nothing -> string {
    let rel = (site-page-rel $output_path)
    let up = (site-up $rel)
    let home = $"($up)index.html"
    $"  <footer>\n    <p><strong>E128.Analyzers</strong> <a href=\"($home)\">documentation</a> <a href=\"($NUGET_URL)\">NuGet</a> <a href=\"($REPO_URL)\">source</a> <a href=\"($REPO_URL)/blob/main/src/E128.Analyzers/LICENSE\">MIT license</a></p>\n  </footer>"
}

# ── Single-file render ───────────────────────────────────────────────────────
# Renders one site markdown file under site/content/ to site/out/. The output
# path mirrors the source name unless --html-path overrides it.
def render-file [md_path: string, --html-path: string = "", --dry-run (-n), --json (-j), --quiet (-q)] {
    let root = ($SITE_ROOT | path expand)
    let abs_md = ($root | path join $md_path)
    if not ($abs_md | path exists) {
        let msg = $"Source file not found: ($md_path)"
        if $json { print ({ status: "fail", reason: $msg } | to json --raw) } else { print $"ERROR: ($msg)" }
        exit 1
    }
    let output_path = if ($html_path | is-not-empty) {
        $html_path
    } else {
        ($md_path | str replace --regex '^site/content/' 'site/out/' | str replace --regex '\.md$' '.html')
    }
    let md_content = (open --raw $abs_md)
    let content_hash = (md-content-hash $md_content)
    let md_lines = ($md_content | lines)
    let title_line = ($md_lines | where { $in | str starts-with "# " } | first | default "Untitled")
    let raw_title = ($title_line | str replace "# " "")
    let now = (date now | date to-timezone UTC | format date "%Y-%m-%dT%H:%M:%SZ")

    mut sections = []
    mut cur_heading = ""
    mut cur_body = []
    mut lede = []
    for line in $md_lines {
        if ($line | str starts-with "## ") {
            if $cur_heading != "" {
                $sections = ($sections | append { heading: $cur_heading, body: $cur_body })
            }
            $cur_heading = ($line | str replace "## " "")
            $cur_body = []
        } else if $cur_heading != "" {
            $cur_body = ($cur_body | append $line)
        } else {
            $lede = ($lede | append $line)
        }
    }
    if $cur_heading != "" {
        $sections = ($sections | append { heading: $cur_heading, body: $cur_body })
    }

    let lede_body = ($lede | where {|l|
        let t = ($l | str trim)
        ($t != "") and (not ($t | str starts-with "# "))
    })
    let lede_raw = (render-lede-blocks $lede_body [] "" ($md_path | path dirname) $output_path $raw_title)
    let lede_html = $lede_raw

    let sec_slugs = (dedupe-slugs ($sections | each {|s| slugify ($s.heading | str trim) }))
    let sub_texts = ($sections | each {|s|
        $s.body | where {|l| $l =~ '^#{3,6} ' }
            | each {|l| (($l | str replace --regex '^#+\s*' "") | str trim) }
    } | flatten)
    let sub_slugs = (dedupe-slugs ($sub_texts | each {|t| slugify $t }) $sec_slugs)
    let sub_counts = ($sections | each {|s| ($s.body | where {|l| $l =~ '^#{3,6} ' } | length) })
    mut sub_off = 0
    mut sub_offsets = []
    for c in $sub_counts {
        $sub_offsets = ($sub_offsets | append $sub_off)
        $sub_off = $sub_off + $c
    }
    let sub_offsets_final = $sub_offsets

    let sections_html = ($sections | enumerate | each {|e|
        let sec = $e.item
        let sec_trim = ($sec.heading | str trim)
        let id = ($sec_slugs | get $e.index)
        let sub_ids = ($sub_slugs | skip ($sub_offsets_final | get $e.index) | take ($sub_counts | get $e.index))
        let inner = (render-blocks $sec.body [] "" ($md_path | path dirname) $output_path $sec_trim $sub_ids $id)
        let h2 = (inline-heading $sec_trim)
        $"    <section>\n      <h2 id=\"($id)\">($h2)(headerlink $id)</h2>\n($inner)\n    </section>"
    } | str join "\n\n")

    let toc_html = if (($sections | length) >= 3) and (($sections | length) <= 12) {
        render-toc $sections $sec_slugs
    } else {
        ""
    }
    let has_mermaid = ($sections_html | str contains 'class="mermaid"')
    let has_hljs = (($lede_html + $sections_html) | str contains '<code class="language-')

    let head = ([
        (html-boilerplate-head)
        $"  <title>(smart-quotes (esc $raw_title))</title>"
        $"  <meta name=\"source-md\" content=\"($md_path)\"/>"
        $"  <meta name=\"content-hash\" content=\"($content_hash)\"/>"
        $"  <meta name=\"template-version\" content=\"($TEMPLATE_VERSION)\"/>"
        $"  <meta name=\"generated\" content=\"($now)\"/>"
        (inline-style-payload "")
        (if $has_mermaid { (mermaid-script) } else { "" })
        (if $has_hljs { (hljs-script) } else { "" })
        "</head>"
    ] | where {|x| $x != "" } | str join "\n")

    let html = ([
        $head
        "<body>"
        (if $has_mermaid { (mermaid-overlay) } else { "" })
        "  <a class=\"skip-link\" href=\"#main-content\">Skip to content</a>"
        (site-nav $output_path)
        "  <main id=\"main-content\">"
        "    <article>"
        $"      <h1>(smart-quotes (esc $raw_title))</h1>"
        $lede_html
        $toc_html
        $sections_html
        "    </article>"
        "  </main>"
        (site-footer $output_path)
        "</body>"
        "</html>"
    ] | where {|x| $x != "" } | str join "\n")

    if $dry_run {
        if $json {
            print ({ status: "dry_run", md_path: $md_path, html_path: $output_path, title: $raw_title } | to json --raw)
        } else {
            print $"  dry   would render ($md_path) -> ($output_path)"
        }
        return
    }

    let abs_html = ($root | path join $output_path)
    mkdir ($abs_html | path dirname)
    (normalize-heading-levels $html) | save -f $abs_html

    if $json {
        print ({ status: "ok", md_path: $md_path, html_path: $output_path, title: $raw_title, sections: ($sections | length), generated: $now } | to json --raw)
    } else if not $quiet {
        print $"  rendered ($md_path) -> ($output_path)"
    }
}

def main [md_path?: string, --html-path: string = "", --dry-run (-n), --json (-j), --quiet (-q)] {
    if ($md_path | is-empty) {
        error make { msg: "usage: html-render.nu <markdown> [--html-path <path>] [--dry-run] [--json] [--quiet]" }
    }
    render-file $md_path --html-path=$html_path --dry-run=$dry_run --json=$json --quiet=$quiet
}
