import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from inventory import inventory, write_reports


TRANSITION = "12345678901234567890123456789000"
PLAYMAKER = "12345678901234567890123456789001"
ASSET = "12345678901234567890123456789002"
MATERIAL = "12345678901234567890123456789003"
SCENES = ("Assets/Scenes/ZFirst.unity", "Assets/Scenes/Second.unity")
HEADER = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"


class InventoryTests(unittest.TestCase):
    def setUp(self):
        temporary = TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.project = self.root / "Project"
        self.put("Assets/Scripts/TransitionPoint.cs", "class TransitionPoint {}")
        self.put("Assets/Scripts/TransitionPoint.cs.meta", f"guid: {TRANSITION}")
        self.put("Assets/Plugins/PlayMaker.dll", "fixture")
        self.put("Assets/Plugins/PlayMaker.dll.meta", f"guid: {PLAYMAKER}")
        self.put("Assets/Resources/Reference.asset", HEADER + f"link: {{fileID: 3, guid: {MATERIAL}, type: 2}}\n")
        self.put("Assets/Resources/Reference.asset.meta", f"guid: {ASSET}")
        self.put("Assets/Material.mat", HEADER)
        self.put("Assets/Material.mat.meta", f"guid: {MATERIAL}")
        self.settings()
        self.first_scene()
        self.put(SCENES[1], HEADER + "--- !u!1 &1\nGameObject:\n  m_Name: 'left door'\n")

    def put(self, path, value):
        target = self.project / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(value + "\n", encoding="utf-8")

    def settings(self, include_destination=True):
        settings = ["EditorBuildSettings:", "  m_Scenes:"]
        for index, path in enumerate(SCENES):
            guid = f"{index + 2:032d}"
            self.put(path + ".meta", f"guid: {guid}")
            enable = int(index == 0 or include_destination)
            settings.extend([f"  - enabled: {enable}", f"    path: {path}", f"    guid: {guid}"])
        self.put("ProjectSettings/EditorBuildSettings.asset", "\n".join(settings))

    def first_scene(self, target="Second", gate="left door"):
        self.put(SCENES[0], HEADER + f"""--- !u!1 &42
GameObject:
  m_Name: Speaker
--- !u!114 &10
MonoBehaviour:
  m_GameObject: {{fileID: 42}}
  m_Script: {{fileID: 11500000, guid: {TRANSITION}, type: 3}}
  targetScene: {target}
  entryPoint: {gate}
  linkedAsset: {{fileID: 1, guid: {ASSET}, type: 2}}
--- !u!114 &11
MonoBehaviour:
  m_GameObject: {{fileID: 42}}
  m_Script: {{fileID: 9, guid: {PLAYMAKER}, type: 3}}
  fsm:
    name: Talk
      actionData:
        actionNames:
        - HutongGames.PlayMaker.Actions.StartConversation
        - PlayerDataBoolTest
        strings:
        - SetPlayerDataBool
""")

    def report(self, order=None):
        return inventory(self.project, None, order)

    def errors(self):
        return {error["code"] for error in self.report()["errors"]}

    def test_order_dependency_graph_and_fsm(self):
        report = self.report()
        self.assertFalse(report["errors"])
        self.assertEqual(report["assetGraph"][SCENES[0]]["dependencies"],
                         ["Assets/Plugins/PlayMaker.dll", "Assets/Resources/Reference.asset",
                          "Assets/Scripts/TransitionPoint.cs"])
        self.assertEqual(report["assetGraph"]["Assets/Resources/Reference.asset"]["dependencies"],
                         ["Assets/Material.mat"])
        evidence = report["serializedEvidence"][SCENES[0]]["playMaker"][0]
        self.assertEqual(evidence["object"], "Speaker")
        self.assertEqual(evidence["actions"], ["PlayerDataBoolTest", "StartConversation"])
        self.assertEqual(report["serializedEvidence"][SCENES[1]]["landingObjects"], ["left door"])
        output = self.root / "results"
        write_reports(report, output)
        self.assertEqual((output / "scenes.txt").read_text().splitlines(), list(SCENES))
        self.assertEqual(json.loads((output / "inventory.json").read_text())["sceneOrderSha256"],
                         report["sceneOrderSha256"])

    def test_missing_scene_file(self):
        (self.project / SCENES[1]).unlink()
        self.assertIn("missing-scene", self.errors())

    def test_importer_metadata_adds_transitive_dependency(self):
        shader_guid = "12345678901234567890123456789004"
        self.put("Assets/Example.shader", "fixture")
        self.put("Assets/Example.shader.meta", f"guid: {shader_guid}")
        self.put("Assets/Material.mat.meta",
                 f"guid: {MATERIAL}\nexternal: {{fileID: 1, guid: {shader_guid}, type: 3}}")
        report = self.report()
        self.assertEqual(report["assetGraph"]["Assets/Material.mat"]["dependencies"], ["Assets/Example.shader"])
        self.assertIn("Assets/Example.shader", report["assetGraph"])

    def test_mixer_parameter_guid_is_not_a_reference(self):
        self.put("Assets/Resources/Reference.asset",
                 HEADER + f"m_ExposedParameters:\n- guid: {MATERIAL}\n  name: Volume\n")
        report = self.report()
        self.assertEqual(report["assetGraph"]["Assets/Resources/Reference.asset"]["dependencies"], [])
        self.assertEqual(report["assetGraph"]["Assets/Resources/Reference.asset"]["unresolvedGuids"], [])

    def test_wrong_guid(self):
        self.put(SCENES[1] + ".meta", "guid: 11111111111111111111111111111111")
        self.assertIn("scene-guid-mismatch", self.errors())

    def test_unregistered_scene(self):
        self.put("Assets/Scenes/Unregistered.unity", HEADER)
        self.assertIn("unregistered-scene", self.errors())

    def test_target_disabled(self):
        self.settings(include_destination=False)
        self.assertIn("transition-target-not-enabled", self.errors())

    def test_wrong_case_target(self):
        self.first_scene(target="second")
        self.assertIn("transition-target-not-enabled", self.errors())

    def test_broken_gate(self):
        self.first_scene(gate="lost gate")
        self.assertIn("landing-gate-not-declared", self.errors())

    def test_dynamic_gate(self):
        self.first_scene(gate="dreamGate")
        self.assertFalse(self.errors())

    def test_order_change(self):
        self.assertEqual(self.report(order="a" * 64)["errors"][0]["code"], "build-scene-order-hash")

    def test_gate_may_be_prefab_instance(self):
        self.first_scene(gate="prefab gate")
        self.put(SCENES[1], HEADER + "--- !u!1001 &1\nPrefabInstance:\n")
        report = self.report()
        self.assertFalse(report["errors"])
        self.assertEqual(report["review"][0]["code"], "landing-gate-not-declared")


if __name__ == "__main__":
    unittest.main()
