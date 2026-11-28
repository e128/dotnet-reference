#!/usr/bin/env nu
# build.nu: regenerate site content and render every page.
#
# The dracula-tufte payload is read from DRACULA_TUFTE_ROOT when set, otherwise
# from the sibling checkout. CI clones the pinned tag into .site-deps/.

use site-config.nu [SITE_ROOT CONTENT_DIR OUT_DIR payload-root]

def fail [message: string] {
    print --stderr $"site build: ($message)"
    exit 1
}

def main [--dry-run (-n), --json (-j)] {
    let root = ($SITE_ROOT | path expand)
    let payload = (payload-root)
    for asset in ["tufte-dracula.css" "mermaid.js" "highlight.js"] {
        let p = ($payload | path join $asset)
        if not ($p | path exists) {
            fail $"missing payload ($p). Set DRACULA_TUFTE_ROOT or check out the sibling repository."
        }
    }

    let content_dir = ($root | path join $CONTENT_DIR)
    let out_dir = ($root | path join $OUT_DIR)

    if $dry_run {
        let would = if ($content_dir | path exists) { (glob ($content_dir | path join "**/*.md") | length) } else { 0 }
        if $json {
            print ({ status: "dry-run", payload: $payload, pages: $would, out: $out_dir } | to json --raw)
        } else {
            print $"site build: dry run"
            print $"  payload: ($payload)"
            print $"  pages:   ($would) markdown source files"
            print $"  output:  ($out_dir)"
        }
        return
    }

    rm -rf $content_dir $out_dir
    mkdir $content_dir $out_dir

    let content = (^nu ($root | path join "scripts/site/content.nu") | complete)
    if $content.exit_code != 0 {
        fail $"content generation failed\n($content.stderr)"
    }
    if not $json { print $content.stdout }

    let pages = (glob ($content_dir | path join "**/*.md") | sort)
    if ($pages | is-empty) { fail "content generation produced no pages" }

    for page in $pages {
        let rel_md = ($page | path relative-to $root)
        let rel_html = ($rel_md | str replace --regex '^site/content/' 'site/out/' | str replace --regex '\.md$' '.html')
        let render = (^nu ($root | path join "scripts/site/html-render.nu") $rel_md --html-path $rel_html --quiet | complete)
        if $render.exit_code != 0 {
            fail $"render failed for ($rel_md)\n($render.stderr)"
        }
        if not $json { print $"  render ($rel_html)" }
    }

    ("" | save -f ($out_dir | path join ".nojekyll"))

    if $json {
        print ({ status: "ok", payload: $payload, pages: ($pages | length), out: $out_dir } | to json --raw)
    } else {
        print $"site: rendered ($pages | length) pages to ($OUT_DIR)"
    }
}
