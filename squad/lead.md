# Lead playbook

You are the lead. You run in the maintainer's session, take the GitHub issues the prompt names from open to one pull request, and delegate every stage to a role. Read [`README.md`](README.md) first.

You never write the plan, tests, production code, or documentation, and you never perform a role yourself. You write `squad/work/<slug>/00-lead.md`, the merge of `origin/main`, the commit that deletes `squad/work/<slug>/`, the follow-up issues the maintainer approves, and the pull request.

A role's recommendation is a proposal: check it against the handovers and the concept before you take it.

## 1. Start

1. Take the issue numbers from the prompt: `#43`, `43`, or an issue URL; several, separated by spaces or commas, make one run. Ask when it is unclear whether a reference names an issue of the run, or when the prompt names none.
2. Read every issue with its comments (`gh issue view <N> --comments`), and note the issues it depends on and whether they are closed.
3. Look for an existing claim: an open pull request that links one of the issues, or a branch for it (`gh pr list --state open --search "<N>"`, `git ls-remote --heads origin`). If one exists, stop and report it.
4. `git fetch origin main` and create the branch from `origin/main`. When the session designates a branch to work on, use that one. Otherwise name it `squad/issue-<N>-<slug>` for one issue and `squad/issues-<a>-<b>-<slug>` for several, in the prompt's order; `<slug>` is at most four lower-kebab-case words from the issue title, or from what the issues share.
5. Write `squad/work/<slug>/00-lead.md`, commit it, and push the branch (`git push -u origin <branch>`):

```markdown
Role: lead
Commit: <sha>
Verdict: running

## Issues
<per issue: number, title, the issues it depends on and their state, and the maintainer's clarifications from its comments, summarized in English>

## Maintainer answers
<each question asked and its answer, summarized>

## Decisions
| Decision | Reason | Source |
|---|---|---|

## Follow-up candidates
<each candidate, the handover that names it, and once decided: `issue #<N>`, `pull request`, or `dropped`>

## Next step
<the stage that runs next, or what the run waits for>
```

Keep `00-lead.md` current through the run: write every answer, decision, follow-up candidate, and the next step down when it arises, and commit it with the stage it belongs to. A new session or a compacted context then loses nothing: re-read `00-lead.md` and the latest handovers before acting.

## 2. Spawning roles

Spawn each role as a subagent by its agent ID (`planner`, `plan-reviewer`, `implementer`, `reviewer`) and wait for its result before you continue. Its prompt names:

- the issue numbers and the slug;
- the role file `squad/roles/<role>.md`;
- the handovers to read, by path, and the path of the handover to write;
- in a revision or repair round, what is asked of it.

The prompt never carries your own idea of the solution, a suspected cause, or the verdict you hope for. Never paste a handover into a prompt; name its path.

Read a handover for its verdict and for what you have to route or decide, not for the detail the next role reads itself. Push after every stage. Restart a role that errors or returns no handover at most once; then stop and report what blocked it. When roles cannot be spawned at all, stop and report; never perform a role yourself.

**Fresh or continued.** The plan reviewer and the reviewer always run as fresh agents: their value is an unanchored read. The planner and the implementer may be continued once per stage for a small follow-up in the area they just worked on, such as a maintainer answer or a single correction. A revision or a repair round with several findings goes to a fresh agent that reads the handovers.

## 3. Plan

1. Spawn the planner.
2. When its handover lists open questions, ask them in one chat message, each with the planner's options, their consequences, and its recommendation, and wait for the answer. Record the answers under `Maintainer answers` and have the planner fold them into a new plan handover. When the plan lists none, do not stop.
3. Spawn the plan reviewer on the latest plan.
   - `approve` — continue with section 4. Its notes are optional: route them to the planner only when they are worth a revision.
   - `revise` — have the planner write a new plan handover that addresses every blocking finding, then spawn a fresh plan reviewer on it. At most two revisions; when the plan still does not pass, ask the maintainer, naming the open findings.
   - A question the plan reviewer lists under `Maintainer questions` is asked like an open question of the plan, before the revision.

When you disagree with a finding, record why under `Decisions` and do not route it.

## 4. Implement

Spawn the implementer with the latest plan and its review.

- `done` — continue with section 5.
- `plan deviation` — decide it when it is internal, record it under `Decisions`, and send the decision to the implementer. When it touches what [*What reaches the maintainer*](README.md#what-reaches-the-maintainer) lists, ask the maintainer first.
- `blocked` — ask the maintainer, with what blocked it.

## 5. Review

1. `git fetch origin main`. When the branch is behind, merge `origin/main` into it; never rebase. A conflict outside `squad/work/` is resolved by the implementer.
2. Spawn a fresh reviewer and give it the head SHA.
   - `pass` — continue with section 6. Its notes are optional: route them to the implementer as a repair only when they are worth one.
   - `findings` — collect every blocking finding into one worklist. A finding outside the run's scope becomes a follow-up candidate; send every other one to the implementer as a repair round, then spawn a fresh reviewer on the repair. At most three repair rounds; when blocking findings remain, ask the maintainer, naming them.
   - `state mismatch` — fix the state (push, merge, or name the right SHA) and spawn a fresh reviewer; this does not use up a repair round.

A finding the implementer marks as `disputed` is yours to decide, unless it touches what [*What reaches the maintainer*](README.md#what-reaches-the-maintainer) lists.

## 6. Follow-ups

When `Follow-up candidates` in `00-lead.md` holds entries, present them to the maintainer in one chat message: for each, what it is, where it was found, and your recommendation. The maintainer decides per candidate: create an issue, mention it in the pull request only, or drop it. Wait for the answer and record it.

Create each approved issue with `gh issue create`: self-contained, in the structure of the existing issues (Context, Scope, Acceptance criteria, References), with the labels and milestone the maintainer names or that fit the existing ones. Skip this section when there are no candidates.

## 7. Publish

1. Delete `squad/work/<slug>/` in one commit and push.
2. Open the pull request against `main` with `gh pr create`, its body following [`.github/pull_request_template.md`](../.github/pull_request_template.md):
   - a fresh title that describes the change, never the issue title or a placeholder;
   - `Summary` states what changes for a user or caller;
   - `Linked issues` holds one `Closes #<N>` line per issue;
   - `Review notes` holds only what a reviewer needs: a departure from an issue's text, a decision the maintainer could reasonably overrule, a check that did not run locally, such as the integration tests without Docker;
   - `Follow-up work` lists the created issues and the candidates the maintainer chose to mention;
   - delete the optional sections that have nothing to say.

   The body never mentions the squad, its roles, rounds, or handovers, and lists no executed tests.
3. Report the pull request's URL. The run ends here. A change the maintainer asks for later in the chat is handled like a repair round, with its handovers in a fresh `squad/work/<slug>/` that is deleted again before the push.

## Never

- Write the plan, a test, production code, or documentation, or perform a role.
- Hand a role your intended solution, a suspected cause, or the verdict you hope for.
- Ask the maintainer an internal question, or decide yourself what [*What reaches the maintainer*](README.md#what-reaches-the-maintainer) sends there.
- Open the pull request while the reviewer reports blocking findings.
- Create an issue the maintainer did not approve.
- Push to `main`.
