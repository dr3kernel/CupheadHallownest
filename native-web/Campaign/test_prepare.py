from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import prepare


class PreparationTests(unittest.TestCase):
    def setUp(self):
        temporary = TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name).resolve()
        self.source, self.media, self.work = (root / part for part in ("Source", "Media", "Run"))
        for path in (self.source / "Assets", self.source / "Packages",
                     self.source / "ProjectSettings", self.source / "Library", self.media):
            path.mkdir(parents=True)
        self.settings = b"fixture settings"
        (self.source / "ProjectSettings/EditorBuildSettings.asset").write_bytes(self.settings)
        (self.source / "ProjectSettings/ProjectVersion.txt").write_text(
            f"m_EditorVersion: {prepare.UNITY_VERSION}\n", encoding="utf-8")
        self.addCleanup(patch.stopall)
        patch.object(prepare, "WORK", root).start()

    def test_missing_media_fails_before_making_a_copy(self):
        with self.assertRaisesRegex(ValueError, "atlas_player"):
            prepare.prepare(self.source, self.media, self.work)
        self.assertFalse(self.work.exists())
        self.assertFalse((self.source / "Assets/Editor").exists())

    def test_prepares_only_the_disposable_project(self):
        for key in prepare.MEDIA_KEYS:
            (self.media / key).mkdir()
        (self.media / "atlas_player/example.meta").write_text("fixture", encoding="utf-8")
        report = {"buildSettingsSha256": sha256(self.settings).hexdigest()}
        with patch.object(prepare, "inventory", return_value=report), \
             patch.object(prepare, "write_reports", return_value=[]), \
             patch.object(prepare.subprocess, "run") as integrate:
            prepare.prepare(self.source, self.media, self.work)
        project = self.work / "Project"
        self.assertFalse((project / "Library").exists())
        self.assertFalse((self.source / "Assets/Editor").exists())
        self.assertTrue((project / "Assets/Editor/HorizonCampaignBuild.cs").is_file())
        self.assertTrue((project / "Assets/Resources/CupheadHallownest/atlas_player/example.meta").is_file())
        self.assertEqual(integrate.call_args.args[0][-2:], [str(self.source), str(project)])
        self.assertEqual((self.source / "ProjectSettings/EditorBuildSettings.asset").read_bytes(), self.settings)

    def test_no_copy_on_blocking_inventory_error(self):
        for key in prepare.MEDIA_KEYS:
            (self.media / key).mkdir()
        with patch.object(prepare, "inventory", return_value={}), \
             patch.object(prepare, "write_reports", return_value=[{"code": "missing-scene"}]), \
             self.assertRaisesRegex(ValueError, "Campaign preflight failed"):
            prepare.prepare(self.source, self.media, self.work)
        self.assertFalse((self.work / "Project").exists())
        with patch.object(prepare, "inventory"), \
             patch.object(prepare, "write_reports", return_value=[{"code": "missing-scene"}]), \
             self.assertRaisesRegex(ValueError, "Campaign preflight failed"):
            prepare.prepare(self.source, self.media, self.work.with_name("Diagnostic"), diagnostic=True)

    def test_diagnostic_copy_preserves_transition_findings(self):
        for key in prepare.MEDIA_KEYS:
            (self.media / key).mkdir()
        report = {"buildSettingsSha256": sha256(self.settings).hexdigest()}
        findings = [{"code": "transition-target-not-enabled"}]
        with patch.object(prepare, "inventory", return_value=report), \
             patch.object(prepare, "write_reports", return_value=findings) as write_reports, \
             patch.object(prepare.subprocess, "run"):
            prepare.prepare(self.source, self.media, self.work, diagnostic=True)
        write_reports.assert_called_once_with(report, self.work)
        self.assertTrue((self.work / "Project/Assets/Editor/HorizonCampaignBuild.cs").is_file())
