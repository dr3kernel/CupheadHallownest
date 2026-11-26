"""Unit tests of the log verifier. Fixtures here are parser inputs, not game evidence."""
import unittest

from run_athena_verification import verify_logs


class VerificationTests(unittest.TestCase):
    run_id = "a" * 32
    barrier = "King's Pass fixture"
    player_log = f"CH_ATHENA_PLAYER {run_id}"

    @classmethod
    def record(cls, payload):
        return f"[Info : Cuphead Hallownest] CH_ATHENA {cls.run_id}|{payload}"

    def setUp(self):
        self.base = [
            "session|1.4.1|sandbox",
            "hero|Tutorial_01|1|3|1|3|0|0|0|0|0|0|0",
            "fixture|passed",
            "fixture|projectile passed",
            "sequence|muzzle|0.42|0.42|8",
            "sequence|impact|0.48|0.48|8",
            "rendered|muzzle|0.42|0.4|0.40",
            "rendered|impact|0.48|0.4|0.50",
            f"obstacle|Tutorial_01|BreakableObject|{self.barrier}|71|2|3|Nail|1|trigger.activated|0|1",
            "hero|Tutorial_01|4|3|1|3|0|0|0|0|0|0|0",
            "hero|Town|1|2|1|3|0|0|0|0|0|0|0",
        ]
        self.base.extend("assert|" + assertion + "|1" for assertion in (
            "damages_enemy", "unrelated tag rejected", "beam terrain and entity deduplication",
            "beam reaches distinct entities on successive pulses", "ghost terrain and entity deduplication",
            "ghost reaches exposed target", "super II starts", "super II restores only its own state",
            *(f"peashooter EX target {i}" for i in range(1, 6)), "peashooter EX piercing cap",
            "charge EX single radial hit", "charge EX respects terrain and reach",
            "converge EX beam blocks on terrain and hits one time per entity",
        ))

    def verify(self, lines=None, player=None, extended=False, raw=""):
        joined = "\n".join(self.record(line) for line in (self.base if lines is None else lines))
        return verify_logs(joined + "\n" + raw, self.player_log if player is None else player,
                           self.run_id, self.barrier, extended)

    def failed(self, check, **kwargs):
        result = self.verify(**kwargs)
        self.assertEqual("failed", result["status"])
        self.assertFalse(result["checks"][check])

    def test_complete_parser_fixture(self):
        self.assertEqual("passed", self.verify()["status"])

    def test_old_hero_binding_marker_is_insufficient(self):
        self.failed("king_pass_slot3_cuphead_visivel", lines=[], raw="CH_HERO_BOUND Knight")

    def test_requires_live_renderer(self):
        self.failed("king_pass_slot3_cuphead_visivel", lines=[
            line.replace("|3|1|3|", "|3|0|3|") for line in self.base
        ])

    def test_rejects_other_profile(self):
        self.failed("slot3_exclusivo", lines=[line.replace("|3|1|3|", "|3|1|2|") for line in self.base])

    def test_requires_exact_obstacle(self):
        self.failed("barreira_nativa_identificada_e_destruida",
                    lines=[line.replace(self.barrier, "other decoration") for line in self.base])

    def test_rejects_missing_fsm_contract(self):
        self.failed("barreira_nativa_identificada_e_destruida",
                    lines=[line.replace("|Nail|1", "|Nail|0") for line in self.base])

    def test_contact_without_state_transition_does_not_prove_destruction(self):
        self.failed("barreira_nativa_identificada_e_destruida", lines=[
            line.replace("|trigger.activated|0|1", "|none|0|0") for line in self.base
        ])

    def test_already_destroyed_contact_does_not_pass(self):
        self.failed("barreira_nativa_identificada_e_destruida", lines=[
            line.replace("|trigger.activated|0|1", "|trigger.activated|1|1") for line in self.base
        ])

    def test_legacy_contact_is_insufficient(self):
        self.failed("logs_e_atestacao_da_sessao", lines=[
            line.replace("|trigger.activated|0|1", "") for line in self.base
        ])

    def test_native_breakable_transition_is_accepted(self):
        result = self.verify(lines=[
            line.replace("|BreakableObject|", "|Breakable|").replace("|trigger.activated|", "|breakable.isBroken|")
            for line in self.base
        ])
        self.assertEqual("passed", result["status"])
        self.assertEqual("breakable.isBroken", result["obstacles"][0]["proof"])

    def test_proof_must_match_native_receiver(self):
        self.failed("barreira_nativa_identificada_e_destruida", lines=[
            line.replace("|trigger.activated|", "|breakable.isBroken|") for line in self.base
        ])

    def test_town_does_not_prove_crossing(self):
        self.failed("barreira_atravessada_e_dirtmouth_alcancada",
                    lines=[line.replace("Tutorial_01|4|", "Tutorial_01|2.8|") for line in self.base])

    def test_requires_town_after_crossing(self):
        self.failed("barreira_atravessada_e_dirtmouth_alcancada",
                    lines=[line for line in self.base if not line.startswith("hero|Town")])

    def test_rejects_oversized_animation(self):
        self.failed("impact_sequencia_e_renderer",
                    lines=[line.replace("sequence|impact|0.48|0.48", "sequence|impact|0.48|50")
                           for line in self.base])

    def test_matches_both_logs_to_run(self):
        self.failed("logs_e_atestacao_da_sessao", player="different session")

    def test_rejects_exception_in_player_despite_clean_bepinex(self):
        self.failed("sem_excecoes_ou_erros", player=self.player_log + "\nArgumentException: failed")

    def test_rejects_runtime_failure_even_without_exception_type(self):
        self.failed("sem_excecoes_ou_erros", raw="CH_RUNTIME_FAILED: failed")

    def test_rejects_assertion_failure(self):
        self.failed("sem_excecoes_ou_erros", raw=self.record("assert|another test|0"))

    def test_rejects_malformed_run_record(self):
        self.failed("logs_e_atestacao_da_sessao", raw=self.record("hero|Tutorial_01"))

    def test_smoke_scope_is_not_extended(self):
        self.failed("dream_nail_reacao_nativa", extended=True)
        self.failed("super_cancelamento_encerramento", extended=True)


if __name__ == "__main__":
    unittest.main()
