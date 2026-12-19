#!/usr/bin/env bash
# Filter and validate host-side credentials before Docker and OpenCode consume them.

set +x
set -euo pipefail

# The Python and Perl lock fallbacks re-execute this script with sentinel
# arguments identifying the locked descriptor and the tool that verified it.
# An ambient environment variable must never be treated as proof of lock
# ownership, and the descriptor itself is re-verified against the lock file.
inherited_lock_fd=""
inherited_lock_via=""
case "${1:-}" in
    --novasharp-lock-fd=*)
        inherited_lock_fd="${1#--novasharp-lock-fd=}"
        shift
        ;;
esac
case "${1:-}" in
    --novasharp-lock-via=*)
        inherited_lock_via="${1#--novasharp-lock-via=}"
        shift
        ;;
esac
unset NOVASHARP_MCP_LOCK_FD

workspace_dir="${1:-$(pwd -P)}"
env_file="${workspace_dir}/.env.local"
devcontainer_dir="${workspace_dir}/.devcontainer"
opencode_dir="${workspace_dir}/.opencode"
generated_env_file="${devcontainer_dir}/.mcp.env"
generated_opencode_file="${opencode_dir}/opencode.json"
lock_file="${devcontainer_dir}/.mcp.env.lock"
temporary_env_file=""
temporary_opencode_file=""
backup_env_file=""
backup_opencode_file=""
legacy_deepseek_backup=""
legacy_model_backup=""
source_snapshot_file=""
# An exported previous_* variable in the invoking environment would keep its
# export attribute through assignment and leak the assigned credential to
# child utilities such as mktemp and chmod, so drop any inherited copies
# before either platform's flow assigns tokens to them.
unset previous_github previous_zai previous_deepseek \
    windows_previous_github windows_previous_zai windows_previous_deepseek
commit_active=0
had_env_file=0
had_opencode_file=0
lock_held=0
readonly deepseek_model="deepseek-coding-plan/deepseek-flash"

fail() {
    printf '[devcontainer:mcp] ERROR: %s\n' "$*" >&2
    exit 1
}

# A failed or interrupted commit restores the previous snapshot instead of
# publishing a model that selects DeepSeek without its credential (or vice
# versa). Backups live in the destination directories so restoration is also an
# atomic rename on the same filesystem. A staged file that still exists was
# never renamed, so only its removal is pending; a missing staged file means its
# rename completed and the previous snapshot must come back. A backup whose
# restore fails is kept on disk and reported so the operator can recover the
# previous file. Superseded legacy files are removed only after staging a copy,
# and a failed publish puts the copies back.
stage_legacy_copy() {
    local legacy_path="$1" backup_var="$2" backup
    if [ ! -e "${legacy_path}" ]; then
        return 0
    fi
    backup="$(mktemp "${devcontainer_dir}/.mcp.env.legacy.XXXXXX")" \
        || fail "Could not stage the superseded $(basename "${legacy_path}")."
    # Register the path before any credential bytes are copied so an
    # interrupted cp cannot leave an untracked private copy behind.
    printf -v "${backup_var}" '%s' "${backup}"
    protect_posix_file "${backup}"
    cp "${legacy_path}" "${backup}" \
        || fail "Could not stage the superseded $(basename "${legacy_path}")."
    chmod 600 "${backup}"
}

restore_legacy_files() {
    local legacy_path backup_var backup
    for backup_var in legacy_deepseek_backup legacy_model_backup; do
        backup="${!backup_var:-}"
        [ -n "${backup}" ] && [ -e "${backup}" ] || continue
        case "${backup_var}" in
            legacy_deepseek_backup) legacy_path="${devcontainer_dir}/.mcp.env.deepseek" ;;
            legacy_model_backup) legacy_path="${devcontainer_dir}/.mcp.env.deepseek-model" ;;
        esac
        if mv -f "${backup}" "${legacy_path}" 2>/dev/null \
            && [ -f "${legacy_path}" ] && [ ! -e "${backup}" ]; then
            printf -v "${backup_var}" '%s' ""
        else
            printf '[devcontainer:mcp] ERROR: Could not restore the superseded legacy file; the previous copy remains at %s.\n' \
                "${backup#"${workspace_dir}/"}" >&2
            printf -v "${backup_var}" '%s' ""
        fi
    done
}

