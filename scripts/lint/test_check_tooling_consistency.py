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

NUGET_MOUNT = "source=novasharp-nuget-cache,target=/home/vscode/.nuget,type=volume"
CLAUDE_MOUNT = "source=novasharp-claude-config,target=/home/vscode/.claude,type=volume"
SEEDS = (
    "RUN install -d -m 0755 -o vscode -g vscode /home/vscode/.nuget \\\n"
    "    && install -d -m 0700 -o vscode -g vscode /home/vscode/.claude\n"
)


class NamedVolumeParsingTests(unittest.TestCase):
    def test_reads_string_and_object_mounts(self) -> None:
        config = {
            "mounts": [
                NUGET_MOUNT,
                {"source": "novasharp-claude-config", "target": "/home/vscode/.claude/", "type": "volume"},
                "src=alias-volume,dst=/opt/alias,type=volume",
            ]
        }
        self.assertEqual(
            MODULE.devcontainer_named_volumes(config),
            {
                "/home/vscode/.nuget": "novasharp-nuget-cache",
                "/home/vscode/.claude": "novasharp-claude-config",
                "/opt/alias": "alias-volume",
            },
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

    def test_missing_mounts_key_yields_no_volumes(self) -> None:
        self.assertEqual(MODULE.devcontainer_named_volumes({}), {})


class DockerfileSeedTests(unittest.TestCase):
    def seeds(self, dockerfile: str, path: str = "/home/vscode/.claude") -> bool:
        return MODULE.dockerfile_seeds_vscode_directory(dockerfile, path)

    def test_accepts_seed_in_continued_command_chain(self) -> None:
        self.assertTrue(self.seeds(SEEDS))
        self.assertTrue(self.seeds(SEEDS, "/home/vscode/.nuget"))

    def test_rejects_other_owner(self) -> None:
        self.assertFalse(self.seeds("RUN install -d -o root -g vscode /home/vscode/.claude\n"))
        self.assertFalse(self.seeds("RUN install -d -o vscode -g root /home/vscode/.claude\n"))

    def test_rejects_ownership_from_a_neighboring_command(self) -> None:
        dockerfile = "RUN install -d /home/vscode/.claude && install -d -o vscode -g vscode /tmp/other\n"
        self.assertFalse(self.seeds(dockerfile))

    def test_requires_the_exact_path(self) -> None:
        self.assertFalse(self.seeds("RUN install -d -o vscode -g vscode /home/vscode/.claude-zai\n"))
        self.assertFalse(self.seeds("RUN install -d -o vscode -g vscode /home/vscode/.claude/sub\n"))

    def test_ignores_comments_and_non_run_instructions(self) -> None:
        self.assertFalse(self.seeds("# RUN install -d -o vscode -g vscode /home/vscode/.claude\n"))
        self.assertFalse(self.seeds("LABEL note=\"install -d -o vscode -g vscode /home/vscode/.claude\"\n"))


class ScriptRootResolutionTests(unittest.TestCase):
    def test_flags_git_root_lookups_from_the_script_directory(self) -> None:
        script = (
            'script_dir="$(cd -- "$(dirname "${BASH_SOURCE[0]}")" && pwd)"\n'
            'repo_root="$(cd "$script_dir" && git rev-parse --show-toplevel 2>/dev/null || true)"\n'
            'root="$(git -C "$script_dir" rev-parse --show-toplevel)"\n'
        )
        self.assertEqual(MODULE.script_dir_git_root_lines(script), [2, 3])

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
        self.assertIn("novasharp-claude-config", violations[0])

    def test_volume_outside_home_needs_no_seed(self) -> None:
        config = self.valid_config()
        config["mounts"].append("source=scratch,target=/opt/scratch,type=volume")
        self.assertEqual(self.run_check(config), [])

    def test_missing_claude_volume_is_reported(self) -> None:
        config = self.valid_config()
        config["mounts"] = [NUGET_MOUNT]
        violations = self.run_check(config)
        self.assertEqual(len(violations), 1)
        self.assertIn("must mount the novasharp-claude-config named volume", violations[0])

    def test_claude_volume_with_another_name_is_reported(self) -> None:
        config = self.valid_config()
        config["mounts"] = [NUGET_MOUNT, CLAUDE_MOUNT.replace("novasharp-claude-config", "other")]
        violations = self.run_check(config)
        self.assertEqual(len(violations), 1)
        self.assertIn("must mount the novasharp-claude-config named volume", violations[0])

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
