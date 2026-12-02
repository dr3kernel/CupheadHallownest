using System;
#if !CUPHEAD_STATIC
using BepInEx.Configuration;
#endif
using UnityEngine;
#if !CUPHEAD_STATIC
using HarmonyLib;
#endif

namespace CupheadHallownest
{
    public enum CupheadCharm
    {
        None = 0,
        SmokeBomb = 1,
        Coffee = 2,
        Heart = 3,
        TwinHeart = 4,
        PSugar = 5,
        Whetstone = 6,
        HeartRing = 7,
        AstralCookie = 8
    }

    internal sealed class CupheadCharmSystem
    {
        private readonly ModEntry mod;
        private readonly ConfigEntry<bool> hideDuringSmokeBombDash;
        private readonly Sprite[] dashSmoke;
        private readonly float dashSmokeScale;
        private CupheadCharm activeCharm = CupheadCharm.SmokeBomb; // Default to signature Smoke Bomb
        private HeartRingParries heartRing;
        private int bonusHpApplied;
        private PlayerData bonusProfile;
        private bool healthSuspended;
        private WhetstoneUse whetstone;
        private int weaponDamageCarry = 50;
        private OriginalDamageCarry originalDamageCarry;
        internal int PreviewOriginalDamage(int milliDamage, out int delta) =>
            originalDamageCarry.Preview(milliDamage, HasTwinHeart ? 90 : HasHeart ? 95 : 100, out delta);
        internal void CommitOriginalDamage(int delta) => originalDamageCarry.Commit(delta);
        internal void ResetOriginalDamage() => originalDamageCarry = default;

        internal CupheadCharm ActiveCharm => activeCharm;

        internal bool HasSmokeBomb => activeCharm == CupheadCharm.SmokeBomb;
        internal bool HasCoffee => activeCharm == CupheadCharm.Coffee;
        internal bool HasHeart => activeCharm == CupheadCharm.Heart;
        internal bool HasTwinHeart => activeCharm == CupheadCharm.TwinHeart;
        internal bool HasPSugar => activeCharm == CupheadCharm.PSugar;
        internal bool HasWhetstone => activeCharm == CupheadCharm.Whetstone;
        internal bool HasHeartRing => activeCharm == CupheadCharm.HeartRing;
        internal bool ProtectsDash(HeroController hero) =>
            HasSmokeBomb && hero != null && hero.cState != null && hero.cState.dashing;

        internal bool HideDuringSmokeBombDash => HasSmokeBomb && hideDuringSmokeBombDash.Value;

        internal CupheadCharmSystem(ModEntry m)
        {
            mod = m;
            hideDuringSmokeBombDash = mod.Config.Bind("OriginalVisual", "HideDuringSmokeBombDash", false,
                "Hide Cuphead during Smoke Bomb dash when its smoke effect is available.");
            dashSmoke = mod.Atlas.TrySequence("dashbomb_smoke_a");
            if (dashSmoke != null) dashSmokeScale = mod.Atlas.ScaleSequence(dashSmoke, DashSmokeWorldSize);
        }

        private const float DashSmokeWorldSize = 1.50f;

        internal bool SpawnDashSmoke(Vector3 point) => HasSmokeBomb && dashSmoke != null &&
            mod.FXPool.Spawn(point, dashSmoke, 0f, dashSmokeScale, DashSmokeWorldSize,
                false, false, "smoke-bomb-dash");

        internal void ResetScene()
        {
            heartRing.Reset();
            whetstone.Reset();
        }

        internal void ResetAirborneParryState()
        {
            whetstone.Reset();
        }

        internal void CycleCharm()
        {
            // The Astral Cookie changes characters. Keep its public enum value but
            // leave it out of Cuphead's single-player loadout.
            int next = ((int)activeCharm + 1) % (int)CupheadCharm.AstralCookie;
            activeCharm = (CupheadCharm)next;
            weaponDamageCarry = 50;
            CupheadAudioSystem.Play("sfx_player_weapon_swap");
            if (mod != null && mod.UI != null)
            {
                mod.UI.ShowNotification("CHARM: " + GetDisplayName().ToUpperInvariant());
            }
            if (mod.EnableDiagnostics.Value)
            {
                mod.Log("CH_CHARM_EQUIPPED charm=" + activeCharm);
            }
        }

