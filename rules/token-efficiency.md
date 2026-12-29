# Token Efficiency

- Use a repository script instead of rebuilding a command sequence. Run `scripts/help.sh` to find one.
- Reuse successful check results until their inputs change. Run affected checks after the final edit.
- Do not reread a file immediately after writing it. The triggers in [Read Before Edit](read-before-edit.md) still apply.
- Batch related edits. Avoid overlapping subagent work.
- Do not echo large file or code blocks unless requested.
- Report results and blockers. Skip tool-by-tool recaps.
