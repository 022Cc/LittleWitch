using System;
using LittleWitch.Framework;
using LittleWitch.Game.Entity.Player;
using Result = LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossAttacks.Result;
using UnityEngine;
using Move = LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossDecision.Move;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossBattle;

namespace LittleWitch.Game.Entity.Boss.MushroomBoss
{
    internal sealed class MushroomBossChoreography : IDisposable
    {
        // 每场战斗复用五个状态实例。只有 StateMachine 决定下一步调度哪个 Tick。
        sealed class Phase : IState
        {
            readonly Action enter;
            readonly Action<float> tick;

            internal Phase(Action enter, Action<float> tick)
            {
                this.enter = enter;
                this.tick = tick;
            }

            public void Enter() => enter();
            public void Tick(float dt, float unscaledDt) => tick(dt);
            public void Exit() { }
        }

        readonly StateMachine machine = new();
        readonly Phase ready, move, attack, stagger, end;
        readonly PlayerController player;
        readonly MushroomBossDance dance;
        readonly MushroomBossMelee receiver;
        readonly MushroomBossAttacks attacks;
        readonly MushroomBossPresentation view;
        readonly MushroomBossDecision decision = new();
        float Limit => attacks.Arena.Limit;
        Step step;
        Act act, elegant, frantic;
        int direction;
        float x, y, elapsed, walking, startX, phaseTime, frenzyHealth;
        bool ReadyForFrenzy => !Frenzy && receiver.Health <= frenzyHealth;
        float Distance => player.Position.x - x;
        public Step Current => step;
        public float Elapsed => elapsed;
        public float PhaseTime => phaseTime;
        public float X => x;
        public float Y => y;
        public float StartX => startX;
        public int Direction => direction;
        public float SpinSpeed => act.spinSpeed;
        public int Round => decision.Round;
        public int Used => decision.Used;
        public bool Frenzy => act == frantic;
        internal bool Waiting => machine.Current == ready && step == Step.Ready;
        public bool Ended => machine.Current == end;
        public bool CanShowHit => step == Step.Walk || step == Step.Pause || step == Step.Practice;
        public float CurtainPosition { get; private set; }
        public Bounds Hurtbox => new(new Vector2(x, attacks.Arena.Ground + y + 1.36f), new Vector3(1.34f, 2.72f, 1));

        public MushroomBossChoreography(PlayerController player, MushroomBossDance dance, MushroomBossMelee receiver,
            MushroomBossAttacks attacks, MushroomBossPresentation view)
        {
            this.player = player;
            this.dance = dance;
            this.receiver = receiver;
            this.attacks = attacks;
            this.view = view;
            ready = new Phase(() => Begin(Step.Ready), TickReady);
            move = new Phase(EnterMove, TickMove);
            attack = new Phase(EnterAttack, TickAttack);
            stagger = new Phase(EnterStagger, TickStagger);
            end = new Phase(EnterEnd, TickEnd);
        }

        public void Reset(Act first, Act second, float threshold)
        {
            act = elegant = first;
            frantic = second;
            frenzyHealth = threshold;
            decision.Reset();
            retreated = forceStomp = false;
            NewRound();
            direction = -1;
            x = attacks.Arena.Start;
            y = walking = phaseTime = 0;
            CurtainPosition = 0;
            if (machine.Current == ready) Begin(Step.Ready);
            else Change(ready);
        }

        public void SetPosition(float horizontal, float vertical)
        {
            x = horizontal;
            y = vertical;
        }

        public void Pose(MushroomBossDance.Clip clip, float time) =>
            view.Pose(receiver.Sample(clip, time, dance.hit, CanShowHit), x, y, direction);

        public void Dispose() => machine.Dispose();

        void Change(Phase next)
        {
            if (!machine.Change(next))
                throw new InvalidOperationException($"重复的蘑菇 Boss 状态切换，当前动作 {step}");
        }