restore_publication() {
    if [ "${commit_active}" != "1" ]; then
        return 0
    fi
    commit_active=0
    restore_legacy_files
    if [ -e "${temporary_opencode_file}" ]; then
        rm -f -- "${temporary_opencode_file}" \
            || printf '[devcontainer:mcp] ERROR: Could not remove the staged OpenCode override at %s.\n' \
                "${temporary_opencode_file#"${workspace_dir}/"}" >&2
    elif [ "${had_opencode_file}" = "1" ] && [ -e "${backup_opencode_file}" ]; then
        if mv -f "${backup_opencode_file}" "${generated_opencode_file}" 2>/dev/null \
            && [ -f "${generated_opencode_file}" ] && [ ! -e "${backup_opencode_file}" ]; then
            backup_opencode_file=""
        else
            printf '[devcontainer:mcp] ERROR: Could not restore the previous OpenCode credential override; the previous snapshot remains at %s.\n' \
                "${backup_opencode_file#"${workspace_dir}/"}" >&2
            backup_opencode_file=""
        fi
    else
        rm -f -- "${generated_opencode_file}" 2>/dev/null \
            || printf '[devcontainer:mcp] ERROR: Could not remove the partially published OpenCode credential override.\n' >&2
    fi
    if [ -e "${temporary_env_file}" ]; then
        rm -f -- "${temporary_env_file}" \
            || printf '[devcontainer:mcp] ERROR: Could not remove the staged MCP environment at %s.\n' \
                "${temporary_env_file#"${workspace_dir}/"}" >&2
    elif [ "${had_env_file}" = "1" ] && [ -e "${backup_env_file}" ]; then
        if mv -f "${backup_env_file}" "${generated_env_file}" 2>/dev/null \
            && [ -f "${generated_env_file}" ] && [ ! -e "${backup_env_file}" ]; then
            backup_env_file=""
        else
            printf '[devcontainer:mcp] ERROR: Could not restore the previous MCP environment snapshot; the previous snapshot remains at %s.\n' \
                "${backup_env_file#"${workspace_dir}/"}" >&2
            backup_env_file=""
        fi
    else
        rm -f -- "${generated_env_file}" 2>/dev/null \
            || printf '[devcontainer:mcp] ERROR: Could not remove the partially published MCP environment.\n' >&2
    fi
}

finish() {
    local status=$?
    local path
    trap '' INT TERM HUP
    restore_publication
    for path in "${temporary_env_file}" "${temporary_opencode_file}" \
        "${backup_env_file}" "${backup_opencode_file}" \
        "${legacy_deepseek_backup}" "${legacy_model_backup}" "${source_snapshot_file}"; do
        if [ -n "${path}" ] && [ -f "${path}" ]; then
            rm -f -- "${path}" \
                || printf '[devcontainer:mcp] ERROR: Could not remove the staged credential file at %s.\n' \
                    "${path#"${workspace_dir}/"}" >&2
        fi
    done
    lock_held=0
    exit "${status}"
}
trap finish EXIT
trap 'exit 143' TERM
trap 'exit 130' INT
trap 'exit 129' HUP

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

# POSIX hosts serialize preflights with an OS-backed advisory lock that the
# kernel releases when its holder exits. There is no PID-file recovery step, so
# two preflights can never tear down each other's live lock. When flock is
# unavailable, a helper acquires the lock and re-executes this script with the
# --novasharp-lock-fd sentinel arguments; nothing else may claim the lock.
assert_single_linked_lock() {
    local path="$1" stat_option link_format
    case "${OSTYPE}" in
        darwin*|*bsd*) stat_option=-f; link_format=%l ;;
        *) stat_option=-c; link_format=%h ;;
    esac
    [ "$(stat "${stat_option}" "${link_format}" "${path}")" = 1 ] \
        || fail "Refusing to use a multiply-linked .devcontainer/.mcp.env.lock."
}

