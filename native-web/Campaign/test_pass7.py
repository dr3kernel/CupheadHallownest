import unittest

from pass7 import patch_edit_mesh_cleanup, patch_persistent_asset_guard, patch_transition, patch_web_save_sync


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

    def test_web_sync_runs_only_after_success_in_each_local_slot_mutation(self):
        body = ("\t{\n\t\tCoreLoop.InvokeNext(() =>\n\t\t{\n\t\t\tif (callback != null)\n"
                "\t\t\t{\n\t\t\t\tcallback(successful);\n\t\t\t}\n\t\t});\n\t}\n")
        original = "".join(f"\tpublic override void {name}(int slotIndex, Action<bool> callback)\n{body}"
                           for name in ("WriteSaveSlot", "ClearSaveSlot", "OtherMethod"))
        updated = patch_web_save_sync(original)
        self.assertEqual(updated.count("#if UNITY_WEBGL && !UNITY_EDITOR\n"
                                       "\t\tif (successful) HorizonWebGLBootstrap.SyncSaveSlots();\n#endif\n"), 2)
        self.assertTrue(updated.endswith(f"\tpublic override void OtherMethod(int slotIndex, Action<bool> callback)\n{body}"))
        self.assertEqual(updated, patch_web_save_sync(updated))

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