        // 动作只在状态实际进入，或同一状态内衔接时初始化。
        void Begin(Step next)
        {
            step = next;
            elapsed = 0;
            startX = x;
            attacks.Begin(next, x, direction);
            if (next == Step.Stumble || next == Step.WindUp || next == Step.Stomp || next == Step.Dive || next == Step.Combo)
                view.Cue(next);
        }

        public void TickPhase(float dt) => phaseTime -= dt;

        public void Advance(float dt) => machine.Tick(dt, dt);

        float AdvanceClock(float dt)
        {
            float previous = elapsed;
            elapsed += dt;
            // Snap floating-point drift at authored millisecond event boundaries.
            float ms = Mathf.Round(elapsed * 1000f) * 0.001f;
            if (Mathf.Abs(ms - elapsed) < 0.000001f) elapsed = ms;
            return previous;
        }

        internal void Open(bool practice)
        {
            if (!Waiting) return;
            if (practice) Begin(Step.Practice);
            else Change(move);
        }

        void TickReady(float dt)
        {
            AdvanceClock(dt);
            Pose(dance.idle, elapsed % dance.idle.duration);
        }

        void TickAttack(float dt)
        {
            float previous = AdvanceClock(dt);
            var result = attacks.Execute(this, previous, spinDuration, spinEnd, finishingSpin);
            // Tick 只接受一次 Change。收势也要先判仍在传播的地刺，再决定能否回到走位。
            if (result == Result.Fatal || attacks.Wave(dt))
            {
                Change(end);
                return;
            }
            switch (result)
            {
                case Result.Launch: Begin(Step.Spin); break;
                case Result.Brake: Begin(Step.Brake); break;
                case Result.Stumble: Change(stagger); break;
                case Result.Complete: Change(move); break;
            }
        }

        void EnterStagger()
        {
            Begin(Step.Stumble);
            Pose(dance.stumble, 0);
        }

        void TickStagger(float dt)
        {
            AdvanceClock(dt);
            if (attacks.Wave(dt)) { Change(end); return; }
            switch (step)
            {
                case Step.Stumble:
                    Pose(dance.stumble, elapsed);
                    if (elapsed >= dance.stumble.duration) Begin(Step.Dizzy);
                    break;
                case Step.Dizzy:
                    Pose(dance.dizzy, elapsed % dance.dizzy.duration);
                    if (elapsed >= act.dizzyLoops * dance.dizzy.duration) Begin(Step.Recover);
                    break;
                case Step.Recover:
                    Pose(dance.recover, elapsed);
                    if (elapsed >= dance.recover.duration)
                    {
                        decision.Recovered(); // the long stun separates the next move from the finisher
                        if (!ReadyForFrenzy) NewRound();
                        Change(move);
                    }
                    break;
            }
        }

        // Battle 在推进状态机前结算玩家近战。致命一击即使触发停顿，也要立即清除地刺。
        public void FinishBattle()
        {
            if (!Ended && receiver.Health == 0) Change(end);
        }

        void EnterEnd()
        {
            if (receiver.Health > 0)
            {
                Begin(Step.Lost);
                return;
            }
            attacks.StopWave();
            y = 0;
            // Give the finale a clear silhouette, including when the last hit was in a corner.
            float side = Distance < 0 ? -1 : 1;
            if (Mathf.Abs(x + side * 2.15f) > Wall - .55f) side *= -1;
            CurtainPosition = x + side * 2.15f;
            Begin(Step.Finale);
            view.Cue(Step.Finale);
        }

        void TickEnd(float dt)
        {
            if (step != Step.Finale) return;
            AdvanceClock(dt);
            if (player.Combo.Playing) player.CancelMelee();
            Pose(dance.death, elapsed);
            if (elapsed >= dance.death.duration)
            {
                Begin(Step.Won);
                view.Cue(Step.Won);
            }
        }

