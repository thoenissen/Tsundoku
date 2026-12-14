@AGENTS.md

# Tsundoku – Claude-specific notes

Everything above is imported from `AGENTS.md`, which holds the repository instructions for every agent. This file adds only what applies to Claude Code.

## Environment

Claude runs in a Linux cloud sandbox that is fresh on every session. The .NET 11 SDK may be missing; a `SessionStart` hook is responsible for installing it into `$HOME/.dotnet` and restoring the local .NET tools.

Docker is not expected to be available in the sandbox, so run only the tests without the `Category=Integration` trait there. Integration tests run in CI.

## GitHub

Use the GitHub CLI (`gh`) for issues and pull requests. Read the issue, including its acceptance criteria and the concept sections it references, before starting. Open the pull request against `main` with `Closes #<issue>` in the description.
