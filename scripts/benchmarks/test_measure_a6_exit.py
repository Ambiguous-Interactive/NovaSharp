#!/usr/bin/env python3
"""Unit tests for the A6 exit measurement driver helpers."""

from __future__ import annotations

import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

MODULE_PATH = Path(__file__).with_name("measure-a6-exit.py")
SPEC = importlib.util.spec_from_file_location("measure_a6_exit", MODULE_PATH)
MEASURE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MEASURE)


class MeasurementAggregationTests(unittest.TestCase):
    def test_median_handles_odd_and_even_counts(self) -> None:
        self.assertEqual(MEASURE.median([3.0, 1.0, 2.0]), 2.0)
        self.assertEqual(MEASURE.median([4.0, 1.0, 3.0, 2.0]), 2.5)
        self.assertEqual(MEASURE.median([]), 0.0)

    def test_summarize_passes_uses_paired_median_ratios(self) -> None:
        native = {
            "5.4": {
                ("string", "Workload"): [
                    {"microseconds": 100.0},
                    {"microseconds": 120.0},
                    {"microseconds": 110.0},
                ]
            }
        }
        nova = {
            "5.4": {
                ("string", "Workload"): [
                    {"microseconds": 250.0, "iterations": 10},
                    {"microseconds": 100.0, "iterations": 10},
                    {"microseconds": 275.0, "iterations": 10},
                ]
            }
        }

        native_medians, nova_medians, ratios = MEASURE.summarize_passes(native, nova)

        self.assertEqual(
            native_medians["5.4"][("string", "Workload")]["microseconds"], 110.0
        )
        self.assertEqual(
            nova_medians["5.4"][("string", "Workload")]["microseconds"], 250.0
        )
        self.assertEqual(ratios["5.4"][("string", "Workload")], 2.5)

    def test_flatten_measurements_is_json_serializable(self) -> None:
        records = MEASURE.flatten_measurements(
            {
                ("string", "Workload"): {
                    "microseconds": 12.5,
                    "iterations": 100,
                }
            }
        )

        self.assertEqual(records[0]["kind"], "string")
        self.assertEqual(records[0]["workload"], "Workload")
        json.dumps(records)


class ReportGenerationTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary_directory = tempfile.TemporaryDirectory()
        root = Path(self.temporary_directory.name)
        (root / "manifest.json").write_text(
            json.dumps({"string": ["Alpha"], "coldLoad": ["Medium", "Large"]}),
            encoding="utf-8",
        )
        self.previous_root = MEASURE.WORKLOAD_ROOT
        self.previous_manifest = MEASURE.WORKLOAD_MANIFEST
        MEASURE.WORKLOAD_ROOT = root
        MEASURE.WORKLOAD_MANIFEST = None

    def tearDown(self) -> None:
        MEASURE.WORKLOAD_ROOT = self.previous_root
        MEASURE.WORKLOAD_MANIFEST = self.previous_manifest
        self.temporary_directory.cleanup()

    def build_synthetic(self, versions: list[str], cold_large_microseconds: float):
        native = {}
        nova = {}
        ratios = {}
        for version in versions:
            native[version] = {
                ("string", "Alpha"): {"microseconds": 100.0},
                ("cold", "Medium"): {"microseconds": 10.0},
                ("cold", "Large"): {"microseconds": 50.0},
                ("first-run", "Medium"): {"microseconds": 1000.0},
                ("first-run", "Large"): {"microseconds": 10000.0},
            }
            nova[version] = {
                ("string", "Alpha"): {"microseconds": 250.0},
                ("cold", "Medium"): {
                    "microseconds": 80.0,
                    "hostAllocatedBytes": 1000,
                },
                ("cold", "Large"): {
                    "microseconds": cold_large_microseconds,
                    "hostAllocatedBytes": 500_000,
                },
                ("first-run", "Medium"): {"microseconds": 12000.0},
                ("first-run", "Large"): {"microseconds": 120000.0},
            }
            ratios[version] = {
                ("string", "Alpha"): 2.5,
                ("cold", "Medium"): 8.0,
                ("cold", "Large"): cold_large_microseconds / 50.0,
                ("first-run", "Medium"): 12.0,
                ("first-run", "Large"): 12.0,
            }
        return native, nova, ratios

    def test_partial_coverage_reports_reason_and_gate_failures(self) -> None:
        native, nova, ratios = self.build_synthetic(["5.4"], 600.0)

        report, failures = MEASURE.build_report(
            native,
            nova,
            ratios,
            {"5.4": "lua5.4"},
            no_pgo=False,
            pinned=True,
            target_seconds=0.5,
            passes=1,
            explicit_filter=False,
        )

        self.assertIn("Coverage: 1 of 5 reference Lua versions", report)
        self.assertIn("missing reference versions", report)
        self.assertIn("Partial coverage:", report)
        self.assertTrue(any("cold 5.4 Large" in failure for failure in failures))

    def test_full_coverage_passes_all_gates(self) -> None:
        versions = ["5.1", "5.2", "5.3", "5.4", "5.5"]
        native, nova, ratios = self.build_synthetic(versions, 400.0)

        report, failures = MEASURE.build_report(
            native,
            nova,
            ratios,
            {version: "lua" for version in versions},
            no_pgo=False,
            pinned=True,
            target_seconds=0.5,
            passes=3,
            explicit_filter=False,
        )

        self.assertIn("Coverage: 5 of 5 reference Lua versions", report)
        self.assertEqual(failures, [])
        self.assertIn("All recorded A6 exit gates pass.", report)

    def test_string_and_allocation_gate_failures_are_reported(self) -> None:
        versions = ["5.1", "5.2", "5.3", "5.4", "5.5"]
        native, nova, ratios = self.build_synthetic(versions, 400.0)
        for version in versions:
            ratios[version][("string", "Alpha")] = 3.5
            nova[version][("cold", "Large")]["hostAllocatedBytes"] = 1_000_000

        report, failures = MEASURE.build_report(
            native,
            nova,
            ratios,
            {version: "lua" for version in versions},
            no_pgo=False,
            pinned=True,
            target_seconds=0.5,
            passes=3,
            explicit_filter=False,
        )

        self.assertIn("MISS", report)
        self.assertTrue(any("string 5.1 Alpha" in failure for failure in failures))
        self.assertTrue(any("allocations 5.1" in failure for failure in failures))

    def test_explicit_filter_is_labelled(self) -> None:
        native, nova, ratios = self.build_synthetic(["5.4"], 400.0)

        report, _ = MEASURE.build_report(
            native,
            nova,
            ratios,
            {"5.4": "lua5.4"},
            no_pgo=True,
            pinned=False,
            target_seconds=0.5,
            passes=1,
            explicit_filter=True,
        )

        self.assertIn("explicit filter", report)
        self.assertIn("DOTNET_TieredCompilation=0", report)


if __name__ == "__main__":
    unittest.main()