acquire_publish_lock() {
    [ ! -L "${lock_file}" ] || fail "Refusing to use a symlinked .devcontainer/.mcp.env.lock."
    if [ -e "${lock_file}" ] && [ ! -f "${lock_file}" ]; then
        fail ".devcontainer/.mcp.env.lock must be a regular file."
    fi
    if [ -n "${inherited_lock_fd}" ]; then
        case "${inherited_lock_via}:${OSTYPE}" in
            python3:*)
                python3 - "${inherited_lock_fd}" "${lock_file}" <<'PY' \
    || fail "The inherited MCP publish lock descriptor does not hold the workspace lock."
import errno
import fcntl
import os
import stat
import sys

descriptor = int(sys.argv[1])
lock_path = sys.argv[2]
descriptor_stat = os.fstat(descriptor)
lock_stat = os.stat(lock_path)
if (descriptor_stat.st_dev, descriptor_stat.st_ino) != (lock_stat.st_dev, lock_stat.st_ino):
    raise SystemExit("descriptor does not reference the publish lock")
if lock_stat.st_nlink != 1 or descriptor_stat.st_nlink != 1:
    raise SystemExit("publish lock is multiply linked")
fcntl.flock(descriptor, fcntl.LOCK_EX | fcntl.LOCK_NB)
PY
                ;;
            perl:*)
                perl -e '
use strict;
use warnings;
use Fcntl qw(:flock);
my ($descriptor, $lock_path) = @ARGV;
open(my $handle, "<&=", $descriptor)
    or exit 1;
my @descriptor_stat = stat $handle;
my @lock_stat = stat $lock_path;
exit 1 unless @descriptor_stat && @lock_stat
    && $descriptor_stat[0] == $lock_stat[0]
    && $descriptor_stat[1] == $lock_stat[1];
flock($handle, LOCK_EX | LOCK_NB) or exit 1;
' "${inherited_lock_fd}" "${lock_file}" \
    || fail "The inherited MCP publish lock descriptor does not hold the workspace lock."
                ;;
            *)
                fail "The MCP publish lock descriptor is missing its verification tool."
                ;;
        esac
        lock_held=1
        return
    fi
    if command -v flock >/dev/null 2>&1; then
        exec 9>>"${lock_file}" || fail "Could not open the MCP credential publish lock."
        assert_single_linked_lock "${lock_file}"
        chmod 600 "${lock_file}" 2>/dev/null || true
        if ! flock -w 30 9; then
            { exec 9>&-; } 2>/dev/null || true
            fail "Timed out waiting for another MCP credential preflight to finish."
        fi
        lock_held=1
        return
    fi
    if command -v python3 >/dev/null 2>&1; then
        exec python3 -c '
import errno
import fcntl
import os
import stat
import sys
import time

lock_path, script_path = sys.argv[1], sys.argv[2]
arguments = sys.argv[3:]
deadline = time.monotonic() + 30.0
try:
    descriptor = os.open(lock_path, os.O_RDWR | os.O_CREAT | os.O_NOFOLLOW, 0o600)
except OSError as error:
    sys.stderr.write(
        f"[devcontainer:mcp] ERROR: Could not open the MCP credential publish lock: {error}\n"
    )
    raise SystemExit(1)
try:
    descriptor_stat = os.fstat(descriptor)
    if not stat.S_ISREG(descriptor_stat.st_mode):
        sys.stderr.write("[devcontainer:mcp] ERROR: .devcontainer/.mcp.env.lock must be a regular file.\n")
        raise SystemExit(1)
    if descriptor_stat.st_nlink != 1:
        sys.stderr.write("[devcontainer:mcp] ERROR: Refusing to use a multiply-linked .devcontainer/.mcp.env.lock.\n")
        raise SystemExit(1)
    os.fchmod(descriptor, 0o600)
    while True:
        try:
            fcntl.flock(descriptor, fcntl.LOCK_EX | fcntl.LOCK_NB)
            break
        except OSError as error:
            if error.errno not in (errno.EACCES, errno.EAGAIN):
                raise
            if time.monotonic() >= deadline:
                sys.stderr.write(
                    "[devcontainer:mcp] ERROR: Timed out waiting for another MCP credential preflight to finish.\n"
                )
                raise SystemExit(1)
            time.sleep(0.1)
    os.set_inheritable(descriptor, True)
    os.execvp("bash", [
        "bash",
        os.path.abspath(script_path),
        f"--novasharp-lock-fd={descriptor}",
        "--novasharp-lock-via=python3",
        *arguments,
    ])
