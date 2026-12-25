using System;
using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;
using UnityEngine;

namespace LittleWitch.Game.Entity.Player
{
    internal sealed class PlayerMelee
    {
        readonly CombatMelee meleeCombat = new();
        PlayerComboAnimation staffArt;
        bool swung, soundedHit;
        float resumeScale;
        int inputFrame = -1;
        readonly PlayerMotor motor;
        readonly PlayerDash dash;
        readonly PlayerCombat combat;
        public PlayerCombo Combo { get; }
        public PlayerComboAnimation Art => staffArt;
        internal Bounds Swing => Combo.Swing(motor.Feet, motor.Facing);

        public PlayerMelee(PlayerMotor motor, PlayerDash dash, PlayerCombat combat, Func<bool> tryDodge)
        {
            this.motor = motor;
            this.dash = dash;
            this.combat = combat;
            Combo = new PlayerCombo(ms => staffArt.Frame(ms), tryDodge, down =>
            {
                combat.Attack();
                swung = soundedHit = false;
            }, ConfigCombat.Load());
        }

        internal void BindMelee(IMeleeTarget[] targets, PlayerComboAnimation art = null)
        {
            Cancel();
            meleeCombat.Bind(targets);
            staffArt = art != null ? art : Resources.Load<PlayerStaff>("PlayerStaff").combo;
        }

        internal void ReplaceTargets(IMeleeTarget[] targets) => meleeCombat.Bind(targets);

        internal void Cancel()
        {
            if (Combo.Stopped) Time.timeScale = resumeScale;
            Combo.Cancel();
        }

        void HitStop(bool lethal)
        {
            if (!Combo.Stopped) resumeScale = Time.timeScale;
            Combo.StopOnHit(lethal);
            if (Combo.Stopped) Time.timeScale = 0;
        }

        // 蘑菇 Boss 战用战斗原有的 10ms 子步驱动。其他场景由玩家自己推进，互斥。
        internal bool BeginMeleeFrame(bool attack, bool dodge, bool controls = true)
        {
            if (inputFrame == Time.frameCount) return false;
            inputFrame = Time.frameCount;
            if (controls && !dash.Active) Combo.Read(attack, dodge);
            bool stopped = Combo.Stopped;
            float carry = Combo.TickStop(Time.unscaledDeltaTime);
            if (stopped && !Combo.Stopped) Time.timeScale = resumeScale;
            if (controls && carry > 0) AdvanceMelee(carry);
            return true;
        }

        public void UpdateMelee(bool attack, bool dodge)
        {
            if (!BeginMeleeFrame(attack, dodge)) return;
            float remaining = Time.deltaTime;
            while (remaining > 0 && Combo.Playing && !Combo.Stopped)
            {
                float dt = Mathf.Min(remaining, PlayerCombo.MaxStep);
                AdvanceMelee(dt);
                remaining -= dt;
                if (Combo.Stopped) Combo.HoldRemainder(remaining);
            }
        }

        internal void AdvanceMelee(float dt)
        {
            Combo.Advance(dt);
            // 上挑与下劈的音头分别领先主峰约 70 / 120 ms，挥动中途取消不会补播。
            if (!swung && Combo.Playing && Combo.Ms >= (Combo.Second ? 20 : 55))
            {
                swung = true;
                CoreEntry.Audio?.Play(Combo.Second ? AudioCue.SwingDown : AudioCue.SwingUp);
            }
            if (!Combo.Active || Combo.Stopped || dash.Active) return;
            var attack = Combo.Attack(motor.Feet, motor.Facing);
            var result = meleeCombat.Resolve(attack);
            if (!result.Hit) return;
            // Resolve 已汇总本次采样，命中停顿后扫到其它目标也不重复叠声。
            if (!soundedHit)
            {
                soundedHit = true;
                CoreEntry.Audio?.Play(attack.Heavy ? AudioCue.HitDown : AudioCue.HitUp);
            }
            if (result.Mana > 0) combat.Reward(result.Mana);
            HitStop(result.Finisher);
        }
    }
}
