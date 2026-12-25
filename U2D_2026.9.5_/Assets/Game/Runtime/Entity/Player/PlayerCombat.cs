using UnityEngine;

namespace LittleWitch.Game.Entity.Player
{
    internal sealed class PlayerCombat
    {
        private const float ManaRecoveryPerSecond = 1.25f;
        private const float CombatDuration = 3f;
        private const float AttackCooldown = .30f;
        float nextAttackAt, combatUntil;
        public PlayerVitals Vitals { get; private set; }
        public void Bind(PlayerVitals vitals) => Vitals = vitals;
        public bool InCombat => Time.time < combatUntil;
        public bool Ready => Time.time >= nextAttackAt;

        public void MarkCombat() => combatUntil = Time.time + CombatDuration;
        public void Attack() => nextAttackAt = Time.time + AttackCooldown;

        public void Reward(float amount)
        {
            if (!Vitals.UsesMana) return;
            Vitals.RecoverMana(amount);
            MarkCombat();
        }

        public void Recover()
        {
            if (Vitals.UsesMana && !InCombat) Vitals.RecoverMana(Time.deltaTime * ManaRecoveryPerSecond);
        }

        public void Reset() => combatUntil = nextAttackAt = 0;
    }
}
