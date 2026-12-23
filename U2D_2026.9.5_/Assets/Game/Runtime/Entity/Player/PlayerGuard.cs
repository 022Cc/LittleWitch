using LittleWitch.Game.World.Region.Practice;
namespace LittleWitch.Game.Entity.Player
{
    internal sealed class PlayerGuard
    {
        public bool Active { get; private set; }
        public float Speed => Active ? .45f : 1f;

        public void Read(bool held, bool dodging, bool slamming)
        {
            Active = held && !dodging && !slamming;
        }

        public void Release() => Active = false;

        public bool Deflect(bool invulnerable, PracticeArena arena)
        {
            if (!invulnerable && !Active) return false;
            arena.ShowFeedback(invulnerable ? "Dodged" : "Blocked");
            return true;
        }
    }
}
