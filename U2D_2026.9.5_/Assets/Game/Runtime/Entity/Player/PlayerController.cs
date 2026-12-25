using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.Practice;
using UnityEngine;
using UnityEngine.Serialization;

namespace LittleWitch.Game.Entity.Player
{
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class PlayerController : MonoBehaviour
    {
        public int MaxHealth => combat.Vitals.MaxHealth;
        public float MaxMana => combat.Vitals.MaxMana;

        public const float H = 131f / 96f;
        public const float FootOffset = 0.515f;
        public const float BodyWidth = 0.48f * H;
        public const float BodyHeight = 0.78f * H;

        [SerializeField] private PracticeArena arena;
        private WorldController forest;
        [SerializeField] private MushroomBossBattle queenBattle;
        [FormerlySerializedAs("climbWall")]
        [SerializeField] private BoxCollider2D leftJumpWall;
        [SerializeField] private BoxCollider2D rightJumpWall;
        readonly PlayerCombat combat = new();
        PlayerDash dash;
        readonly PlayerGuard guard = new();
        readonly PlayerRest rest = new();
        int restExitFrame = -1;
        internal bool Resting => rest.Active;
        PlayerSlam slam;
        PlayerMotor motor;
        PlayerMelee melee;
        internal PlayerInputReader Input { get; private set; }

        private Rigidbody2D body;
        private PhysicsMaterial2D frictionless;
        private PlayerVisual visual;
        private Vector2 spawn;
        public int Health => combat.Vitals.Health;
        public float Mana => combat.Vitals.Mana;
        ModelPlayer abilities;
        ISlamSurface slamSurface;

        internal void BindWorld(PlayerVitals vitals, ModelPlayer model, ISlamSurface surface)
        {
            combat.Bind(vitals);
            abilities = model;
            slamSurface = surface;
        }
        public int Facing => motor.Facing;
        public bool Guarding => guard.Active;
        public bool Dodging => dash.Active;
        internal bool DebugInvincible { get; set; }
        internal PlayerVitals DebugVitals => combat.Vitals;
        public bool DodgeInvulnerable => DebugInvincible || dash.Invulnerable;
        public bool OnWall => motor.Jump.OnWall;
        internal PlayerLift Lift { get; private set; }
        internal bool Standing => Lift.Active || motor.Grounded(.1f);
        internal bool DroppingThroughPlatform => motor.Dropping;
        public bool Slamming => slam.Active;
        public bool InCombat => combat.InCombat;
        public string SpellName => arena ? arena.SpellName : string.Empty;
        public Bounds HitBounds => new(Position, new Vector3(0.84f, 1f, 0f));
        public Vector2 Position => body.position;
        public float DodgeReady => dash.Ready;
        internal PlayerCombo Combo => melee.Combo;
        internal Bounds Swing => melee.Swing;

        internal void BindMelee(IMeleeTarget[] targets, PlayerComboAnimation art = null) =>
            melee.BindMelee(targets, art);
        internal void CancelMelee() => melee?.Cancel();
        internal bool BeginMeleeFrame(bool attack, bool dodge, bool controls = true) => melee.BeginMeleeFrame(attack, dodge, controls);
        internal void AdvanceMelee(float dt) => melee.AdvanceMelee(dt);

        internal void SetClimbWalls(BoxCollider2D[] walls) => motor.ClimbWalls = walls;
        internal void ReplaceTargets(IMeleeTarget[] targets) => melee.ReplaceTargets(targets);

        void SetWalls(BoxCollider2D leftWall, BoxCollider2D rightWall)
        {
            leftJumpWall = leftWall;
            rightJumpWall = rightWall;
            if (motor == null) return; // 场景制作工具会在 Awake 前配置。
            motor.LeftWall = leftWall;
            motor.RightWall = rightWall;
        }

        public void Configure(MushroomBossBattle battle, BoxCollider2D leftWall, BoxCollider2D rightWall)
        {
            CancelMelee();
            if (visual) visual.ClearHitFeedback();
            queenBattle = battle;
            SetWalls(leftWall, rightWall);
        }

        public void ReceiveQueenHit() => ApplyDamage();

        internal bool ApplyDamage(double protectedUntil = 0)
        {
            if (DebugInvincible) return false;
            CancelRest();
            CancelMelee();
            int before = Health;
            bool dead = combat.Vitals.TakeHit();
            if (Health < before)
            {
                visual.Hit(dead ? 0 : protectedUntil);
                CoreEntry.Audio?.Play(AudioCue.Hurt);
            }
            if (dead) motor.StopInput();
            return dead;
        }

        public void Configure(PracticeArena practiceArena, BoxCollider2D leftWall, BoxCollider2D rightWall)
        {
            arena = practiceArena;
            SetWalls(leftWall, rightWall);
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            forest = GetComponent<WorldController>();
            var settings = CoreEntry.PlayerSettings;
            dash = new PlayerDash(settings);
            slam = new PlayerSlam(settings);
            // 主线由 WorldController 绑定会话。独立 Boss 和练习场各用本地状态。
            if (!forest) combat.Bind(new PlayerVitals(new ModelPlayer(settings), practice: arena != null));
            var hitbox = GetComponent<BoxCollider2D>();
            visual = GetComponentInChildren<PlayerVisual>();
            motor = new PlayerMotor(body, hitbox, settings) { LeftWall = leftJumpWall, RightWall = rightJumpWall };
            Lift = new PlayerLift(body, motor);
            melee = new PlayerMelee(motor, dash, combat, TryDodge);
            spawn = body.position;
            body.gravityScale = 0f; // Integrate the jump at the midpoint of each physics step.
            // Pushing into a wall must not slow the ascent or cancel the slide.
            frictionless = new PhysicsMaterial2D("Witch movement") { friction = 0f };
            hitbox.sharedMaterial = frictionless;
        }

        private void OnDestroy() => Destroy(frictionless);

        private void OnEnable() => Input = new PlayerInputReader();

        private void OnDisable()
        {
            if (visual) visual.ClearHitFeedback();
            Input?.Dispose();
            Input = null;
            ClearMotion();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) motor?.StopInput();
        }

