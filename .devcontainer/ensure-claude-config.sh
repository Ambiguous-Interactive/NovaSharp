#!/usr/bin/env bash
# Keep the persisted Claude Code state volume usable by the current runtime user.
#
# Docker copies the image seed's owner and mode only into an empty named volume.
# After the host UID changes (updateRemoteUserUID), an existing volume keeps the
# previous owner and mode 0700, which locks Claude Code out of its login,
# settings, and memory. The volume belongs to this checkout's devcontainer, so
# handing it to the current runtime user does not expose another user's state.

set -euo pipefail

config_dir="${CLAUDE_CONFIG_DIR:-${HOME:?HOME must be set}/.claude}"

error() {
    printf '[devcontainer:claude] ERROR: %s\n' "$*" >&2
}

recovery_message() {
    local quoted
    quoted="$(printf '%q' "${config_dir}")"
    printf '[devcontainer:claude] Claude Code cannot use %s.\n' "${config_dir}" >&2
    printf '[devcontainer:claude] Repair it as root: chmod -R u+rwX %s && chown -R %s:%s %s && chmod 700 %s\n' \
        "${quoted}" "$(id -u)" "$(id -g)" "${quoted}" "${quoted}" >&2
    printf '[devcontainer:claude] Or discard the state: remove this container, then\n' >&2
    printf '[devcontainer:claude]   docker volume rm novasharp-claude-config-<devcontainer-id>\n' >&2
    printf '[devcontainer:claude] See .devcontainer/README.md, "Claude Code state volume".\n' >&2
}

case "${config_dir}" in
    /*) ;;
    *)
        error "refusing to repair a relative path: ${config_dir}"
        exit 1
        ;;
esac

if [ -L "${config_dir}" ]; then
    error "${config_dir} must not be a symbolic link."
    exit 1
fi

if [ -e "${config_dir}" ] && [ ! -d "${config_dir}" ]; then
    error "${config_dir} must be a directory."
    recovery_message
    exit 1
fi

state_is_usable() {
    [ -d "${config_dir}" ] && [ -O "${config_dir}" ] || return 1
    [ "$(stat -c %a "${config_dir}")" = "700" ] || return 1
    # Any entry the runtime user does not own blocks Claude Code, as does a
    # file or directory it cannot read and rewrite, or a directory it cannot
    # enter. Symlinks are skipped: access checks follow them, and a dangling
    # link is not a permission problem.
    local blocked
    blocked="$(find "${config_dir}" \( ! -user "$(id -u)" -o \( ! -type l \( ! -readable -o ! -writable \
        -o \( -type d ! -executable \) \) \) \) -print -quit 2>/dev/null)" || return 1
    [ -z "${blocked}" ]
}

# The state holds credentials and transcripts. Its owner can make it private
# without privilege, so the common case never needs sudo.
if [ -d "${config_dir}" ] && [ -O "${config_dir}" ] \
    && [ "$(stat -c %a "${config_dir}")" != "700" ]; then
    chmod 700 "${config_dir}"
    printf '[devcontainer:claude] Restricted %s to mode 0700.\n' "${config_dir}"
fi

if state_is_usable; then
    exit 0
fi

# A missing directory under a writable HOME needs no privilege.
if [ ! -e "${config_dir}" ]; then
    if (umask 077 && mkdir -p "${config_dir}") 2>/dev/null && state_is_usable; then
        exit 0
    fi
fi

if [ "$(id -u)" = "0" ]; then
    elevate() { "$@"; }
else
    if ! command -v sudo >/dev/null 2>&1; then
        error "${config_dir} is not usable and sudo is unavailable."
        recovery_message
        exit 1
    fi
    if ! sudo -n true >/dev/null 2>&1; then
        error "${config_dir} is not usable and passwordless sudo is unavailable."
        recovery_message
        exit 1
    fi
    elevate() { sudo -n "$@"; }
fi

# Restore owner access first so the recursive chown can traverse every entry;
# the owner bits then carry over to the runtime user.
if ! elevate mkdir -p "${config_dir}" \
    || ! elevate chmod -R u+rwX "${config_dir}" \
    || ! elevate chown -R "$(id -u):$(id -g)" "${config_dir}" \
    || ! elevate chmod 700 "${config_dir}"; then
    recovery_message
    exit 1
fi

if ! state_is_usable; then
    recovery_message
    exit 1
fi

printf '[devcontainer:claude] Repaired ownership of %s for uid %s.\n' \
    "${config_dir}" "$(id -u)"
