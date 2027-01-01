#!/usr/bin/env nu
# render-test.nu: regression checks for attribute and URL escaping in html-render.nu.
#
# Renders a fixture page that carries hostile fence languages, link targets, and
# image sources, then asserts that no event handler attribute and no script URL
# reaches the HTML. A control page proves the same patterns stay silent on clean
# content. The renderer needs the dracula-tufte payload, so run it where the
# renderer finds one. See github-pages.md.
# Usage: nu scripts/site/render-test.nu

use site-config.nu [SITE_ROOT]

const WORK = ".opencode/tmp/render-test"
const EVENT_HANDLER = '(?i)<[a-z][^>]*\son[a-z]+\s*='
const SCRIPT_URL = '(?i)(href|src)="\s*(javascript|vbscript|data):'

# Blank every quoted attribute value, so only a real attribute name can match.
def has-event-handler [html: string]: nothing -> bool {
    ($html | str replace --all --regex '"[^"]*"' '""') =~ $EVENT_HANDLER
}

def render [name: string, lines: list<string>]: nothing -> string {
    let dir = ($SITE_ROOT | path join $WORK)
    mkdir $dir
    let md_rel = $"($WORK)/($name).md"
    $lines | str join "\n" | save -f ($SITE_ROOT | path join $md_rel)
    let result = (^$nu.current-exe ($SITE_ROOT | path join scripts site html-render.nu) $md_rel --html-path $"($WORK)/($name).html" --quiet | complete)
    if $result.exit_code != 0 {
        print --stderr $"render failed for ($name): ($result.stderr)"
        exit 1
    }
    open --raw ($SITE_ROOT | path join $"($WORK)/($name).html")
}

def main [] {
    let hostile = (render "hostile" [
        '# Fixture'
        ''
        '![lede](javascript:x)'
        ''
        '## Section'
        ''
        '```x" onmouseover="location=1'
        'code'
        '```'
        ''
        '[js](javascript:alert)'
        ''
        '[mixed case](JaVaScRiPt:alert)'
        ''
        "[tab](java\tscript:alert)"
        ''
        '[quote](x" onclick="location=1)'
        ''
        '![alt](x"onerror="location=1)'
        ''
        '![A onerror=location.hash=1//](foo[a](b))'
        ''
        '[span](http://x/`" onmouseover="location=1`)'
        ''
        '[emphasis](https://x/*y*z)'
    ])
    let clean = (render "clean" [
        '# Fixture'
        ''
        '## Section'
        ''
        '```csharp'
        'var x = 1;'
        '```'
        ''
        '[ok](https://example.com/a?b=1&c=2) and [rel](rules.html#e128001)'
    ])

    let checks = [
        { name: "hostile input cannot add an event handler attribute", pass: (not (has-event-handler $hostile)) }
        { name: "hostile input cannot run a script URL", pass: (not ($hostile =~ $SCRIPT_URL)) }
        { name: "a blocked target becomes a bare anchor", pass: ($hostile | str contains 'href="#"') }
        { name: "a blocked figure source becomes a bare anchor", pass: ($hostile | str contains 'src="#"') }
        { name: "emphasis marks in a target stay literal", pass: ($hostile | str contains 'href="https://x/&#42;y&#42;z"') }
        { name: "control page has no event handler attribute", pass: (not (has-event-handler $clean)) }
        { name: "control fence keeps its language class", pass: ($clean | str contains 'class="language-csharp"') }
        { name: "control https link keeps its target", pass: ($clean | str contains 'href="https://example.com/a?b=1&amp;c=2"') }
        { name: "control relative link keeps its target", pass: ($clean | str contains 'href="rules.html#e128001"') }
    ]

    for c in $checks {
        let label = if $c.pass { "pass" } else { "FAIL" }
        print $"($label)  ($c.name)"
    }
    rm -rf ($SITE_ROOT | path join $WORK)
    if ($checks | any {|c| not $c.pass }) {
        exit 1
    }
}