        internal void SelectCharm(CupheadCharm selection)
        {
            if (selection == activeCharm) return;
            activeCharm = selection;
            weaponDamageCarry = 50;
        }

        internal void Tick(HeroController hero)
        {
            if (hero == null || !ModEntry.Applies(hero)) return;

            // Coffee charm: Passive Super Meter builder (+0.80% per second on 100-scale meter, matching Cuphead 0.40/50s)
            if (HasCoffee && mod.Super != null && mod.Inputs?.IsInputAllowed() == true)
            {
                mod.Super.AddMeter(0.80f * Time.deltaTime);
            }

            RefreshHealthBonus(hero.playerData);
        }

        private bool RefreshHealthBonus(PlayerData profile)
        {
            if (healthSuspended) return false;
            if (profile != bonusProfile)
            {
                ReleaseHealthBonus();
                bonusProfile = profile;
            }

            if (profile == null) return false;
            int desired = DesiredHealthBonus(profile);
            int delta = desired - bonusHpApplied;
            if (delta == 0) return false;
            bonusHpApplied = desired;
            ApplyHealthDelta(profile, delta);
            if (GameManager.instance != null && GameManager.instance.ui != null)
                PlayMakerFSM.BroadcastEvent("UPDATE BLUE HEALTH");
            return delta > 0;
        }

        private int DesiredHealthBonus(PlayerData profile) =>
            CharmHealthRules.HealthBonus(HasTwinHeart ? 2 : HasHeart ? 1 : HasHeartRing ? heartRing.BonusHealth : 0,
                profile.GetBool("equippedCharm_27"), BossSequenceController.BoundShell);

        private static void ApplyHealthDelta(PlayerData profile, int delta)
        {
            profile.maxHealth = Math.Max(1, profile.maxHealth + delta);
            if (profile.health > 0)
                profile.health = CharmHealthRules.ClampMasks(profile.health + Math.Max(0, delta), profile.maxHealth);
            profile.prevHealth = CharmHealthRules.ClampMasks(profile.prevHealth, profile.maxHealth);
        }

        internal void ReleaseHealthBonus()
        {
            if (bonusProfile != null && bonusHpApplied != 0)
                ApplyHealthDelta(bonusProfile, -bonusHpApplied);
            bonusProfile = null;
            bonusHpApplied = 0;
        }

        internal struct HealthScope
        {
            private readonly CupheadCharmSystem manager;
            private readonly PlayerData profile;
            private readonly int health, previousHealth, bonus;

            internal HealthScope(CupheadCharmSystem manager, PlayerData profile, int bonus)
            {
                this.manager = manager;
                this.profile = profile;
                this.bonus = bonus;
                health = profile.health;
                previousHealth = profile.prevHealth;
                manager.healthSuspended = true;
                manager.bonusHpApplied = 0;
                ApplyHealthDelta(profile, -bonus);
            }

            internal void Restore(bool recomputed)
            {
                if (manager == null) return;
                manager.healthSuspended = false;
                if (manager.bonusProfile != profile) return;

                if (recomputed)
                {
                    manager.bonusHpApplied = manager.DesiredHealthBonus(profile);
                    ApplyHealthDelta(profile, manager.bonusHpApplied);
                }
                else
                {
                    manager.bonusHpApplied = bonus;
                    profile.maxHealth += bonus;
                    profile.health = health;
                    profile.prevHealth = previousHealth;
                }
            }
        }

        internal HealthScope SuspendHealthBonus(PlayerData profile)
        {
            if (healthSuspended || bonusHpApplied == 0 || profile == null || profile != bonusProfile) return default;
            return new HealthScope(this, profile, bonusHpApplied);
        }

        internal const int WhetstoneDamage = 16;
        internal bool CanUseWhetstone(bool enemy) => whetstone.CanStrike(HasWhetstone, enemy);
        internal void SpendWhetstoneOnParry() => whetstone.SpendOnParry();

