#!/usr/bin/env python3
"""Focused tests for the home-volume and script-root rules in check-tooling-consistency.py."""

from __future__ import annotations

import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

SCRIPT_PATH = Path(__file__).with_name("check-tooling-consistency.py")
SPEC = importlib.util.spec_from_file_location("check_tooling_consistency", SCRIPT_PATH)
if SPEC is None or SPEC.loader is None:
    raise RuntimeError(f"Could not load {SCRIPT_PATH}")
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)

CLAUDE_VOLUME = "novasharp-claude-config-${devcontainerId}"
NUGET_MOUNT = "source=novasharp-nuget-cache,target=/home/vscode/.nuget,type=volume"
CLAUDE_MOUNT = f"source={CLAUDE_VOLUME},target=/home/vscode/.claude,type=volume"
SEEDS = (
    "RUN install -d -m 0755 -o vscode -g vscode /home/vscode/.nuget \\\n"
    "    && install -d -m 0700 -o vscode -g vscode /home/vscode/.claude\n"
)
Seed = MODULE.DirectorySeed


class NamedVolumeParsingTests(unittest.TestCase):
    def test_reads_string_and_object_mounts(self) -> None:
        config = {
            "mounts": [
                NUGET_MOUNT,
                {"source": CLAUDE_VOLUME, "target": "/home/vscode/.claude/", "type": "volume"},
                "src=alias-volume,dst=/opt/alias,type=volume",
            ]
        }
        self.assertEqual(
            MODULE.devcontainer_named_volumes(config),
            {
                "/home/vscode/.nuget": "novasharp-nuget-cache",
                "/home/vscode/.claude": CLAUDE_VOLUME,
                "/opt/alias": "alias-volume",
            },
        )

    def test_string_mounts_default_to_volumes_with_case_insensitive_keys(self) -> None:
        config = {"mounts": ["Source=cache,Target=/home/vscode/.cache", "source=x,target=/y,TYPE=Volume"]}
        self.assertEqual(
            MODULE.devcontainer_named_volumes(config),
            {"/home/vscode/.cache": "cache", "/y": "x"},
        )

    def test_ignores_bind_mounts_and_incomplete_entries(self) -> None:
        config = {
            "mounts": [
                "source=/host/path,target=/home/vscode/.ssh,type=bind",
                "target=/home/vscode/.anonymous,type=volume",
                42,
            ]
        }
        self.assertEqual(MODULE.devcontainer_named_volumes(config), {})

    def test_missing_or_null_mounts_yield_no_volumes(self) -> None:
        self.assertEqual(MODULE.devcontainer_named_volumes({}), {})
        self.assertEqual(MODULE.devcontainer_named_volumes({"mounts": None}), {})


class DockerfileSeedTests(unittest.TestCase):
    def seeds(self, dockerfile: str) -> dict:
        return MODULE.dockerfile_directory_seeds(dockerfile)

    def test_reads_seeds_from_continued_command_chain(self) -> None:
        self.assertEqual(
            self.seeds(SEEDS),
            {
                "/home/vscode/.nuget": Seed("vscode", "vscode", "0755"),
                "/home/vscode/.claude": Seed("vscode", "vscode", "0700"),
            },
        )

    def test_accepts_equivalent_install_spellings(self) -> None:
        expected = {"/home/vscode/.claude": Seed("vscode", "vscode", "0700")}
        for dockerfile in (
            "RUN install -m 0700 -d -o vscode -g vscode /home/vscode/.claude/\n",
            "RUN install -dm0700 -ovscode -gvscode '/home/vscode/.claude'\n",
            "RUN install --directory --mode=0700 --owner vscode --group=vscode /home/vscode/.claude\n",
            "run --mount=type=cache,target=/var/cache install -d -m 0700 -o vscode -g vscode /home/vscode/.claude\n",
            "RUN install -d -m 0700 -o vscode -g vscode -- /home/vscode/.claude\n",
        ):
            with self.subTest(dockerfile=dockerfile):
                self.assertEqual(self.seeds(dockerfile), expected)

    def test_keeps_options_within_one_command(self) -> None:
        for dockerfile in (
            "RUN install -d /home/vscode/.claude && install -d -o vscode -g vscode /tmp/other\n",
            "RUN install -d /home/vscode/.claude | tee -o vscode -g vscode\n",
            "RUN install -d /home/vscode/.claude; chown vscode:vscode /home/vscode/.claude\n",
        ):
            with self.subTest(dockerfile=dockerfile):
                self.assertEqual(self.seeds(dockerfile)["/home/vscode/.claude"], Seed(None, None, None))

    def test_ignores_files_comments_and_other_instructions(self) -> None:
        for dockerfile in (
            "RUN install -m 0644 -o vscode -g vscode source /home/vscode/.claude\n",
            "# RUN install -d -o vscode -g vscode /home/vscode/.claude\n",
            'LABEL note="install -d -o vscode -g vscode /home/vscode/.claude"\n',
            "RUN echo 'unbalanced\n",
        ):
            with self.subTest(dockerfile=dockerfile):
                self.assertEqual(self.seeds(dockerfile), {})

    def test_private_mode_requires_exactly_0700(self) -> None:
        self.assertTrue(MODULE.is_private_directory_mode("0700"))
        self.assertTrue(MODULE.is_private_directory_mode("700"))
        for mode in (None, "0755", "0770", "u=rwx,go=", ""):
            with self.subTest(mode=mode):
                self.assertFalse(MODULE.is_private_directory_mode(mode))


