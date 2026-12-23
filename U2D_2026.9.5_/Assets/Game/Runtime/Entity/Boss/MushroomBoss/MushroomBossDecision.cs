using UnityEngine;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossBattle;

namespace LittleWitch.Game.Entity.Boss.MushroomBoss
{
    internal sealed class MushroomBossDecision
    {
        public enum Move { None, Spin, Stomp, Dive, Combo }
        const int Opportunities = 3;
        int round, used, seen;
        Move last;
        public int Round => round;
        public int Used => used;
        public bool Closing => used == Opportunities;
        bool Seen(Move move) => (seen & (1 << (int)move)) != 0;

        public void Reset()
        {
            round = 0;
            Recovered();
        }

        public void Recovered() => last = Move.None;
        public void NewRound()
        {
            round++;
            used = seen = 0;
        }

        public Move Choose(bool forceStomp, bool corner, float gap, bool frenzy, float waveRange,
            bool comboFits, float approach)
        {
            last = Closing ? Move.Spin : SelectAttack(forceStomp, corner, gap, frenzy, waveRange, comboFits, approach);
            if (!Closing)
            {
                used += last == Move.Combo ? 2 : 1;
                seen |= 1 << (int)last;
            }
            return last;
        }

        Move SelectAttack(bool forceStomp, bool corner, float gap, bool frenzy, float waveRange,
            bool comboFits, float approach)
        {
            if (forceStomp) return Move.Stomp;
            if (corner)
            {
                // Only use the aerial attack at the far end where a wave cannot reach.
                return gap > waveRange + 0.51f && last != Move.Dive ? Move.Dive : Move.Stomp;
            }
            if (round == 1)
                return used == 0 ? Move.Spin : used == 1 ? Move.Stomp : Move.Dive;

            float d = gap;
            if (frenzy && used <= 1 && d > 2 && d <= 4 && last != Move.Spin &&
                comboFits)
                return Move.Combo;
            if (last == Move.Combo) return Move.Dive;
            if (d > 6) return last == Move.Dive ? Move.Spin : Move.Dive;
            if (d <= 2) return last == Move.Stomp ? Move.Dive : Move.Stomp;
            if (used == 2)
                return last != Move.Dive && (!Seen(Move.Dive) || d > 4 || last == Move.Stomp)
                    ? Move.Dive : Move.Stomp;
            if (d > 4 && last != Move.Dive && approach > 1)
                return Move.Dive;
            if (last != Move.Spin && !Seen(Move.Spin)) return Move.Spin;
            if (last != Move.Stomp && !Seen(Move.Stomp) && d <= 4) return Move.Stomp;
            return last != Move.Dive ? Move.Dive : Move.Spin;
        }
    }
}
