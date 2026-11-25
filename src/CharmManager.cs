using System;
using UnityEngine;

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

    internal sealed class CharmManager
    {
        private readonly ModEntry mod;
        private CupheadCharm activeCharm = CupheadCharm.SmokeBomb; // Default to signature Smoke Bomb
        private int parryCounter = 0;
        private int bonusHpApplied = 0;
        private bool wasDashInvulnerable = false;

        internal CupheadCharm ActiveCharm => activeCharm;

        internal bool HasSmokeBomb => activeCharm == CupheadCharm.SmokeBomb;
        internal bool HasCoffee => activeCharm == CupheadCharm.Coffee;
        internal bool HasHeart => activeCharm == CupheadCharm.Heart;
        internal bool HasTwinHeart => activeCharm == CupheadCharm.TwinHeart;
        internal bool HasPSugar => activeCharm == CupheadCharm.PSugar;
        internal bool HasWhetstone => activeCharm == CupheadCharm.Whetstone;
        internal bool HasHeartRing => activeCharm == CupheadCharm.HeartRing;
        internal bool HasAstralCookie => activeCharm == CupheadCharm.AstralCookie;

        internal CharmManager(ModEntry m)
        {
            mod = m;
        }

        internal void ResetScene()
        {
            parryCounter = 0;
            wasDashInvulnerable = false;
        }

        internal void CycleCharm()
        {
            int next = ((int)activeCharm + 1) % 9;
            activeCharm = (CupheadCharm)next;
            AudioManager.Play("sfx_player_weapon_swap");
            if (mod != null && mod.UI != null)
            {
                mod.UI.ShowNotification("CHARM: " + GetDisplayName().ToUpperInvariant());
            }
            if (mod.EnableDiagnostics.Value)
            {
                mod.Log("CH_CHARM_EQUIPPED charm=" + activeCharm);
            }
        }

        internal void Tick(HeroController hero)
        {
            if (hero == null || !ModEntry.Applies(hero)) return;

            // Smoke Bomb dash invulnerability recovery
            if (wasDashInvulnerable && (hero.cState == null || !hero.cState.dashing))
            {
                wasDashInvulnerable = false;
                if (hero.cState != null && !hero.cState.hazardRespawning && (mod.Super == null || !mod.Super.IsInvincible))
                {
                    hero.cState.invulnerable = false;
                }
            }

            // Coffee charm: Passive Super Meter builder (+0.40% per second)
            if (HasCoffee && mod.Super != null)
            {
                mod.Super.AddMeter(0.40f * Time.deltaTime);
            }

            // Heart & Twin Heart HP adjustments (safe: no full health cheat)
            var pd = PlayerData.instance;
            if (pd != null)
            {
                int targetBonusHp = HasTwinHeart ? 2 : (HasHeart ? 1 : 0);
                if (targetBonusHp != bonusHpApplied)
                {
                    int diff = targetBonusHp - bonusHpApplied;
                    bonusHpApplied = targetBonusHp;

                    pd.maxHealthBase += diff;
                    pd.maxHealth += diff;
                    if (diff > 0)
                    {
                        pd.health = Mathf.Min(pd.health + diff, pd.maxHealth);
                    }
                    else
                    {
                        pd.health = Mathf.Clamp(pd.health, 1, pd.maxHealth);
                    }

                    if (GameManager.instance != null && GameManager.instance.ui != null)
                    {
                        PlayMakerFSM.BroadcastEvent("UPDATE BLUE HEALTH");
                    }
                }
            }
        }

        internal void OnDashStart(HeroController hero)
        {
            if (hero == null) return;

            if (HasSmokeBomb || (hero.cState != null && hero.cState.shadowDashing))
            {
                if (hero.cState != null)
                {
                    hero.cState.shadowDashing = true;
                    hero.cState.invulnerable = true;
                    wasDashInvulnerable = true;
                }
            }
        }

        internal void OnParrySuccess(HeroController hero, GameObject target)
        {
            if (hero == null) return;
            parryCounter++;

            // Heart Ring: 1st, 3rd, and 6th parry restores 1 HP
            if (HasHeartRing)
            {
                if (parryCounter == 1 || parryCounter == 3 || parryCounter == 6)
                {
                    hero.AddHealth(1);
                    AudioManager.Play("sfx_player_health_up");
                    if (mod.EnableDiagnostics.Value) mod.Log("CH_HEART_RING_HEAL parry=" + parryCounter);
                }
            }

            // Whetstone: first parry deals an extra 16 damage (scaled with nail progression)
            if (HasWhetstone && target != null)
            {
                int baseDamage = 16;
                int scaledDamage = Mathf.RoundToInt(baseDamage * GetNailMultiplier());
                var hit = new HitInstance
                {
                    Source = hero.gameObject,
                    AttackType = AttackTypes.Nail,
                    DamageDealt = scaledDamage,
                    Direction = 90f,
                    CircleDirection = false,
                    IgnoreInvulnerable = true,
                    Multiplier = 1f,
                    MagnitudeMultiplier = 1f,
                    MoveDirection = false,
                    IsExtraDamage = false
                };
                HitTaker.Hit(target, hit);
                AudioManager.Play("sfx_player_parry_axe_01");
                if (mod.EnableDiagnostics.Value) mod.Log("CH_WHETSTONE_SLASH dmg=" + scaledDamage);
            }
        }

        internal float GetDamageMultiplier()
        {
            float mult = 1.0f;
            if (HasHeart) mult *= 0.95f;      // -5% damage debuff
            if (HasTwinHeart) mult *= 0.90f;  // -10% damage debuff

            // Multiply by nail level progression
            mult *= GetNailMultiplier();
            return mult;
        }

        internal float GetNailMultiplier()
        {
            var pd = PlayerData.instance;
            if (pd == null) return 1.0f;
            int nailDmg = pd.nailDamage;
            // Old Nail = 5 (1.0x), Sharpened = 9 (1.20x), Channeled = 13 (1.40x), Coiled = 17 (1.60x), Pure = 21 (1.80x)
            return Mathf.Max(1.0f, 1.0f + (nailDmg - 5) * 0.05f);
        }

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
}
