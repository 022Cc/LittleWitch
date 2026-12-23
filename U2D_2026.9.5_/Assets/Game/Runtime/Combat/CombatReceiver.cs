using System;

namespace LittleWitch.Game.Combat
{
    // 每个目标独立持有。普通敌人与蘑菇 Boss 共用实际扣血规则，演出和停顿由调用方决定。
    internal sealed class CombatReceiver
    {
        public int Health { get; private set; }
        public int Armor { get; private set; }
        double immuneUntil;

        public void Reset(int health, int armor = 0)
        {
            Health = Math.Max(0, health);
            Armor = Math.Max(0, armor);
            immuneUntil = 0;
        }

        public bool CanReceive(double now) => Health > 0 && now >= immuneUntil;

        // 破甲先结算，本击即可受益。无敌期间不受伤、不破甲、不刷新无敌。
        public int Receive(int damage, int armorBreak = 0, double now = 0, float protection = 0)
        {
            if (damage <= 0 || armorBreak < 0 || !CanReceive(now)) return 0;
            Armor = Math.Max(0, Armor - armorBreak);
            int actual = Math.Min(Health, Math.Max(1, damage - Armor));
            Health -= actual;
            immuneUntil = now + protection;
            return actual;
        }
    }
}