class ScriptRootResolutionTests(unittest.TestCase):
    def test_flags_git_root_lookups_from_the_script_directory(self) -> None:
        script = (
            'script_dir="$(cd -- "$(dirname "${BASH_SOURCE[0]}")" && pwd)"\n'
            'repo_root="$(cd "$script_dir" && git rev-parse --show-toplevel 2>/dev/null || true)"\n'
            'root="$(git -C "$script_dir" rev-parse --show-toplevel)"\n'
        )
        self.assertEqual(MODULE.script_dir_git_root_lines(script), [2, 3])

    def test_flags_lookups_after_a_standalone_cd_into_the_script_directory(self) -> None:
        script = (
            'cd "$script_dir"\n'
            "# comment lines do not change directory\n"
            'repo_root="$(git rev-parse --show-toplevel)"\n'
            "pushd -- ${script_dir} >/dev/null && true\n"
            "top=$(git rev-parse --show-toplevel)\n"
            'cd "$repo_root"\n'
            'root="$(git rev-parse --show-toplevel)"\n'
        )
        self.assertEqual(MODULE.script_dir_git_root_lines(script), [3, 5])

    def test_allows_path_based_roots_comments_and_cwd_lookups(self) -> None:
        script = (
            "# Never run git rev-parse --show-toplevel from script_dir in a hook.\n"
            'repo_root="$(dirname "$(dirname "$script_dir")")"\n'
            'repo_root="$(git rev-parse --show-toplevel 2>/dev/null || printf \'\')"\n'
        )
        self.assertEqual(MODULE.script_dir_git_root_lines(script), [])


class RepositoryTests(unittest.TestCase):
    def test_repository_home_volumes_pass(self) -> None:
        violations: list[str] = []
        MODULE.check_devcontainer_home_volumes(violations)
        self.assertEqual(violations, [])

    def test_repository_scripts_resolve_root_from_their_path(self) -> None:
        violations: list[str] = []
        MODULE.check_shell_repo_root_resolution(violations)
        self.assertEqual(violations, [])


