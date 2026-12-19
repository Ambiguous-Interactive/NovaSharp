#!/usr/bin/env bash
# Filter and validate host-side credentials before Docker consumes .mcp.env.

set +x
set -euo pipefail

workspace_dir="${1:-$(pwd -P)}"
env_file="${workspace_dir}/.env.local"
devcontainer_dir="${workspace_dir}/.devcontainer"
generated_env_file="${devcontainer_dir}/.mcp.env"
generated_key_file="${devcontainer_dir}/.mcp.env.deepseek"
generated_model_file="${devcontainer_dir}/.mcp.env.deepseek-model"
temporary_env_file=""
temporary_key_file=""
temporary_model_file=""
lock_directory="${devcontainer_dir}/.mcp.env.lock"
lock_held=0
readonly deepseek_model="deepseek-coding-plan/deepseek-flash"

fail() {
    printf '[devcontainer:mcp] ERROR: %s\n' "$*" >&2
    exit 1
}

release_publish_lock() {
    if [ "${lock_held}" = "1" ]; then
        rm -f -- "${lock_directory}/owner.pid"
        rmdir -- "${lock_directory}" 2>/dev/null || true
        lock_held=0
    fi
}

cleanup_temporary_file() {
    local path
    for path in "${temporary_env_file}" "${temporary_key_file}" "${temporary_model_file}"; do
        if [ -n "${path}" ] && [ -f "${path}" ]; then
            rm -f -- "${path}"
        fi
    done
    release_publish_lock
}

acquire_publish_lock() {
    local attempts=0 owner
    while true; do
        if [ -L "${lock_directory}" ]; then
            fail "Refusing to use a symlinked .devcontainer/.mcp.env.lock."
        fi
        if [ -e "${lock_directory}" ] && [ ! -d "${lock_directory}" ]; then
            fail ".devcontainer/.mcp.env.lock must be a directory."
        fi
        if mkdir -- "${lock_directory}" 2>/dev/null; then
            lock_held=1
            printf '%s\n' "$$" >"${lock_directory}/owner.pid"
            return
        fi
        if [ -d "${lock_directory}" ] && [ ! -L "${lock_directory}" ]; then
            owner=""
            if [ -f "${lock_directory}/owner.pid" ] && [ ! -L "${lock_directory}/owner.pid" ]; then
                read -r owner <"${lock_directory}/owner.pid" || true
            fi
            if [ -n "${owner}" ] && ! kill -0 "${owner}" 2>/dev/null; then
                rm -f -- "${lock_directory}/owner.pid"
                rmdir -- "${lock_directory}" 2>/dev/null || true
                continue
            fi
        fi
        attempts=$((attempts + 1))
        if [ "${attempts}" -ge 300 ]; then
            fail "Timed out waiting for another MCP credential preflight to finish."
        fi
        sleep 0.1
    done
}

protect_posix_file() {
    local path="$1" stat_option mode_format link_format
    case "${OSTYPE}" in
        darwin*|*bsd*) stat_option=-f; mode_format=%Lp; link_format=%l ;;
        *) stat_option=-c; mode_format=%a; link_format=%h ;;
    esac
    [ -O "${path}" ] || fail "Credential file must belong to the current host user."
    [ "$(stat "${stat_option}" "${link_format}" "${path}")" = 1 ] \
        || fail "Refusing to change a multiply-linked credential file."
    chmod 600 "${path}" || fail "Could not restrict credential file permissions."
    [ "$(stat "${stat_option}" "${mode_format}" "${path}")" = 600 ] \
        || fail "Credential filesystem did not enforce mode 0600."
}

[ -d "${workspace_dir}" ] || fail "Workspace directory does not exist."
[ -d "${devcontainer_dir}" ] && [ ! -L "${devcontainer_dir}" ] \
    || fail ".devcontainer must be a real directory inside the workspace."
trap cleanup_temporary_file EXIT
for generated_path in "${generated_env_file}" "${generated_key_file}" "${generated_model_file}"; do
    generated_name="$(basename "${generated_path}")"
    [ ! -L "${generated_path}" ] \
        || fail "Refusing to replace a symlinked .devcontainer/${generated_name}."
    if [ -e "${generated_path}" ] && [ ! -f "${generated_path}" ]; then
        fail ".devcontainer/${generated_name} must be a regular file."
    fi
done
unset generated_name generated_path
# Keep the previous files available to other launches until replacements are
# ready. A failed preflight stops the current launch without changing them.
[ ! -L "${env_file}" ] \
    || fail "Refusing to read a symlinked .env.local."
acquire_publish_lock

# A WSL distro can have both Windows and Linux filesystems. Select the
# permission mechanism by the workspace mount, not simply by the host OS.
windows_path_tool=""
case "${OSTYPE}" in
    msys*|cygwin*) windows_path_tool=cygpath ;;
    linux*)
        if command -v wslpath >/dev/null; then
            workspace_fs="$(findmnt -n -o FSTYPE --target "${workspace_dir}")" \
                || fail "Could not identify the WSL workspace filesystem."
            case "${workspace_fs}" in
                drvfs|9p) windows_path_tool=wslpath ;;
            esac
        fi
        ;;