        float Wall => attacks.Arena.Wall;
        float PlayerEdge => Wall - PlayerController.BodyWidth * 0.5f;
        const float DashRange = 2.28f;
        const float CornerGap = 2.05f, Clearance = 3.8f;
        const float PhaseWalk = 1.4f;
        bool jumped, retreated, forceStomp, finishingSpin;
        float retreatEnd, spinEnd, spinDuration, walkDuration, playerAtRest, jumpDirection;
        float Gap => Mathf.Abs(Distance);
        bool Corner => PlayerEdge - Mathf.Abs(player.Position.x) < DashRange;
        bool Closing => decision.Closing;

        void FacePlayer()
        {
            if (Gap > 0.05f) direction = Distance > 0 ? 1 : -1;
        }

        void NewRound()
        {
            decision.NewRound();
            jumped = finishingSpin = false;
        }

        void ChangeAct()
        {
            act = frantic;
            NewRound();
            forceStomp = retreated = false;
            playerAtRest = player.Position.x;
            walking = 0.23f;
            phaseTime = PhaseWalk;
            view.Cue(Step.Walk);
            Begin(Step.ChangeAct);
        }

        // Plan exactly one adjustment. Its duration counts toward the cooldown.
        void EnterMove()
        {
            // 保留开场和旋转收势各自的走路动画起始帧。
            float firstFrame = step == Step.Ready ? 0f : step == Step.Brake ? 1.35f : .23f;
            y = 0;
            if (ReadyForFrenzy) { ChangeAct(); return; }
            FacePlayer();
            walking = firstFrame;
            walkDuration = act.interval;
            playerAtRest = player.Position.x;
            bool canRetreat = !retreated;
            retreated = forceStomp = false;
            if (!Closing && !jumped && Mathf.Abs(x) >= Wall - 1.25f &&
                x * direction < 0 && Gap >= 1.5f && Gap <= 3.5f)
            {
                float landing = x + direction * dance.lowJump.endOffset.x / MushroomBossDance.Ppu;
                if (Mathf.Abs(landing) <= Wall - 1 && Mathf.Abs(player.Position.x - landing) >= 1.5f)
                {
                    jumped = true;
                    jumpDirection = direction;
                    Begin(Step.LowJump);
                    return;
                }
                forceStomp = true;
            }

            if (Closing && Corner)
            {
                Begin(Step.ClearCorner);
                return;
            }
            float room = Limit + direction * x;
            float stride = -dance.retreat.frames[8].offset.x / MushroomBossDance.Ppu;
            if (canRetreat && !forceStomp && room >= stride &&
                (Gap <= 2 || (Corner && Gap < 3.5f && x * direction > 0)))
            {
                retreated = true;
                retreatEnd = room >= 2 * stride && (Corner || Gap < 1.6f || Frenzy)
                    ? dance.retreat.duration : dance.retreat.frames[8].time;
                Begin(Step.Retreat);
                return;
            }
            Begin(Step.Walk);
        }

