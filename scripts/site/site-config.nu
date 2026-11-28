# site-config.nu: shared configuration for the E128.Analyzers documentation site.
#
# The renderer reads the dracula-tufte payload from a sibling checkout by
# default. Set DRACULA_TUFTE_ROOT to override it. CI clones the pinned upstream
# tag into .site-deps/ and sets that variable.

export const SITE_ROOT = (path self | path dirname | path dirname | path dirname)
export const CONTENT_DIR = "site/content"
export const OUT_DIR = "site/out"
export const TEMPLATE_VERSION = "1.0.0"
export const PAYLOAD_TAG = "v1.76.0"
export const PAYLOAD_COMMIT = "df628764e957e8a56ad580843cbf1e5c05734d02"
export const REPO_URL = "https://github.com/e128/dotnet-reference"
export const NUGET_URL = "https://www.nuget.org/packages/E128.Analyzers"
export const SITE_TITLE = "E128.Analyzers"
export const DEFAULT_PAYLOAD_ROOT = "~/repos/e128/dracula-tufte"

# Resolve the dracula-tufte checkout once. The environment variable wins so CI
# and a local run share one code path.
export def payload-root []: nothing -> path {
    let raw = ($env.DRACULA_TUFTE_ROOT? | default $DEFAULT_PAYLOAD_ROOT)
    $raw | path expand
}

# Resolve one payload asset. The renderer is the only caller.
export def payload-asset [asset: string]: nothing -> path {
    payload-root | path join $asset
}