        internal bool ReadingMap => forest && forest.ReadingMap;
        internal bool GameplayBlocked => forest && forest.GameplayBlocked;
        internal bool InForest => forest != null;

        private void Update()
        {
            if (GameplayBlocked || ReadingMap || (Time.timeScale == 0f && !Combo.Stopped))
            {
                motor.StopInput();
                return;
            }
            motor.RefreshDrop();
            // Queen processes its ready prompt after this Update. Keep the opening input.
            if (queenBattle != null && !queenBattle.ControlsEnabled && !queenBattle.Ready)
            {
                motor.StopInput();
                return;
            }

            if (queenBattle == null && Input.RestartPressed)
            {
                if (forest != null) forest.ReturnToCheckpoint();
                else arena.ResetPractice();
                return;
            }

            if (Resting || restExitFrame == Time.frameCount || Lift.Active) return;
            motor.Read(Input, Dodging || Combo.LockFacing,
                !Dodging && !Slamming && !slam.Recovering && !Input.DodgePressed);
            if (queenBattle != null) return;
            if (forest != null)
            {
                if (Slamming || slam.Recovering) return;
                if (abilities.Slam && slamSurface != null && TrySlam(Input.AttackPressed, Input.DodgePressed)) return;
                melee.UpdateMelee(Input.AttackPressed, abilities.Dash && Input.DodgePressed);
                return;
            }
            if (!arena) return;
            if (!slam.Recovering) ReadPracticeAbilities();
            combat.Recover();
        }

        internal bool TryDodge()
        {
            if (Resting || Slamming || slam.Recovering || !dash.TryStart()) return false;
            motor.FaceMovement();
            visual.Dodge();
            CoreEntry.Audio?.Play(AudioCue.Dash);
            guard.Release();
            motor.EndJump();
            return true;
        }

        private bool TrySlam(bool attack, bool dodge)
        {
            if (!attack || !Input.Down || dodge || Dodging || motor.Dropping || !combat.Ready || motor.Grounded()) return false;
            motor.EndJump();
            CancelMelee();
            combat.Attack();
            visual.Slam();
            slam.Start(motor);
            return true;
        }

        private void ReadPracticeAbilities()
        {
            guard.Read(Input.GuardHeld, Dodging, Slamming);
            if (Guarding && Combo.Playing) CancelMelee();
            if (Input.CyclePressed) arena.CycleSpell();
            bool attack = !Guarding && !Dodging && !Slamming && Input.AttackPressed && (Combo.Playing || combat.Ready);
            bool dodge = Input.DodgePressed;
            if (TrySlam(attack, dodge)) return;
            melee.UpdateMelee(attack, dodge);
            if (!Dodging && !Guarding && !Slamming && Input.CastPressed)
                arena.TryCastSpell(combat, melee, visual, Position, Facing);
        }

        private void FixedUpdate()
        {
            if (!body.simulated) return;
            motor.RefreshDrop();
            if (Lift.Active) return;
            if (Resting)
            {
                if (motor.Grounded(.1f))
                {
                    body.velocity = Vector2.zero;
                    return;
                }
                CancelRest();
            }
            if (body.position.y < (forest != null ? forest.FallLimit : -2.65f))
            {
                if (queenBattle != null)
                {
                    queenBattle.Restart();
                    return;
                }
                if (forest != null)
                {
                    forest.ReturnToCheckpoint();
                    return;
                }
                bool reachedBank = body.position.x > PracticeArena.WaterLeft;
                Respawn(reachedBank ? new Vector2(0.75f, 0.65f) : spawn);
                arena.ShowFeedback("Back on solid ground");
                return;
            }
            if (Slamming)
            {
                ISlamSurface terrain = forest != null ? slamSurface : arena;
                slam.Step(terrain, motor, visual, combat);
                return;
            }
            if (Dodging)
            {
                motor.Move(dash.Step(Facing));
                return;
            }
            int kick = motor.Step(slam.LockedStep, Input.JumpHeld, guard.Speed, Combo.GroundSpeed, queenBattle);
            if (kick == 0) return;
            visual.Kick(kick);
            if (arena != null) arena.ShowFeedback("Wall jump");
        }

