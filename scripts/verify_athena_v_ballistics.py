"""Behavioral checks of the Athena VI runtime evidence verifier.

The inputs below are deliberately synthetic. To verify a Windows game session
use run_athena_verification.py validate --extended with the real logs.
"""
import unittest

from run_athena_verification import verify_ballistics


def projectile(stage, identity, weapon, damage, sprite, speed, direction="1", reach="30"):
    return ("projectile", [stage, identity, weapon, "0", str(damage), "0.35", "1.25", reach,
                           "1", "2", direction, "0", sprite, "0", "0", "1.20", str(speed)])


def contact(projectile_id, before, after, immune="0", target="Crawler"):
    return ("projectile-hit", ["Tutorial_01", "Peashooter", projectile_id, target, "41", "Nail",
                               str(before), str(after), immune])


class AthenaEvidenceTests(unittest.TestCase):
    def checks(self, *records):
        return verify_ballistics(records)["checks"]

    def test_reports_configuration_separately_from_measured_cadence(self):
        records = [("shot", ["Tutorial_01", "Peashooter", time, "0.11", "1"])
                   for time in ("1.0", "1.12", "1.24", "1.36", "2.0")]
        result = verify_ballistics(records)
        self.assertEqual(result["configured"]["peashooter_cadence_seconds"], [0.11])
        self.assertAlmostEqual(result["measured"]["peashooter_sustained_median_seconds"], 0.12)
        self.assertTrue(result["checks"]["peashooter_cadencia_medida"])
        self.assertIsNone(verify_ballistics([])["measured"]["peashooter_sustained_median_seconds"])

    def test_too_fast_or_missing_measurements_do_not_pass(self):
        records = [("shot", ["Tutorial_01", "Peashooter", time, "0.11", "1"])
                   for time in ("1.0", "1.06", "1.15", "1.27")]
        self.assertFalse(self.checks(*records)["peashooter_cadencia_medida"])

    def test_crawlid_requires_two_distinct_hits_and_exact_hp(self):
        projectiles = [projectile("spawn", identity, "Peashooter", 4, "pea", 40.9)
                       for identity in ("1", "2")]
        self.assertTrue(self.checks(*projectiles, contact("1", 8, 4), contact("2", 4, 0))[
            "crawlid_dano_cumulativo_sem_duplicacao"])
        self.assertFalse(self.checks(*projectiles, contact("1", 8, 4), contact("1", 4, 0))[
            "crawlid_dano_cumulativo_sem_duplicacao"])
        self.assertFalse(self.checks(*projectiles, contact("1", 8, 0))["crawlid_dano_cumulativo_sem_duplicacao"])

    def test_damaging_an_invincible_enemy_is_rejected(self):
        self.assertTrue(self.checks(contact("1", 8, 8, "1", "Shield"))["imunidade_nativa_respeitada"])
        self.assertFalse(self.checks(contact("1", 8, 4, "1", "Shield"))["imunidade_nativa_respeitada"])

    def test_same_crackshot_changes_projectile_art_damage_and_speed(self):
        start = projectile("spawn", "33", "Crackshot", 5, "crack_bullet_a01", 19.1)
        second = projectile("second-stage", "33", "CrackshotHoming", 3, "crack_comet_a01", 29.1, reach="20")
        self.assertTrue(self.checks(start, second)["crackshot_transformacao"])
        self.assertFalse(self.checks(start, projectile("second-stage", "34", "CrackshotHoming", 3,
                                                       "crack_comet_a01", 29.1, reach="20"))["crackshot_transformacao"])

    def test_roundabout_must_actually_return_faster_and_change_frames(self):
        start = projectile("spawn", "18", "Roundabout", 5, "roundabout_loopA01", 20.0)
        fast = projectile("second-stage", "18", "Roundabout", 5, "roundabout_loopB01", 32.0, "-1")
        slow = projectile("second-stage", "18", "Roundabout", 5, "roundabout_loopB01", 20.0, "-1")
        self.assertTrue(self.checks(start, fast)["roundabout_retorno"])
        self.assertFalse(self.checks(start, slow)["roundabout_retorno"])

    def test_parry_requires_a_contact_bounce_and_card_for_each_phase(self):
        records = [("parry", [identity, stage, phase, target, value])
                   for identity, phase in (("1", "rising"), ("2", "falling"))
                   for stage, target, value in (("start", "", "0"), ("hit", "Crawler", "20"), ("bounce", "", "8"))]
        result = self.checks(*records, ("parry", ["3", "start", "falling", "", "0"]),
                             ("parry", ["3", "miss", "falling", "", "0"]), ("pose", ["parry", "8"]))
        self.assertTrue(result["parry_rising_contato_e_impulso"])
        self.assertTrue(result["parry_falling_contato_e_impulso"])
        self.assertTrue(result["parry_sem_alvo"])
        self.assertTrue(result["parry_pose_original"])
        self.assertFalse(self.checks(*records[:-1])["parry_falling_contato_e_impulso"])


    def test_parry_cannot_mix_an_unrelated_bounce_or_out_of_order_events(self):
        start = ("parry", ["21", "start", "falling", "", "0"])
        hit = ("parry", ["21", "hit", "falling", "Crawler", "20"])
        bounce = ("parry", ["21", "bounce", "falling", "", "8"])
        other = ("parry", ["22", "bounce", "falling", "", "8"])
        self.assertFalse(self.checks(start, hit, other)["parry_falling_contato_e_impulso"])
        self.assertFalse(self.checks(start, bounce, hit)["parry_falling_contato_e_impulso"])
        self.assertTrue(self.checks(start, hit, bounce)["parry_falling_contato_e_impulso"])


    def test_hit_stop_needs_matching_start_and_end_and_correct_elapsed_time(self):
        normal = ("parry-freeze", ["61", "start", "rising", "0.185", "0"])
        ended = ("parry-freeze", ["61", "end", "rising", "0.201", "7"])
        too_short = ("parry-freeze", ["61", "end", "rising", "0.140", "7"])
        other = ("parry-freeze", ["62", "end", "rising", "0.201", "7"])
        self.assertTrue(self.checks(normal, ended)["parry_hit_stop_normal"])
        self.assertFalse(self.checks(normal, too_short)["parry_hit_stop_normal"])
        self.assertFalse(self.checks(normal, other)["parry_hit_stop_normal"])
        axe = ("parry-freeze", ["63", "start", "falling", "0.13875", "0"])
        axe_ended = ("parry-freeze", ["63", "end", "falling", "0.145", "4"])
        self.assertTrue(self.checks(axe, axe_ended)["parry_hit_stop_whetstone"])


if __name__ == "__main__":
    unittest.main()
