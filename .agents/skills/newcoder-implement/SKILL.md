---
name: newcoder-implement
description: Implement a task of a newcoder spec (.newcoder/specs) and record it with a Spec-Task trailer.
---

Implement one task of a newcoder spec.

Work in a git worktree of your own, on a branch of the task (`<spec>--T<n>`) created from the
branch of the spec, so that nobody else's work is touched. Use the worktree mechanism of your
harness, or `git worktree add` in `../<project>-worktrees/<branch>`, next to the
folder of the project and named after it. Do not create another one when you are already
in a worktree for this task, and work in the person's copy only when they ask for it. If you cannot
create a worktree, say so and ask before working in the person's copy.

1. Read `.newcoder/specs/<spec>/requirements.md`, `design.md` and `tasks.md`.
2. Implement only the requested task, following the design and the project conventions in AGENTS.md.
   Change files with your editing tool and keep their encoding: rewriting them from a shell can break the
   accents.
3. Add or update the tests that prove its acceptance criteria, with the id of the criterion in the
   name of each test (`<spec>:R1.2`): it is how newcoder knows which test proves it.
4. Tick the task's box in tasks.md, stage the change and run `newcoder commit template`: it prints the team's commit template with the `Spec-Task: <spec>/T<n>` trailer of the staged tasks. Write the message following it, keep the trailer, and use the trailer in any earlier commit of the same task too.
   Run `git add` and `git commit` in a command of their own, with nothing else in it: if your harness asks for
   permission, whoever answers sees only a commit. In a worktree, git writes outside its folder: if your
   sandbox denies it, ask for permission to run that same command. Do not end your turn without asking, and do not
   look for a way around it.
5. Validate the commits with newcoder before saying that the task is done: run
   `newcoder review <spec-branch>...HEAD` inside the worktree, with three dots, so that it compares with the point
   where the branch started. Passing tests do not replace it: the review checks the change against the
   spec. Fix the real findings as the newcoder-review skill says, commit, and review again, at most twice.
   If newcoder starts a review by itself when the task is ticked, use that one.
6. If the project has the `software-documentation` skill, check whether the task asks to update the
   documentation, always, once the findings are resolved. Use its UPDATE mode, from the list of
   affected documents of the review and from what you know of the change: the list only has the documents that
   name something removed or changed, so an empty one does not mean that there is nothing to do. Change
   only what the task asks for, commit it apart with the same `Spec-Task` trailer, and check it with
   its VALIDATE mode. Do not review again for commits that only touch documentation. If nothing needs
   updating, say so.
7. Say that the task is done with the id of the last review, the findings still open, the
   documentation you updated and the result of the tests. If the review could not be done (no permission, quota, session or provider), say that
   the task is not validated, and why.
8. If the task contradicts the spec, stop and propose a spec change instead of implementing it
   silently.

If you follow minimal-code rules (such as ponytail), the spec comes first: its acceptance criteria, the
tests that prove them, the tasks and the design. The minimum is the code that meets the whole spec. A
deliberate shortcut never leaves a criterion unmet or untested; if a task seems to ask for more than it
needs, propose a change to the spec instead of cutting it. Your rules' own reply format or comments
(such as `shortcut:`) do not replace what this skill asks when the task is done: the review, its open
findings and the tests.

On Windows, if PowerShell does not let `newcoder` run because scripts are disabled, run
`newcoder.cmd` with the same arguments: npm installs both and it is the same program.
