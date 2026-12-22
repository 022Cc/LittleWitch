using UnityEngine;
using Move = SpellPractice.QueenDecision.Move;
using static SpellPractice.MushroomQueenBattle;

namespace SpellPractice
{
    internal sealed class QueenChoreography
    {
        readonly SpellPracticePlayer player;
        readonly QueenDance dance;
        readonly QueenMelee receiver;
        readonly QueenAttacks attacks;
        readonly QueenPresentation view;
        readonly QueenDecision decision = new();
        const float Limit = 6.55f;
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
        public bool Ended => step == Step.Won || step == Step.Lost || step == Step.Finale;
        public bool CanShowHit => step == Step.Walk || step == Step.Pause || step == Step.Practice;
        public float CurtainPosition { get; private set; }
        public Bounds Hurtbox => new(new Vector2(x, y + 1.36f), new Vector3(1.34f, 2.72f, 1));

        public QueenChoreography(SpellPracticePlayer player, QueenDance dance, QueenMelee receiver,
            QueenAttacks attacks, QueenPresentation view)
        {
            this.player = player;
            this.dance = dance;
            this.receiver = receiver;
            this.attacks = attacks;
            this.view = view;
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
            x = 3.25f;
            y = walking = phaseTime = 0;
            Enter(Step.Ready);
        }

        public void SetPosition(float horizontal, float vertical)
        {
            x = horizontal;
            y = vertical;
        }

        public void Pose(QueenDance.Clip clip, float time) =>
            view.Pose(receiver.Sample(clip, time, dance.hit, CanShowHit), x, y, direction);

        public void Enter(Step next)
        {
            step = next;
            elapsed = 0;
            startX = x;
            attacks.Begin(next, x, direction);
            if (next == Step.Stumble || next == Step.WindUp || next == Step.Stomp || next == Step.Dive || next == Step.Combo)
                view.Cue(next);
        }

        public static float ClampX(float value) => Mathf.Clamp(value, -Limit, Limit);
        public void TickPhase(float dt) => phaseTime -= dt;

        public void Advance(float dt)
        {
            float previous = elapsed;
            elapsed += dt;
            // Snap floating-point drift at authored millisecond event boundaries.
            float ms = Mathf.Round(elapsed * 1000f) * 0.001f;
            if (Mathf.Abs(ms - elapsed) < 0.000001f) elapsed = ms;
            switch (step)
            {
                case Step.Ready:
                case Step.Practice:
                    Pose(dance.idle, elapsed % dance.idle.duration);
                    break;
                case Step.Walk:
                case Step.Pause:
                case Step.Retreat:
                case Step.ClearCorner:
                case Step.ChangeAct:
                case Step.LowJump:
                    StepAside(dt);
                    break;
                case Step.WindUp:
                case Step.Spin:
                case Step.Brake:
                case Step.Stomp:
                case Step.Combo:
                case Step.Dive:
                    attacks.Execute(this, previous, spinDuration, spinEnd, finishingSpin);
                    break;
                case Step.Stumble:
                    Pose(dance.stumble, elapsed);
                    if (elapsed >= dance.stumble.duration) Enter(Step.Dizzy);
                    break;
                case Step.Dizzy:
                    Pose(dance.dizzy, elapsed % dance.dizzy.duration);
                    if (elapsed >= act.dizzyLoops * dance.dizzy.duration) Enter(Step.Recover);
                    break;
                case Step.Recover:
                    Pose(dance.recover, elapsed);
                    if (elapsed >= dance.recover.duration)
                    {
                        decision.Recovered(); // the long stun separates the next move from the finisher
                        if (!ReadyForFrenzy) NewRound();
                        Adjust();
                    }
                    break;
                case Step.Finale:
                    if (player.Combo.Playing) player.CancelMelee();
                    Pose(dance.death, elapsed);
                    if (elapsed >= dance.death.duration)
                    {
                        Enter(Step.Won);
                        view.Cue(Step.Won);
                    }
                    return;
            }
            if (!Ended) attacks.Wave(this, dt);
        }

        public void FinishBattle()
        {
            attacks.StopWave();
            y = 0;
            // Give the finale a clear silhouette, including when the last hit was in a corner.
            float side = Distance < 0 ? -1 : 1;
            if (Mathf.Abs(x + side * 2.15f) > 6.8f) side *= -1;
            CurtainPosition = x + side * 2.15f;
            Enter(Step.Finale);
            view.Cue(Step.Finale);
        }

        const float Wall = 7.35f, PlayerEdge = Wall - SpellPracticePlayer.BodyWidth * 0.5f, DashRange = 2.28f;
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
            Enter(Step.ChangeAct);
        }

