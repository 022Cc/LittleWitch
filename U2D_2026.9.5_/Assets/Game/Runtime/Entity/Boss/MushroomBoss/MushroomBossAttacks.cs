using LittleWitch.Game.Entity.Player;
using UnityEngine;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossBattle;

namespace LittleWitch.Game.Entity.Boss.MushroomBoss
{
    internal sealed class MushroomBossAttacks
    {
        public const float LockTime = 0.97f, ImpactTime = 1.42f;
        const float StompTime = 0.89f;
        readonly PlayerController player;
        internal readonly MushroomBossArena Arena;
        readonly MushroomBossDance dance;
        readonly SpriteRenderer wave;
        readonly MushroomBossPresentation view;
        MushroomBossDance.Clip activeWave;
        float waveAge, waveX, safeTime, targetX, apexX;
        float spinRadius, diveRadius, waveRange, invulnerability;
        bool locked, connected, waveConnected;
        public float Range => waveRange;
        public float Invulnerability => invulnerability;
        public float SafeTime => safeTime;
        public float TargetX => targetX;
        public float ApexX => apexX;
        public bool Locked => locked;
        public bool WaveActive => waveAge < .61f;
        public Bounds Witch => new(player.Position, new Vector3(0.56f, 0.94f, 1));
        public Bounds SpinBox(float x) => new(new Vector2(x, Arena.Ground + 1.5f), new Vector3(spinRadius * 2, 3, 1));
        public Bounds DiveBox => new(new Vector2(targetX, Arena.Ground + 1.03f), new Vector3(diveRadius * 2, 2.06f, 1));

        public MushroomBossAttacks(PlayerController player, MushroomBossDance dance, SpriteRenderer wave, MushroomBossPresentation view,
            MushroomBossArena arena = default)
        {
            this.player = player;
            Arena = arena;
            this.dance = dance;
            this.wave = wave;
            this.view = view;
        }

        public void Reset(float spin, float dive, float range, float protection)
        {
            spinRadius = spin;
            diveRadius = dive;
            waveRange = range;
            invulnerability = protection;
            waveConnected = false;
            activeWave = dance.wave;
            safeTime = 0;
            StopWave();
        }

        public void StopWave()
        {
            waveAge = 10;
            wave.sprite = null;
        }

        public void Begin(Step next, float x, int direction)
        {
            connected = locked = false;
            if (next == Step.Dive)
                apexX = Arena.ClampX(x + direction * 430f / MushroomBossDance.Ppu);
        }

        public bool SpinActive(MushroomBossChoreography motion) => motion.Current == Step.Spin ||
            (motion.Current == Step.Combo && motion.Elapsed >= dance.combo.frames[9].time &&
            motion.Elapsed < dance.combo.frames[17].time);

        public bool DiveWarning(MushroomBossChoreography motion) => motion.Current == Step.Dive &&
            motion.Elapsed >= dance.dive.frames[2].time && motion.Elapsed < ImpactTime;

        public void TickProtection(float dt) => safeTime -= dt;

        // 只报告本步结果。动作衔接、独立地刺与结算优先级由编排处理。
        internal enum Result { Running, Launch, Brake, Stumble, Complete, Fatal }

