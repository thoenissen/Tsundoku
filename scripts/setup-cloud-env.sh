#!/usr/bin/env bash
#
# Prepares a Claude Code cloud session for working on Tsundoku.
#
# - Installs the .NET SDK channel pinned in global.json into DOTNET_INSTALL_DIR (default:
#   $HOME/.dotnet) when no compatible SDK is available.
# - Persists DOTNET_ROOT and PATH for the rest of the session through CLAUDE_ENV_FILE.
# - Restores the local .NET tools when a tool manifest exists in the repository root.
#
# The script is idempotent: when a compatible SDK is already present it does not download
# anything. Outside Claude Code cloud sessions (CLAUDE_CODE_REMOTE is not "true") it does nothing.
#
# Progress is written to stderr; stdout only receives a one-line summary, because Claude Code adds
# the stdout of SessionStart hooks to the session context.

set -euo pipefail

readonly dotnet_install_script_url="https://dot.net/v1/dotnet-install.sh"

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
install_dir="${DOTNET_INSTALL_DIR:-$HOME/.dotnet}"
installer_file=""

trap '[ -z "$installer_file" ] || rm -f "$installer_file"' EXIT

log() {
    echo "setup-cloud-env: $*" >&2
}

# Succeeds when the dotnet found on PATH provides an SDK that satisfies global.json.
has_compatible_sdk() {
    command -v dotnet > /dev/null 2>&1 && (cd "$repo_root" && dotnet --version > /dev/null 2>&1)
}

# Puts the install directory in front of PATH unless it is already there.
use_install_dir() {
    case ":$PATH:" in
        *":$install_dir:"*) ;;
        *) export PATH="$install_dir:$PATH" ;;
    esac
}

# Prints the SDK channel (major.minor) of the SDK version pinned in global.json.
read_sdk_channel() {
    sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([0-9]\{1,\}\.[0-9]\{1,\}\)\..*/\1/p' "$repo_root/global.json" | head -n 1
}

install_sdk() {
    local channel
    channel="$(read_sdk_channel)"

    if [ -z "$channel" ]; then
        log "could not read the SDK version from $repo_root/global.json"
        return 1
    fi

    log "installing the .NET SDK (channel $channel) into $install_dir"

    installer_file="$(mktemp)"
    curl -fsSL --retry 3 -o "$installer_file" "$dotnet_install_script_url"
    bash "$installer_file" --channel "$channel" --install-dir "$install_dir" --no-path >&2
}

# Appends each given line to CLAUDE_ENV_FILE unless the file already contains it.
persist_env() {
    local line

    if [ -z "${CLAUDE_ENV_FILE:-}" ]; then
        return 0
    fi

    for line in "$@"; do
        if [ ! -f "$CLAUDE_ENV_FILE" ] || ! grep -qxF -- "$line" "$CLAUDE_ENV_FILE"; then
            echo "$line" >> "$CLAUDE_ENV_FILE"
        fi
    done
}

if [ "${CLAUDE_CODE_REMOTE:-}" != "true" ]; then
    log "not running in a Claude Code cloud session, nothing to do"
    exit 0
fi

if [ -x "$install_dir/dotnet" ]; then
    use_install_dir
fi

if ! has_compatible_sdk; then
    install_sdk
    use_install_dir

    if ! has_compatible_sdk; then
        log "the installed .NET SDK does not satisfy $repo_root/global.json"
        exit 1
    fi
fi

if [ "$(command -v dotnet)" = "$install_dir/dotnet" ]; then
    export DOTNET_ROOT="$install_dir"
    persist_env "export DOTNET_ROOT=\"$install_dir\"" "export PATH=\"$install_dir:\$PATH\""
fi

if [ -f "$repo_root/.config/dotnet-tools.json" ] || [ -f "$repo_root/dotnet-tools.json" ]; then
    (cd "$repo_root" && dotnet tool restore) >&2
fi

echo ".NET SDK $(cd "$repo_root" && dotnet --version) is ready ($(command -v dotnet))."
