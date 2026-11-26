"""Behavioral tests for exporting frame traces from isolated run logs."""
import csv
from pathlib import Path
import tempfile
import unittest

from run_athena_verification import export_origin_trace


class OriginTraceTests(unittest.TestCase):
    def test_only_matching_well_formed_rows_are_exported(self):
        log = "\n".join((
            "[Info] CH_ATHENA selected|origin-audio|8|0.15|one-shot|slap|1",
            "[Info] CH_ATHENA old|origin-audio|8|0.15|one-shot|wrong|1",
            "[Info] CH_ATHENA selected|origin-audio|incomplete",
            "[Info] CH_ATHENA selected|origin-parry|8|0.15|1|freeze-start|rising|0|0.185|0",
        ))
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory)
            files = {row["name"]: row for row in export_origin_trace(log, "selected", path)}
            self.assertEqual(files["origin-audio.csv"]["rows"], 1)
            self.assertEqual(files["origin-parry.csv"]["rows"], 1)
            self.assertEqual(files["origin-physics.csv"]["rows"], 0)
            self.assertEqual(len(files["origin-audio.csv"]["sha256"]), 64)
            with (path / "origin-audio.csv").open(newline="", encoding="utf-8") as stream:
                self.assertEqual(list(csv.DictReader(stream))[0]["clip"], "slap")


if __name__ == "__main__":
    unittest.main()
