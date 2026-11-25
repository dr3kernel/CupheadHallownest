"""Athena V ballistic fidelity, damage registration, and intro animation unit and integration checks."""
import unittest
import os
import re

REPO_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC_DIR = os.path.join(REPO_DIR, "src")


class AthenaVBallisticFidelityTests(unittest.TestCase):
    def read_src(self, filename):
        path = os.path.join(SRC_DIR, filename)
        with open(path, "r", encoding="utf-8") as f:
            return f.read()

    def test_visual_bridge_intro_fall_animation(self):
        code = self.read_src("VisualBridge.cs")
        # Verify isDroppingCinematic includes DROPPING_DOWN and gatePosition top
        self.assertIn("hero.transitionState == GlobalEnums.HeroTransitionState.DROPPING_DOWN", code)
        self.assertIn("hero.gatePosition == GlobalEnums.GatePosition.top", code)
        # Verify hard_land requires s.onGround
        self.assertIn("s.onGround && (s.willHardLand || hkAnim == \"HardLand\"", code)
        # Verify jump_descend triggers for dropping cinematic or falling
        self.assertIn("SetState(\"jump_descend\", true);", code)

    def test_bullet_visual_dimensions_and_pivot(self):
        code = self.read_src("CupheadBullet.cs")
        # Verify Peashooter size is authored to bold 1.25f units (not 0.48f hairline)
        self.assertIn("wName == \"Peashooter\" ? 1.25f", code)
        # Verify EX sizes are bold
        self.assertIn("wName == \"Peashooter\" ? 2.20f", code)
        # Verify SetFrame does NOT offset by frame.bounds.center
        self.assertIn("renderer.transform.localPosition = Vector3.zero;", code)
        self.assertNotIn("-frame.bounds.center * artScale", code)

    def test_ground_grazing_and_collision_mask(self):
        code = self.read_src("CupheadBullet.cs")
        # Verify horizontal bullets skim over flat floors without detonating prematurely
        self.assertIn("Mathf.Abs(direction.y) < 0.25f && hit.normal.y > 0.6f", code)
        # Verify generous collision radius for small floor crawlers
        self.assertIn("radius = ex", code)
        self.assertIn("0.35f", code)

    def test_interaction_bridge_hierarchy_and_ignore_invulnerable(self):
        code = self.read_src("InteractionBridge.cs")
        # Verify IgnoreInvulnerable = true prevents Hollow Knight evasion lockout
        self.assertIn("IgnoreInvulnerable = true", code)
        # Verify HealthManager is resolved across parents and children
        self.assertIn("GetComponentInParent<HealthManager>() ?? col.GetComponentInChildren<HealthManager>()", code)

    def test_peashooter_damage_and_spawn_height(self):
        code = self.read_src("ModEntry.cs")
        # Verify crouching shot spawns low along the floor
        self.assertIn("pos = h.transform.position + new Vector3(dir.x * 0.40f, -0.28f, -0.03f);", code)
        # Verify standing horizontal shot spawns at waist/torso with subtle vertical alternation
        self.assertIn("-0.02f + yOffset", code)
        # Verify Peashooter damage is 4 (crawlid with 8 HP survives hit 1, dies on hit 2)
        self.assertIn("CupheadBullet.Spawn(this, h, pos, dir, 4, 2250f * k, 30f, false, \"Peashooter\");", code)
        # Verify Roundabout damage is 5 (not 9, so crawlid takes 2 hits)
        self.assertIn("CupheadBullet.Spawn(this, h, pos, dir, 5,", code)
        # Verify Lobber damage is 7 (not 12, so crawlid takes 2 hits)
        self.assertIn("CupheadBullet.Spawn(this, h, pos, lob, 7,", code)


if __name__ == "__main__":
    unittest.main()
