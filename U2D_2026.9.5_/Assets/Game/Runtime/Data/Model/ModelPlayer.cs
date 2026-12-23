using LittleWitch.Game.Data.Config;

namespace LittleWitch.Game.Data.Model
{
    internal sealed class ModelPlayer
    {
        readonly int initialHealth;
        readonly float initialMana;
        public int MaxHealth { get; private set; }
        public float MaxMana { get; private set; }

        public ModelPlayer(in ConfigPlayer.Values settings)
        {
            MaxHealth = initialHealth = settings.MaxHealth;
            MaxMana = initialMana = settings.MaxMana;
        }

        public bool Dash { get; private set; }
        public bool WallJump { get; private set; }
        public bool Slam { get; private set; }
        public bool RangedCompanion { get; private set; }
        internal bool HeavyCompanion { get; private set; }
        internal bool HeavySelected { get; private set; }

        public void LearnDash() => Dash = true;
        public void LearnWallJump() => WallJump = true;
        public void LearnSlam() => Slam = true;
        public void RecruitCompanion() => RangedCompanion = true;
        internal void RecruitHeavy() => HeavyCompanion = true;
        internal void SelectHeavy(bool selected) => HeavySelected = selected && HeavyCompanion;

        internal void RestoreLimits(int health, float mana)
        {
            MaxHealth = health;
            MaxMana = mana;
        }

        public void Reset()
        {
            RestoreLimits(initialHealth, initialMana);
            Dash = WallJump = Slam = RangedCompanion = HeavyCompanion = HeavySelected = false;
        }
    }
}
