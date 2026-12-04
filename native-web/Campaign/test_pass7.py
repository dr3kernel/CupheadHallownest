import struct
import unittest

from pass7 import patch_edit_mesh_cleanup, patch_persistent_asset_guard, patch_transition
from structural import clear_embedded_video, patch_save, resource_ranges


class Pass7PatchTests(unittest.TestCase):
    GUID = "a" * 32

    def test_edit_mesh_cleanup_preserves_runtime_destroy_and_is_idempotent(self):
        original = ("\t\t\tObject.Destroy(mesh);\n\t\t\tObject.Destroy(meshColliderMesh);\n"
                    "\tpublic override void Build()\n")
        updated = patch_edit_mesh_cleanup(original)
        self.assertIn("Object.Destroy(value);", updated)
        self.assertIn("!UnityEditor.EditorUtility.IsPersistent(value)", updated)
        self.assertEqual(updated, patch_edit_mesh_cleanup(updated))

    def test_editor_skips_persistent_assets_and_preserves_runtime_cleanup(self):
        original = "\t\t\tObject.DestroyImmediate(obj);\n"
        updated = patch_persistent_asset_guard(original)
        self.assertIn("#if UNITY_EDITOR\n", updated)
        self.assertIn("UnityEditor.EditorUtility.IsPersistent(obj)", updated)
        self.assertTrue(updated.endswith(original))
        self.assertEqual(updated, patch_persistent_asset_guard(updated))

    def test_save_patch_keeps_online_dispatch_and_aborts_failed_temp_before_promotion(self):
        def method(name, arguments):
            return (f"\tpublic override void {name}(int slotIndex, {arguments}Action<bool> callback)\n"
                    "\t{\n\t\tif (onlineSubsystem != null)\n\t\t{\n"
                    f"\t\t\tonlineSubsystem.{name}(slotIndex, callback);\n\t\t\treturn;\n\t\t}}\n"
                    "\t\tCoreLoop.InvokeNext(() =>\n\t\t{\n\t\t\tcallback(successful);\n\t\t});\n\t}\n")

        anchor = "\tprivate int GetBackupNumber(string backupPath)\n"
        original = method("WriteSaveSlot", "byte[] bytes, ") + method("ClearSaveSlot", "") + anchor
        updated = patch_save(original)
        self.assertEqual(updated.count("HorizonWebGLBootstrap.PersistSaveSlot("), 2)
        self.assertIn("onlineSubsystem.WriteSaveSlot(slotIndex, callback);", updated)
        self.assertIn("Guid.NewGuid()", updated)
        self.assertIn("FileMode.CreateNew", updated)
        self.assertRegex(updated, r"file.Write\(bytes, 0, bytes.Length\);\n\s+\}\n\s+if \(File.Exists\(path\)\)")
        self.assertRegex(updated, r"File.Replace\(temp, path, backup \+ GetBackupNumber\(backup\)\);")
        self.assertRegex(updated, r"Debug.LogException\(error\);\n\s+return false;\n\s+\}\n\s+finally")
        self.assertIn("File.Delete(temp);", updated)
        self.assertTrue(updated.endswith(anchor))
        self.assertEqual(updated, patch_save(updated))

    def test_internal_resource_range_validates_bounds(self):
        name = b"sharedassets5.resource"
        header = b"UnityWebData1.0\0" + struct.pack("<I", 32 + len(name))
        entry = struct.pack("<III", 32 + len(name), 4, len(name)) + name
        self.assertEqual(list(resource_ranges(header + entry + b"test")), [(name.decode(), 32 + len(name), 4)])
        with self.assertRaisesRegex(ValueError, "Invalid UnityWebData entry"):
            list(resource_ranges(header + entry + b"tes"))

    def test_clear_only_the_verified_embedded_reference(self):
        clip = "b" * 32
        text = (f"  m_Script: {{fileID: 11500000, guid: {self.GUID}, type: 3}}\n"
                f"  m_Name: Intro\n  videoAssetPath: intro\n  audioAssetPath: audio\n"
                f"  embeddedVideoClip: {{fileID: 32900000, guid: {clip}, type: 3}}\n")
        expected = text[:text.index("  embeddedVideoClip:")] + "  embeddedVideoClip: {fileID: 0}\n"
        self.assertEqual(clear_embedded_video(text, clip, self.GUID, "Intro"), expected)
        with self.assertRaisesRegex(ValueError, "Unexpected embedded"):
            clear_embedded_video(text, "c" * 32, self.GUID, "Intro")

    def test_change_is_scoped_to_the_transition_component(self):
        entry = (
            "--- !u!114 &11\nMonoBehaviour:\n"
            f"  m_Script: {{fileID: 11500000, guid: {self.GUID}, type: 3}}\n"
            "  targetScene: Old\n  entryPoint: left1\n"
        )
        other = entry.replace("&11", "&12")
        output = patch_transition(entry + other, "11", self.GUID, ("Old", "left1"), ("New", "right1"))
        self.assertEqual(output, entry.replace("Old", "New").replace("left1", "right1") + other)

    def test_dynamic_door_can_retain_only_its_fsm_route(self):
        entry = (
            "--- !u!114 &77\nMonoBehaviour:\n"
            f"  m_Script: {{fileID: 11500000, guid: {self.GUID}, type: 3}}\n"
            "  targetScene: 0.\n  entryPoint: left1\n"
        )
        output = patch_transition(entry, "77", self.GUID, ("0.", "left1"), ("", ""))
        self.assertTrue(output.endswith("  targetScene:\n  entryPoint:\n"))

    def test_refuses_changed_component_type_or_values(self):
        entry = (
            "--- !u!114 &11\nMonoBehaviour:\n"
            f"  m_Script: {{fileID: 11500000, guid: {self.GUID}, type: 3}}\n"
            "  targetScene: Existing\n  entryPoint: left1\n"
        )
        with self.assertRaisesRegex(ValueError, "Missing TransitionPoint"):
            patch_transition(entry, "11", "b" * 32, ("Existing", "left1"), ("New", "left1"))
        with self.assertRaisesRegex(ValueError, "anchor changed"):
            patch_transition(entry, "11", self.GUID, ("Old", "left1"), ("New", "left1"))
