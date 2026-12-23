using System;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;
using UnityEngine;

namespace LittleWitch.Game.Entity.Player
{
    // 每个主角独立持有。输入只传本帧按下沿，动作时间使用毫秒，帧增量使用秒。
    public sealed class PlayerCombo
    {
        const float BufferStart = 10 * 1000f / 60, LinkStart = 14 * 1000f / 60, LinkEnd = 22 * 1000f / 60;
        const float DownWindup = 80, DownEnd = 220, DownDuration = 360;
        const float UpperLink = 270, UpperBuffer = 110;
        public const float MaxStep = 0.01f;

        readonly Func<float, int> frameAt;
        readonly Func<bool> tryDodge;
        readonly Action<bool> onSwing;
        readonly ConfigCombat.Values settings;
        uint swingId;
        bool bufferedAttack, bufferedDodge, keepStaff;

        public PlayerCombo(Func<float, int> frameAt, Func<bool> tryDodge, Action<bool> onSwing = null)
            : this(frameAt, tryDodge, onSwing, ConfigCombat.Values.Defaults) { }

        internal PlayerCombo(Func<float, int> frameAt, Func<bool> tryDodge, Action<bool> onSwing, ConfigCombat.Values settings)
        {
            this.settings = settings;
            this.frameAt = frameAt;
            this.tryDodge = tryDodge;
            this.onSwing = onSwing;
        }

        public float Ms { get; private set; } = -1;
        public bool Playing => Ms >= 0;
        public bool Second { get; private set; }
        public bool Returning => !Second && Ms >= LinkEnd;
        public bool Active => Second ? Ms >= DownWindup && Ms < DownEnd : Ms >= 100 && Ms < 200;
        public float StopLeft { get; private set; }
        public bool Stopped => StopLeft > 0;
        public bool LockFacing => Active || Stopped;
        public float GroundSpeed => !Playing ? 1 :
            Second ? (Ms < DownWindup ? settings.SecondWindupSpeed : Ms < DownEnd ? settings.SecondSwingSpeed : 1) :
            Ms < 100 ? settings.FirstWindupSpeed : Ms < 200 ? settings.FirstSwingSpeed : 1;

        // 保留原37帧时间表。下劈只压缩前摇与收势，挥击按原速播放。
        float DownClipMs => Ms < DownWindup ? 320 + Ms * 120 / DownWindup :
            Ms < DownEnd ? 440 + (Ms - DownWindup) : 580 + (Ms - DownEnd) * 200 / 140;
        internal float ClipMs => Second ? DownClipMs : Ms;
        internal bool KeepGrip => keepStaff || Second && bufferedAttack;
        public int Frame => Second ? frameAt(ClipMs) :
            Returning ? (Ms < LinkEnd + 22 ? 16 : Ms < LinkEnd + 45 ? 34 : Ms < LinkEnd + 68 ? 35 : 36)
            : Math.Clamp(frameAt(Ms), keepStaff ? 1 : 0, 16);

        public void Cancel()
        {
            Ms = -1;
            StopLeft = pending = 0;
            Second = bufferedAttack = bufferedDodge = keepStaff = false;
        }

        void Begin(bool down, float carry = 0)
        {
            bool lowGrip = !down && Second && Frame < 34;
            Cancel();
            if (++swingId == 0) ++swingId;
            keepStaff = lowGrip;
            Second = down;
            Ms = carry;
            onSwing?.Invoke(down);
        }

        // 命中帧中未走完的时间参与输入窗口计算，停顿结束后才推进姿势。
        float pending;
        public void HoldRemainder(float seconds) => pending = seconds;

        public void Read(bool attackPressed, bool dodgePressed)
        {
            float inputMs = Clock(pending);
            if (dodgePressed)
            {
                if (!Active && tryDodge()) { Cancel(); return; }
                if (Active && inputMs >= (Second ? DownEnd - 80 : 120)) bufferedDodge = true;
            }
            if (!attackPressed || bufferedDodge) return;
            if (Second)
            {
                if (inputMs >= UpperLink && !Stopped) Begin(false);
                else if (inputMs >= UpperBuffer) bufferedAttack = true;
            }
            else if (!Playing || Returning) Begin(false);
            else if (inputMs >= LinkStart && !Stopped) Begin(true);
            else if (inputMs >= BufferStart) bufferedAttack = true;
        }

        float Clock(float dt)
        {
            float ms = Ms + dt * 1000;
            float rounded = (float)Math.Round(ms);
            if (Math.Abs(ms - rounded) < 0.001f) return rounded;
            if (!Second)
            {
                if (Math.Abs(ms - BufferStart) < 0.001f) return BufferStart;
                if (Math.Abs(ms - LinkStart) < 0.001f) return LinkStart;
                if (Math.Abs(ms - LinkEnd) < 0.001f) return LinkEnd;
            }
            return ms;
        }

        public void Advance(float dt)
        {
            if (!Playing || Stopped) return;
            Ms = Clock(dt);
            if (bufferedDodge && !Active)
            {
                bufferedDodge = false;
                if (tryDodge()) { Cancel(); return; }
            }
            if (!Second && bufferedAttack && Ms >= LinkStart) Begin(true, Ms - LinkStart);
            else if (Second && bufferedAttack && Ms >= UpperLink) Begin(false, Ms - UpperLink);
            else if (Returning && Ms >= LinkEnd + 90 || Second && Ms >= DownDuration) Cancel();
        }

        public MeleeAttack Attack(Vector2 feet, int facing) => Active && !Stopped
            ? new MeleeAttack(swingId, Second, Frame, facing, Swing(feet, facing))
            : default;

        public void StopOnHit(bool lethal) =>
            StopLeft = lethal ? settings.FinisherStop : Second ? settings.SecondStop : settings.FirstStop;

        public float TickStop(float unscaledSeconds)
        {
            StopLeft = Math.Max(0, StopLeft - unscaledSeconds);
            if (Stopped) return 0;
            float carry = pending;
            pending = 0;
            return carry;
        }

        // 脚锚为原点，96 像素/单位。只取杖尖前沿，弧光残影不参与伤害。
        public Bounds Swing(Vector2 feet, int facing)
        {
            (float reach, float bottom, float top) = Frame switch
            {
                8 => (28, 0, 48),
                9 => (48, 0, 58),
                10 => (106, 5, 84),
                11 => (142, 36, 114),
                12 => (158, 64, 142),
                23 => (42, 72, 142),
                24 => (72, 66, 144),
                25 => (128, 38, 134),
                26 => (156, 14, 100),
                27 => (163, 3, 78),
                _ => (156, 0, 56)
            };
            Vector2 center = feet + new Vector2(facing * reach / 192, (bottom + top) / 192);
            return new Bounds(center, new Vector3(reach / 96, (top - bottom) / 96, 1));
        }
    }
}
