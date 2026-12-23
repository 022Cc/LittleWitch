using System;
using LittleWitch.Framework;

namespace LittleWitch.Game.Entity.Enemy
{
    // 按定稿的 50 Hz 帧号划分动作。Animator 只采样姿势，不负责过渡或发射事件。
    internal sealed class EnemyHedgehogCycle : IDisposable
    {
        internal enum Pose { Curl, Roll, Brake, Charge, Volley, Rest, Death }

        sealed class ActionState : IState
        {
            readonly EnemyHedgehogCycle owner;
            internal readonly Pose Pose;
            internal readonly int Start, End;

            internal ActionState(EnemyHedgehogCycle owner, Pose pose, int start, int end)
            {
                this.owner = owner;
                Pose = pose;
                Start = start;
                End = end;
            }

            public void Enter()
            {
                owner.Frame = Start;
                if (Pose == Pose.Curl) owner.Direction *= -1;
            }

            public void Tick(float dt, float unscaled)
            {
                owner.Frame = Math.Min(End, owner.Frame + dt * 50);
                if (owner.Frame < End - .0001f) return;
                owner.Frame = End;
                if (Pose == Pose.Death) return;
                owner.machine.Change(owner.states[((int)Pose + 1) % (int)Pose.Death]);
            }

            public void Exit() { }
        }

        readonly StateMachine machine = new();
        readonly ActionState[] states;
        float vulnerable;
        ActionState Current => (ActionState)machine.Current;
        internal Pose Action => Current.Pose;
        internal int Direction { get; private set; }
        internal float Frame { get; private set; }
        internal float Normalized => (Frame - Current.Start) / (Current.End - Current.Start);
        internal bool Guarding => Action is Pose.Roll or Pose.Brake or Pose.Charge;
        internal bool Dead => Action == Pose.Death;
        internal float Stun { get; private set; }
        internal bool Finished => Dead && Frame >= 81;
        internal float Dissolve => Dead ? Math.Clamp((Frame - 66) / 15, 0, 1) : 0;

        internal EnemyHedgehogCycle()
        {
            int[] edges = { 0, 17, 59, 68, 96, 123, 173 };
            states = new ActionState[(int)Pose.Death + 1];
            for (int i = 0; i < edges.Length - 1; ++i)
                states[i] = new ActionState(this, (Pose)i, edges[i], edges[i+1]);
            states[(int)Pose.Death] = new ActionState(this, Pose.Death, 0, 81);
            Reset();
        }

        internal void Reset()
        {
            Direction = -1;
            Stun = vulnerable = 0;
            if (machine.Current == states[0]) Current.Enter();
            else machine.Change(states[0]);
        }

        internal void Hit(bool lethal, bool heavy)
        {
            if (Dead) return;
            if (lethal)
            {
                Stun = vulnerable = 0;
                machine.Change(states[(int)Pose.Death]);
            }
            else if (!Guarding && Action != Pose.Volley)
            {
                Stun = heavy ? .15f : .10f;
                if (!heavy) vulnerable = .4f;
            }
        }

        // 调用方按最多 10ms 子步推进。返回本步是否越过三刺齐射帧。
        internal bool Tick(float dt)
        {
            vulnerable = Math.Max(0, vulnerable - dt);
            float frozen = Math.Min(Stun, dt);
            Stun -= frozen;
            dt -= frozen;
            bool fire = false;
            while (dt > 0 && !Finished)
            {
                // 只延后完全成球，不延长硬直。保证上挑后原地还可衔接下劈。
                if (Action == Pose.Curl && vulnerable > 0 && Frame >= 16) break;
                float limit = Action == Pose.Curl && vulnerable > 0 ? 16 : Current.End;
                float step = Math.Min(dt, (limit - Frame) / 50);
                float before = Frame;
                machine.Tick(step, step);
                if (Action == Pose.Volley && before < 100 && Frame >= 100) fire = true;
                dt -= step;
            }
            return fire;
        }

        public void Dispose() => machine.Dispose();
    }
}
