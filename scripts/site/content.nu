#!/usr/bin/env nu
# content.nu: build the site markdown from repository sources.
#
# Sources are the package README, the two AnalyzerReleases files, and the
# project version. The generated markdown lives under site/content/ and is not
# committed. Links between site pages are output-relative (.html), so the
# renderer leaves them untouched.

use site-config.nu [SITE_ROOT REPO_URL NUGET_URL]

const CATEGORIES = [
    { name: "Design", slug: "design", blurb: "API shape, sealed types, and dependency injection." }
    { name: "Reliability", slug: "reliability", blurb: "Async, cancellation, disposal, and process lifetime." }
    { name: "Performance", slug: "performance", blurb: "Allocations, enumeration, and hot-path work." }
    { name: "Security", slug: "security", blurb: "Cryptography, regex safety, and untrusted input." }
    { name: "Style", slug: "style", blurb: "Small consistency rules and pragma hygiene." }
    { name: "Testing", slug: "testing", blurb: "Test shape, fixtures, and assertion quality." }
    { name: "Maintainability", slug: "maintainability", blurb: "Switch coverage, reflection, and conditional sprawl." }
    { name: "Unsafe", slug: "unsafe", blurb: "Pointer, reinterpret, and blittability rules." }
]

# Build a markdown link without interpolation. Nushell consumes the parentheses
# in an interpolated string, so `[$x]($href)` loses its markup.
def md-link [text: string, href: string]: nothing -> string {
    "[" + $text + "](" + $href + ")"
}

def slugify [text: string]: nothing -> string {
    $text
    | str lowercase
    | str replace -a -r '[^\w\s-]' ''
    | str replace -a ' ' '-'
}

# The README writes prose in markdown with HTML entities. The renderer escapes
# every `&`, so an entity would display literally. Decode the named entities the
# sources use; every output path escapes the resulting characters again.
def decode-entities [lines: list<string>]: nothing -> list<string> {
    $lines | each {|l|
        $l
        | str replace --all "&mdash;" "—"
        | str replace --all "&ndash;" "–"
        | str replace --all "&ge;" "≥"
        | str replace --all "&le;" "≤"
        | str replace --all "&gt;" ">"
        | str replace --all "&lt;" "<"
        | str replace --all "&amp;" "&"
        | str replace --all "&middot;" "·"
        | str replace --all "&hellip;" "…"
    }
}

def readme-lines []: nothing -> list<string> {
    decode-entities (open --raw ($SITE_ROOT | path join "src/E128.Analyzers/README.md") | lines)
}

def index-of [lines: list<string>, text: string]: nothing -> int {
    let hits = ($lines | enumerate | where {|e| $e.item == $text } | get index)
    if ($hits | is-empty) { -1 } else { $hits | first }
}

def get-version []: nothing -> string {
    let csproj = (open --raw ($SITE_ROOT | path join "src/E128.Analyzers/E128.Analyzers.csproj"))
    $csproj | parse --regex '<Version>(?<v>[^<]+)</Version>' | get v | first | str trim
}

def parse-rules [lines: list<string>]: nothing -> list<record> {
    let start = (index-of $lines "## Rules")
    let end = (index-of $lines "## What each rule catches")
    let block = ($lines | skip ($start + 1) | take ($end - $start - 1))
    mut category = ""
    mut rows = []
    for l in $block {
        if ($l | str starts-with "### ") {
            $category = ($l | str replace "### " "")
        } else if ($l | str starts-with "| E128") {
            let cells = ($l | str trim | str trim --char "|" | split row "|" | each {|c| $c | str trim })
            if ($cells | length) >= 3 {
                let id = ($cells | get 0)
                let title = ($cells | get 1)
                let fix = ($cells | get 2)
                let heading = $"($id): ($title)"
                $rows = ($rows | append {
                    id: $id
                    title: $title
                    fix: $fix
                    category: $category
                    heading: $heading
                    anchor: (slugify $heading)
                })
            }
        }
    }
    $rows
}