finally:
    os.close(descriptor)
' "${lock_file}" "${BASH_SOURCE[0]}" "$@"
    fi
    if command -v perl >/dev/null 2>&1; then
        exec perl -e '
use strict;
use warnings;
use Fcntl qw(:DEFAULT :flock F_SETFD);

my ($lock_path, $script_path, @arguments) = @ARGV;
my $deadline = time() + 30;
my $open_flags = O_RDWR | O_CREAT | (defined &O_NOFOLLOW ? O_NOFOLLOW : 0);
sysopen(my $handle, $lock_path, $open_flags, 0600)
    or die "[devcontainer:mcp] ERROR: Could not open the MCP credential publish lock: $!\n";
my ($descriptor_stat_dev, $descriptor_stat_ino, $descriptor_stat_nlink) = (stat $handle)[0, 1, 3];
-f $handle
    or die "[devcontainer:mcp] ERROR: .devcontainer/.mcp.env.lock must be a regular file.\n";
$descriptor_stat_nlink == 1
    or die "[devcontainer:mcp] ERROR: Refusing to use a multiply-linked .devcontainer/.mcp.env.lock.\n";
chmod 0600, $handle;
while (1) {
    last if flock($handle, LOCK_EX | LOCK_NB);
    die "[devcontainer:mcp] ERROR: Timed out waiting for another MCP credential preflight to finish.\n"
        if time() >= $deadline;
    select(undef, undef, undef, 0.1);
}
fcntl($handle, F_SETFD, 0)
    or die "[devcontainer:mcp] ERROR: Could not inherit the MCP credential publish lock: $!\n";
exec {"bash"} "bash", $script_path, "--novasharp-lock-fd=" . fileno($handle), "--novasharp-lock-via=perl", @arguments
    or die "[devcontainer:mcp] ERROR: Could not resume the MCP credential preflight: $!\n";
' "${lock_file}" "${BASH_SOURCE[0]}" "$@"
    fi
    fail "Publishing MCP credentials needs flock, python3, or perl for the workspace lock."
}

# Only this preflight may replace the overlay: it must be the empty object
# this preflight writes, or byte-for-byte the snapshot this preflight generates
# (the marker, model, and provider settings with any key value). Any other
# file — a user file that merely mentions the marker, an overlay with extra
# settings, or one generated before the marker existed — aborts the preflight
# with a move-or-remove remediation.
assert_opencode_config_is_managed() {
    [ -e "${generated_opencode_file}" ] || return 0
    local normalized expected
    # The key value is the only part of the generated snapshot that varies, and
    # the rest is compared byte-for-byte (including whitespace), so a user edit
    # anywhere else — even one that only changes spacing inside a value — is a
    # user file this preflight must not own.
    normalized="$(sed -E -e 's/^([[:space:]]*"apiKey": ")[^"]*("\r?)$/\1@KEY@\2/' \
        "${generated_opencode_file}")"
    # Drop the trailing newline that `sed` preserves from the file.
    normalized="${normalized%$'\n'}"
    normalized="${normalized%$'\r'}"
    if [ "${normalized}" = "{}" ]; then
        return 0
    fi
    expected='{
  "x-novasharp-preflight": true,
  "model": "'"${deepseek_model}"'",
  "providers": {
    "deepseek-coding-plan": {
      "settings": {
        "baseURL": "https://api.deepseekv4pro.com/v1",
        "headerTimeout": 600000,
        "apiKey": "@KEY@"
      }
    }
  }
}'
    if [ "${normalized}" = "${expected}" ]; then
        return 0
    fi
    fail "Existing .opencode/opencode.json is not generated by this preflight; move or remove it (older preflights generated it without the marker) so the credential overlay can be published."
}

