using LittleWitch.Game.Combat;
using UnityEngine;
using static SpellPractice.MushroomQueenBattle;

namespace SpellPractice
{
    internal sealed class QueenMelee
    {
        readonly CombatReceiver receiver = new();
        float hurtTime;
        bool hitPose;
        public int Health => receiver.Health;

        public void Reset(int health)
        {
            receiver.Reset(health);
            hurtTime = 10;
            hitPose = false;
        }

        public void Tick(float dt) => hurtTime += dt;

        public QueenDance.Frame Sample(QueenDance.Clip clip, float time, QueenDance.Clip hit, bool canShowHit) =>
            hitPose && canShowHit && hurtTime < hit.duration ? hit.Sample(hurtTime) : clip.Sample(time);

        public MeleeResult Receive(in MeleeAttack attack, QueenChoreography sequence, QueenContact contact,
            int normalDamage, int secondDamage, int dizzyDamage, int secondDizzyDamage)
        {
            int damage = sequence.Current == Step.Dizzy ? (attack.Heavy ? secondDizzyDamage : dizzyDamage)
                : (attack.Heavy ? secondDamage : normalDamage);
            damage = receiver.Receive(damage);
            if (damage == 0) return default;
            hurtTime = 0;
            hitPose = sequence.CanShowHit;
            contact.Contact(attack.Heavy, sequence.Hurtbox.ClosestPoint(attack.Area.center));
            return new MeleeResult(damage, finisher: Health == 0);
        }
    }
}
