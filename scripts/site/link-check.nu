#!/usr/bin/env nu
# link-check.nu: verify every internal href and anchor in site/out.
#
# A rule table links to a per-rule anchor. A mismatch between the table title
# and the detail heading produces a dead anchor, so the build gate checks both
# the file target and the fragment.

use site-config.nu [SITE_ROOT OUT_DIR]

def main [--json (-j)] {
    let root = ($SITE_ROOT | path expand | path join $OUT_DIR)
    let pages = (glob ($root | path join "**/*.html") | sort)
    mut problems = []
    for page in $pages {
        let rel = ($page | path relative-to $root)
        let html = (open --raw $page)
        let hrefs = ($html | parse --regex 'href="(?<u>[^"]+)"' | get u | uniq)
        for h in $hrefs {
            if ($h =~ '^(https?:|mailto:|tel:|javascript:)') { continue }
            let parts = ($h | split row "#")
            let target = ($parts | first)
            let anchor = ($parts | skip 1 | str join "#")
            let resolved = (if ($target | is-empty) { $page } else {
                ($page | path dirname | path join $target | path expand)
            })
            if not ($resolved | path exists) {
                $problems = ($problems | append { file: $rel, href: $h, kind: "missing_target" })
                continue
            }
            if ($anchor | is-not-empty) {
                let target_html = (open --raw $resolved)
                if not ($target_html | str contains $"id=\"($anchor)\"") {
                    $problems = ($problems | append { file: $rel, href: $h, kind: "missing_anchor" })
                }
            }
        }
    }
    let status = (if ($problems | is-empty) { "ok" } else { "fail" })
    if $json {
        print ({ status: $status, pages: ($pages | length), problems: $problems } | to json)
    } else if $status == "fail" {
        print $"link-check: ($problems | length) broken link\(s\)"
        for p in ($problems | first 40) {
            print $"  ✗ ($p.file) -> ($p.href) \(($p.kind)\)"
        }
    } else {
        print $"link-check: ok ($pages | length) pages"
    }
    if $status == "fail" { exit 1 }
}
