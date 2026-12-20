@AGENTS.md

# Tsundoku – Claude-specific notes

Everything above is imported from `AGENTS.md`, which holds the repository instructions for every agent. This file adds only what applies to Claude Code.

## Environment

Claude runs in a Linux cloud sandbox that is fresh on every session. The .NET 11 SDK is not pre-installed there.

The `SessionStart` hook in `.claude/settings.json` runs `scripts/setup-cloud-env.sh`, which:

- installs the SDK channel pinned in `global.json` into `$HOME/.dotnet` with `dotnet-install.sh` if no compatible SDK is available,
- persists `DOTNET_ROOT` and `PATH` for the session through `CLAUDE_ENV_FILE`,
- runs `dotnet tool restore` when a tool manifest (`.config/dotnet-tools.json` or `dotnet-tools.json`) exists.

The script is idempotent and only downloads the SDK when it is missing. It does nothing outside cloud sessions (`CLAUDE_CODE_REMOTE` is not `true`). If `dotnet` is not found in a session, run `bash scripts/setup-cloud-env.sh` manually and check its output. The script's tests run with `bash scripts/tests/setup-cloud-env.test.sh`.

### Network allowlist

The cloud environment must allow the required hosts below. With **Limited** network access and **Allow package managers** checked, add the ones not covered by the default allowlist under **Allowed domains**:

| Host | Purpose | Required | In default allowlist |
| --- | --- | --- | --- |
| `dot.net` | `dotnet-install.sh` | yes | yes |
| `builds.dotnet.microsoft.com` | `dotnet-install.sh` (redirect target), SDK version lookup and SDK archives | yes | no |
| `api.nuget.org` | NuGet packages and .NET tools | yes | yes |
| `aka.ms` | Preferred lookup of the latest SDK in the channel; `dotnet-install.sh` falls back to `builds.dotnet.microsoft.com` | no | no |
| `ci.dot.net` | Fallback SDK feed | no | no |

### Tests

Docker is not expected to be available in the sandbox, so run only the tests without the `Category=Integration` trait there. Integration tests run in CI.

```shell
dotnet test -c Release --filter "Category!=Integration"
```

## GitHub

Use the GitHub CLI (`gh`) for issues and pull requests. Read the issue, including its acceptance criteria and the concept sections it references, before starting. Open the pull request against `main` with `Closes #<issue>` in the description.

## The squad

Start a run with `/squad <issue>` or `/squad <issue> <issue> ...`; the session agent becomes the lead and follows [`squad/lead.md`](squad/lead.md). The roles are subagents under `.claude/agents/`, each of which sets model, effort and tools and points at `squad/roles/<role>.md`. Spawn a role by its `subagent_type` without a model argument, so re-tuning a role stays a frontmatter change. Continue an agent with `SendMessage` where `squad/lead.md` allows it; otherwise spawn a fresh one.

When the conversation is compacted during a run, keep the run's slug, issue numbers, branch, the path `squad/work/<slug>/00-lead.md`, and the last finished and the next step. After a compaction, re-read `00-lead.md` and the latest handovers before acting.