def parse-rule-sections [lines: list<string>]: nothing -> list<record> {
    let start = (index-of $lines "## What each rule catches")
    let block = ($lines | skip ($start + 1))
    mut current = { id: "", title: "", body: [] }
    mut out = []
    mut in_global = false
    for l in $block {
        if ($l | str starts-with "### E128") {
            if $current.id != "" { $out = ($out | append $current) }
            let h = ($l | str replace "### " "")
            let id = ($h | parse --regex '^(?<id>E128\d+)' | get id | first)
            let title = ($h | str replace --regex '^E128\d+(?: and E128\d+)?\s*(?:—|&mdash;|:)\s*' '')
            $current = { id: $id, title: $title, body: [] }
            $in_global = false
        } else if ($l | str starts-with "## ") {
            $in_global = true
        } else if (not $in_global) and ($current.id != "") {
            $current = { id: $current.id, title: $current.title, body: ($current.body | append $l) }
        }
    }
    if $current.id != "" { $out = ($out | append $current) }
    $out
}

def section-lines [lines: list<string>, start_heading: string, end_heading: string]: nothing -> list<string> {
    let start = (index-of $lines $start_heading)
    let end = (index-of $lines $end_heading)
    if $start < 0 { return [] }
    if $end < 0 { return ($lines | skip ($start + 1)) }
    $lines | skip ($start + 1) | take ($end - $start - 1)
}

def write-page [rel: string, text: string] {
    let path = ($SITE_ROOT | path join "site/content" | path join $rel)
    mkdir ($path | path dirname)
    $text | save -f $path
    print $"  page   site/content/($rel)"
}

def trim-blank-edges [lines: list<string>]: nothing -> list<string> {
    let from = ($lines | enumerate | where {|e| ($e.item | str trim) != "" } | get index? | first)
    if $from == null { return [] }
    let rev = ($lines | reverse | enumerate | where {|e| ($e.item | str trim) != "" } | get index | first)
    $lines | skip $from | take (($lines | length) - $from - $rev)
}

# The release files hold GFM pipe tables without a leading or trailing pipe.
# The renderer recognizes only the pipe-delimited form, so wrap each table row.
def normalize-pipe-tables [lines: list<string>]: nothing -> list<string> {
    mut out = []
    mut in_table = false
    for e in ($lines | enumerate) {
        let l = $e.item
        let t = ($l | str trim)
        let next = (if ($e.index + 1) < ($lines | length) { $lines | get ($e.index + 1) } else { "" } | str trim)
        let next_is_sep = (($next | str contains "-") and ($next | str replace --all --regex '[|:-]' '' | str trim | is-empty))
        if ($t | is-empty) {
            $in_table = false
            $out = ($out | append $l)
        } else if ((not $in_table) and ($l | str contains "|") and $next_is_sep) {
            $in_table = true
            $out = ($out | append ("| " + $t + " |"))
        } else if ($in_table and ($l | str contains "|")) {
            $out = ($out | append ("| " + $t + " |"))
        } else {
            $in_table = false
            $out = ($out | append $l)
        }
    }
    $out
}

def release-records [path: string]: nothing -> list<record> {
    let lines = (normalize-pipe-tables (decode-entities (open --raw $path | lines)))
    mut current = { version: "", body: [] }
    mut out = []
    for l in $lines {
        if ($l | str starts-with "## Release ") {
            if $current.version != "" { $out = ($out | append $current) }
            $current = { version: ($l | str replace "## Release " ""), body: [] }
        } else if ($current.version != "") {
            $current = { version: $current.version, body: ($current.body | append $l) }
        }
    }
    if $current.version != "" { $out = ($out | append $current) }
    $out
}

def category-page [slug: string, name: string, blurb: string, rows: list<record>, sections: list<record>]: nothing -> string {
    let table = ([
        "| Rule | Title | Code fix |"
        "| --- | --- | --- |"
        ($rows | each {|r|
            let href = "#" + $r.anchor
            let cell = (md-link $r.id $href)
            $"| ($cell) | ($r.title) | ($r.fix) |"
        })
    ] | flatten | str join "\n")
    let details = ($rows | each {|r|
        let sec = ($sections | where {|s| $s.id == $r.id } | get 0?)
        let body = if ($sec | is-empty) { [] } else { $sec.body }
        (["" $"### ($r.id): ($r.detail_title)" ""] ++ $body)
    } | flatten)
    (([
        $"# ($name) rules"
        ""
        $blurb
        ""
        "## Rules"
        ""
        $table
        ""
        "## Rule details"
    ] | append $details) | str join "\n")
}

