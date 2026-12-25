using System;
using System.Collections.Generic;
using UnityEngine;

namespace LittleWitch.Game.Manager.Audio
{
    internal enum AudioCue
    {
        Select, Confirm, Back, Adjust, Ability, RestSit, Save, Hat,
        Step, Jump, Land, Dash, Slam, Hurt,
        SwingUp, SwingDown, HitUp, HitDown, Shot, Punch, Latch, Creak, BridgeLand,
        BossSweep, BossStumble
    }

    // 四路均归 CoreEntry。暂停冻结场内和 Boss 战音效，音乐压低，菜单和能力弹窗仍可发声。
    public sealed class AudioService : IDisposable
    {
        internal const float HatTime = .34f; // RestRise 指尖起光，飞帽声的重心落在戴帽帧。
        const float ForestLevel = .32f, HomeLevel = .20f, PauseLevel = .14f;
        readonly AudioSource music, effects, menu, battle;
        readonly Dictionary<AudioCue, AudioClip> clips = new();
        readonly Dictionary<AudioCue, double> next = new();
        float master = 1, musicLevel = 1, effectLevel = 1;
        float gain, target;
        bool disposed;

        internal AudioService(GameObject owner)
        {
            music = owner.AddComponent<AudioSource>();
            try
            {
                effects = owner.AddComponent<AudioSource>();
                menu = owner.AddComponent<AudioSource>();
                battle = owner.AddComponent<AudioSource>();
                music.playOnAwake = effects.playOnAwake = menu.playOnAwake = battle.playOnAwake = false;
                music.ignoreListenerPause = menu.ignoreListenerPause = true;
                music.loop = true;
                music.priority = 32;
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

        void Mix()
        {
            if (disposed) return;
            music.volume = master * musicLevel * gain;
            menu.volume = effects.volume = battle.volume = master * effectLevel;
            if (master * effectLevel == 0) StopEffects();
        }

        internal void Home()
        {
            effects.Stop();
            battle.Stop();
            ForestMusic(HomeLevel);
        }

        internal void EnterRoom(bool forest) => ForestMusic(forest ? ForestLevel : 0);

        void ForestMusic(float level)
        {
            target = level;
            if (level == 0 || music.clip) return;
            var clip = Resources.Load<AudioClip>("Audio/Forest");
            if (!clip) return;
            music.clip = clip;
            music.volume = 0;
            music.Play();
        }

        internal void Tick(float unscaledDeltaTime)
        {
            if (!music.clip) return;
            float goal = AudioListener.pause ? Mathf.Min(target, PauseLevel) : target;
            if (gain != goal)
            {
                gain = Mathf.MoveTowards(gain, goal, Mathf.Min(.1f, unscaledDeltaTime) * .30f);
                music.volume = master * musicLevel * gain;
            }
            if (target == 0 && gain == 0) StopMusic();
        }

        internal void Play(AudioCue cue, float level = 1)
        {
            bool ui = cue is AudioCue.Select or AudioCue.Confirm or AudioCue.Back or AudioCue.Adjust or AudioCue.Ability;
            PlayOn(ui ? menu : effects, cue, level);
        }

        internal void PlayBattle(AudioCue cue, float level) => PlayOn(battle, cue, level);

        void PlayOn(AudioSource source, AudioCue cue, float level)
        {
            if (disposed || master * effectLevel == 0 || (source != menu && AudioListener.pause)) return;
            double now = Time.unscaledTimeAsDouble;
            if (next.TryGetValue(cue, out double ready) && now < ready) return;
            if (!clips.TryGetValue(cue, out var clip))
                clips[cue] = clip = Resources.Load<AudioClip>("Audio/Effects/" + cue);
            if (!clip) return;
            next[cue] = now + (cue switch
            {
                AudioCue.Step => .16,
                AudioCue.Adjust => .125,
                AudioCue.Select => .065,
                _ => .05
            });
            source.PlayOneShot(clip, level);
        }

        public void PlayMusic(AudioClip clip)
        {
            if (disposed) throw new ObjectDisposedException(nameof(AudioService));
            if (!clip) return;
            gain = target = 1;
            Mix();
            if (music.clip == clip) return;
            music.clip = clip;
            music.Play();
        }

        public void PlayEffect(AudioClip clip) => PlayEffect(clip, 1);

        internal void PlayEffect(AudioClip clip, float level)
        {
            if (disposed) throw new ObjectDisposedException(nameof(AudioService));
            if (clip && master * effectLevel > 0 && !AudioListener.pause) effects.PlayOneShot(clip, level);
        }

        public void StopMusic()
        {
            if (music == null) return;
            music.Stop();
            music.clip = null;
            gain = target = 0;
        }

        public void StopEffects()
        {
            if (effects != null) effects.Stop();
            if (battle != null) battle.Stop();
            if (menu != null) menu.Stop();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            StopMusic();
            StopEffects();
            if (music != null) UnityEngine.Object.Destroy(music);
            if (effects != null) UnityEngine.Object.Destroy(effects);
            if (battle != null) UnityEngine.Object.Destroy(battle);
            if (menu != null) UnityEngine.Object.Destroy(menu);
        }
    }
}
