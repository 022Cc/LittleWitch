using UnityEngine;
using LittleWitch.Game.Player;

namespace SpellPractice
{
    internal sealed class PlayerCombat
    {
        private const float CastCooldown = 0.22f;
        private const float ManaRecoveryPerSecond = 1.25f;
        private const float CombatDuration = 3f;
        private const float AttackCooldown = .30f;
        float nextCastAt, nextAttackAt, combatUntil;
        bool returningSpell;
        public PlayerVitals Vitals { get; private set; }
        public void Bind(PlayerVitals vitals) => Vitals = vitals;
        public bool InCombat => Time.time < combatUntil;
        public bool Ready => Time.time >= nextAttackAt;
        public string SpellName => returningSpell ? "Returning ghostfire" : "Straight ghostfire";

        public void MarkCombat() => combatUntil = Time.time + CombatDuration;
        public void Attack() => nextAttackAt = Time.time + AttackCooldown;

        public void Reward(float amount)
        {
            Vitals.RecoverMana(amount);
            MarkCombat();
        }

        public void Recover()
        {
            if (!InCombat) Vitals.RecoverMana(Time.deltaTime * ManaRecoveryPerSecond);
        }

        public void Cycle(SpellPracticeArena arena)
        {
            returningSpell = !returningSpell;
            arena.ShowFeedback(SpellName + " selected");
        }

        public void Reset()
        {
            returningSpell = false;
            combatUntil = nextAttackAt = nextCastAt = 0;
        }

        public void Cast(SpellPracticeArena arena, PlayerMelee melee, LittleWitchVisual visual, Vector2 position, int facing)
        {
            if (Time.time < nextCastAt)
                return;

            if (!Vitals.TryCast())
            {
                arena.ShowFeedback("Need one mana");
                return;
            }

            nextCastAt = Time.time + CastCooldown;
            melee.Cancel();
            MarkCombat();
            visual.Cast(returningSpell);
            arena.Cast(position + new Vector2(facing * 0.54f, 0.06f), facing, returningSpell);
        }
    }
}
