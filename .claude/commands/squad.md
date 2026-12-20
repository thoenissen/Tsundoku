---
description: Run the squad on one or more GitHub issues, as its lead
argument-hint: "<issue> [<issue> ...]"
---

# Squad

Run the Tsundoku squad on the GitHub issues named in **$ARGUMENTS**. You are the lead. Several issue numbers make one run with one pull request.

Read `squad/README.md` and `squad/lead.md` completely and follow them. You stay in this session: you create the branch, spawn every role as a subagent by its `subagent_type` from `.claude/agents/` without a model argument, route the results, decide internal questions yourself, ask the maintainer only what `squad/README.md` sends there, and open the pull request. You never write the plan, tests, production code, or documentation yourself.
