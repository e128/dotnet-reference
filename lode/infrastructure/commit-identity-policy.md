# Commit Identity Policy
*Updated: 2026-12-11T11:05:00Z*

Every commit uses an approved author and committer identity. The gate rejects a
personal name or email before the change reaches a remote.

## Approved Identities

| Name | Email | Use |
| ---- | ----- | --- |
| `E128 maintainers` | `30500177+e128@users.noreply.github.com` | Human commits |
| `renovate[bot]` | `29139614+renovate[bot]@users.noreply.github.com` | Renovate commits |
| `GitHub` | `noreply@github.com` | GitHub merge committer |

A new identity needs an entry in `scripts/internal/commit-identity-check.sh`.
A name and an email are checked separately, so an approved email does not excuse
a personal name.

GitHub writes the account display name into the author of a merge commit. The
script approves that display name, because every merged pull request would
otherwise fail the gate. The display name is the one exception to the neutral
identity. The script holds the value. Record the reason here, never the value.

## Gate

`scripts/internal/commit-identity-check.sh` scans the durable refs: `main` and
every `origin/*` ref. It reports each unapproved name or email and exits 1.
`scripts/check.sh` runs it as the `commit-identity` step.

Local-only branches are scratch space and stay outside the scan. A stale local
branch that predates the 2026-12-09 rewrite still carries pre-rewrite commits,
and a whole-repo scan would block every local ship until each branch is
deleted. Provenance lives in the durable refs, so the scan follows them.

```bash
scripts/internal/commit-identity-check.sh
scripts/internal/commit-identity-check.sh --self-test
scripts/internal/commit-identity-check.sh --repo PATH
```

## Configured Identity

The check also reads the effective `user.name` and `user.email` for the
repository. An unapproved value fails before the commit is made. A fresh clone
inherits the global identity, so set the repository identity in every clone.
The check skips an empty value, because git refuses the commit in that case.

## Apply

Set the repository identity before a commit:

```bash
git config user.name "E128 maintainers"
git config user.email "30500177+e128@users.noreply.github.com"
```

A commit that already carries a personal identity needs an amend, or a history
rewrite when it is published. The check reads commit metadata, not the working
tree, so a clean file edit does not clear a bad commit.

## Why

A public repository exposes commit metadata forever. Git hosts also retain old
objects after a force push. The check makes the neutral identity the default and
stops a personal or company address from returning. The 2026-12-09 history
rewrite removed those values from every ref. Record the reason here, never the
removed values. The 2026-12-11 scan narrowed the scope to the durable refs,
because the local pre-rewrite branches kept the old commits reachable and
failed the whole-repo scan on every local ship.

## Related

- [secret-scanning.md](secret-scanning.md): file-content secret scan
- [shipping.md](shipping.md): commit script and message policy
- [tooling-home.md](tooling-home.md): why this is a shell script