[ -d "${workspace_dir}" ] || fail "Workspace directory does not exist."
[ -d "${devcontainer_dir}" ] && [ ! -L "${devcontainer_dir}" ] \
    || fail ".devcontainer must be a real directory inside the workspace."
[ -d "${opencode_dir}" ] && [ ! -L "${opencode_dir}" ] \
    || fail ".opencode must be a real directory inside the workspace."
# Validate every destination, including superseded legacy paths, before any
# credential bytes are staged or replaced.
for generated_path in "${generated_env_file}" "${generated_opencode_file}" \
    "${devcontainer_dir}/.mcp.env.deepseek" \
    "${devcontainer_dir}/.mcp.env.deepseek-model"; do
    [ ! -L "${generated_path}" ] \
        || fail "Refusing to replace a symlinked $(printf '%s' "${generated_path#"${workspace_dir}/"}")."
    if [ -e "${generated_path}" ] && [ ! -f "${generated_path}" ]; then
        fail "$(printf '%s' "${generated_path#"${workspace_dir}/"}") must be a regular file."
    fi
done
# Keep the previous files available to other launches until replacements are
# ready. A failed preflight stops the current launch without changing them.
[ ! -L "${env_file}" ] \
    || fail "Refusing to read a symlinked .env.local."

# Parse the allowlisted credentials from one private snapshot of .env.local.
# The snapshot prevents an editor that atomically replaces the file between key
# reads from publishing a combination that never existed together. Validation
# failures exit with remediation; callers may re-invoke this to detect a source
# that changed between reads.
# Set NOVA_MCP_SOFT_READ=1 to return 1 instead of exiting when the source is
# missing or invalid (used by the post-publish re-verification).
read_env_local_credentials() {
    unset github_token zai_token deepseek_token value
    github_token=""
    zai_token=""
    deepseek_token=""
    if [ -e "${env_file}" ]; then
        [ -f "${env_file}" ] || fail ".env.local must be a regular file."
        if [ -z "${windows_path_tool}" ]; then
            protect_posix_file "${env_file}"
        fi

        if [ -n "${windows_path_tool}" ]; then
            # Windows drives need the helper's private NTFS ACL before any
            # bytes land; SnapshotSource reads .env.local directly (do not pipe
            # the source into it, or a large file could SIGPIPE cat).
            windows_snapshot_path="$(MSYS2_ARG_CONV_EXCL='*' \
                "${windows_helper[@]}" -Action SnapshotSource </dev/null)" \
                || fail "Could not stage the .env.local snapshot."
            # PowerShell writes CRLF line endings, so strip both before use.
            windows_snapshot_path="${windows_snapshot_path%$'\n'}"
            windows_snapshot_path="${windows_snapshot_path%$'\r'}"
            # The helper prints a Windows pathname; convert it once with the
            # selected path tool so every later read, parse, and cleanup uses
            # a pathname this shell can open (cygpath under Git Bash,
            # wslpath under WSL).
            source_snapshot_file="$("${windows_path_tool}" -u "${windows_snapshot_path}")" \
                || fail "Could not convert the .env.local snapshot path."
            [ -n "${source_snapshot_file}" ] \
                || fail "Could not convert the .env.local snapshot path."
        else
            source_snapshot_file="$(mktemp "${devcontainer_dir}/.mcp.env.src.XXXXXX")" \
                || fail "Could not stage the .env.local snapshot."
            protect_posix_file "${source_snapshot_file}"
            cat "${env_file}" >"${source_snapshot_file}" \
                || fail ".env.local could not be read."
        fi

        # Command substitution strips NUL bytes, so reject them in the staged
        # copy before any value is read; otherwise a key like "abc\0def"
        # would publish as "abcdef".
        if [ "$(tr -d '\0' <"${source_snapshot_file}" | wc -c)" -ne "$(wc -c <"${source_snapshot_file}")" ]; then
            rm -f -- "${source_snapshot_file}" 2>/dev/null || true
            source_snapshot_file=""
            if [ "${NOVA_MCP_SOFT_READ:-0}" = "1" ]; then
                rm -f -- "${source_snapshot_file}" 2>/dev/null || true
                source_snapshot_file=""
                return 1
            fi
            fail ".env.local contains a NUL byte; Docker env-file syntax cannot represent it."
        fi

        for key in GITHUB_PERSONAL_ACCESS_TOKEN ZAI_API_KEY DEEPSEEK_CODING_PLAN_API_KEY; do
            definition_count="$({ grep -Ec "^${key}=" "${source_snapshot_file}" || [ "$?" = "1" ]; })"
            case "${definition_count}" in
                0) continue ;;
                1) ;;
                *)
                    if [ "${NOVA_MCP_SOFT_READ:-0}" = "1" ]; then
                        rm -f -- "${source_snapshot_file}" 2>/dev/null || true
                        source_snapshot_file=""
                        return 1
                    fi
                    fail "${key} must appear at most once in .env.local." ;;
            esac
            value="$(sed -n "s/^${key}=//p" "${source_snapshot_file}" | head -n 1)"
            value="${value%$'\r'}"
            case "${value}" in
                *[[:space:][:cntrl:]\"\'\\]*)
                    if [ "${NOVA_MCP_SOFT_READ:-0}" = "1" ]; then
                        rm -f -- "${source_snapshot_file}" 2>/dev/null || true
                        source_snapshot_file=""
                        return 1
                    fi
                    fail "${key} must use Docker env-file syntax without quotes, backslashes, or whitespace."
                    ;;
            esac
            case "${key}" in
                GITHUB_PERSONAL_ACCESS_TOKEN) github_token="${value}" ;;
                ZAI_API_KEY) zai_token="${value}" ;;
                DEEPSEEK_CODING_PLAN_API_KEY) deepseek_token="${value}" ;;
            esac
        done
        rm -f -- "${source_snapshot_file}" 2>/dev/null || true
        source_snapshot_file=""
    fi
}

