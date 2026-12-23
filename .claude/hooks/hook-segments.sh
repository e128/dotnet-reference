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

# Skip the wrapper words and VAR=value prefixes in front of a command.
# Sets HOOK_INDEX to the index of the real command word in the token list.
hook_skip_wrappers() {
    local -a t=("$@")
    local i=0
    while [ $i -lt ${#t[@]} ]; do
        case "${t[$i]}" in
            sudo | time | nohup | exec | builtin | eval | busybox) i=$((i + 1)) ;;
            command)
                i=$((i + 1))
                case "${t[$i]:-}" in
                    -p | -v | -V | --) i=$((i + 1)) ;;
                esac
                ;;
            env)
                i=$((i + 1))
                while [ $i -lt ${#t[@]} ]; do
                    case "${t[$i]}" in
                        -u | -C | -S) i=$((i + 2)) ;;
                        -* | *=*) i=$((i + 1)) ;;
                        *) break ;;
                    esac
                done
                ;;
            timeout)
                i=$((i + 1))
                while [ $i -lt ${#t[@]} ]; do
                    case "${t[$i]}" in
                        -s | -k) i=$((i + 2)) ;;
                        -*) i=$((i + 1)) ;;
                        *) break ;;
                    esac
                done
                [ $i -lt ${#t[@]} ] && i=$((i + 1))
                ;;
            nice | ionice | stdbuf)
                i=$((i + 1))
                while [ $i -lt ${#t[@]} ]; do
                    case "${t[$i]}" in
                        -n | -p | -i | -o | -e) i=$((i + 2)) ;;
                        -*) i=$((i + 1)) ;;
                        *) break ;;
                    esac
                done
                ;;
            *=*) i=$((i + 1)) ;;
            *) break ;;
        esac
    done
    export HOOK_INDEX=$i
}
