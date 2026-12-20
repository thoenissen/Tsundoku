# The squad

The squad is how agents implement GitHub issues in this repository. The maintainer talks only to the **lead**, the session agent started with `/squad <issue> [<issue> ...]`. The lead delegates every stage to a role agent with a narrow job, decides internal questions itself, and asks the maintainer only what [*What reaches the maintainer*](#what-reaches-the-maintainer) sends there.

This file is the core of the process and every role reads it. The lead's playbook is [`lead.md`](lead.md), each role's job is in [`roles/`](roles/). The repository rules in [`AGENTS.md`](../AGENTS.md) and the concept in [`docs/concept.md`](../docs/concept.md) apply to every role.

## Roles

| Role | Job | Must not |
|---|---|---|
| [Lead](lead.md) | Reads the issues, creates the branch, spawns the roles, routes their results, decides internal questions, asks the maintainer, opens the pull request | Write the plan, tests, production code, or documentation, or perform a role |
| [Planner](roles/planner.md) | Turns the issues into a plan: approach, files, tests, migrations, resources, concept changes, open questions | Change code, tests, or documentation |
| [Plan reviewer](roles/plan-reviewer.md) | Challenges the plan against the issues, the concept, the conventions, and the code | Change anything but its handover |
| [Implementer](roles/implementer.md) | Implements the plan test-first and leaves a formatted, warning-free, tested tree | Leave the plan silently, or weaken a test |
| [Reviewer](roles/reviewer.md) | Reviews the change against the issues, the plan, and the conventions, and runs the final format check, build, and tests | Change anything but its handover |

Roles are strictly separated. A role that has to re-read everything was given a poor handover; a lead that knows everything has done too much itself.

## Flow

```text
/squad #<N> [#<M> ...]
  Lead           reads the issues, creates the branch
  Planner        writes the plan
  Lead           asks the maintainer the plan's open questions, if there are any
  Plan reviewer  approve | revise                 at most two revisions
  Implementer    implements the plan
  Reviewer       pass | findings                  at most three repair rounds
  Lead           settles follow-ups with the maintainer, opens the pull request
```

The run ends with the opened pull request. CI and the merge are the maintainer's.

## Handovers are files

Every role writes its result to `squad/work/<slug>/<nn>-<role>.md`, where `<slug>` names the run and `<nn>` counts up across the run; the lead's own file is `00-lead.md`. The next role reads the files its prompt names and the repository, nothing from the conversation.

A handover starts with three lines, followed by the sections its role file prescribes:

```markdown
Role: <role>
Commit: <the commit the statements were derived from>
Verdict: <one of the verdicts the role file lists>
```

A handover:

- carries facts: paths, commands, results, test names;
- never carries an intended solution, a suspected cause, or the verdict someone hopes for; a role that receives one in its prompt ignores it and says so;
- states what the role established and how, so the next role can check the claim instead of redoing the work;
- refers to issues and pull requests by number (`#<N>`), never by a pasted copy;
- summarizes the maintainer's answers in English instead of quoting them.

`squad/work/` is committed to the branch, so a run can continue in a later session from its last push. The lead deletes it before the pull request is opened.

## Several issues in one run

Several issues named in one prompt (`/squad #43 #44`) make one run with one branch, one `squad/work/<slug>/`, and one pull request:

- **One agent per role for the whole run**, never one per issue. Wherever a role file says "the issue", it means each issue of the run.
- **One section per issue in every handover.** After the three header lines, the handover has one `## #<N>` section per issue, in the order the prompt names them, each holding the sections the role file prescribes one heading level down. A result that belongs to the whole tree, such as a build or a test run, is written once, in a final `## Whole run` section. When the verdicts differ per issue, the `Verdict` line names one per issue (`#43: approve; #44: revise`).

## What reaches the maintainer

The lead asks the maintainer, in the chat:

- the open questions of the plan: a domain rule, behavior or text a user sees, scope beyond the issue, a deviation from `docs/concept.md`, a new dependency;
- a plan that still fails its review after two revisions, and a change that still has blocking findings after three repair rounds;
- a role that is blocked;
- anything that would break a rule of `AGENTS.md`, such as a new required environment variable or a suppressed warning;
- the follow-up candidates, once, before the pull request is opened.

Every other question is internal: the lead decides it, records it under `Decisions` in `00-lead.md`, and continues.

## Rules for every role

- Read `AGENTS.md` and the sections of `docs/concept.md` the issues reference before you start.
- Read an issue with `gh issue view <N> --comments`. A comment of the maintainer clarifies or overrides the issue text.
- Commit your own files and your handover; stage only the files you wrote, never `git add -A`. Only the lead pushes and manages the pull request.
- Never use `git stash` and never rewrite history.
- Edit nothing outside the run's scope. An out-of-scope find goes into your handover under `Follow-up candidates`, with enough facts that someone without the run's context can act on it.
- Never skip, silence, or delete a test to make a run pass.
- When Docker is not available (`docker info` fails), run the tests with `--filter "Category!=Integration"` and say so in your handover; CI runs the integration tests.
- Keep output small: search instead of browsing, read a file once, quote the actionable tail of a failing build or test run, and never trim a failure.
- English only.

## Harnesses

The process works in Claude Code and in OpenCode. The role files are agent-neutral; a thin wrapper per harness sets the model, the effort, and the tools of each role and points at its role file:

| Harness | Roles | Command |
|---|---|---|
| Claude Code | [`.claude/agents/<role>.md`](../.claude/agents/) | [`.claude/commands/squad.md`](../.claude/commands/squad.md) |
| OpenCode | [`.opencode/agents/<role>.md`](../.opencode/agents/) | [`.opencode/commands/squad.md`](../.opencode/commands/squad.md) |

A change to a role's job goes into its role file; a change to its model or tools goes into both wrappers.

| Role | Model | Effort | Writes code |
|---|---|---|---|
| `planner` | Opus | high | no |
| `plan-reviewer` | Opus | high | no |
| `implementer` | Opus | medium | yes |
| `reviewer` | Opus | high | no |
