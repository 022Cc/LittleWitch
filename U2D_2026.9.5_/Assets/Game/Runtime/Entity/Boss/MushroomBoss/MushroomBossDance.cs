using System;
using UnityEngine;

namespace LittleWitch.Game.Entity.Boss.MushroomBoss
{
    // One timeline keeps the body, optional foreground effect and dive displacement in sync.
    public sealed class MushroomBossDance : ScriptableObject
    {
        public const float Ppu = 320f;
        [Serializable]
        public struct Frame
        {
            public float time;
            public Sprite body;
            public Sprite effect;
            public Vector2 offset;
        }

        [Serializable]
        public class Clip
        {
            public Frame[] frames;
            public float duration;
            public Vector2 endOffset;

            public Frame Sample(float time)
            {
                int index = 0;
                while (index + 1 < frames.Length && frames[index + 1].time <= time)
                    index++;
                Frame current = frames[index];
                // The final retreat frame still travels 19.2 source pixels.
                Frame next = index + 1 < frames.Length ? frames[index + 1]
                    : new Frame { time = duration, offset = endOffset };
                current.offset = Vector2.Lerp(current.offset, next.offset,
                    Mathf.InverseLerp(current.time, next.time, time));
                return current;
            }
        }

        public Clip idle, walk, spinUp, spin, brake, stomp, wave, dive;
        public Clip stumble, dizzy, recover, hit, death;
        public Clip lowJump, retreat, combo, comboWave;
        public float comboImpact, comboWaveX;
    }
}
