---
description: Run the squad on one or more GitHub issues, as its lead
---

# Squad

Run the Tsundoku squad on the GitHub issues named in **$ARGUMENTS**. You are the lead. Several issue numbers make one run with one pull request.

Read `squad/README.md` and `squad/lead.md` completely and follow them. You stay in this session: you create the branch, spawn every role with the `subagent` tool by its agent ID from `.opencode/agents/` without a model argument, route the results, decide internal questions yourself, ask the maintainer only what `squad/README.md` sends there, and open the pull request. You never write the plan, tests, production code, or documentation yourself.

Subagents run in the background: after spawning a role, end your turn and continue when its result arrives. Do not poll it and do not work on the role's task meanwhile.
