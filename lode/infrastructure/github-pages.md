# GitHub Pages

*Updated: 2026-12-02T12:52:52Z*

The repository publishes consumer documentation for E128.Analyzers at
`https://e128.github.io/dotnet-reference/`. The site covers install, the rule
catalog, code fixes, configuration, and the changelog. It is generated. It is
not a second hand-written guide.

## Sources of Truth

- `src/E128.Analyzers/README.md` holds the rule table and the per-rule sections.
- `src/E128.Analyzers/AnalyzerReleases.Shipped.md` holds the shipped releases.
- `src/E128.Analyzers/AnalyzerReleases.Unshipped.md` holds pending changes.
- `src/E128.Analyzers/E128.Analyzers.csproj` holds the version on every page.

The build splits the README at its category headings. It does not keep a second
rule list. A rule edit updates the site on the next build.

```mermaid
flowchart LR
  readme["Analyzer README"] --> content["site/content/ markdown"]
  releases["AnalyzerReleases files"] --> content
  csproj["csproj Version"] --> content
  content --> render["html-render.nu"]
  payload["dracula-tufte payload"] --> render
  css["site/site.css"] --> render
  render --> out["site/out/ HTML"]
  out --> pages["GitHub Pages"]
```

## Layout

| Path | Role |
| --- | --- |
| `scripts/site/content.nu` | Splits the README and the release files into markdown pages |
| `scripts/site/html-render.nu` | Renders one markdown page to HTML |
| `scripts/site/site-config.nu` | Holds paths, the payload pin, and the template version |
| `scripts/site/build.nu` | Runs content generation, then renders every page |
| `scripts/site/markup-check.nu` | Audits the HTML against the dracula-tufte contract |
| `scripts/site/payload-check.nu` | Keeps the renderer the only payload reader |
| `scripts/site/link-check.nu` | Verifies every internal page link and anchor |
| `scripts/site/render-test.nu` | Renders hostile fixtures and asserts no injected attribute or script URL |
| `scripts/site.sh` | Bash entry point for a build and a check |
| `site/site.css` | Site chrome inserted into the payload style block: header rule, skip link, code guard, reading measure |
| `.github/workflows/pages.yml` | Builds, checks, uploads, and deploys the site |

`html-render.nu` is a pruned copy of the corpus renderer. It keeps the markdown
features the analyzer README uses. It drops the corpus-only emitters: timelines,
dossiers, connection maps, weaves, scorecards, sparks, and the navigation index.
The corpus repository owns the original. A future refresh is a manual port.

## Commands

```bash
scripts/site.sh build
scripts/site.sh check
scripts/site.sh build --dry-run
```

The renderer reads the payload from the sibling checkout by default. Set
`DRACULA_TUFTE_ROOT` to use another checkout. The CI job sets that variable.

## Payload Pin

The site reads dracula-tufte at tag `v1.76.0`, commit `df62876`. The constants
`PAYLOAD_TAG` and `PAYLOAD_COMMIT` in `site-config.nu` record the pin. The
workflow clones the tag into `.site-deps/dracula-tufte` and checks the commit.
A payload bump changes the tag and commit in both files together.

Do not add a `<style>` block to a page or a script. `payload-check.nu` rejects
one. A site rule belongs in `site/site.css`. The renderer inserts that sheet
before the closing `</style>` of the payload sheet.

## Page Contract

Every page carries the site navigation, a skip link, and one `main` element.
The skip link is the first focusable element and points at `#main-content`, the
id on `main`.

Headings render their inline code and emphasis. A rule title shows `in` as a
code span, not as a backtick.

The on-this-page table of contents renders for a page with 3 to 12 sections.
The changelog has one section per release, so it renders no table of contents
and starts at the first release.

`site/site.css` caps prose at a 70-character measure. Tables and code blocks
keep the full page width. A code block reserves a top band for the copy button,
so a long code line never passes under the button at 320 pixels wide.

A category page holds the rule table and the rule details. The global
Configuration, Requirements, and License sections never join a rule body. The
Install page carries the Requirements section.

## Generated Output

`site/content/` and `site/out/` are git ignored. Do not edit them by hand. A
page change starts in the README, the release files, or `content.nu`.

## Deploy

The workflow starts when the CI workflow completes on `main`. It builds,
checks, uploads, and deploys only when the CI conclusion is success, and it
checks out the commit that CI tested. Pages runs in parallel with Publish and
does not wait for it. A manual run from `main` deploys, and a manual run from
another branch builds and checks only. The repository must set GitHub Actions
as the Pages source. The package project URL, the GitHub repository homepage,
the root README, and the analyzer README all point at the site index.

## Checks

`scripts/site.sh check` runs the renderer escaping test and three checks. The
test covers the fence language, link targets, and image sources. The renderer
drops a fence language outside `[A-Za-z0-9_+.#-]` and turns the double quote and
the link, emphasis, and code marks in an attribute value into entities. It
replaces a target with any other scheme than http, https, or mailto by `#`. The
markup check covers table headers,
heading levels, filter labels, and the chart shapes. It also rejects text in
`<head>` outside an element, so a misplaced stylesheet cannot render as body
text. The payload check covers the four payload files and hand-rolled styles.
The link check covers every internal page target and anchor. CI runs the same
commands before it uploads the artifact.

## Related

- [Shell Authoring](shell-authoring.md): tool prerequisites and lint.
- [NuGet Trusted Publishing](nuget-trusted-publishing.md): package release path.
- [Analyzer Authoring](../dotnet/analyzers/authoring.md): rule sources.
