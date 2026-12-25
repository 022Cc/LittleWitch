using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Model;
using System;

namespace LittleWitch.Game.Entity.Player
{
    internal sealed class PlayerVitals
    {
        readonly ModelPlayer model;
        public int MaxHealth => model.MaxHealth;
        public float MaxMana => model.MaxMana;
        // 存档仍保留上限，只有旧施法练习场启用魔力。
        public bool UsesMana { get; }
        public int Health { get; private set; }
        public float Mana { get; private set; }
        internal bool DebugHealth { get; set; }
        internal bool DebugMana { get; set; }

        public PlayerVitals(bool practice = false) : this(new ModelPlayer(ConfigPlayer.Values.Defaults), practice) { }

        public PlayerVitals(ModelPlayer model, bool practice = false)
        {
            this.model = model;
            UsesMana = practice;
            Restore();
        }

        public bool TakeHit()
        {
            if (DebugHealth)
            {
                Heal();
                return false;
            }
            if (Health > 0) Health--;
            return Health == 0;
        }

        public void Heal() => Health = MaxHealth;

        public void Restore()
        {
            Heal();
            Mana = MaxMana;
        }

        public bool TryCast()
        {
            if (!UsesMana) return false;
            if (DebugMana)
            {
                Mana = MaxMana;
                return true;
            }
            if (Mana < 1f) return false;
            Mana -= 1f;
            return true;
        }

        public void RecoverMana(float amount)
        {
            if (UsesMana && amount > 0f) Mana = Math.Min(MaxMana, Mana + amount);
        }
    }
}
