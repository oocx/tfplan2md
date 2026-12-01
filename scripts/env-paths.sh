#!/usr/bin/env bash
# Shared non-login PATH bootstrap for workflow, UAT, and test scripts. Sourced, not executed.
#
# Non-login shells used by AI agents often omit user tool directories or place
# /usr/bin before ~/.dotnet (causing /usr/bin/dotnet 10 to shadow ~/.dotnet 11).
# Prepend directories in priority order so ~/.dotnet wins and jq/gh/az/ast-grep/rtk resolve.

ADDED_PATHS=()
_home="${HOME:-}"
_candidate_dirs=(
    "/opt/homebrew/bin"
    "/home/linuxbrew/.linuxbrew/bin"
)
if [ -n "$_home" ]; then
    _candidate_dirs=(
        "$_home/.dotnet"
        "/opt/homebrew/bin"
        "/home/linuxbrew/.linuxbrew/bin"
        "$_home/.local/bin"
        "$_home/.cargo/bin"
    )
fi

# Iterate in reverse so the first entry ($_home/.dotnet) ends up first in PATH.
for (( _i=${#_candidate_dirs[@]}-1; _i>=0; _i-- )); do
    _tool_dir="${_candidate_dirs[$_i]}"
    [ -d "$_tool_dir" ] || continue
    if [[ ":$PATH:" != *":$_tool_dir:"* ]]; then
        PATH="$_tool_dir${PATH:+:$PATH}"
        ADDED_PATHS+=("$_tool_dir")
    elif [ -n "$_home" ] && [ "$_tool_dir" = "$_home/.dotnet" ]; then
        case ":$PATH:" in
            *":/usr/bin:"*":$_tool_dir:"*)
                PATH=":$PATH:"
                PATH="${PATH//:$_tool_dir:/:}"
                PATH="${PATH#:}"
                PATH="${PATH%:}"
                PATH="$_tool_dir${PATH:+:$PATH}"
                ;;
        esac
    fi
done

unset _i _tool_dir _candidate_dirs _home
export PATH
