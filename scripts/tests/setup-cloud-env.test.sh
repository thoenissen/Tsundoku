#!/usr/bin/env bash
#
# Tests for scripts/setup-cloud-env.sh.
#
# curl, the .NET install script and dotnet are replaced by stubs, so the tests run offline and never
# touch a real SDK installation. Every test runs in its own temporary sandbox.
#
# Usage: bash scripts/tests/setup-cloud-env.test.sh

set -uo pipefail

script_under_test="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/setup-cloud-env.sh"
sandbox=""
output=""
status=0

# Creates a sandbox with a copy of the script, a repository skeleton and the stubs.
create_sandbox() {
    sandbox="$(mktemp -d)"

    mkdir -p "$sandbox/repo/scripts" "$sandbox/repo/.config" "$sandbox/home" "$sandbox/bin" "$sandbox/stubs"
    cp "$script_under_test" "$sandbox/repo/scripts/setup-cloud-env.sh"
    write_global_json "11.0.100"
    echo '{ "version": 1, "isRoot": true, "tools": {} }' > "$sandbox/repo/.config/dotnet-tools.json"
    touch "$sandbox/calls.log"

    # dotnet as provided by a successful installation.
    cat > "$sandbox/stubs/dotnet-compatible" << 'EOF'
#!/usr/bin/env bash
case "$1" in
    --version) echo "11.0.101" ;;
    tool) echo "dotnet tool $2 in $(pwd)" >> "$STUB_LOG" ;;
esac
EOF

    # dotnet whose SDKs do not satisfy global.json.
    cat > "$sandbox/stubs/dotnet-incompatible" << 'EOF'
#!/usr/bin/env bash
echo "A compatible .NET SDK was not found." >&2
exit 145
EOF

    # dotnet-install.sh: records the call and puts a dotnet stub into the install directory.
    cat > "$sandbox/stubs/dotnet-install.sh" << 'EOF'
#!/usr/bin/env bash
install_dir=""
channel=""
while [ $# -gt 0 ]; do
    case "$1" in
        --install-dir) install_dir="$2"; shift 2 ;;
        --channel) channel="$2"; shift 2 ;;
        *) shift ;;
    esac
done
echo "dotnet-install --channel $channel --install-dir $install_dir" >> "$STUB_LOG"
mkdir -p "$install_dir"
cp "$STUB_DIR/${STUB_INSTALLED_DOTNET:-dotnet-compatible}" "$install_dir/dotnet"
chmod +x "$install_dir/dotnet"
EOF

    # curl: records the call and serves the dotnet-install.sh stub.
    cat > "$sandbox/bin/curl" << 'EOF'
#!/usr/bin/env bash
target=""
url=""
while [ $# -gt 0 ]; do
    case "$1" in
        -o) target="$2"; shift 2 ;;
        -*) shift ;;
        *) url="$1"; shift ;;
    esac
done
echo "curl $url" >> "$STUB_LOG"
cp "$STUB_DIR/dotnet-install.sh" "$target"
EOF

    # The dotnet on the system PATH has no compatible SDK unless a test replaces it.
    cp "$sandbox/stubs/dotnet-incompatible" "$sandbox/bin/dotnet"

    chmod +x "$sandbox/bin/"* "$sandbox/stubs/"*
}

remove_sandbox() {
    rm -rf "$sandbox"
}

write_global_json() {
    printf '{\n  "sdk": {\n    "version": "%s",\n    "rollForward": "latestFeature"\n  }\n}\n' "$1" > "$sandbox/repo/global.json"
}

# Runs the script inside the sandbox as a cloud session would. Extra environment assignments can be
# passed as arguments. Sets $output (stdout) and $status (exit code).
run_setup() {
    if output="$(env -u DOTNET_INSTALL_DIR -u DOTNET_ROOT \
        HOME="$sandbox/home" \
        PATH="$sandbox/bin:/usr/bin:/bin" \
        CLAUDE_CODE_REMOTE=true \
        CLAUDE_ENV_FILE="$sandbox/claude-env.sh" \
        STUB_LOG="$sandbox/calls.log" \
        STUB_DIR="$sandbox/stubs" \
        "$@" \
        bash "$sandbox/repo/scripts/setup-cloud-env.sh" 2> "$sandbox/stderr.log")"; then
        status=0
    else
        status=$?
    fi
}

fail() {
    echo "    $*"
    echo "    --- calls.log ---"
    sed 's/^/    /' "$sandbox/calls.log"
    echo "    --- stderr ---"
    sed 's/^/    /' "$sandbox/stderr.log" 2> /dev/null
    exit 1
}

assert_equals() {
    if [ "$1" != "$2" ]; then
        fail "$3: expected '$1', got '$2'"
    fi
}

# Prints how many lines of a file are exactly equal to the given line.
count_lines() {
    if [ -f "$2" ]; then
        grep -cxF -- "$1" "$2"
    else
        echo 0
    fi
}

# Prints how many lines of a file start with the given prefix.
count_prefixed() {
    if [ -f "$2" ]; then
        grep -c "^$1" "$2"
    else
        echo 0
    fi
}

