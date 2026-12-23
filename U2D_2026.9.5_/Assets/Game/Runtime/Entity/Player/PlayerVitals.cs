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
        public int Health { get; private set; }
        public float Mana { get; private set; }
        internal bool DebugHealth { get; set; }
        internal bool DebugMana { get; set; }

        public PlayerVitals() : this(new ModelPlayer(ConfigPlayer.Values.Defaults)) { }

        public PlayerVitals(ModelPlayer model)
        {
            this.model = model;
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
            if (amount > 0f) Mana = Math.Min(MaxMana, Mana + amount);
        }
    }
}