def main [] {
    let lines = (readme-lines)
    let sections = (parse-rule-sections $lines)
    let rules = (parse-rules $lines | each {|r|
        let sec = ($sections | where {|s| $s.id == $r.id } | get 0?)
        let detail_title = if ($sec | is-empty) { $r.title } else { $sec.title }
        ({
            id: $r.id
            title: $r.title
            fix: $r.fix
            category: $r.category
            detail_title: $detail_title
            anchor: (slugify ($r.id + ": " + $detail_title))
        })
    })
    let version = (get-version)
    let total = ($rules | length)
    let fixable = ($rules | where {|r| $r.fix == "Yes" } | length)

    let category_rows = ($CATEGORIES | each {|c|
        let members = ($rules | where {|r| $r.category == $c.name })
        ({
            name: $c.name
            slug: $c.slug
            blurb: $c.blurb
            count: ($members | length)
            fixes: ($members | where {|r| $r.fix == "Yes" } | length)
        })
    })

    let at_a_glance = ([
        "| Category | Rules | Code fixes |"
        "| --- | --- | --- |"
        ($category_rows | each {|c|
            let href = "rules/" + $c.slug + ".html"
            let cell = (md-link $c.name $href)
            $"| ($cell) | ($c.count) | ($c.fixes) |"
        })
    ] | flatten | str join "\n")

    write-page "index.md" (([
        "# E128.Analyzers"
        ""
        $"Roslyn analyzers and code fixes that enforce opinionated .NET conventions at compile time. Version ($version) ships ($total) rules, and ($fixable) of them carry a code fix."
        ""
        "## Install"
        ""
        '```xml'
        $"<PackageReference Include=\"E128.Analyzers\" Version=\"($version)\" PrivateAssets=\"all\" />"
        '```'
        ""
        "The package targets the Roslyn band the host SDK provides. See [Install](install.html) for the supported hosts and the transitive pinning guidance."
        ""
        "## Rules at a glance"
        ""
        $at_a_glance
        ""
        "## Start here"
        ""
        "- [Install the package](install.html), including the supported Roslyn bands."
        "- [Browse the rule catalog](rules/index.html), grouped by category."
        "- [Find a code fix](fixers.html) for the rule that flags your code."
        "- [Tune severity](configuration.html) in your own configuration file."
        "- [Read the changelog](changelog.html) for every release."
        ""
        "## Links"
        ""
        ("- " + (md-link "E128.Analyzers on NuGet" $NUGET_URL))
        ("- " + (md-link "Source repository" $REPO_URL))
        ("- " + (md-link "MIT license" ($REPO_URL + "/blob/main/src/E128.Analyzers/LICENSE")))
    ]) | str join "\n")

    let install_body = (section-lines $lines "## Installation" "## Transitive Pinning Guidance")
    let pinning_body = (section-lines $lines "## Transitive Pinning Guidance" "## Rule Retirement")
    let requirements_body = (section-lines $lines "## Requirements" "## License")
    write-page "install.md" (([
        "# Install"
        ""
        $"E128.Analyzers ($version) is a development-only NuGet package. Add it to the project that needs the rules and keep it out of the published dependency graph."
        ""
        "## Installation"
    ] | append $install_body | append [
        ""
        "## Transitive Pinning Guidance"
    ] | append $pinning_body | append [
        ""
        "## Requirements"
    ] | append $requirements_body) | str join "\n")

    let catalog = ([
        "| Category | Rules | Code fixes |"
        "| --- | --- | --- |"
        ($category_rows | each {|c|
            let href = $c.slug + ".html"
            let cell = (md-link $c.name $href)
            $"| ($cell) | ($c.count) | ($c.fixes) |"
        })
    ] | flatten | str join "\n")
    write-page "rules/index.md" (([
        "# Rule catalog"
        ""
        $"The package ships ($total) rules across ($category_rows | length) categories. Each category page lists its rules, then the detection shape and code fix for each rule."
        ""
        "## Rules by category"
        ""
        $catalog
    ]) | str join "\n")

    for c in $CATEGORIES {
        let members = ($rules | where {|r| $r.category == $c.name })
        write-page ("rules/" + $c.slug + ".md") (category-page $c.slug $c.name $c.blurb $members $sections)
    }

    let fix_rows = ($rules | where {|r| $r.fix == "Yes" } | each {|r|
        let cat = ($CATEGORIES | where {|c| $c.name == $r.category } | get 0?)
        let href = "rules/" + $cat.slug + ".html#" + $r.anchor
        let cell = (md-link $r.id $href)
        $"| ($r.category) | ($cell) | ($r.title) |"
    })
    write-page "fixers.md" (([
        "# Code fixes"
        ""
        $"($fixable) of the ($total) rules carry a code fix. Run the fix from the IDE light bulb, or from the command line with `dotnet format analyzers`."
        ""
        "## Rules with a code fix"
        ""
        "| Category | Rule | Title |"
        "| --- | --- | --- |"
    ] | append $fix_rows) | str join "\n")

    write-page "configuration.md" (([
        "# Configuration"
        ""
        "E128.Analyzers reads the standard Roslyn configuration surfaces. Set severity per rule, per category, or project-wide. Set the two analyzer options in the same file."
        ""
        "## Severity"
        ""
        "A rule-specific key wins over a category key, which wins over the blanket key."
        ""
        '```ini'
        "# Promote one rule to an error"
        "dotnet_diagnostic.E128008.severity = error"
        ""
        "# Disable one rule"
        "dotnet_diagnostic.E128005.severity = none"
        ""
        "# Set every rule in one category"
        "dotnet_analyzer_diagnostic.category-E128-Security.severity = error"
        '```'
        ""
        "Each E128 rule declares a category named `E128-<Area>`. The areas are Design, Maintainability, Performance, Reliability, Security, Style, Testing, and Unsafe. A bulk key reaches only a rule that is enabled by default."
        ""
        "## Analyzer options"
        ""
        '```ini'
        "# E128062: the minimum reference-assembly band the test suite must use"
        "e128_minimum_framework_version = 100"
        ""
        "# E128103: service types whose Add* registration lives in another assembly"
        "e128_registered_services = ITerminal, IPreferenceStore"
        '```'
        ""
        "Place these keys in `.globalconfig` at the repository root, or in an `.editorconfig` section for a narrower path. `e128_minimum_framework_version` is path-scoped, so a test directory can override the project value."
        ""
        "## MSBuild properties"
        ""
        "An MSBuild property reaches an analyzer only after the build opts it in with a `CompilerVisibleProperty` item. The key then carries a `build_property.` prefix. This package reads no MSBuild property today. Use the `.globalconfig` keys above."
        ""
        "## Exemptions"
        ""
        "Use a severity entry for a false positive. The package ships no diagnostic suppressor, because a suppressor cannot silence a rule whose default severity is Error."
    ]) | str join "\n")

    let shipped = (release-records ($SITE_ROOT | path join "src/E128.Analyzers/AnalyzerReleases.Shipped.md"))
    let unshipped = (release-records ($SITE_ROOT | path join "src/E128.Analyzers/AnalyzerReleases.Unshipped.md"))
    let retirement = (trim-blank-edges (section-lines $lines "## Rule Retirement" "## Rules"))
    mut release_blocks = []
    let pending_body = (if ($unshipped | is-empty) { [] } else { (trim-blank-edges ($unshipped | get 0 | get body)) })
    $release_blocks = ($release_blocks | append (["## Unreleased" ""] ++ (if ($pending_body | is-empty) { ["No unreleased changes."] } else { $pending_body })))
    for r in $shipped {
        let body = (trim-blank-edges $r.body)
        $release_blocks = ($release_blocks | append ([""] ++ [$"## ($r.version)" ""] ++ (if ($body | is-empty) { ["No rule changes."] } else { $body })))
    }
    write-page "changelog.md" (([
        "# Changelog"
        ""
        $"Every published release of E128.Analyzers. The current package version is ($version)."
        ""
        "## Rule retirement"
    ] | append $retirement | append [""] | append $release_blocks) | str join "\n")

    print $"content: ($total) rules, ($fixable) code fixes, ($category_rows | length) categories"
}
