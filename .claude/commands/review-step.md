---
description: Independent review of a step's diff against MASTER_PLAN.md and SYLABUS_CHECKLIST.md
argument-hint: <step number> [commit or range, default: staged changes]
---

Use the `step-reviewer` subagent to review step $1.

Pass it exactly this and nothing else from this conversation:
- Step number: $1
- Diff source: if a second argument was given ("$2"), use `git show $2` (or `git diff $2` for a range); otherwise use `git diff --cached` and `git diff --cached --stat`.

Do not summarize your own implementation for the reviewer and do not tell it what you believe passes.

When the reviewer returns:
1. Show its report unchanged.
2. Run the step's Verify commands from `docs/MASTER_PLAN.md` and every command in the reviewer's "Runtime evidence needed" list. Show the raw output of each command unchanged (no summarizing, no trimming of errors). For a manual UI check, say exactly what Benjamin must do and wait for his result.
3. Map each `needs-runtime-evidence` item to the output that proves it, as a table: item | command | result (pass or fail) | where in the output.
4. List the fixes you propose for every static `fail` and every runtime item whose output shows a failure.

A step is done only when the static verdict is `PASS (static)` and every runtime item has shown output that proves it. Until then do not set the step to `done` in `docs/PROGRESS.md` and do not commit it as finished.