# Docker injects .mcp.env into every container process, so only credentials
# that process-wide consumers require belong there.
write_filtered_env() {
    if [ -n "${github_token}" ]; then
        printf 'GITHUB_PERSONAL_ACCESS_TOKEN=%s\n' "${github_token}"
    fi
    if [ -n "${zai_token}" ]; then
        printf 'ZAI_API_KEY=%s\n' "${zai_token}"
    fi
}

# OpenCode replaces a provider's `settings` object when an overlay defines it,
# so the private overlay repeats the tracked endpoint settings next to the key.
# Publishing the key and the conditional default model as one snapshot means
# OpenCode can never select the DeepSeek model without its credential, and an
# empty overlay leaves the user's global default model untouched.
write_opencode_config() {
    if [ -n "${deepseek_token}" ]; then
        printf '{\n'
        printf '  "x-novasharp-preflight": true,\n'
        printf '  "model": "%s",\n' "${deepseek_model}"
        printf '  "providers": {\n'
        printf '    "deepseek-coding-plan": {\n'
        printf '      "settings": {\n'
        printf '        "baseURL": "https://api.deepseekv4pro.com/v1",\n'
        printf '        "headerTimeout": 600000,\n'
        printf '        "apiKey": "%s"\n' "${deepseek_token}"
        printf '      }\n'
        printf '    }\n'
        printf '  }\n'
        printf '}\n'
    else
        printf '{}\n'
    fi
}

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
    # Publication and commit share one helper invocation under the OS named
    # mutex, so concurrent preflights can never interleave. Defer termination
    # signals for the duration; the helper either commits or rolls back
    # internally, and a signal received meanwhile is honored afterwards against
    # the consistent snapshot on disk.
    windows_signal_received=""
    handle_windows_signal() {
        [ -n "${windows_signal_received}" ] && return
        windows_signal_received=$1
    }
    windows_publish_attempts=0
    while :; do
        windows_publish_attempts=$((windows_publish_attempts + 1))
        windows_recheck_failed=0
        read_env_local_credentials
        # Reject a user-authored overlay before the helper touches any
        # destination; the helper publishes under the mutex but does not
        # evaluate ownership itself.
        assert_opencode_config_is_managed
        windows_previous_github="${github_token}"
        windows_previous_zai="${zai_token}"
        windows_previous_deepseek="${deepseek_token}"
        windows_signal_received=""
        trap 'handle_windows_signal 143' TERM
        trap 'handle_windows_signal 130' INT
        trap 'handle_windows_signal 129' HUP
        windows_publish_status=0
        { write_filtered_env && printf '\0'; write_opencode_config && printf '\0'; } \
            | MSYS2_ARG_CONV_EXCL='*' "${windows_helper[@]}" -Action PublishSnapshot \
            || windows_publish_status=$?
        trap 'exit 143' TERM
        trap 'exit 130' INT
        trap 'exit 129' HUP
        if [ "${windows_publish_status}" -ne 0 ]; then
            fail "Could not publish the private MCP credential snapshot."
        fi
        NOVA_MCP_SOFT_READ=1 read_env_local_credentials \
            || windows_recheck_failed=1
        unset NOVA_MCP_SOFT_READ
        if [ -n "${windows_signal_received}" ]; then
            exit "${windows_signal_received}"
        fi
        if [ "${windows_recheck_failed:-0}" = "1" ] \
            || [ "${windows_previous_github}" != "${github_token}" ] \
            || [ "${windows_previous_zai}" != "${zai_token}" ] \
            || [ "${windows_previous_deepseek}" != "${deepseek_token}" ]; then
            # The published snapshot was verified against the tokens read
            # before publication; a later source change is repaired by
            # republishing with fresh values (bounded so a continuously edited
            # checkout fails cleanly). The snapshot on disk stays coherent.
            if [ "${windows_publish_attempts}" -ge 5 ]; then
                fail ".env.local kept changing during publication; rebuild once the checkout is quiet."
            fi
            continue
        fi
        windows_recheck_failed=0
        break
    done
