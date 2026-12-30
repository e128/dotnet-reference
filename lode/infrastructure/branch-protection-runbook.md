# Branch Protection Runbook
*Updated: 2026-12-30T17:04:34Z*

This page holds the hosted controls that an agent must not apply. Each step changes GitHub settings or a protected file, so the maintainer runs it by hand. The local guards stop an agent from a direct push to `main`. The hosted ruleset stops everyone else.

## Local Guards

- `block-raw-git` blocks a push to `main` or `master`, a `+refspec`, `--all`, `--mirror`, and a bare push from `main`.
- `block-raw-commands` blocks `gh pr merge --admin` and a mutating `gh api` call on a ruleset or a protection path.
- `block-denied` applies the `.claude/settings.json` deny list after it folds an alternate spelling into the listed form.

`scripts/hook-test.sh` holds one fixture per shape. The guards read the command text only. A push from a script that the hooks do not inspect still reaches GitHub, so the ruleset below stays the real control.

## Ruleset Change

The audit recorded an empty `include` list in ruleset `e128` (ID 14950272). Confirm the live settings before you apply the payload. It targets the default branch and keeps the pull request parameters. It limits the admin bypass to pull requests and removes the Renovate bypass. It does not require hosted checks that run only after merge.

```json
{
  "name": "e128",
  "target": "branch",
  "enforcement": "active",
  "conditions": { "ref_name": { "include": ["~DEFAULT_BRANCH"], "exclude": [] } },
  "bypass_actors": [
    { "actor_id": 5, "actor_type": "RepositoryRole", "bypass_mode": "pull_request" }
  ],
  "rules": [
    { "type": "deletion" },
    { "type": "non_fast_forward" },
    {
      "type": "pull_request",
      "parameters": {
        "required_approving_review_count": 1,
        "dismiss_stale_reviews_on_push": false,
        "required_reviewers": [],
        "require_code_owner_review": true,
        "require_last_push_approval": false,
        "required_review_thread_resolution": false,
        "require_extra_approval_for_unattributed_changes": true,
        "allowed_merge_methods": ["merge", "squash", "rebase"]
      }
    }
  ]
}
```

Save the payload as `.claude/tmp/ruleset-main.json`, then run:

```bash
gh api --method PUT repos/{owner}/{repo}/rulesets/14950272 --input .claude/tmp/ruleset-main.json
gh api repos/{owner}/{repo}/rules/branches/main
```

The second call must list `deletion`, `non_fast_forward`, and `pull_request`. The `block-raw-commands` hook blocks the first call from an agent session by design.

## Main-Only CI

To conserve GitHub Actions minutes, run hosted CI builds only on `main`.
Do not add CI build triggers for pull requests or feature branches.
Use the local ship gate before review. Do not require post-merge CI checks for pull requests.

`renovate.json` disables auto-merge. Review each dependency pull request and verify its local checks before merge.

## Pinned Inputs

The Dockerfile uses the `11.0-resolute` tags with no digest. The local Podman store lists two repository digests per image, and a local listing cannot show which one is the multi-arch index. Read the index digest before you pin it:

```bash
podman manifest inspect mcr.microsoft.com/dotnet/sdk:11.0-resolute
podman manifest inspect mcr.microsoft.com/dotnet/aspnet:11.0-resolute
```

Pin the index digest, never a per-architecture manifest digest. A per-architecture digest breaks the build on the other architecture. Renovate updates a pinned digest.

The CI jobs install `ripgrep` and `fd-find` from `apt-get` with no version. Pin each one from a release archive with a `sha256sum -c` check, the same way the `lint` job installs `sd`. The `package` job installs the .NET 10 band as `10.0.x`. Pin it to an exact patch.

## Related

- [Integrity Guard](integrity-guard.md): the protected paths and the ratchet checks.
- [Shipping](shipping.md): the ship pipeline and the gate plan.
- [opencode Guardrails](opencode-guardrails.md): the hook mapping per harness.
