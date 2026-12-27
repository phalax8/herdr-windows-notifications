---
name: newcoder-review
description: Review code changes with newcoder and handle its findings. Use before finishing any coding task.
---

Review the current changes with newcoder before finishing a task.

1. When the newcoder MCP server is available, use its `newcoder_review` tool: it can review with
   your own model and its answer says which model reviewed. Otherwise run
   `newcoder review --format markdown` (add a branch or commit to review something else).
   The MCP server reviews the copy it was started in. When you work in another git worktree, run
   `newcoder review` inside it, or it will not see your uncommitted changes.
   When the person asks for a provider or a model, pass them: the `provider` and `model`
   arguments of the tool, or `--provider <id> --model <model>` (for example
   `--provider claude-code --model claude-sonnet-5-5`). Do not choose them on your own.
   Tell the person which model reviewed: it is in the review, and it need not be yours.
2. Read every finding. Fix the real ones. For false positives, do not accept or
   dismiss them yourself: tell the user why and propose
   `newcoder findings dismiss <id> --reason "<why>"`, and run it only if they ask.
3. Never weaken or skip tests to make a finding disappear.
4. The review also lists documents the change leaves behind (`affectedDocuments`, the section about
   affected documentation). They are not findings: they do not stop anything, and the review does not
   change them. If the project has the `software-documentation` skill and you are not doing a task of a
   spec, tell the person which documentation the change asks to update, also when the list is empty but
   you know of something, and do it with that skill only after their yes. Do not propose it for a
   change that only touches documentation.

On Windows, if PowerShell does not let `newcoder` run because scripts are disabled, run
`newcoder.cmd` with the same arguments: npm installs both and it is the same program.