        internal Result Execute(MushroomBossChoreography motion, float previous, float spinDuration, float spinEnd, bool finishingSpin)
        {
            float elapsed = motion.Elapsed, startX = motion.StartX;
            int direction = motion.Direction;
            switch (motion.Current)
            {
                case Step.WindUp:
                    motion.Pose(dance.spinUp, elapsed);
                    if (elapsed < dance.spinUp.duration) return Result.Running;
                    return spinDuration > 0 ? Result.Launch : Result.Brake;
                case Step.Spin:
                    motion.SetPosition(Mathf.MoveTowards(startX, spinEnd, motion.SpinSpeed * elapsed), motion.Y);
                    motion.Pose(dance.spin, elapsed % dance.spin.duration);
                    if (CheckDamage(SpinBox(motion.X), ref connected)) return Result.Fatal;
                    return elapsed >= spinDuration ? Result.Brake : Result.Running;
                case Step.Brake:
                    motion.SetPosition(Arena.ClampX(startX + direction * dance.brake.Sample(elapsed).offset.x / MushroomBossDance.Ppu), motion.Y);
                    if (finishingSpin && elapsed >= dance.brake.frames[10].time) return Result.Stumble;
                    motion.Pose(dance.brake, elapsed);
                    return elapsed >= dance.brake.duration ? Result.Complete : Result.Running;
                case Step.Stomp:
                    motion.Pose(dance.stomp, elapsed);
                    if (previous < StompTime && elapsed >= StompTime)
                        SpawnWave(dance.wave, motion.X + direction * 164f / MushroomBossDance.Ppu, elapsed - StompTime);
                    return elapsed >= dance.stomp.duration ? Result.Complete : Result.Running;
                case Step.Combo:
                    var frame = dance.combo.Sample(elapsed);
                    motion.SetPosition(startX + direction * frame.offset.x / MushroomBossDance.Ppu, motion.Y);
                    motion.Pose(dance.combo, elapsed);
                    if (SpinActive(motion) && CheckDamage(SpinBox(motion.X), ref connected)) return Result.Fatal;
                    if (previous < dance.comboImpact && elapsed >= dance.comboImpact)
                        SpawnWave(dance.comboWave, startX + direction * dance.comboWaveX, elapsed - dance.comboImpact);
                    return elapsed >= dance.combo.duration ? Result.Complete : Result.Running;
                case Step.Dive:
                    if (Dive(motion)) return Result.Fatal;
                    return elapsed >= dance.dive.duration ? Result.Complete : Result.Running;
                default:
                    throw new System.InvalidOperationException($"无效的攻击动作 {motion.Current}");
            }
        }

        void SpawnWave(MushroomBossDance.Clip clip, float origin, float overshoot)
        {
            activeWave = clip;
            waveX = origin;
            waveAge = overshoot;
            waveConnected = false;
            view.Impact();
        }

        bool Dive(MushroomBossChoreography motion)
        {
            float elapsed = motion.Elapsed, startX = motion.StartX;
            Vector2 root = dance.dive.Sample(elapsed).offset;
            if (!locked)
            {
                targetX = Arena.ClampX(player.Position.x);
                if (elapsed >= LockTime)
                {
                    locked = true;
                    view.Cue(Step.Spin);
                }
            }
            float x = root.x <= 430 ? Mathf.Lerp(startX, apexX, root.x / 430f)
                : Mathf.Lerp(apexX, targetX, (root.x - 430f) / 1360f);
            // Keep the entire roll below the HUD. Preserve the authored compression on impact.
            float y = (root.y > 0 ? root.y * 0.73f : root.y) / MushroomBossDance.Ppu;
            motion.SetPosition(x, y);
            motion.Pose(dance.dive, elapsed);
            if (elapsed >= ImpactTime && !connected)
            {
                view.Impact();
                bool fatal = CheckDamage(DiveBox, ref connected);
                connected = true;
                return fatal;
            }
            return false;
        }

        // The crest crosses ~930 source pixels in the first 14 frames. The trailing
        // petals fall back into the ground harmlessly during the remaining six.
        public Bounds Crest(int side)
        {
            float distance = waveRange * Mathf.Clamp01((waveAge + 0.012f) / 0.54f);
            return new Bounds(new Vector2(waveX + side * distance, Arena.Ground + 0.27f), new Vector3(0.74f, 0.54f, 1));
        }

        internal bool Wave(float dt)
        {
            if (waveAge >= activeWave.duration) return false;
            wave.transform.position = new Vector3(waveX, Arena.Ground + 128f / MushroomBossDance.Ppu);
            wave.transform.localScale = new Vector3(waveRange * MushroomBossDance.Ppu / 930f, 1, 1);
            wave.sprite = activeWave.Sample(waveAge).body;
            bool fatal = WaveActive && (CheckDamage(Crest(-1), ref waveConnected) ||
                CheckDamage(Crest(1), ref waveConnected));
            waveAge += dt;
            if (waveAge >= activeWave.duration) wave.sprite = null;
            return fatal;
        }

        bool CheckDamage(Bounds box, ref bool spent)
        {
            if (spent || !box.Intersects(Witch)) return false;
            spent = true;
            if (player.DodgeInvulnerable || safeTime > 0) return false;
            player.ReceiveQueenHit();
            safeTime = invulnerability;
            view.Cue(Step.Lost);
            return player.Health <= 0;
        }
    }
}
