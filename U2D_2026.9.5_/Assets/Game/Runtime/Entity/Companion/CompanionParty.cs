using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Interaction;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World.Room;
using UnityEngine;

namespace LittleWitch.Game.Entity.Companion
{
    internal sealed class CompanionParty
    {
        readonly PlayerController player;
        readonly HUDController hud;
        readonly CompanionRanged ranged;
        readonly CompanionHeavy heavy;
        readonly InteractionPracticeRock rock;
        bool noCooldown;

        internal CompanionParty(PlayerController player, HUDController hud, CompanionRanged ranged,
            CompanionHeavy heavy, InteractionPracticeRock rock)
        {
            this.player = player;
            this.hud = hud;
            this.ranged = ranged;
            this.heavy = heavy;
            this.rock = rock;
        }

        internal bool Busy => ranged.Active || heavy.Busy;
        internal bool Aiming => ranged.Aiming;
        internal float CancelDistance => ranged.CancelDistance;
        internal bool Charging => heavy.Charging;
        internal string Status => Aiming ? "瞄准中" : Charging ? "重拳蓄力中" :
            ranged.Remaining > 0 ? $"远射 {ranged.Remaining:0.0}s" : "远射可用";
        internal float Cooldown(bool isHeavy) => isHeavy ? heavy.Remaining : ranged.Remaining;
        internal bool NoCooldown
        {
            get => noCooldown;
            set
            {
                noCooldown = value && Application.isEditor;
                if (noCooldown) ClearCooldown();
            }
        }

        void ClearCooldown()
        {
            ranged.ClearCooldown();
            heavy.ClearCooldown();
        }

        internal void Cancel()
        {
            ranged.Cancel();
            heavy.Cancel();
            rock.ClearEffects();
        }

        internal void Practice(RoomTracker rooms, bool active) => rock.Refresh(rooms, active);

        internal void Reset(RoomTracker rooms, bool practice)
        {
            Cancel();
            ClearCooldown();
            rock.Refresh(rooms, practice);
        }

        internal void Tick(ModelPlayer abilities)
        {
            var input = player.Input;
            rock.Tick(Time.time, player.Position);
            if (input.CyclePressed && abilities.HeavyCompanion && abilities.RangedCompanion)
            {
                abilities.SelectHeavy(!abilities.HeavySelected);
                hud.Tell(abilities.HeavySelected ? "重拳    按住蓄力，双环重合时松开" : "远射    点按自动瞄准，长按手动瞄准", 1);
            }
            // 切换只改变下一次召唤。已按住的那一位仍等同一次松手，已离手的攻击继续推进。
            if (input.CastPressed)
            {
                if (abilities.HeavyCompanion && (abilities.HeavySelected || !abilities.RangedCompanion))
                    heavy.Begin();
                else if (abilities.RangedCompanion) ranged.Begin();
            }
            ranged.Tick(input.CastHeld, noCooldown);
            heavy.Tick(input.CastHeld, noCooldown);
        }
    }
}