class HomeVolumeCheckTests(unittest.TestCase):
    def setUp(self) -> None:
        self.directory = tempfile.TemporaryDirectory()
        self.root = Path(self.directory.name)
        (self.root / ".devcontainer").mkdir()
        self.devcontainer = self.root / ".devcontainer" / "devcontainer.json"
        self.dockerfile = self.root / ".devcontainer" / "Dockerfile"
        for name, value in (
            ("REPO_ROOT", self.root),
            ("DEVCONTAINER_JSON", self.devcontainer),
            ("DEVCONTAINER_DOCKERFILE", self.dockerfile),
        ):
            patcher = mock.patch.object(MODULE, name, value)
            patcher.start()
            self.addCleanup(patcher.stop)

    def tearDown(self) -> None:
        self.directory.cleanup()

    def run_check(self, config: dict | str, dockerfile: str = SEEDS) -> list[str]:
        text = config if isinstance(config, str) else "// JSONC header comment\n" + json.dumps(config, indent=4)
        self.devcontainer.write_text(text, encoding="utf-8")
        self.dockerfile.write_text(dockerfile, encoding="utf-8")
        violations: list[str] = []
        MODULE.check_devcontainer_home_volumes(violations)
        return violations

    @staticmethod
    def valid_config() -> dict:
        return {
            "containerEnv": {"CLAUDE_CONFIG_DIR": "/home/vscode/.claude"},
            "mounts": [NUGET_MOUNT, CLAUDE_MOUNT],
        }

    def test_valid_configuration_passes(self) -> None:
        self.assertEqual(self.run_check(self.valid_config()), [])

    def test_unseeded_home_volume_is_reported(self) -> None:
        dockerfile = "RUN install -d -m 0755 -o vscode -g vscode /home/vscode/.nuget\n"
        violations = self.run_check(self.valid_config(), dockerfile)
        self.assertEqual(len(violations), 1)
        self.assertIn("must seed /home/vscode/.claude", violations[0])
        self.assertIn(CLAUDE_VOLUME, violations[0])

    def test_seed_with_wrong_owner_is_reported(self) -> None:
        dockerfile = SEEDS.replace("-o vscode -g vscode /home/vscode/.nuget", "-o root -g vscode /home/vscode/.nuget")
        violations = self.run_check(self.valid_config(), dockerfile)
        self.assertEqual(len(violations), 1)
        self.assertIn("must seed /home/vscode/.nuget", violations[0])

    def test_type_less_mount_still_needs_a_seed(self) -> None:
        config = self.valid_config()
        config["mounts"][0] = "source=novasharp-nuget-cache,target=/home/vscode/.nuget"
        dockerfile = "RUN install -d -m 0700 -o vscode -g vscode /home/vscode/.claude\n"
        violations = self.run_check(config, dockerfile)
        self.assertEqual(len(violations), 1)
        self.assertIn("must seed /home/vscode/.nuget", violations[0])

    def test_shared_claude_seed_mode_is_reported(self) -> None:
        dockerfile = "RUN install -d -m 0755 -o vscode -g vscode /home/vscode/.nuget /home/vscode/.claude\n"
        violations = self.run_check(self.valid_config(), dockerfile)
        self.assertEqual(len(violations), 1)
        self.assertIn("with `-m 0700`", violations[0])

    def test_volume_outside_home_needs_no_seed(self) -> None:
        config = self.valid_config()
        config["mounts"].append("source=scratch,target=/opt/scratch,type=volume")
        self.assertEqual(self.run_check(config), [])

    def test_missing_or_renamed_claude_volume_is_reported(self) -> None:
        for mounts in (
            [NUGET_MOUNT],
            [NUGET_MOUNT, CLAUDE_MOUNT.replace(CLAUDE_VOLUME, "novasharp-claude-config")],
        ):
            with self.subTest(mounts=mounts):
                config = self.valid_config()
                config["mounts"] = mounts
                violations = self.run_check(config)
                self.assertEqual(len(violations), 1)
                self.assertIn(f"must mount the {CLAUDE_VOLUME} named volume", violations[0])

    def test_null_mounts_are_reported_without_raising(self) -> None:
        config = self.valid_config()
        config["mounts"] = None
        violations = self.run_check(config)
        self.assertEqual(len(violations), 1)
        self.assertIn("must mount the", violations[0])

    def test_missing_or_wrong_config_dir_is_reported(self) -> None:
        for container_env in (None, {}, {"CLAUDE_CONFIG_DIR": "/home/vscode/.claude-other"}, ["wrong"]):
            with self.subTest(container_env=container_env):
                config = self.valid_config()
                if container_env is None:
                    del config["containerEnv"]
                else:
                    config["containerEnv"] = container_env
                violations = self.run_check(config)
                self.assertEqual(len(violations), 1)
                self.assertIn("containerEnv.CLAUDE_CONFIG_DIR", violations[0])

    def test_invalid_json_is_reported_without_raising(self) -> None:
        violations = self.run_check('{"mounts": [,]}')
        self.assertEqual(len(violations), 1)
        self.assertIn("must be JSON apart from whole-line // comments", violations[0])


if __name__ == "__main__":
    unittest.main()
