using System;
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
        PlayerSlam slam;
        PlayerMotor motor;
        PlayerMelee melee;
        internal PlayerInputReader Input { get; private set; }

        private Rigidbody2D body;
        private BoxCollider2D hitbox;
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
        internal bool CameraGrounded => motor.Grounded(.1f);
        public bool Slamming => slam.Active;
        public bool InCombat => combat.InCombat;
        public string SpellName => arena ? arena.SpellName : string.Empty;
        public Bounds HitBounds => new(Position, new Vector3(0.84f, 1f, 0f));
        public Vector2 Position => body.position;
        public float DodgeReady => dash.Ready;
        internal PlayerCombo Combo => melee.Combo;
        internal Bounds Swing => melee.Swing;

        internal void BindMelee(IMeleeTarget[] targets, PlayerComboAnimation art = null, Action<bool> sound = null) =>
            melee.BindMelee(targets, art, sound);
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
            queenBattle = battle;
            SetWalls(leftWall, rightWall);
        }

        public void ReceiveQueenHit() => TakeHit();

        internal bool ApplyDamage()
        {
            if (DebugInvincible) return false;
            CancelMelee();
            bool dead = combat.Vitals.TakeHit();
            if (dead) motor.StopInput();
            return dead;
        }

        private void TakeHit()
        {
            if (DebugInvincible) return;
            ApplyDamage();
            visual.Hit();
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
            // 独立蘑菇 Boss 和练习场使用本地血魔。主线由 WorldController.Register 绑定会话。
            if (!forest) combat.Bind(new PlayerVitals(new ModelPlayer(settings)));
            hitbox = GetComponent<BoxCollider2D>();
            visual = GetComponentInChildren<PlayerVisual>();
            motor = new PlayerMotor(body, hitbox, settings) { LeftWall = leftJumpWall, RightWall = rightJumpWall };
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

            if (forest != null && forest.Riding) return;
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
            if (arena && !slam.Recovering) ReadPracticeAbilities();
            combat.Recover();
        }

        internal bool TryDodge()
        {
            if (Slamming || slam.Recovering || !dash.TryStart()) return false;
            motor.FaceMovement();
            visual.Dodge();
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
            slam.Start(body);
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
            if (forest != null && forest.Riding) return;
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
                slam.Step(body, hitbox, terrain, motor, visual, combat);
                return;
            }
            if (Dodging)
            {
                motor.StepDash(dash.Step(Facing));
                return;
            }
            int kick = motor.Step(slam.LockedStep, Input.JumpHeld, guard.Speed, Combo.GroundSpeed, queenBattle);
            if (kick == 0) return;
            visual.Kick(kick);
            if (arena != null) arena.ShowFeedback("Wall jump");
        }

        internal void StopForLift() => ClearMotion();

        private void ClearMotion()
        {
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
            if (GameplayBlocked) return;
            if (Combo.Playing)
            {
                visual.ShowAttack(Combo, melee.Art, Facing, motor.Grounded(.1f), body.velocity);
                return;
            }
            visual.Animate(this, motor.Grounded(.1f), body.velocity, motor.Jump.Grip);
        }

        public void MarkCombat() => combat.MarkCombat();

        public void ReceivePracticePulse()
        {
            if (DebugInvincible) return;
            MarkCombat();
            if (guard.Deflect(DodgeInvulnerable, arena)) return;
            TakeHit();
            arena.ShowFeedback("Hit by the practice pulse");
            if (Health == 0) Respawn(spawn);
        }

        internal void EnterForestBattle()
        {
            ResetEncounter(new Vector2(-3.25f, FootOffset + 0.024f));
        }

        public void ResetPractice()
        {
            combat.Vitals.Restore();
            ResetEncounter(forest != null && queenBattle != null ? new Vector2(-3.25f, FootOffset + 0.024f) : spawn);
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