        void TickMove(float dt)
        {
            AdvanceClock(dt);
            if (attacks.Wave(dt)) { Change(end); return; }
            if (step == Step.Retreat)
            {
                var frame = dance.retreat.Sample(Mathf.Min(elapsed, retreatEnd));
                x = startX + direction * frame.offset.x / MushroomBossDance.Ppu;
                Pose(dance.retreat, Mathf.Min(elapsed, retreatEnd - 0.001f));
                if (elapsed >= retreatEnd)
                {
                    if (walkDuration > retreatEnd)
                    {
                        walkDuration -= retreatEnd;
                        Begin(Step.Pause);
                    }
                    else TryAttack();
                }
                return;
            }
            if (step == Step.LowJump)
            {
                var delta = dance.lowJump.Sample(elapsed).offset / MushroomBossDance.Ppu;
                x = startX + jumpDirection * delta.x;
                y = delta.y;
                if (elapsed >= dance.lowJump.frames[32].time && elapsed - dt < dance.lowJump.frames[32].time)
                    FacePlayer();
                Pose(dance.lowJump, elapsed);
                // The 0.61s of grounded recovery after FeetDown includes the turn.
                if (elapsed >= dance.lowJump.duration) { y = 0; TryAttack(); }
                return;
            }
            if (step == Step.ClearCorner)
            {
                float sign = Mathf.Sign(player.Position.x);
                float destination = sign * Mathf.Max(0, Mathf.Abs(player.Position.x) - Clearance);
                float before = x;
                if (Corner && sign * x > sign * destination)
                    x = Mathf.MoveTowards(x, destination, 2f * dt);
                if (x != before)
                {
                    direction = x > before ? 1 : -1;
                    walking += dt * 2 / (200f / MushroomBossDance.Ppu);
                    Pose(dance.walk, walking % dance.walk.duration);
                }
                else
                {
                    FacePlayer();
                    Pose(dance.idle, elapsed % dance.idle.duration);
                }
                if (elapsed >= walkDuration && (!Corner || sign * x <= sign * destination)) TryAttack();
                return;
            }

            if (step == Step.Pause || forceStomp)
                Pose(dance.idle, elapsed % dance.idle.duration);
            else
            {
                FacePlayer();
                bool transition = step == Step.ChangeAct;
                float speed = transition ? Mathf.Lerp(elegant.walkSpeed, frantic.walkSpeed, elapsed / PhaseWalk) : act.walkSpeed;
                float stop = Corner ? Clearance : Frenzy && Gap > 2 ? 2.65f : 1.55f;
                float travel = Mathf.Min(speed * dt, Mathf.Max(0, Gap - stop));
                if (travel > 0 || transition)
                {
                    x = attacks.Arena.ClampX(x + direction * travel);
                    walking += dt * speed / (200f / MushroomBossDance.Ppu);
                    Pose(dance.walk, walking % dance.walk.duration);
                }
                else Pose(dance.idle, elapsed % dance.idle.duration);
            }
            if (ReadyForFrenzy) ChangeAct();
            else if (elapsed >= (step == Step.ChangeAct ? PhaseWalk : walkDuration)) TryAttack();
        }

        void TryAttack()
        {
            if (ReadyForFrenzy) { ChangeAct(); return; }
            FacePlayer();
            finishingSpin = Closing;
            if (finishingSpin && Corner && Mathf.Sign(player.Position.x) * Distance < Clearance - 0.01f)
            {
                // The player may have reached the wall during this adjustment.
                walkDuration = 0;
                Begin(Step.ClearCorner);
                return;
            }
            Change(attack);
        }

        void EnterAttack()
        {
            // 只有确认进入攻击后才消耗回合次数，墙角让位期间不会试选。
            float comboEnd = x + direction * dance.combo.endOffset.x / MushroomBossDance.Ppu;
            bool fits = Mathf.Abs(comboEnd) <= Wall - 1 && Wall - direction * comboEnd >= DashRange;
            Move choice = decision.Choose(forceStomp, Corner, Gap, Frenzy, attacks.Range, fits,
                (player.Position.x - playerAtRest) * direction);
            switch (choice)
            {
                case Move.Combo: Begin(Step.Combo); break;
                case Move.Stomp: Begin(Step.Stomp); break;
                case Move.Dive: Begin(Step.Dive); break;
                default:
                    PlanSpin();
                    Begin(Step.WindUp);
                    break;
            }
        }

        void PlanSpin()
        {
            // Keep the direction chosen before the wind-up. Reserve room for the moving brake frames.
            float brake = (finishingSpin ? dance.brake.frames[10].offset.x : dance.brake.endOffset.x) / MushroomBossDance.Ppu;
            float space = Limit - x * direction - brake;
            if (finishingSpin && Corner)
                space = Mathf.Min(space, Distance * direction - CornerGap - brake, 2 * act.spinSpeed * dance.spin.duration);
            int cycles = Mathf.Clamp(Mathf.FloorToInt(space / (dance.spin.duration * act.spinSpeed)), 1, act.spinLoops);
            float travel = Mathf.Clamp(space, 0, cycles * dance.spin.duration * act.spinSpeed);
            spinDuration = travel / act.spinSpeed;
            spinEnd = x + direction * travel;
        }
    }
}