        internal ParryReward ClaimParryReward(HeroController hero, CupheadParryEngine attempt, float multiplier)
        {
            if (!ModEntry.Applies(hero) || !attempt.TryClaimContactReward()) return default;

            var reward = heartRing.Decide(HasHeartRing, multiplier);
            if (reward.Heal)
            {
                if (!RefreshHealthBonus(hero.playerData)) hero.AddHealth(1);
                var visual = mod.Visual;
                var center = visual != null ? visual.ParryVisualCenter :
                    mod.Host.Feet + Vector3.up * ParryGeometry.CenterHeight(mod.VisualScale);
                mod.Effects?.HeartRing(center, visual?.PixelScale ?? mod.VisualScale);
                visual?.QueueHealerFlash();
                if (!CupheadAudioSystem.TryPlayVariation("sfx_player_charmhealer_extraheart"))
                    CupheadAudioSystem.Play("sfx_player_health_up");
                if (mod.EnableDiagnostics.Value) mod.Log("CH_HEART_RING_HEAL parry=" + heartRing.Count);
            }

            var super = mod.Super;
            if (reward.Meter <= 0f || super == null) return reward;
            float before = super.Meter;
            super.AddMeter(reward.Meter);
            float gained = super.Meter - before;
            if (gained > 0f) CupheadAudioSystem.PlayParryMeter(super.Meter >= SuperMeter.Capacity);
            return new ParryReward(false, gained);
        }

        internal bool HasWeaponPenalty => HasHeart || HasTwinHeart;

        internal int WeaponDamage(int damage, out int remainder) =>
            BallisticRules.DiscountWeaponDamage(damage, HasTwinHeart ? 90 : 95, weaponDamageCarry, out remainder);

        internal void CommitWeaponDamage(int remainder) { weaponDamageCarry = remainder; }

        internal string GetDisplayName()
        {
            switch (activeCharm)
            {
                case CupheadCharm.SmokeBomb: return "Smoke Bomb";
                case CupheadCharm.Coffee: return "Coffee";
                case CupheadCharm.Heart: return "Heart (+1 HP)";
                case CupheadCharm.TwinHeart: return "Twin Heart (+2 HP)";
                case CupheadCharm.PSugar: return "P. Sugar";
                case CupheadCharm.Whetstone: return "Whetstone";
                case CupheadCharm.HeartRing: return "Heart Ring";
                case CupheadCharm.AstralCookie: return "Astral Cookie";
                default: return "None";
            }
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(GameManager), "SaveGame", typeof(int), typeof(Action<bool>))]
#endif
    internal static class NativeSaveHealthPatch
    {
        private static int saveHealthLogsRemaining = 32;

        internal static void Prefix(GameManager __instance, out CupheadCharmSystem.HealthScope __state)
        {
            var mod = ModEntry.Instance;
            var pd = __instance != null ? __instance.playerData : null;
            int beforeMax = pd != null ? pd.maxHealth : -1;
            int beforeHp = pd != null ? pd.health : -1;
            __state = mod?.Charms?.SuspendHealthBonus(pd) ?? default;
            if (mod != null && mod.EnableDiagnostics.Value && pd != null && saveHealthLogsRemaining > 0)
            {
                saveHealthLogsRemaining--;
                mod.Log($"CH_SAVE_HEALTH phase=suspend hp={beforeHp}/{beforeMax}->{pd.health}/{pd.maxHealth} charm={mod.Charms?.ActiveCharm}");
            }
        }

        internal static void Finalizer(GameManager __instance, CupheadCharmSystem.HealthScope __state)
        {
            __state.Restore(recomputed: false);
            var mod = ModEntry.Instance;
            var pd = __instance != null ? __instance.playerData : null;
            if (mod != null && mod.EnableDiagnostics.Value && pd != null && saveHealthLogsRemaining > 0)
            {
                saveHealthLogsRemaining--;
                mod.Log($"CH_SAVE_HEALTH phase=restore hp={pd.health}/{pd.maxHealth} charm={mod.Charms?.ActiveCharm}");
            }
        }
    }

#if !CUPHEAD_STATIC
    [HarmonyPatch(typeof(HeroController), "CharmUpdate")]
#endif
    internal static class NativeCharmHealthPatch
    {
        internal static void Prefix(HeroController __instance, out CupheadCharmSystem.HealthScope __state)
        {
            __state = ModEntry.Instance?.Charms?.SuspendHealthBonus(__instance.playerData) ?? default;
        }

        internal static void Finalizer(CupheadCharmSystem.HealthScope __state)
        {
            __state.Restore(recomputed: true);
        }
    }

}