test_installs_sdk_when_missing() {
    run_setup

    assert_equals 0 "$status" "exit code"
    assert_equals 1 "$(count_lines "curl https://dot.net/v1/dotnet-install.sh" "$sandbox/calls.log")" "install script downloads"
    assert_equals 1 "$(count_lines "dotnet-install --channel 11.0 --install-dir $sandbox/home/.dotnet" "$sandbox/calls.log")" "SDK installations"
    assert_equals 1 "$(count_lines "dotnet tool restore in $sandbox/repo" "$sandbox/calls.log")" "tool restores"
    assert_equals 1 "$(count_lines "export DOTNET_ROOT=\"$sandbox/home/.dotnet\"" "$sandbox/claude-env.sh")" "DOTNET_ROOT export"
    assert_equals 1 "$(count_lines "export PATH=\"$sandbox/home/.dotnet:\$PATH\"" "$sandbox/claude-env.sh")" "PATH export"
    assert_equals ".NET SDK 11.0.101 is ready ($sandbox/home/.dotnet/dotnet)." "$output" "summary"
}

test_second_run_does_not_reinstall_sdk() {
    run_setup
    run_setup

    assert_equals 0 "$status" "exit code"
    assert_equals 1 "$(count_prefixed "curl " "$sandbox/calls.log")" "install script downloads"
    assert_equals 1 "$(count_prefixed "dotnet-install " "$sandbox/calls.log")" "SDK installations"
    assert_equals 2 "$(count_prefixed "dotnet tool restore " "$sandbox/calls.log")" "tool restores"
    assert_equals 1 "$(count_prefixed "export DOTNET_ROOT=" "$sandbox/claude-env.sh")" "DOTNET_ROOT exports"
    assert_equals 1 "$(count_prefixed "export PATH=" "$sandbox/claude-env.sh")" "PATH exports"
}

test_honors_dotnet_install_dir() {
    run_setup DOTNET_INSTALL_DIR="$sandbox/custom-dotnet"

    assert_equals 0 "$status" "exit code"
    assert_equals 1 "$(count_lines "dotnet-install --channel 11.0 --install-dir $sandbox/custom-dotnet" "$sandbox/calls.log")" "SDK installations"
    assert_equals 1 "$(count_lines "export DOTNET_ROOT=\"$sandbox/custom-dotnet\"" "$sandbox/claude-env.sh")" "DOTNET_ROOT export"
}

test_uses_channel_from_global_json() {
    write_global_json "12.0.100-preview.1.26001.1"

    run_setup

    assert_equals 0 "$status" "exit code"
    assert_equals 1 "$(count_prefixed "dotnet-install --channel 12.0 " "$sandbox/calls.log")" "SDK installations"
}

test_uses_compatible_sdk_from_path() {
    cp "$sandbox/stubs/dotnet-compatible" "$sandbox/bin/dotnet"

    run_setup

    assert_equals 0 "$status" "exit code"
    assert_equals 0 "$(count_prefixed "curl " "$sandbox/calls.log")" "install script downloads"
    assert_equals 0 "$(count_prefixed "dotnet-install " "$sandbox/calls.log")" "SDK installations"
    assert_equals 1 "$(count_prefixed "dotnet tool restore " "$sandbox/calls.log")" "tool restores"
    assert_equals 0 "$(count_prefixed "export " "$sandbox/claude-env.sh")" "exports"
}

test_skips_tool_restore_without_manifest() {
    rm "$sandbox/repo/.config/dotnet-tools.json"

    run_setup

    assert_equals 0 "$status" "exit code"
    assert_equals 1 "$(count_prefixed "dotnet-install " "$sandbox/calls.log")" "SDK installations"
    assert_equals 0 "$(count_prefixed "dotnet tool " "$sandbox/calls.log")" "tool restores"
}

test_restores_tools_with_manifest_in_repository_root() {
    mv "$sandbox/repo/.config/dotnet-tools.json" "$sandbox/repo/dotnet-tools.json"

    run_setup

    assert_equals 0 "$status" "exit code"
    assert_equals 1 "$(count_lines "dotnet tool restore in $sandbox/repo" "$sandbox/calls.log")" "tool restores"
}

test_works_without_claude_env_file() {
    run_setup CLAUDE_ENV_FILE=

    assert_equals 0 "$status" "exit code"
    assert_equals 1 "$(count_prefixed "dotnet-install " "$sandbox/calls.log")" "SDK installations"
    assert_equals 1 "$(count_prefixed "dotnet tool restore " "$sandbox/calls.log")" "tool restores"
}

test_fails_when_installed_sdk_is_incompatible() {
    run_setup STUB_INSTALLED_DOTNET=dotnet-incompatible

    assert_equals 1 "$status" "exit code"
    assert_equals 0 "$(count_prefixed "dotnet tool " "$sandbox/calls.log")" "tool restores"
    assert_equals 0 "$(count_prefixed "export " "$sandbox/claude-env.sh")" "exports"
}

test_does_nothing_outside_cloud_session() {
    run_setup CLAUDE_CODE_REMOTE=

    assert_equals 0 "$status" "exit code"
    assert_equals 0 "$(wc -l < "$sandbox/calls.log" | tr -d ' ')" "stub calls"
    assert_equals 0 "$(count_prefixed "export " "$sandbox/claude-env.sh")" "exports"
    assert_equals "" "$output" "summary"
}

failures=0
tests=0

for test_name in $(declare -F | awk '{ print $3 }' | grep '^test_'); do
    tests=$((tests + 1))
    create_sandbox

    if (set -u; "$test_name"); then
        echo "PASS $test_name"
    else
        echo "FAIL $test_name"
        failures=$((failures + 1))
    fi

    remove_sandbox
done

echo "$((tests - failures)) of $tests tests passed."

if [ "$failures" -gt 0 ]; then
    exit 1
fi
