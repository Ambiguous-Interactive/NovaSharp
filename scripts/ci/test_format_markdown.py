#!/usr/bin/env python3
"""Regression tests for the Markdown formatter."""

from __future__ import annotations

import os
import subprocess
import tempfile
import unittest
from unittest import mock
from pathlib import Path

import format_markdown


def isolated_git_environment(root: Path) -> dict[str, str]:
    """Keep temporary repositories independent of user/system git config and outer checkouts."""
    return {
        "GIT_CONFIG_GLOBAL": os.devnull,
        "GIT_CONFIG_NOSYSTEM": "1",
        "GIT_CEILING_DIRECTORIES": str(root.parent),
    }


class FormatMarkdownTests(unittest.TestCase):
    def test_preserves_yaml_front_matter(self) -> None:
        original = """---
triggers:
  - "example"
category: workflow
priority: core
---

# Heading

Text
"""

        with tempfile.TemporaryDirectory() as temporary_directory:
            path = Path(temporary_directory) / "skill.md"
            path.write_text(original, encoding="utf-8")

            format_markdown.format_file(path, write_back=True)
            formatted = path.read_text(encoding="utf-8")
            expected_front_matter = original.split("\n\n# Heading", 1)[0] + "\n"

            self.assertTrue(formatted.startswith(expected_front_matter))
            self.assertFalse(format_markdown.format_file(path, write_back=False))

    def test_directory_walk_skips_gitignored_markdown(self) -> None:
        with tempfile.TemporaryDirectory() as temporary_directory:
            root = Path(temporary_directory).resolve()
            patcher = mock.patch.dict(os.environ, isolated_git_environment(root))
            patcher.start()
            self.addCleanup(patcher.stop)
            subprocess.run(["git", "init", "-q"], cwd=root, check=True)
            (root / ".gitignore").write_text("scratch/\n", encoding="utf-8")
            (root / "tracked.md").write_text("# Tracked\n", encoding="utf-8")
            (root / "untracked.md").write_text("# Untracked\n", encoding="utf-8")
            (root / "scratch" / "worktree").mkdir(parents=True)
            (root / "scratch" / "worktree" / "ignored.md").write_text("# Ignored\n", encoding="utf-8")
            subprocess.run(["git", "add", "tracked.md"], cwd=root, check=True)

            visible = format_markdown.git_visible_markdown_files(root)

            self.assertEqual(visible, {root / "tracked.md", root / "untracked.md"})

    def test_repository_walk_skips_gitignored_markdown(self) -> None:
        with tempfile.TemporaryDirectory() as temporary_directory:
            root = Path(temporary_directory).resolve()
            patcher = mock.patch.dict(os.environ, isolated_git_environment(root))
            patcher.start()
            self.addCleanup(patcher.stop)
            subprocess.run(["git", "init", "-q"], cwd=root, check=True)
            (root / ".gitignore").write_text("scratch/\n", encoding="utf-8")
            (root / "guide.md").write_text("# Guide\n", encoding="utf-8")
            (root / "scratch").mkdir()
            (root / "scratch" / "ignored.md").write_text("# Ignored\n", encoding="utf-8")

            original_root = format_markdown.REPO_ROOT
            format_markdown.REPO_ROOT = root
            try:
                walked = format_markdown.iter_markdown_files(None, include_skipped=False)
                named = format_markdown.iter_markdown_files(["scratch"], include_skipped=False)
            finally:
                format_markdown.REPO_ROOT = original_root

            self.assertEqual(walked, [root / "guide.md"])
            # An explicitly named folder is walked whole, even when gitignored.
            self.assertEqual(named, [root / "scratch" / "ignored.md"])

    def test_git_visibility_is_unavailable_outside_a_checkout(self) -> None:
        with tempfile.TemporaryDirectory() as temporary_directory:
            root = Path(temporary_directory).resolve()
            patcher = mock.patch.dict(os.environ, isolated_git_environment(root))
            patcher.start()
            self.addCleanup(patcher.stop)
            (root / "notes.md").write_text("# Notes\n", encoding="utf-8")

            self.assertIsNone(format_markdown.git_visible_markdown_files(root))


if __name__ == "__main__":
    unittest.main()
