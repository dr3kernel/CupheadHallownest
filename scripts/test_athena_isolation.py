"""Isolation checks using only temporary profiles and a mocked process launch."""
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from run_athena_verification import require_disposable_profile, start_sandbox


class IsolationTests(unittest.TestCase):
    def test_missing_sandbox_never_launches_or_mutates_profile(self):
        with tempfile.TemporaryDirectory() as directory:
            base = Path(directory)
            save = base / "user3.dat"
            save.write_bytes(b"existing profile")
            args = SimpleNamespace(output=base / "evidence")
            with patch("run_athena_verification.sandbox_executable", return_value=base / "missing.exe"), \
                    patch("run_athena_verification.subprocess.Popen") as launch:
                with self.assertRaisesRegex(ValueError, "Windows Sandbox indisponível"):
                    start_sandbox(args)
                launch.assert_not_called()
            self.assertEqual(save.read_bytes(), b"existing profile")
            self.assertFalse(args.output.exists())

    def test_wrong_user_fails_before_resolving_profile(self):
        with self.assertRaisesRegex(ValueError, "conta descartável"):
            require_disposable_profile("WORKSTATION\\Andre", None)

    def test_only_fresh_disposable_profile_passes(self):
        with tempfile.TemporaryDirectory() as directory:
            profile = Path(directory) / "WDAGUtilityAccount"
            profile.mkdir()
            path = require_disposable_profile("SANDBOX\\WDAGUtilityAccount", profile)
            self.assertFalse(path.exists())
            path.mkdir(parents=True)
            save = path / "user3.dat"
            save.write_bytes(b"existing sandbox save")
            with self.assertRaisesRegex(ValueError, "sessão não está limpa"):
                require_disposable_profile("SANDBOX\\WDAGUtilityAccount", profile)
            self.assertEqual(save.read_bytes(), b"existing sandbox save")


if __name__ == "__main__":
    unittest.main()
