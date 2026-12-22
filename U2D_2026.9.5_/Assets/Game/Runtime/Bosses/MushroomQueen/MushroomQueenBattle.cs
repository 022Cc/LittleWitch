using LittleWitch.Game.Combat;
using LittleWitch.Game.Config;
using UnityEngine;

namespace SpellPractice
{
    [DefaultExecutionOrder(50)]
    public sealed class MushroomQueenBattle : MonoBehaviour, IMeleeTarget
    {
        internal enum Step { Ready, Practice, Walk, Retreat, Pause, LowJump, ClearCorner, ChangeAct, WindUp, Spin, Brake,
            Stomp, Dive, Combo, Stumble, Dizzy, Recover, Finale, Won, Lost }

        [System.Serializable]
        public class Act
        {
            [Min(0.2f)] public float walkSpeed = 0.75f;
            [Min(0.1f)] public float interval = 1.4f;
            [Min(0.1f)] public float spinSpeed = 5f;
            [Range(1, 6)] public int spinLoops = 4;
            [Min(1)] public int dizzyLoops = 2;
        }

        [Header("战斗参数")]
        [SerializeField, InspectorName("原地陪练（仅编辑器）"), Tooltip("切换后按 R 重开。女王原地待机，正常受击和扣血。")]
        bool stationaryPractice = true;
        [Min(1)] public int maxHealth = 172;
        [Range(0.1f, 0.9f)] public float frenzyThreshold = 0.5f;
        [Min(1)] public int normalDamage = 2, dizzyDamage = 4;
        [Min(0.1f)] public float invulnerability = 1.05f;
        [Min(0.1f)] public float spinRadius = 1.12f, diveRadius = 1.52f;
        [Min(1)] public float waveRange = 5.6f;
        public Act elegant = new();
        public Act frantic = new()
        {
            walkSpeed = 1.25f, interval = 0.8f
        };

        [Header("场景与动画")]
        public QueenDance dance;
        public SpellPracticePlayer player;
        public SpriteRenderer queen, effects, wave, stage;
        public Camera arenaCamera;

        [SerializeField] SpriteRenderer forestBody, forestLeftWave, forestRightWave, forestStrike;
        [Header("小女巫 · 双手握杖")]
        public WitchCombo melee;
        [Min(1)] public int secondDamage = 3, secondDizzyDamage = 6;

        readonly QueenMelee receiver = new();
        QueenChoreography sequence;
        QueenAttacks attacks;
        QueenPresentation view;
        ForestQueen forestView;
        bool pendingOpening;

        internal bool Ready => sequence == null || sequence.Current == Step.Ready;
        internal bool DebugFrozen { get; set; }
        bool Frozen => DebugFrozen && Application.isEditor && !InFinale;
        public bool ControlsEnabled => sequence != null && (!Ready || Frozen) && !sequence.Ended;
        public bool InFinale => sequence?.Current == Step.Finale;
        public float CurtainPosition => sequence.CurtainPosition;
        internal bool ForestLost => sequence?.Current == Step.Lost;
        internal bool ForestWon => sequence?.Current == Step.Won;

        internal void BeginForestBattle()
        {
            stationaryPractice = false;
            gameObject.SetActive(true);
            if (view != null) ResetEncounter(true);
        }

        void OnEnable() => player.BindMelee(new IMeleeTarget[] { this }, melee, PlaySwing);
        void PlaySwing(bool heavy) => view.Contact.PlaySwing(heavy);

        void Start()
        {
            ApplySettings(ConfigMushroomQueen.Load(), ConfigCombat.Load());
            view = new QueenPresentation(this, forestBody != null);
            attacks = new QueenAttacks(player, dance, wave, view);
            sequence = new QueenChoreography(player, dance, receiver, attacks, view);
            if (forestBody) forestView = new ForestQueen(forestBody, forestLeftWave, forestRightWave, forestStrike);
            ResetEncounter(player.InForest);
        }

