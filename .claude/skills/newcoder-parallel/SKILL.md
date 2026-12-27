---
name: newcoder-parallel
description: Implement several tasks or specs of newcoder at the same time, each in its own git worktree, and integrate them. Use only when the person asks to work in parallel.
---

Implement several tasks of a newcoder spec, or several specs, at the same time.

Do this only when the person asks to work in parallel. newcoder tells what can be parallel; you
create the worktrees, do the work and integrate it.

1. Get the plan: the `newcoder_plan` tool of the newcoder MCP server, or
   `newcoder spec plan <spec> --format json` (without a spec, the plan of the specs). Only what it
   lists as `parallel` can be done at the same time. What is `alone` is done by itself, with nothing
   else in progress; what is `waiting` or `undeclared` is not started in parallel. If you think a task is
   wrongly marked, say so: do not decide it on your own.
2. Before creating any worktree or starting any subagent, write a message to the person with the
   plan: which tasks go at the same time, which go alone or wait, and how you will do them
   (subagents, sessions). Reading the plan with a tool does not show it to them. You need not wait
   for an answer when they already asked for the work, unless something in the plan is in doubt.
3. Check that the spec is committed on its branch: a worktree only has what is committed. Create one
   worktree and one branch per task, `<spec>--T<n>`, from the branch of the spec. Use the worktree
   mechanism of your harness, or `git worktree add` in `../<project>-worktrees/<branch>`, next to the
   folder of the project and named after it. If you cannot create
   worktrees, say so and do the tasks one after the other: never two at once in the same copy.
4. Install the dependencies of the project in each worktree, if it needs them.
5. Give each worktree one task. Use one subagent per task if your harness has them and the person
   wants it; otherwise use several sessions, or do the tasks one after the other. Each one follows
   the newcoder-implement skill: only its task, with its tests, its box ticked and its
   `Spec-Task: <spec>/T<n>` trailer. Tell it the path of its worktree and to change nothing outside it.
6. Check that each task is reviewed before integrating it. Whoever implements it runs
   `newcoder review <spec-branch>...HEAD` inside its worktree (the MCP server reviews the copy it was
   started in, not the worktree), or uses the review newcoder starts by itself when the task is
   ticked, if the project has it enabled. The three dots matter: with two, what other tasks have
   already integrated looks deleted. Open the review with `newcoder review show <id>`. When there is none,
   or there are commits after it that touch more than documentation, run it yourself in the worktree. Wait for it to finish; the real
   findings are fixed before integrating.
7. Integrate the branches into the branch of the spec one at a time, with `git merge --no-ff`: do not
   squash or rebase, which lose or rewrite the commits with their `Spec-Task`. Run the tests of the
   project after each merge. Conflicts that are only about boxes of tasks.md keep the ticked box; the
   newcoder merge driver (`newcoder merge-driver install`) resolves them by itself. If you changed the
   branch of the person's copy to integrate, put it back on the one it was on when you finish.
8. Stop and ask the person, before integrating the other branches, if there is any other conflict or
   if the tests fail after a merge.
9. Remove the worktrees already integrated with `git worktree remove`, without `--force`. Never
   remove one with uncommitted changes or with commits not integrated without the person's permission.
10. Get the plan again: finishing these tasks may let others start. When there are none left, review
    the branch of the spec as a whole with the newcoder-review skill.

With several specs, do the same with one branch and one worktree per spec, created from the base
branch. Each spec is integrated by its own pull or merge request, not by you.

If you follow minimal-code rules (such as ponytail), the spec comes first: its acceptance criteria, the
tests that prove them, the tasks and the design. The minimum is the code that meets the whole spec. A
deliberate shortcut never leaves a criterion unmet or untested; if a task seems to ask for more than it
needs, propose a change to the spec instead of cutting it. Your rules' own reply format or comments
(such as `shortcut:`) do not replace what this skill asks when the task is done: the review, its open
findings and the tests.

On Windows, if PowerShell does not let `newcoder` run because scripts are disabled, run
`newcoder.cmd` with the same arguments: npm installs both and it is the same program.