        // Plan exactly one adjustment. Its duration counts toward the cooldown.
        public void Adjust(float firstFrame = 0.23f)
        {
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
                float landing = x + direction * dance.lowJump.endOffset.x / QueenDance.Ppu;
                if (Mathf.Abs(landing) <= Wall - 1 && Mathf.Abs(player.Position.x - landing) >= 1.5f)
                {
                    jumped = true;
                    jumpDirection = direction;
                    Enter(Step.LowJump);
                    return;
                }
                forceStomp = true;
            }

            if (Closing && Corner)
            {
                Enter(Step.ClearCorner);
                return;
            }
            float room = Limit + direction * x;
            float stride = -dance.retreat.frames[8].offset.x / QueenDance.Ppu;
            if (canRetreat && !forceStomp && room >= stride &&
                (Gap <= 2 || (Corner && Gap < 3.5f && x * direction > 0)))
            {
                retreated = true;
                retreatEnd = room >= 2 * stride && (Corner || Gap < 1.6f || Frenzy)
                    ? dance.retreat.duration : dance.retreat.frames[8].time;
                Enter(Step.Retreat);
                return;
            }
            Enter(Step.Walk);
        }

        void StepAside(float dt)
        {
            if (step == Step.Retreat)
            {
                var frame = dance.retreat.Sample(Mathf.Min(elapsed, retreatEnd));
                x = startX + direction * frame.offset.x / QueenDance.Ppu;
                Pose(dance.retreat, Mathf.Min(elapsed, retreatEnd - 0.001f));
                if (elapsed >= retreatEnd)
                {
                    if (walkDuration > retreatEnd)
                    {
                        walkDuration -= retreatEnd;
                        Enter(Step.Pause);
                    }
                    else ChooseAttack();
                }
                return;
            }
            if (step == Step.LowJump)
            {
                var delta = dance.lowJump.Sample(elapsed).offset / QueenDance.Ppu;
                x = startX + jumpDirection * delta.x;
                y = delta.y;
                if (elapsed >= dance.lowJump.frames[32].time && elapsed - dt < dance.lowJump.frames[32].time)
                    FacePlayer();
                Pose(dance.lowJump, elapsed);
                // The 0.61s of grounded recovery after FeetDown includes the turn.
                if (elapsed >= dance.lowJump.duration) { y = 0; ChooseAttack(); }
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
                    walking += dt * 2 / (200f / QueenDance.Ppu);
                    Pose(dance.walk, walking % dance.walk.duration);
                }
                else
                {
                    FacePlayer();
                    Pose(dance.idle, elapsed % dance.idle.duration);
                }
                if (elapsed >= walkDuration && (!Corner || sign * x <= sign * destination)) ChooseAttack();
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
                    x = ClampX(x + direction * travel);
                    walking += dt * speed / (200f / QueenDance.Ppu);
                    Pose(dance.walk, walking % dance.walk.duration);
                }
                else Pose(dance.idle, elapsed % dance.idle.duration);
            }
            if (ReadyForFrenzy) ChangeAct();
            else if (elapsed >= (step == Step.ChangeAct ? PhaseWalk : walkDuration)) ChooseAttack();
        }

        void ChooseAttack()
        {
            if (ReadyForFrenzy) { ChangeAct(); return; }
            FacePlayer();
            finishingSpin = Closing;
            if (finishingSpin && Corner && Mathf.Sign(player.Position.x) * Distance < Clearance - 0.01f)
            {
                // The player may have reached the wall during this adjustment.
                walkDuration = 0;
                Enter(Step.ClearCorner);
                return;
            }
            float end = x + direction * dance.combo.endOffset.x / QueenDance.Ppu;
            bool fits = Mathf.Abs(end) <= Wall - 1 && Wall - direction * end >= DashRange;
            Move choice = decision.Choose(forceStomp, Corner, Gap, Frenzy, attacks.Range, fits,
                (player.Position.x - playerAtRest) * direction);
            switch (choice)
            {
                case Move.Combo: Enter(Step.Combo); break;
                case Move.Stomp: Enter(Step.Stomp); break;
                case Move.Dive: Enter(Step.Dive); break;
                default:
                    PlanSpin();
                    Enter(Step.WindUp);
                    break;
            }
        }

        void PlanSpin()
        {
            // Keep the direction chosen before the wind-up. Reserve room for the moving brake frames.
            float brake = (finishingSpin ? dance.brake.frames[10].offset.x : dance.brake.endOffset.x) / QueenDance.Ppu;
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
