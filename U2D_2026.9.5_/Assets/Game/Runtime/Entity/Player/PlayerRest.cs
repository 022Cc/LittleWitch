namespace LittleWitch.Game.Entity.Player
{
    // 逻辑与 Body / Effects 使用同一只钟。暂停和地图不推进，循环不再触发落座。
    internal sealed class PlayerRest
    {
        internal enum Phase { None, Enter, Loop, Rise }
        internal Phase Pose { get; private set; }
        internal bool Active => Pose != Phase.None;
        internal float Seconds => (float)elapsed;
        double elapsed;
        bool leave;

        // 与 100 Hz 的 RestEnter / RestLoop / RestRise 片段一致。
        internal const double Enter = 1.05, Loop = 3, Rise = .80;

        internal void Begin(bool move)
        {
            if (Active) return;
            Pose = Phase.Enter;
            elapsed = 0;
            leave = move;
        }

        // 仅跨过落座边界的这一帧返回 true。短按也要等完整入座后才能起身。
        internal bool Advance(double delta, bool move)
        {
            if (!Active || delta <= 0) return false;
            elapsed += delta;
            switch (Pose)
            {
                case Phase.Enter:
                    leave |= move;
                    if (elapsed + 1e-7 < Enter) return false;
                    elapsed = System.Math.Max(0, elapsed - Enter);
                    Pose = leave ? Phase.Rise : Phase.Loop;
                    return true;
                case Phase.Loop:
                    if (move)
                    {
                        Pose = Phase.Rise;
                        elapsed = 0;
                    }
                    else elapsed %= Loop;
                    break;
                case Phase.Rise:
                    if (elapsed + 1e-7 >= Rise) Cancel();
                    break;
            }
            return false;
        }

        internal void Cancel()
        {
            Pose = Phase.None;
            leave = false;
            elapsed = 0;
        }
    }
}