        internal void StartLift(Rigidbody2D car, Vector2 from, Vector2 to, float halfHeight, float duration, bool solidAtEnd)
        {
            ClearMotion();
            Lift.Begin(car, from, to, halfHeight, duration, solidAtEnd);
        }

        internal bool CanStartInteraction => !Resting && body.simulated && Health > 0 &&
            !motor.Dropping && !OnWall && !Dodging && !Slamming && !slam.Recovering && !Combo.Playing &&
            !Input.JumpPressed && !Input.DodgePressed && !Input.AttackPressed;

        internal bool CanRest => CanStartInteraction && motor.Grounded(.1f);

        internal bool BeginRest()
        {
            if (!CanRest) return false;
            CancelMelee();
            motor.StopInput();
            motor.EndJump(true);
            guard.Release();
            body.velocity = Vector2.zero;
            rest.Begin(Input.WantsMove);
            return true;
        }

        internal bool AdvanceRest()
        {
            var pose = rest.Pose;
            float before = rest.Seconds;
            bool seated = rest.Advance(Time.deltaTime, Input.WantsMove);
            // 与采样姿势一起停走，不把被打断的休息声排进延时队列。
            if (pose == PlayerRest.Phase.Enter && before < .54f && (seated || rest.Seconds >= .54f))
                CoreEntry.Audio?.Play(AudioCue.RestSit);
            if (pose == PlayerRest.Phase.Rise && before < AudioService.HatTime &&
                (!Resting || rest.Seconds >= AudioService.HatTime))
                CoreEntry.Audio?.Play(AudioCue.Hat);
            if (!Resting)
            {
                EndRest();
                // 不依赖两个 Update 的执行顺序，只接回仍按住的方向，不补发跳跃和攻击。
                motor.ReadDirection(Input.Move);
            }
            return seated;
        }

        internal void CancelRest()
        {
            if (!Resting) return;
            rest.Cancel();
            EndRest();
        }

        void EndRest()
        {
            restExitFrame = Time.frameCount;
            visual.ResetPose();
        }

        private void ClearMotion()
        {
            Lift.Cancel();
            CancelRest();
            CancelMelee();
            motor.StopInput();
            motor.EndJump(true);
            dash.Reset();
            slam.Reset();
            guard.Release();
            body.velocity = Vector2.zero;
        }

        private void LateUpdate()
        {
            visual.UpdateHitFeedback(Health > 0 && queenBattle && queenBattle.HitProtected);
            if (GameplayBlocked) return;
            if (Resting)
            {
                visual.ShowRest(rest, Facing);
                return;
            }
            if (Combo.Playing)
            {
                visual.ShowAttack(Combo, melee.Art, Facing, motor.Grounded(.1f), body.velocity);
                return;
            }
            visual.Animate(this, Standing, Lift.Active ? Vector2.zero : body.velocity, motor.Jump.Grip,
                restExitFrame == Time.frameCount && motor.Movement != 0);
        }

        public void MarkCombat() => combat.MarkCombat();

        public void ReceivePracticePulse()
        {
            if (DebugInvincible) return;
            MarkCombat();
            if (guard.Deflect(DodgeInvulnerable, arena)) return;
            ApplyDamage();
            arena.ShowFeedback("Hit by the practice pulse");
            if (Health == 0) Respawn(spawn);
        }

        Vector2 QueenStart => new(-3.25f, queenBattle.Arena.Ground + FootOffset + 0.024f);

        internal void EnterForestBattle()
        {
            ResetEncounter(QueenStart);
        }

        public void ResetPractice()
        {
            if (combat.Vitals.UsesMana) combat.Vitals.Restore();
            else combat.Vitals.Heal();
            ResetEncounter(forest != null && queenBattle != null ? QueenStart : spawn);
        }

        private void ResetEncounter(Vector2 point)
        {
            MoveToSpawn(point);
            motor.ResetFacing();
            combat.Reset();
            if (arena) arena.ResetSpells();
        }

        private void Respawn(Vector2 point)
        {
            combat.Vitals.Heal();
            MoveToSpawn(point);
        }

        private void MoveToSpawn(Vector2 point)
        {
            visual.ResetPose();
            body.position = point;
            ClearMotion();
            if (arena) arena.OnPlayerPlaced();
        }
    }
}
