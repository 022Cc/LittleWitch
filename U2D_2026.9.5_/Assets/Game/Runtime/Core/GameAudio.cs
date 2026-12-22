using System;
using System.Collections.Generic;
using LittleWitch.Game.UI;
using UnityEngine;

namespace LittleWitch.Game
{
    // 两路基础音量独立保留。外部声源只跟随音量，生命周期仍归场景。
    public sealed class GameAudio : IDisposable
    {
        readonly AudioSource music, effects;
        readonly List<AudioSource> linked = new();
        float master = 1, musicLevel = 1, effectLevel = 1;
        bool disposed;

        internal GameAudio(GameObject owner)
        {
            music = owner.AddComponent<AudioSource>();
            try
            {
                effects = owner.AddComponent<AudioSource>();
                music.playOnAwake = effects.playOnAwake = false;
                music.loop = true;
                UISettings.Current.Apply(this);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public float MasterVolume { get => master; set { master = Level(value); Mix(); } }
        public float MusicVolume { get => musicLevel; set { musicLevel = Level(value); Mix(); } }
        public float EffectsVolume { get => effectLevel; set { effectLevel = Level(value); Mix(); } }

        static float Level(float value) => float.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);

        internal void RegisterEffect(AudioSource source)
        {
            if (disposed || !source || linked.Contains(source)) return;
            linked.Add(source);
            Mix();
        }

        void Mix()
        {
            if (disposed) return;
            music.volume = master * musicLevel;
            effects.volume = master * effectLevel;
            for (int i = linked.Count - 1; i >= 0; i--)
            {
                if (!linked[i]) linked.RemoveAt(i);
                else linked[i].volume = effects.volume;
            }
        }

        public void PlayMusic(AudioClip clip)
        {
            if (disposed) throw new ObjectDisposedException(nameof(GameAudio));
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            music.clip = clip;
            music.Play();
        }

        public void PlayEffect(AudioClip clip)
        {
            if (disposed) throw new ObjectDisposedException(nameof(GameAudio));
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            effects.PlayOneShot(clip);
        }

        public void StopMusic()
        {
            if (music == null) return;
            music.Stop();
            music.clip = null;
        }

        public void StopEffects()
        {
            if (effects != null) effects.Stop();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            linked.Clear();
            StopMusic();
            StopEffects();
            if (music != null) UnityEngine.Object.Destroy(music);
            if (effects != null) UnityEngine.Object.Destroy(effects);
        }
    }
}