else
    # POSIX publication. The Windows flow above already committed or rolled
    # back the snapshot before reaching this point. Forward the script
    # arguments so the lock fallbacks can re-execute this preflight against
    # the workspace the caller selected.
    acquire_publish_lock "$@"
    umask 077
    posix_signal_received=""
    handle_posix_signal() {
        [ -n "${posix_signal_received}" ] && return
        posix_signal_received=$1
    }
    posix_publish_attempts=0
    while :; do
        posix_publish_attempts=$((posix_publish_attempts + 1))
        posix_recheck_failed=0
        read_env_local_credentials
        # Reject a user-authored overlay before anything is staged.
        assert_opencode_config_is_managed
        previous_github="${github_token}"
        previous_zai="${zai_token}"
        previous_deepseek="${deepseek_token}"
        temporary_env_file="$(mktemp "${devcontainer_dir}/.mcp.env.tmp.XXXXXX")" \
            || fail "Could not create the filtered MCP environment file."
        temporary_opencode_file="$(mktemp "${opencode_dir}/opencode.json.tmp.XXXXXX")" \
            || fail "Could not create the OpenCode credential override."
        protect_posix_file "${temporary_env_file}"
        protect_posix_file "${temporary_opencode_file}"
        write_filtered_env >"${temporary_env_file}"
        write_opencode_config >"${temporary_opencode_file}"
        if [ -e "${generated_env_file}" ]; then
            had_env_file=1
            backup_env_file="$(mktemp "${devcontainer_dir}/.mcp.env.backup.XXXXXX")" \
                || fail "Could not stage the previous MCP environment snapshot."
            protect_posix_file "${backup_env_file}"
            cp "${generated_env_file}" "${backup_env_file}" \
                || fail "Could not stage the previous MCP environment snapshot."
            chmod 600 "${backup_env_file}"
        fi
        if [ -e "${generated_opencode_file}" ]; then
            had_opencode_file=1
            backup_opencode_file="$(mktemp "${opencode_dir}/opencode.json.backup.XXXXXX")" \
                || fail "Could not stage the previous OpenCode credential override."
            protect_posix_file "${backup_opencode_file}"
            cp "${generated_opencode_file}" "${backup_opencode_file}" \
                || fail "Could not stage the previous OpenCode credential override."
            chmod 600 "${backup_opencode_file}"
        fi
        # Remove the superseded legacy files only after rollback is armed, so an
        # interrupt or removal failure puts the staged copies back via the exit
        # trap. Failure restores are safe even when a file was never removed.
        stage_legacy_copy "${devcontainer_dir}/.mcp.env.deepseek" legacy_deepseek_backup
        stage_legacy_copy "${devcontainer_dir}/.mcp.env.deepseek-model" legacy_model_backup
        commit_active=1
        # Keep this a simple command: a signal received during the removal must be
        # able to run the exit trap before anything else is renamed.
        legacy_rm_status=0
        rm -f -- "${devcontainer_dir}/.mcp.env.deepseek" \
            "${devcontainer_dir}/.mcp.env.deepseek-model" || legacy_rm_status=$?
        if [ "${legacy_rm_status}" -ne 0 ]; then
            fail "Could not remove the superseded legacy DeepSeek files; no credentials were changed."
        fi
        mv -f "${temporary_env_file}" "${generated_env_file}" \
            || fail "Could not publish the filtered MCP environment file."
        mv -f "${temporary_opencode_file}" "${generated_opencode_file}" \
            || fail "Could not publish the OpenCode credential override."
        [ ! -e "${temporary_env_file}" ] && [ -f "${generated_env_file}" ] \
            || fail "Atomic replacement did not create the filtered MCP environment file."
        [ ! -e "${temporary_opencode_file}" ] && [ -f "${generated_opencode_file}" ] \
            || fail "Atomic replacement did not create the OpenCode credential override."

        # Re-read the source around the commit; on a mismatch roll this attempt
        # back and retry with fresh values so an editor that replaces
        # .env.local mid-publication cannot publish stale tokens.
        if ! NOVA_MCP_SOFT_READ=1 read_env_local_credentials; then
            posix_recheck_failed=1
        fi
        unset NOVA_MCP_SOFT_READ
        if [ "${posix_recheck_failed:-0}" = "1" ] \
            || [ "${previous_github}" != "${github_token}" ] \
            || [ "${previous_zai}" != "${zai_token}" ] \
            || [ "${previous_deepseek}" != "${deepseek_token}" ]; then
            restore_publication
            restore_legacy_files
            if [ "${posix_publish_attempts}" -ge 5 ]; then
                fail ".env.local kept changing during publication; rebuild once the checkout is quiet."
            fi
            continue
        fi
        commit_active=0
        # The commit is irreversible: defer termination signals while backups
        # are finalized so a canceled rebuild cannot interrupt cleanup. The
        # deferred signal is honored afterwards against the coherent published
        # snapshot, matching the Windows helper's documented semantics.
        trap 'handle_posix_signal 143' TERM
        trap 'handle_posix_signal 130' INT
        trap 'handle_posix_signal 129' HUP
        for backup_var in backup_env_file backup_opencode_file \
            legacy_deepseek_backup legacy_model_backup; do
            backup="${!backup_var:-}"
            [ -n "${backup}" ] && [ -f "${backup}" ] || continue
            if rm -f -- "${backup}" 2>/dev/null; then
                printf -v "${backup_var}" '%s' ""
            fi
            # A backup that cannot be deleted stays registered; the exit trap
            # retries it and reports the workspace-relative path on failure.
        done
        temporary_env_file=""
        temporary_opencode_file=""
        if [ -n "${posix_signal_received}" ]; then
            trap 'exit 143' TERM
            trap 'exit 130' INT
            trap 'exit 129' HUP
            exit "${posix_signal_received}"
        fi
        break
    done
fi

printf '[devcontainer:mcp] Filtered MCP environment generated.\n'
