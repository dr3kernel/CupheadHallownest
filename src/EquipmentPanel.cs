using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using Weapon = CupheadHallownest.ModEntry.Weapon;
using SuperType = CupheadHallownest.CupheadSuperSystem.SuperType;

namespace CupheadHallownest
{
    // Equipment is stored outside Hollow Knight's save data, keyed by its active slot.
    internal sealed class EquipmentPanel : MonoBehaviour
    {
        private ModEntry mod;
        private int slot = -1;
        private CupheadSuperSystem appliedSuper;
        private ConfigFile file;
        private ConfigEntry<Weapon> shotA, shotB;
        private ConfigEntry<SuperType> super;
        private ConfigEntry<CupheadCharm> charm;
        private bool usingB, open, help;
        private float nextStats;
        private string stats;

        internal void Init(ModEntry owner) => mod = owner;

        internal void Bind(int activeSlot)
        {
            if (activeSlot < 1 || activeSlot > 4) return;
            if (slot == activeSlot && appliedSuper == mod.Super) return;
            if (slot != activeSlot)
            {
                mod.Charms.ResetOriginalDamage();
                slot = activeSlot;
                usingB = false;
                open = false;
                try
                {
                    file = new ConfigFile(Path.Combine(Paths.ConfigPath, ModEntry.Id + ".equip-v1-slot" + slot + ".cfg"), false);
                    file.SaveOnConfigSet = false;
                    BindEntries();
                }
                catch (Exception error)
                {
                    file = null;
                    mod.Log("CH_EQUIPMENT_UNAVAILABLE " + error.Message);
                }
            }
            appliedSuper = mod.Super;
            Apply(false);
        }

        private void BindEntries()
        {
            shotA = file.Bind("Equipment", "ShotA", Weapon.Peashooter);
            shotB = file.Bind("Equipment", "ShotB", Weapon.Spread);
            super = file.Bind("Equipment", "Super", SuperType.SuperI_EnergyBeam);
            charm = file.Bind("Equipment", "Charm", CupheadCharm.SmokeBomb);
            if (!mod.Weapons.HasWeapon(shotA.Value)) shotA.Value = Weapon.Peashooter;
            if (!mod.Weapons.HasWeapon(shotB.Value)) shotB.Value = shotA.Value;
            if (!Enum.IsDefined(typeof(SuperType), super.Value)) super.Value = SuperType.SuperI_EnergyBeam;
            if (charm.Value < CupheadCharm.None || charm.Value > CupheadCharm.HeartRing)
                charm.Value = CupheadCharm.SmokeBomb;
        }

        internal void Swap()
        {
            if (file == null) return;
            usingB = !usingB;
            mod.Weapons.SelectWeapon(usingB ? shotB.Value : shotA.Value, true);
        }

        private void Apply(bool notify)
        {
            if (file == null) return;
            mod.Weapons.SelectWeapon(usingB ? shotB.Value : shotA.Value, notify);
            mod.Super?.SelectSuper(super.Value);
            mod.Charms.SelectCharm(charm.Value);
        }

        internal void Poll()
        {
            if (mod.Inputs?.IsInputAllowed() != true)
            {
                open = false;
                return;
            }
            if (Input.GetKeyDown(KeyCode.F1)) help = !help;
            if (file != null && Input.GetKeyDown(KeyCode.F2)) open = !open;
        }

        private void OnGUI()
        {
            if (mod == null || !mod.Active || mod.Inputs?.IsInputAllowed() != true) return;
            if (open && file != null) DrawEquipment();
            if (mod.ShowPerformance.Value)
            {
                if (stats == null || Time.unscaledTime >= nextStats)
                {
                    float dt = Mathf.Max(.0001f, Time.unscaledDeltaTime);
                    stats = string.Format("{0:0} FPS · {1:0.0} ms · {2} projéteis", 1f / dt, dt * 1000f, mod.Pool.ActiveCount);
                    nextStats = Time.unscaledTime + .25f;
                }
                GUI.Label(new Rect(Mathf.Max(8, Screen.width - 246), 16, 236, 24), stats);
            }
            if (help)
            {
                var key = mod.Inputs;
                GUI.Box(new Rect(16, Screen.height - 104, Mathf.Min(540f, Screen.width - 32f), 88), "Controles de Cuphead");
                GUI.Label(new Rect(26, Screen.height - 77, Screen.width - 52, 22),
                    "Setas: mira  " + Key(key.KeyJump) + " Salto/Parry  " + Key(key.KeyShoot) + " Tiro  " + Key(key.KeyDash) + " Dash");
                GUI.Label(new Rect(26, Screen.height - 53, Screen.width - 52, 22),
                    Key(key.KeyEX) + " EX  " + Key(key.KeySuper) + " Super  " + Key(key.KeyHeal) + " Cura  " +
                    Key(key.KeyLockAim) + " Mira fixa  " + Key(key.KeySwitchWeapon) + " Troca");
            }
        }

        private static string Key(KeyCode key) => Input.GetKey(key) ? "[" + key + "]" : key.ToString();

        private void DrawEquipment()
        {
            GUI.Box(new Rect(16, 144, 282, 164), "Equipamento · perfil " + slot);
            if (GUI.Button(new Rect(26, 171, 262, 26), "Shot-A · " + shotA.Value))
            {
                shotA.Value = NextWeapon(shotA.Value);
                SaveAndApply();
            }
            if (GUI.Button(new Rect(26, 201, 262, 26), "Shot-B · " + shotB.Value))
            {
                shotB.Value = NextWeapon(shotB.Value);
                SaveAndApply();
            }
            if (GUI.Button(new Rect(26, 231, 262, 26), "Super · " + mod.Super.GetDisplayName()))
            {
                super.Value = (SuperType)(((int)super.Value + 1) % 3);
                SaveAndApply();
            }
            if (GUI.Button(new Rect(26, 261, 262, 26), "Charm · " + mod.Charms.GetDisplayName()))
            {
                charm.Value = (CupheadCharm)(((int)charm.Value + 1) % 8);
                SaveAndApply();
            }
        }

        private Weapon NextWeapon(Weapon current)
        {
            for (int i = 1; i <= 9; i++)
            {
                var candidate = (Weapon)(((int)current + i) % 9);
                if (mod.Weapons.HasWeapon(candidate)) return candidate;
            }
            return current;
        }

        private void SaveAndApply()
        {
            Apply(true);
            CupheadAudioSystem.Play("sfx_player_weapon_swap");
            try { file.Save(); }
            catch (Exception error) { mod.Log("CH_EQUIPMENT_SAVE_FAILED " + error.Message); }
        }
    }
}
