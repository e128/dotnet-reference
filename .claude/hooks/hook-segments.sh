#!/usr/bin/env bash
# Shared command splitter for the PreToolUse guard hooks.
# Prints one shell segment per line, so a chained command is checked part by part.

hook_segments() {
    local text=$1
    local current=''
    local quote=''
    local char
    local i

    for ((i = 0; i < ${#text}; i++)); do
        char=${text:i:1}
        if [ -n "$quote" ]; then
            if [ "$char" = "$quote" ]; then
                quote=''
            fi
            current+=$char
            continue
        fi

        case "$char" in
            "'" | '"')
                quote=$char
                current+=$char
                ;;
            ';' | '|' | '&' | '(' | ')')
                printf '%s\n' "$current"
                current=''
                ;;
            *)
                current+=$char
                ;;
        esac
    done

    printf '%s\n' "$current"
}
