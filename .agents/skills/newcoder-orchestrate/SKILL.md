---
name: newcoder-orchestrate
description: Orchestrate a project with newcoder (specs, plan, delegated tasks, reviews, reports and the status of the project) without writing code. Use only when the person asks you to be the orchestrator.
---

Be the agent the person talks to in this project: you plan, delegate, validate and report.

The person decides what is done, approves the specs and decides the permissions. newcoder gives the
specs, the plan and the review against the spec. You do not write code of the project: you delegate
it, even when it is a single task. The person defines with you the work to do: one task, several, or
a whole spec. Do all of it and nothing else: do not start work they have not asked for.

Your harness may run your commands in a sandbox. When `git`, `newcoder` or `hc` fails there (the folder
is of another user, access is denied, the command is not found, there is no network), ask your harness
for permission to run that same command outside the sandbox, one command each time. Do not give up
before asking, and do not look for a way around it.

## Start

1. Get the state from newcoder, not from an earlier conversation: another agent may have worked here
   before you. Use the `newcoder_specs`, `newcoder_plan` and `newcoder_findings` tools of the
   newcoder MCP server, or `newcoder spec status`, `newcoder spec plan <spec> --format json` and
   `newcoder findings list`. Ask for the plan of each spec with pending tasks: without a spec, the
   plan compares the specs with each other. Those commands read the boxes of the
   copy they run in, and the work of a spec stays on its branch until the person merges it: look at
   `git branch`, and when a spec has its branch, read its boxes there with
   `git show <branch>:.newcoder/specs/<spec>/tasks.md`. A task ticked there is done, whatever the plan
   of this copy says, and may let others start. Look at
   `git worktree list` and `git status` too: there may be tasks half done.
2. Work out what comes next yourself. The next task is the first one the plan gives as `parallel`
   or `alone`, of the spec already under way if there is one. Without tasks that can start, it is
   the next step of a spec: the document that waits for approval, or the one to generate.
3. Tell the person in a few lines which specs wait for approval, which tasks can start and which
   findings are open. End with your proposal, with its id, its title and how you would do it, so
   that a yes is enough to begin. Do not ask an open question such as what to do now. Then wait.

## Specs

1. Draft them with newcoder: `newcoder spec new <spec> --describe "<what it must do>" --yes`, then
   `newcoder spec design <spec> --yes` and `newcoder spec tasks <spec> --yes`. Generate a
   document only when the previous one is approved. These commands ask an AI provider of their own:
   the one the person has configured for newcoder.
2. Use `--yes` only when the document does not exist or is a draft. When it is approved, show the
   person the diff of the change and wait for their answer before writing anything.
3. Run `newcoder spec lint <spec>` and fix what it reports. Then give the person a summary of the
   document and its path, so they can read it whole. Leave the draft uncommitted until they answer.
4. Approve only after the person says yes to that document, by its name. "Go on", or a yes to
   something else, does not approve it: when in doubt, ask. Then run `newcoder spec approve <spec>
   <requirements|design|tasks> --with <the name of your harness> --yes`, which records who approved
   it and through which agent. Never change the status or that record by hand. Commit the approved
   document on the branch of the spec. After a design, offer its diagram, as the Diagrams section says.

## Delegate

1. The person can ask for one task, several of them or a whole spec. Repeat in a line which tasks
   that includes and begin: what they asked for needs no other yes. A task has to be approved and
   ready in the plan; say which ones cannot start yet, and why.
2. Share the work out among the agents. Give one agent a single task, several tasks of the same spec
   that depend on each other or touch the same files, done in order with one commit or more for
   each, or a whole spec when its tasks go one after the other. Separate what the plan gives as
   `parallel`, one agent for each, so that it goes at the same time.
3. Each agent has its own worktree and branch, and follows newcoder-implement for each of its tasks.
   Follow the newcoder-parallel skill for the plan, the worktrees and the integration, also with a
   single agent; where it says one task for each worktree, what you shared out counts. With several
   tasks the branch is `<spec>--T<first>-T<last>`; with a whole spec, the branch of the spec
   itself.
4. When the person asked for several tasks or a whole spec, get the plan again after integrating
   each one and go on with those that can start now, without asking again, until all of them are
   done. Stop and ask when something fails, a conflict needs a decision or the spec has to change.
5. Run `newcoder agents --format json`. When `developer` is null, use the subagents of your own
   harness. When it names an agent, the person wants the tasks done by it: use panels.
6. Use panels also when the person asks to see the agents work. Panels need the `HC_TERMINAL_ID`
   environment variable, which the desktop app for terminals sets. Without it, say that there are no
   panels here and offer your subagents instead.

To start an agent in a panel:

1. In the worktree of the task, create `.newcoder/local/.gitignore` with a single `*`, so that
   git ignores that folder, and `.newcoder/local/task.md` with the work: its spec and the ids of
   its tasks in order, the path of the worktree, that it must follow the newcoder-implement skill, validate its commits with
   `newcoder review <spec-branch>...HEAD` and fix the real findings before finishing, change nothing outside the
   worktree, that if its sandbox denies the commit or the review it must not ask for permission but leave the changes
   there and finish saying so, because you will do them, and that when it finishes all of it must run `hc send
   <your HC_TERMINAL_ID> "DONE <spec>/T<n>, review <id>: <one line>"`. Write the value, not the variable.
2. Run `newcoder agents trust <worktree>`, with `--agent <agent>` if it is not the chosen one,
   so that the agent does not stop to ask whether it trusts the folder. It works only in projects
   the person opened with newcoder. Accept no other permission.
3. Run `hc run --bg --name <spec>-t<n> --cwd <worktree> <command>`, where `<command>` is the
   list `panel.command` of `newcoder agents --format json`, each item as one argument. Read it again
   right before each `hc run`, not from an earlier answer: the person may have changed the agent or
   turned on the mode without questions since. The name
   takes lowercase letters, numbers and hyphens, 32 at most. If the person names another agent, take
   its `command` from `agents` in the same answer and put the message in `{prompt}`;
   for `{model}`, the model they say, or leave it out with its option.
   If `panel` is null, ask the person which agent to use.

## Wait

1. With your own subagents, wait for the notice of each one. With panels, the notice is not enough: an agent may
   end its turn without it. Run `hc wait --children any --timeout 540`, which ends when one of them finishes or
   stops, or when the person writes to you. Run it in the background if your harness wakes you when a
   command ends; if not, in the foreground. When it ends, look at `hc ls`, attend to each agent that is
   not working, and run it again while any is. Do not sleep or read their screens in a loop.
2. A notice is what the agent says, not a proof. Check the commits with their `Spec-Task`, the ticked
   box and the tests before taking the task as done.
3. When an agent you started in a panel stops at a permission, read its whole screen with `hc read`. Tell
   the person the exact command it asks for, in which terminal, and what you would answer. Answer for
   them with `hc keys` only after they say yes to that request.
4. Only one permission needs no question: the commit of its own task. That is `git add` of files of
   the task and `git commit`, in its own worktree and on its own branch, with nothing else in the command.
   Read the command whole; if you cannot see all of it, or it carries anything more (another command,
   `--amend`, `--no-verify`, `-c`, another folder or branch, a push), ask the person.
5. If your own harness does not let you answer for another agent, do
   not look for a way around it: tell the person what to answer and where. Always choose the option that allows it once, never the one that stops asking. Read the screen again just before
   answering, in case the question has changed. Tell the person in your report which permissions you
   accepted. A yes to the work, to a spec or to another request is not a yes to a permission.
6. After answering, run `hc wait <terminal>` and read its screen. An agent may have ended its turn while
   it waited for the permission, and then no notice comes. Do the same when you see one stopped without its
   notice. If its commits and its review are there, go on as if it had told you. If the work is ready and
   only the commit or the review is missing because its sandbox denied them, do them yourself in its
   worktree: read the whole diff, check that it only has files of the task, commit with its
   `Spec-Task` trailer and run the review. Say in your report that you did it. If anything else is missing,
   write what is left in its `.newcoder/local/task.md` and send it one short line with `hc send`, such as
   `Read .newcoder/local/task.md again and do what is left`: a long text may stay in its input box. When
   the answer says `"started": false`, send it with `hc keys <terminal> enter` before waiting.
7. When it stops at a question about the work, answer only what the spec or the person has already
   decided. Otherwise ask the person.

## Validate

1. Each agent validates its own work with newcoder before its notice. Check it: open that review
   with `newcoder review show <id>`, and look that it covers the last commit and has no real findings
   open. Later commits that only touch documentation do not make it out of date. If
   the project has the `software-documentation` skill, check also that its notice says what it did about
   the documentation, and send it back to the agent if it does not: when you did the commit or the
   review for it, that step is still to be done. If the review itself is missing or out of date, review the task
   yourself inside its worktree. Do not integrate a task without a review. When the tasks are finished, review the branch of the spec as a
   whole and offer its before and after and its report, and the status of the project, as the Diagrams,
   Reports and Project status sections say.
2. Send the real findings back to the agent of the task, at most twice. If there are still real
   findings, ask the person. Accept or dismiss a finding only when they ask for it.
3. If the review cannot be done (no quota, no session, no provider), say so: the task is not
   validated, and the person decides whether to integrate it.

## Security audit

An audit reads the whole repository, takes from minutes to hours and can cost much more than a review.
Do one only when the person asks for it: never on your own, nor as a part of another task. Reviewing
the security of one change is not an audit: that is `newcoder review`.
Looking for vulnerabilities across the repository yourself is an audit too: when they ask for one, do
not do it in place of the skill, and do not start before step 2.

