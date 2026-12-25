using System;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;

namespace LittleWitch.Game.Entity.Enemy
{
    // 每步 40 ms。身体、离身壳和消散各用自己的时钟。这里没有 Animator 或场景依赖。
    internal sealed class EnemySnailCycle
    {
        internal enum Pose { Start, Away, Home, Return, Escape, Death, HurtHit, HurtFall,
            Dive, Dig, Tunnel, KillHit, KillFall, Drop, LandDead }
        internal const int Fps = 25;
        readonly CombatReceiver body = new(), shell = new();
        ConfigEnemy.Values settings;
        bool bitten;
        int flight, deathAge;
        uint bodySwing, shellSwing;
        internal Pose Action { get; private set; }
        internal int Frame { get; private set; }
        internal int ShellAge { get; private set; }
        internal int AirAge { get; private set; }
        internal int Health => body.Health;
        internal int Durability => shell.Health;
        internal bool Dead => Health == 0;
        internal bool Broken => Durability == 0;
        internal bool Detached => Action is Pose.Away or Pose.Dig or Pose.Tunnel || Flying;
        internal bool ShellOpen => Detached && !Dead && !Broken;
        internal bool Flying => Action is Pose.HurtHit or Pose.HurtFall or Pose.Dive
            or Pose.KillHit or Pose.KillFall or Pose.Drop;
        internal bool Airborne => Flying || Action == Pose.Away && Frame >= 64 && Frame <= 86;
        internal bool Biting => !bitten && Action == Pose.Away && Frame >= 67 && Frame <= 83;
        internal float ShellFade => Dead ? Math.Min(1, deathAge / 47f) : 0;
        internal float BodyFade => Action is Pose.LandDead or Pose.Death
            ? Math.Clamp((Frame - (Action == Pose.LandDead ? 33 : 40)) / 21f, 0, 1) : 0;
        internal bool Finished => BodyFade >= 1 && (Broken ? ShellAge >= 40 : ShellFade >= 1);
        internal bool Exposed => !Dead && Action switch
        {
            Pose.Away => Frame >= 47 && Frame <= 94,
            Pose.Home => Frame >= 138 && Frame < 155 || Frame >= 171,
            Pose.Dig => Frame < 8,
            Pose.Return => Frame >= 5,
            Pose.Tunnel => false,
            _ => true
        };

        internal void Reset(ConfigEnemy.Values values)
        {
            settings = values;
            body.Reset(values.SnailHealth);
            shell.Reset(values.ShellHealth);
            ShellAge = -1;
            deathAge = flight = AirAge = 0;
            bodySwing = shellSwing = 0;
            bitten = false;
            Enter(Pose.Start);
        }

        void Enter(Pose action, int frame = 0)
        {
            Action = action;
            Frame = frame;
        }

        internal bool Bite(bool intersects)
        {
            if (!intersects || !Biting) return false;
            bitten = true;
            return true;
        }

        internal bool Available(bool isShell, double now) =>
            isShell ? ShellOpen && shell.CanReceive(now) : Exposed && body.CanReceive(now);

        // 下落距离以原画像素计，重力每帧 2 px。命中时保留少量原来的竖向动量。
        internal static int FallFrames(float height, float angle, bool lethal, bool falling)
        {
            float distance = Math.Max(0, height - (lethal ? 68.57f : 103.67f));
            float carry = falling ? -1f : Math.Clamp(2 + angle * .06f, -2, 2);
            return Math.Max(1, (int)Math.Round(Math.Sqrt(distance) + carry));
        }

        internal int Hit(bool isShell, int damage, double now, uint swing = 0, bool punch = false, int fallFrames = 0)
        {
            if (damage <= 0 || !Available(isShell, now)) return 0;
            if (swing != 0 && swing == (isShell ? shellSwing : bodySwing)) return 0;
            if (isShell)
            {
                if (swing != 0) shellSwing = swing;
                ShellAge = 0;
                return shell.Receive(punch ? Durability : damage, 0, now, settings.Protection);
            }
            if (swing != 0) bodySwing = swing;
            int actual = body.Receive(damage, 0, now, settings.Protection);
            if (Airborne)
            {
                flight = Math.Max(1, fallFrames);
                AirAge = 0;
                Enter(Dead ? Pose.KillHit : Pose.HurtHit);
            }
            else if (Dead) Enter(Pose.Death);
            return actual;
        }

        // 高处连续循环，下落时间短时允许提前进入贴地段，碰地优先。
        void Fall()
        {
            int left = flight - ++AirAge;
            int hit = Dead ? 6 : 7;
            if (left <= 0) Enter(Dead ? Pose.LandDead : Pose.Dig);
            else if (left <= 3) Enter(Dead ? Pose.Drop : Pose.Dive, 3 - left);
            else if (AirAge < hit) Frame = !Dead && flight == 9 && AirAge == 5 ? 6 : AirAge;
            else Enter(Dead ? Pose.KillFall : Pose.HurtFall, (AirAge - hit) % 4);
        }

        void ReturnHome()
        {
            if (!Broken) Enter(Pose.Home, 130);
            else
            {
                if (Health > settings.EscapeHealth) body.Reset(settings.EscapeHealth);
                Enter(Pose.Return);
            }
        }

        internal void Step()
        {
            if (ShellAge >= 0 && ShellAge < 40) ShellAge++;
            if (Dead) deathAge++;
            if (Flying) { Fall(); return; }
            Frame++;
            switch (Action)
            {
                case Pose.Start:
                    if (Frame == 26) Enter(Pose.Away, 26);
                    break;
                case Pose.Away:
                    if (Frame == 130) ReturnHome();
                    break;
                case Pose.Dig:
                    if (Frame == 9) Enter(Pose.Tunnel);
                    break;
                case Pose.Tunnel:
                    if (Frame == 34) ReturnHome();
                    break;
                case Pose.Home:
                    if (Frame == 155 && !Broken && !Dead) body.Reset(settings.SnailHealth);
                    if (Frame == 204) { bitten = false; Enter(Pose.Start); }
                    break;
                case Pose.Return:
                    if (Frame == 67) Enter(Pose.Escape);
                    break;
                case Pose.Escape:
                    Frame %= 16;
                    break;
            }
        }
    }
}
