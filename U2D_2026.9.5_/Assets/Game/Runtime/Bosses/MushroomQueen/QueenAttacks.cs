using UnityEngine;
using static SpellPractice.MushroomQueenBattle;

namespace SpellPractice
{
    internal sealed class QueenAttacks
    {
        public const float LockTime = 0.97f, ImpactTime = 1.42f;
        const float StompTime = 0.89f;
        readonly SpellPracticePlayer player;
        readonly QueenDance dance;
        readonly SpriteRenderer wave;
        readonly QueenPresentation view;
        QueenDance.Clip activeWave;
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
        public Bounds SpinBox(float x) => new(new Vector2(x, 1.5f), new Vector3(spinRadius * 2, 3, 1));
        public Bounds DiveBox => new(new Vector2(targetX, 1.03f), new Vector3(diveRadius * 2, 2.06f, 1));

        public QueenAttacks(SpellPracticePlayer player, QueenDance dance, SpriteRenderer wave, QueenPresentation view)
        {
            this.player = player;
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
                apexX = QueenChoreography.ClampX(x + direction * 430f / QueenDance.Ppu);
        }

        public bool SpinActive(QueenChoreography motion) => motion.Current == Step.Spin ||
            (motion.Current == Step.Combo && motion.Elapsed >= dance.combo.frames[9].time &&
            motion.Elapsed < dance.combo.frames[17].time);

        public bool DiveWarning(QueenChoreography motion) => motion.Current == Step.Dive &&
            motion.Elapsed >= dance.dive.frames[2].time && motion.Elapsed < ImpactTime;

        public void TickProtection(float dt) => safeTime -= dt;

        public void Execute(QueenChoreography motion, float previous, float spinDuration, float spinEnd, bool finishingSpin)
        {
            float elapsed = motion.Elapsed, startX = motion.StartX;
            int direction = motion.Direction;
            switch (motion.Current)
            {
                case Step.WindUp:
                    motion.Pose(dance.spinUp, elapsed);
                    if (elapsed >= dance.spinUp.duration) motion.Enter(spinDuration > 0 ? Step.Spin : Step.Brake);
                    break;
                case Step.Spin:
                    motion.SetPosition(Mathf.MoveTowards(startX, spinEnd, motion.SpinSpeed * elapsed), motion.Y);
                    motion.Pose(dance.spin, elapsed % dance.spin.duration);
                    CheckDamage(motion, SpinBox(motion.X), ref connected);
                    if (!motion.Ended && elapsed >= spinDuration) motion.Enter(Step.Brake);
                    break;
                case Step.Brake:
                    motion.SetPosition(QueenChoreography.ClampX(startX + direction * dance.brake.Sample(elapsed).offset.x / QueenDance.Ppu), motion.Y);
                    if (finishingSpin && elapsed >= dance.brake.frames[10].time)
                    {
                        motion.Enter(Step.Stumble);
                        motion.Pose(dance.stumble, 0);
                    }
                    else
                    {
                        motion.Pose(dance.brake, elapsed);
                        if (elapsed >= dance.brake.duration) motion.Adjust(1.35f);
                    }
                    break;
                case Step.Stomp:
                    motion.Pose(dance.stomp, elapsed);
                    if (previous < StompTime && elapsed >= StompTime)
                        SpawnWave(dance.wave, motion.X + direction * 164f / QueenDance.Ppu, elapsed - StompTime);
                    if (elapsed >= dance.stomp.duration) motion.Adjust();
                    break;
                case Step.Combo:
                    var frame = dance.combo.Sample(elapsed);
                    motion.SetPosition(startX + direction * frame.offset.x / QueenDance.Ppu, motion.Y);
                    motion.Pose(dance.combo, elapsed);
                    if (SpinActive(motion)) CheckDamage(motion, SpinBox(motion.X), ref connected);
                    if (previous < dance.comboImpact && elapsed >= dance.comboImpact)
                        SpawnWave(dance.comboWave, startX + direction * dance.comboWaveX, elapsed - dance.comboImpact);
                    if (elapsed >= dance.combo.duration) motion.Adjust();
                    break;
                case Step.Dive:
                    Dive(motion);
                    if (!motion.Ended && elapsed >= dance.dive.duration) motion.Adjust();
                    break;
            }
        }

        void SpawnWave(QueenDance.Clip clip, float origin, float overshoot)
        {
            activeWave = clip;
            waveX = origin;
            waveAge = overshoot;
            waveConnected = false;
            view.Impact();
        }

        void Dive(QueenChoreography motion)
        {
            float elapsed = motion.Elapsed, startX = motion.StartX;
            Vector2 root = dance.dive.Sample(elapsed).offset;
            if (!locked)
            {
                targetX = QueenChoreography.ClampX(player.Position.x);
                if (elapsed >= LockTime)
                {
                    locked = true;
                    view.Cue(Step.Spin);
                }
            }
            float x = root.x <= 430 ? Mathf.Lerp(startX, apexX, root.x / 430f)
                : Mathf.Lerp(apexX, targetX, (root.x - 430f) / 1360f);
            // Keep the entire roll below the HUD. Preserve the authored compression on impact.
            float y = (root.y > 0 ? root.y * 0.73f : root.y) / QueenDance.Ppu;
            motion.SetPosition(x, y);
            motion.Pose(dance.dive, elapsed);
            if (elapsed >= ImpactTime && !connected)
            {
                view.Impact();
                CheckDamage(motion, DiveBox, ref connected);
                connected = true;
            }
        }

        // The crest crosses ~930 source pixels in the first 14 frames. The trailing
        // petals fall back into the ground harmlessly during the remaining six.
        public Bounds Crest(int side)
        {
            float distance = waveRange * Mathf.Clamp01((waveAge + 0.012f) / 0.54f);
            return new Bounds(new Vector2(waveX + side * distance, 0.27f), new Vector3(0.74f, 0.54f, 1));
        }

        public void Wave(QueenChoreography motion, float dt)
        {
            if (waveAge >= activeWave.duration) return;
            wave.transform.position = new Vector3(waveX, 128f / QueenDance.Ppu);
            wave.transform.localScale = new Vector3(waveRange * QueenDance.Ppu / 930f, 1, 1);
            wave.sprite = activeWave.Sample(waveAge).body;
            if (waveAge < 0.61f)
            {
                CheckDamage(motion, Crest(-1), ref waveConnected);
                CheckDamage(motion, Crest(1), ref waveConnected);
            }
            waveAge += dt;
            if (waveAge >= activeWave.duration) wave.sprite = null;
        }

        void CheckDamage(QueenChoreography motion, Bounds box, ref bool spent)
        {
            if (spent || !box.Intersects(Witch)) return;
            spent = true;
            if (player.DodgeInvulnerable || safeTime > 0) return;
            player.ReceiveQueenHit();
            safeTime = invulnerability;
            view.Cue(Step.Lost);
            if (player.Health <= 0) motion.Enter(Step.Lost);
        }
    }
}