esac
if [ -n "${windows_path_tool}" ]; then
    acl_script="$(dirname "${BASH_SOURCE[0]}")/mcp-env-windows.ps1"
    windows_helper=(powershell.exe -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass
        -File "$("${windows_path_tool}" -aw "${acl_script}")" -Workspace "$("${windows_path_tool}" -aw "${workspace_dir}")")
    MSYS2_ARG_CONV_EXCL='*' "${windows_helper[@]}" -Action Protect \
        || fail "Could not protect Windows MCP credential paths."
fi

unset github_token zai_token deepseek_token value
github_token=""
zai_token=""
deepseek_token=""
if [ -e "${env_file}" ]; then
    [ -f "${env_file}" ] || fail ".env.local must be a regular file."
    if [ -z "${windows_path_tool}" ]; then
        protect_posix_file "${env_file}"
    fi

    for key in GITHUB_PERSONAL_ACCESS_TOKEN ZAI_API_KEY DEEPSEEK_CODING_PLAN_API_KEY; do
        definition_count="$({ grep -Ec "^${key}=" "${env_file}" || [ "$?" = "1" ]; })"
        case "${definition_count}" in
            0) continue ;;
            1) ;;
            *) fail "${key} must appear at most once in .env.local." ;;
        esac
        value="$(sed -n "s/^${key}=//p" "${env_file}")"
        value="${value%$'\r'}"
        case "${value}" in
            *[[:space:]\"\']*)
                fail "${key} must use Docker env-file syntax without quotes or whitespace."
                ;;
        esac
        case "${key}" in
            GITHUB_PERSONAL_ACCESS_TOKEN) github_token="${value}" ;;
            ZAI_API_KEY) zai_token="${value}" ;;
            DEEPSEEK_CODING_PLAN_API_KEY) deepseek_token="${value}" ;;
        esac
    done
fi

# Docker injects .mcp.env into every container process, so only credentials
# that process-wide consumers require belong there. OpenCode reads the DeepSeek
# key and conditional default model from separate private files instead.
write_filtered_env() {
    if [ -n "${github_token}" ]; then
        printf 'GITHUB_PERSONAL_ACCESS_TOKEN=%s\n' "${github_token}"
    fi
    if [ -n "${zai_token}" ]; then
        printf 'ZAI_API_KEY=%s\n' "${zai_token}"
    fi
}

write_deepseek_key() {
    if [ -n "${deepseek_token}" ]; then
        printf '%s' "${deepseek_token}"
    fi
}

write_deepseek_model() {
    if [ -n "${deepseek_token}" ]; then
        printf '%s' "${deepseek_model}"
    fi
}

if [ -n "${windows_path_tool}" ]; then
    # An EOF alone can mean the producer was interrupted partway through.
    { write_filtered_env && printf '\0'; } | MSYS2_ARG_CONV_EXCL='*' \
        "${windows_helper[@]}" -Action Publish -Target .mcp.env \
        || fail "Could not publish the private Windows MCP environment file."
    { write_deepseek_key && printf '\0'; } | MSYS2_ARG_CONV_EXCL='*' \
        "${windows_helper[@]}" -Action Publish -Target .mcp.env.deepseek \
        || fail "Could not publish the private Windows DeepSeek key file."
    { write_deepseek_model && printf '\0'; } | MSYS2_ARG_CONV_EXCL='*' \
        "${windows_helper[@]}" -Action Publish -Target .mcp.env.deepseek-model \
        || fail "Could not publish the Windows DeepSeek default-model file."
else
    umask 077
    temporary_env_file="$(mktemp "${devcontainer_dir}/.mcp.env.tmp.XXXXXX")" \
        || fail "Could not create the filtered MCP environment file."
    temporary_key_file="$(mktemp "${devcontainer_dir}/.mcp.env.tmp.XXXXXX")" \
        || fail "Could not create the OpenCode DeepSeek key file."
    temporary_model_file="$(mktemp "${devcontainer_dir}/.mcp.env.tmp.XXXXXX")" \
        || fail "Could not create the OpenCode DeepSeek model file."
    protect_posix_file "${temporary_env_file}"
    protect_posix_file "${temporary_key_file}"
    protect_posix_file "${temporary_model_file}"
    write_filtered_env >"${temporary_env_file}"
    write_deepseek_key >"${temporary_key_file}"
    write_deepseek_model >"${temporary_model_file}"
    mv -f "${temporary_env_file}" "${generated_env_file}"
    mv -f "${temporary_key_file}" "${generated_key_file}"
    mv -f "${temporary_model_file}" "${generated_model_file}"
    [ ! -e "${temporary_env_file}" ] && [ -f "${generated_env_file}" ] \
        || fail "Atomic replacement did not create the filtered MCP environment file."
    [ ! -e "${temporary_key_file}" ] && [ -f "${generated_key_file}" ] \
        || fail "Atomic replacement did not create the OpenCode DeepSeek key file."
    [ ! -e "${temporary_model_file}" ] && [ -f "${generated_model_file}" ] \
        || fail "Atomic replacement did not create the OpenCode DeepSeek model file."
fi
release_publish_lock
trap - EXIT
printf '[devcontainer:mcp] Filtered MCP environment generated.\n'
