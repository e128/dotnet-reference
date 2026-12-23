# Wait Loop
*Updated: 2026-12-23T20:10:00Z*

`scripts/loop.sh` waits for a condition, a command, a process ID, or a process
pattern. It prints one result and exits with status 0 on success or 1 on
timeout. Agents call it instead of sleeping in a Bash loop.

## Modes

```bash
scripts/loop.sh --interval 5 --timeout 300 -- true
scripts/loop.sh --until-clean
scripts/loop.sh --until-build
scripts/loop.sh --pid 71668 --interval 2 --timeout 600 --log build.log
scripts/loop.sh --process 'scripts/check.sh' --interval 5 --timeout 900
scripts/loop.sh --pid 71668 --json
```

- `--pid PID` checks the process with `kill -0`. It returns when the PID is gone.
- `--process PATTERN` checks `pgrep -f PATTERN`. It excludes the loop process
  and its parent chain, because their own arguments carry the pattern.
- `--log FILE` prints the last `--tail N` lines after the wait ends in human
  mode. It does not mix the tail into `--json` output.
- `--json` prints `status`, `mode`, `attempts`, and `elapsed`.

The command and condition modes keep the original retry behavior. A command is
retried until it succeeds.

## Sleep Guard

`.claude/hooks/block-sleep-poll` denies a Bash command whose first command word
is `sleep`. It reaches every harness through the shared guardrail layer.
The reason names the replacement:

- Wait for a background task notice, and do not call `sleep`.
- Wait for a PID with `scripts/loop.sh --pid PID`.
- Wait for a process pattern with `scripts/loop.sh --process PATTERN`.
- For a subagent, stop the turn and wait for the completion notice.

The hook parses chained segments, so `cd src && sleep 10` is denied.
A search pattern that mentions `sleep` stays allowed.

## Tests

`scripts/loop-test.sh` covers command success, timeout, PID exit, process exit,
self-exclusion, log tail, clean mode, and argument validation. It runs in
`scripts/tool-self-tests.sh`. `scripts/hook-test.sh` covers the sleep guard.

## Related

- [Shell Authoring](shell-authoring.md): script prerequisites and the lint gate
- [Script Performance](script-performance.md): process cost rules
- [opencode Guardrails](opencode-guardrails.md): harness hook mapping
- [Claude Code Maintenance](claude-code-maintenance.md): hook registry
