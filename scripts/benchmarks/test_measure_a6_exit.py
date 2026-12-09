#!/usr/bin/env python3
"""Unit tests for the A6 exit measurement driver helpers."""

from __future__ import annotations

import importlib.util
import json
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
                    {"microseconds": 300.0, "iterations": 10},
                    {"microseconds": 275.0, "iterations": 10},
                ]
            }
        }

        native_medians, nova_medians, ratios = MEASURE.summarize_passes(native, nova)

        self.assertEqual(
            native_medians["5.4"][("string", "Workload")]["microseconds"], 110.0
        )
        self.assertEqual(
            nova_medians["5.4"][("string", "Workload")]["microseconds"], 275.0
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


if __name__ == "__main__":
    unittest.main()