        // 仅在首次创建表现前装配。旧场景逐项保留定制值，重开时仍可沿用调试参数。
        void ApplySettings(ConfigMushroomQueen.Values v, ConfigCombat.Values staff)
        {
            var d = ConfigMushroomQueen.Values.Defaults;
            if (maxHealth == d.MaxHealth) maxHealth = v.MaxHealth;
            if (frenzyThreshold == d.FrenzyThreshold) frenzyThreshold = v.FrenzyThreshold;
            if (invulnerability == d.Invulnerability) invulnerability = v.Invulnerability;
            if (spinRadius == d.SpinRadius) spinRadius = v.SpinRadius;
            if (diveRadius == d.DiveRadius) diveRadius = v.DiveRadius;
            if (waveRange == d.WaveRange) waveRange = v.WaveRange;
            if (elegant.walkSpeed == d.ElegantWalkSpeed) elegant.walkSpeed = v.ElegantWalkSpeed;
            if (elegant.interval == d.ElegantInterval) elegant.interval = v.ElegantInterval;
            if (elegant.spinSpeed == d.ElegantSpinSpeed) elegant.spinSpeed = v.ElegantSpinSpeed;
            if (elegant.spinLoops == d.ElegantSpinLoops) elegant.spinLoops = v.ElegantSpinLoops;
            if (elegant.dizzyLoops == d.ElegantDizzyLoops) elegant.dizzyLoops = v.ElegantDizzyLoops;
            if (frantic.walkSpeed == d.FranticWalkSpeed) frantic.walkSpeed = v.FranticWalkSpeed;
            if (frantic.interval == d.FranticInterval) frantic.interval = v.FranticInterval;
            if (frantic.spinSpeed == d.FranticSpinSpeed) frantic.spinSpeed = v.FranticSpinSpeed;
            if (frantic.spinLoops == d.FranticSpinLoops) frantic.spinLoops = v.FranticSpinLoops;
            if (frantic.dizzyLoops == d.FranticDizzyLoops) frantic.dizzyLoops = v.FranticDizzyLoops;

            var baseStaff = ConfigCombat.Values.Defaults;
            if (normalDamage == baseStaff.FirstDamage) normalDamage = staff.FirstDamage;
            if (secondDamage == baseStaff.SecondDamage) secondDamage = staff.SecondDamage;
            if (dizzyDamage == baseStaff.FirstDamage * d.DizzyMultiplier) dizzyDamage = normalDamage * v.DizzyMultiplier;
            if (secondDizzyDamage == baseStaff.SecondDamage * d.DizzyMultiplier) secondDizzyDamage = secondDamage * v.DizzyMultiplier;
        }

        void OnDisable()
        {
            if (player != null) player.CancelMelee();
        }

        void OnDestroy() => view?.Dispose();
        void OnGUI() => view?.Draw(sequence, attacks, receiver, Frozen);
        void LateUpdate() => forestView?.Draw(sequence, attacks, view.Contact);

        public void Restart() => ResetEncounter(false);

        void ResetEncounter(bool enteringForest)
        {
            pendingOpening = false;
            view.Contact.ResetContact();
            if (enteringForest) player.EnterForestBattle();
            else player.ResetPractice();
            receiver.Reset(maxHealth);
            attacks.Reset(spinRadius, diveRadius, waveRange, invulnerability);
            sequence.Reset(elegant, frantic, maxHealth * frenzyThreshold);
            view.ResetPresentation(sequence, attacks, receiver);
            sequence.Pose(dance.idle, 0);
        }

        void Update()
        {
            if (player.GameplayBlocked || player.ReadingMap) return;
            var input = player.Input;
            if (input.RestartPressed)
            {
                Restart();
                return;
            }
            view.ReadShortcuts(input);
            bool attack = input.AttackPressed, dodge = input.DodgePressed;
            // 在开场提示时冻结也能试招。解冻后接续开场，不让进行中的连击停在半途。
            if (Ready && (input.JumpPressed || input.Move != 0 || attack || dodge)) pendingOpening = true;
            if (Ready && pendingOpening && !Frozen)
            {
                pendingOpening = false;
                if (Application.isEditor && stationaryPractice) sequence.Enter(Step.Practice);
                else sequence.Adjust(0);
            }

            view.Contact.UpdateContact(Time.unscaledDeltaTime);
            if (!player.BeginMeleeFrame(attack, dodge, ControlsEnabled)) return;
            // Substep short damage windows even if a frame takes longer than a sprite.
            float remaining = Time.deltaTime;
            while (remaining > 0 && !player.Combo.Stopped && !ForestWon && !ForestLost)
            {
                float dt = Mathf.Min(remaining, LittleWitch.Game.Player.StaffCombo.MaxStep);
                Tick(dt);
                remaining -= dt;
                // A hit can stop a 10 ms substep before the end of this scaled Update.
                // Count its remainder for input now, but hold the exact contact pose until release.
                if (player.Combo.Stopped && ControlsEnabled) player.Combo.HoldRemainder(remaining);
            }
            view.Present(sequence, attacks, receiver);
        }

        void Tick(float dt)
        {
            receiver.Tick(dt);
            // 木桩只冻结女王的行动、判伤和阶段时钟。致命一击仍能进入谢幕。
            if (!Frozen)
            {
                attacks.TickProtection(dt);
                sequence.TickPhase(dt);
            }
            if (ControlsEnabled) player.AdvanceMelee(dt);
            if (!Frozen && !player.Combo.Stopped) sequence.Advance(dt);
        }

        bool IMeleeTarget.TryGetHurtbox(out int id, out Bounds area)
        {
            id = 0;
            area = default;
            if (!this || !isActiveAndEnabled || !ControlsEnabled || receiver.Health <= 0) return false;
            id = GetInstanceID();
            area = sequence.Hurtbox;
            return true;
        }

        MeleeResult IMeleeTarget.Receive(in MeleeAttack attack)
        {
            var result = receiver.Receive(attack, sequence, view.Contact, normalDamage, secondDamage, dizzyDamage, secondDizzyDamage);
            if (result.Finisher) sequence.FinishBattle();
            return result;
        }
    }
}