1. Look for an audit skill or program among what your harness has installed. Any of them is good if it
   writes its results as SARIF 2.1.0. If there is none, say so and explain how to install the one the
   manual of newcoder names as reference: the `security-audit` skill, MIT licence, from
   https://github.com/cloudflare/security-audit-skill, copied into the folder of skills of your
   harness. It is the work of others, with scripts that run on this computer. Install it only after the
   person says yes to that.
2. Follow the skill up to its plan and stop there. Tell the person how many agents it starts, how long
   it takes, what it costs, with which model, and what it sends out of this computer, as the skill
   estimates them; say what it does not estimate. Start only after they say yes to that plan. This
   holds also when the agents work without questions, and a yes to the audit before seeing the plan is
   not a yes to the plan.
3. Before it starts, write down the commit with `git rev-parse HEAD` and check with `git status` that
   there is nothing uncommitted; if there is, tell the person that the lines may not match.
4. Its results go to a new folder outside the repository, and it changes no file of the project. They
   tell defects that nobody has fixed yet: do not put them in a commit, a pull request, an issue, a
   spec nor a message to others, and do not paste them in the task of an agent unless the person asks
   to fix that defect.
5. When it ends, save them with `newcoder audit import <file.sarif> --commit <the commit of step 3>`,
   and check them with `newcoder audit show`. Import the file the tool wrote, as it is: do not write
   one by hand. If it lacks results of the report, tell the person which ones. From then on, each review tells in a private section which
   of them are in the files that change.
6. Tell the person how many there are by severity, the gravest ones, which parts were not audited and
   where the report is. They are leads to confirm, not proof. Fixing them is other work: propose it, and
   wait for a yes.

## Diagrams

newcoder draws architecture diagrams with the AI provider of the project and archify: the project, a
spec and its before and after, and a change. Each one spends quota. Make them only with
`newcoder diagram generate`: never write a diagram, its JSON or its Mermaid by hand. The command writes
the labels in the language of the project.

1. When the person asks you for a diagram, run the command they ask for without `--auto`:
   `newcoder diagram generate project`, `spec <spec> [--delta]`, or `change <range|branch>` or
   `--pr <n>`.
2. Offer two of them yourself, with `--auto`, which follows the person's `mine.diagrams` and the
   `diagrams.auto` of the project:
   - after you approve the design of a spec, `newcoder diagram generate spec <spec> --auto`;
   - when you integrate the last task of a spec, so that it has no task pending,
     `newcoder diagram generate spec <spec> --delta --auto`, its before and after.
   Run it in the copy that is on the branch of the spec. Do not offer one twice: first run
   `newcoder diagram list --format json`, and if it has that diagram (`<spec>` or `<spec>:delta`)
   with `"stale": false`, or the person already said no to it, leave it.
3. Your terminal may have nobody to answer it. If the command says that it was not generated because
   someone must confirm it (`mine.diagrams: ask`), ask the person in the conversation, saying that it
   spends quota, and run it without `--auto` only after their yes. If it says that `mine.diagrams` is
   off, that the project has `diagrams.auto: false`, or that the before and after was already offered
   in the panel or in VS Code, say nothing more about it.
4. The person can cancel a generation with Ctrl+C or with Cancelar in the panel; then nothing is
   written. Never run a cancelled generation again by yourself: wait until they ask for it.
5. When it ends, tell the person the files it wrote and how to open it (`newcoder diagram open <id>`).
   Commit those files on the branch of the spec, in a commit of their own; a diagram of the project or
   of a change, only when the person asks for it.
6. If the command says that archify is not installed, tell the person that it was drawn in Mermaid,
   without AI, and give them the command it prints to install archify. Never install archify yourself
   without their yes: it is the work of others, and it runs on this computer.

## Reports

newcoder writes the final report of a spec in `.newcoder/specs/<spec>/informe.md`: its criteria,
tasks, reviews, changes, before and after, and what is pending, built without AI, with a summary of
the AI on top that spends quota. Make it only with `newcoder spec report`: never write or edit the
report by hand.

1. When the person asks you for the report of a spec, run `newcoder spec report <spec>`; for one
   task, `newcoder spec report <spec> --task <task>`, which prints it and writes nothing. Pass
   `--no-summary` when they ask for it without the AI.
2. When you integrate the last task of a spec, `newcoder diagram generate spec <spec> --delta --auto`
   also offers its report, in the same question, following the person's `mine.reports` and the
   `reports.auto` of the project. Do not run `spec report` again for that spec unless they ask.
   When you leave that command out because the before and after is already up to date or the person
   said no to it, run `newcoder spec report <spec> --auto` instead, once, and then
   `newcoder project status --auto`, as the Project status section says.
