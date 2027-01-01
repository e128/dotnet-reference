#!/usr/bin/env nu
# payload-check.nu — enforce the HTML payload contract for the site.
#
# Asserts that the only reader of the dracula-tufte payload (tufte-dracula.css,
# mermaid.js, filter.js, highlight.js) is scripts/site/html-render.nu, reached
# through the payload-asset helper in site-config.nu. Flags any other read of
# those four files, and any hand-rolled <style>...</style> block (with CSS
# property keywords inside), under scripts/ or .opencode/skills/.
#
# Exit 1 on violation, 0 on clean. --json for structured output.

const ROOT = path self | path dirname

# Files allowed to reference the dracula-tufte payload (through the
# DRACULA_TUFTE_ROOT environment variable or a literal path to
# tufte-dracula.css, mermaid.js, filter.js, highlight.js) or to contain a
# literal <style> block. Add a path here only when a legitimate new writer
# needs to name these files.
const ALLOWED_READERS = [
    "scripts/site/html-render.nu"
    "scripts/site/site-config.nu"
    "scripts/site/payload-check.nu"
    "scripts/site/build.nu"
]

# Translate an absolute filesystem path to a repo-relative path (one or two
# leading components), e.g. /…/scripts/html-render.nu → scripts/html-render.nu.
# The repo root is one level above the scripts/ directory.
def read-rel [path: string]: nothing -> string {
    let full = ($path | path expand)
    let repo = ($ROOT | path expand | path dirname | path dirname)
    if ($full | str starts-with $repo) {
        $full | path relative-to $repo
    } else { $full }
}

# Find all script and skill files in scope. .opencode/skills/ and scripts/ are
# the only places that could be writing lode-html/ (the only dracula-tufte reads
# the contract is meant to lock down live there).
def collect-files []: nothing -> list<string> {
    # ROOT is the scripts/ directory; collect every .nu under it.
    let scripts = (glob ($ROOT | path expand | path join "**" | path join "*.nu")
        | each { |f| (read-rel $f) })
    let skills_dir = ($ROOT | path expand | path join ".." | path join ".opencode" | path join "skills")
    let skills = (if ($skills_dir | path exists) {
        glob ($skills_dir | path join "**" | path join "SKILL.md")
            | each { |f| (read-rel $f) }
    } else { [] })
    $scripts | append $skills
}

# Detect a hand-rolled <style>...</style> block in code (comments already
# stripped by the caller). A hand-rolled block has the <style> open-tag and
# the </style> close-tag on separate lines with at least one CSS property
# keyword (color/font/background/margin/padding/display/border) between them.
# The renderer emits the wrapper tags as separate string literals and reads the
# actual content from $DRACULA_TUFTE_ROOT/tufte-dracula.css, so its code never
# has CSS property keywords between the tags.
def has-handrolled-style [code: string]: nothing -> bool {
    let lines = ($code | lines)
    mut open_idx = -1
    mut prop_idx = -1
    mut close_idx = -1
    for li in ($lines | enumerate) {
        let l = $li.item
        if ($l | str contains "<style>") { $open_idx = $li.index }
        if ($l =~ "(color|font|background|margin|padding|display|border):") and $prop_idx == -1 and $open_idx != -1 {
            $prop_idx = $li.index
        }
        if ($l | str contains "</style>") and $close_idx == -1 and $prop_idx != -1 {
            $close_idx = $li.index
        }
    }
    ($open_idx != -1) and ($prop_idx != -1) and ($close_idx != -1) and ($open_idx < $prop_idx) and ($prop_idx < $close_idx)
}

# True if the file path is one of the allowed readers.
def is-allowed [rel: string]: nothing -> bool {
    $ALLOWED_READERS | any { |a| $rel == $a }
}

def main [
    --json              # Emit structured JSON output
] {
    let files = (collect-files)
    let repo = ($ROOT | path expand | path dirname | path dirname)
    let violations = ($files | each {|f|
        let abs = ($repo | path join $f)
        if not ($abs | path exists) { return [] }
        let content = (open --raw $abs)
        let allowed = (is-allowed $f)
        let rel = $f
        mut found = []

        # Read violations: any reference to the payload outside the allowlist.
        # The payload root is the DRACULA_TUFTE_ROOT constant now, so a script
        # reaches the files through that token or a literal dracula-tufte/<asset>
        # path. The renderer never reads filter.js, but a hand-copied <script>
        # would escape the <style>-block detector below, so the scan names it.
        if not $allowed {
            if ($content | str contains "DRACULA_TUFTE_ROOT") {
                $found = ($found | append {
                    file: $rel
                    kind: "unauthorized_read"
                    detail: "references DRACULA_TUFTE_ROOT outside the allowlist"
                })
            }
            for asset in ["tufte-dracula.css" "mermaid.js" "filter.js" "highlight.js"] {
                let pattern = $"dracula-tufte/($asset)"
                if ($content | str contains $pattern) {
                    $found = ($found | append {
                        file: $rel
                        kind: "unauthorized_read"
                        detail: $"references ($pattern) outside the allowlist"
                    })
                }
            }
        }

        # Inline-style violations: a hand-rolled <style>...</style> block in
        # code (comments stripped). A legit writer inlines via inline-style,
        # which reads from the dracula-tufte checkout at render time. The renderer
        # emits just the wrapper tags as separate string literals, and the content
        # comes from tufte-dracula.css. The detector requires CSS property keywords
        # between the tags, so self-mentions of "<style>" in the checker's
        # own error messages and the renderer's tag literals pass through.
        let code_lines = ($content | lines | where { |l| not ($l | str trim | str starts-with "#") })
        let code = ($code_lines | str join "\n")
        if (has-handrolled-style $code) {
            $found = ($found | append {
                file: $rel
                kind: "inlined_style"
                detail: "contains a hand-rolled <style>...</style> block — must read tufte-dracula.css at render time"
            })
        }
        $found
    } | flatten)

    let status = (if ($violations | is-empty) { "ok" } else { "fail" })

    if $json {
        print ({
            status: $status
            allowed_readers: $ALLOWED_READERS
            scanned: ($files | length)
            violations: $violations
        } | to json)
    } else if $status == "fail" {
        let n = ($violations | length)
        print $"payload-check: ($n) violation\(s\)"
        for v in $violations {
            print $"  ✗ ($v.file) — ($v.kind): ($v.detail)"
        }
    } else {
        let n = ($files | length)
        let readers = ($ALLOWED_READERS | str join ", ")
        print $"payload-check: ok \(($n) files scanned; allowed readers: ($readers)\)"
    }

    if $status == "fail" { exit 1 }
}