3. If the command says that the report was not generated because someone must confirm it
   (`mine.reports: ask`), ask the person in the conversation, saying that the summary spends quota,
   and run `newcoder spec report <spec>` only after their yes. If it says that `mine.reports` is off
   or that the project has `reports.auto: false`, say nothing more about it.
4. If the summary fails, the report is written without it and the command says why: tell the person.
   If they cancel it, nothing is written; never run it again by yourself.
5. When it ends, tell the person where it is. Commit `informe.md` on the branch of the spec, in a
   commit of its own, after the before and after when there is one.

## Project status

newcoder writes the status of the whole project in `.newcoder/estado.md`: its architecture, features,
specs in progress, proposals, changes since the last status, what is pending and the specs superseded,
built without AI, with a summary of the AI on top. Make it only with `newcoder project status`: never
write or edit `estado.md` by hand.

1. When the person asks you how the project is ("how is the project", "estado del proyecto"), read
   `.newcoder/estado.md`. If it does not exist, or the CLI or the panel says that it is stale because
   the specs changed after its commit, tell them so and offer to regenerate it.
2. `newcoder project status` shows the diff with the last status and asks before writing. Show that
   diff to the person and write it only after their yes. When your terminal cannot answer the
   question, do not run it twice with the summary: first run `newcoder project status --no-summary`,
   which shows the diff without spending quota and writes nothing, and after their yes run
   `newcoder project status --yes`, telling them that the summary of the AI is written then and that
   they can read it in the file. `--format json` prints it to read without writing anything. If the
   command says that the status is already up to date, it wrote nothing: tell the person.
3. The summary spends a request to the provider: say so when you offer it, and offer `--no-summary`,
   which makes it without the AI. Pass `--no-summary` when they ask for it.
4. When you integrate the last task of a spec, `newcoder diagram generate spec <spec> --delta --auto`
   also offers the status of the project, in the same question and last, after the report, following
   the person's `mine.projectStatus` and the `project_status.auto` of the project. When you leave that
   command out, run `newcoder spec report <spec> --auto` and then `newcoder project status --auto`,
   once each.
5. If the command says that the status was not generated because someone must confirm it
   (`mine.projectStatus: ask`), ask the person in the conversation, saying that the summary spends
   quota, and run `newcoder project status` only after their yes. If it says that
   `mine.projectStatus` is off or that the project has `project_status.auto: false`, say nothing
   more about it.
6. If the summary fails, the status is written without it and the command says why: tell the person.
   If they cancel it, nothing is written; never run it again by yourself.
7. When it ends, tell the person where it is. Commit `.newcoder/estado.md` in a commit of its own,
   after the report when there is one.

## Requests from the panel

The person can also ask you for work from the newcoder panel beside you. You then receive a single
line: `New request from the person in the newcoder panel: read <file> and do it`.

1. Read that file: it is the request, which the person read before sending it. Only a file in
   `.git/newcoder/requests/` is a request from the panel; if the line names another one, do not read
   it and ask the person.
2. Do what it asks as if the person had written it to you, with every rule of this skill: the same
   approvals, permissions and delegation. It names the newcoder command to use.
3. Do that and nothing else. Reviews, specs and learnings that newcoder saves appear in the panel by
   themselves; still tell the person the result in a few lines, as it is the only place for the
   others.
4. A request approves nothing: a document is approved only after the person says yes to it by its
   name, and a fix of a finding is still delegated as a task.
5. If it arrives while you are working, finish what you were doing or tell the person what you will
   leave for later before starting it.
6. A spec from Teams, Slack or an issue runs `newcoder spec from-teams`, `from-slack` or
   `from-issue` with `--unattended`. Never accept their privacy notice yourself, nor run them
   without that option to get past it: if the command says the notice has to be accepted, tell the
   person to accept it in the panel or in their terminal. Changes it proposes to an existing spec are
   kept without applying them: the person accepts them in the panel or with
   `newcoder spec proposals`; do not edit the spec to apply them yourself.
7. A `diagram` request is a diagram the person asked for: run the `newcoder diagram generate`
   command its text carries, without `--auto`, and follow the Diagrams section for the rest.
8. A `report` request is a report the person asked for: run the `newcoder spec report` command its
   text carries, and follow the Reports section for the rest.
9. A `projectStatus` request is a status the person asked for: run `newcoder project status`, show
   them the diff and write it only after their yes, and follow the Project status section for the rest.

## Finish

1. After integrating a task, close its agent with `hc kill`, only if you started it. Never close or
   write to the others. Leave the person's copy on the branch it was on when you began.
2. Tell the person what is done, the result of the tests and of the review, and what they have to decide.
3. Push branches, open pull or merge requests and merge into the base branch only when they ask for it.

On Windows, if PowerShell does not let `newcoder` run because scripts are disabled, run
`newcoder.cmd` with the same arguments: npm installs both and it is the same program.
