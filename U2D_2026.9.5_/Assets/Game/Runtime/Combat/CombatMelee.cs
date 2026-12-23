using System.Collections.Generic;
using UnityEngine;

namespace LittleWitch.Game.Combat
{
    // 同一挥击的多个采样共用编号，范围随动作帧和位置变化。
    public readonly struct MeleeAttack
    {
        public readonly uint SwingId;
        public readonly bool Heavy;
        public readonly int Frame, Facing;
        public readonly Bounds Area;

        public MeleeAttack(uint swingId, bool heavy, int frame, int facing, Bounds area)
        {
            SwingId = swingId;
            Heavy = heavy;
            Frame = frame;
            Facing = facing;
            Area = area;
        }
    }

    public interface IMeleeTarget
    {
        // 当前不可受击时返回 false。多个判定框属于同一目标时应返回同一编号。
        bool TryGetHurtbox(out int id, out Bounds area);
        MeleeResult Receive(in MeleeAttack attack);
    }

    // 默认值表示拒绝受击。只有需要终结演出的目标才请求加长停顿。
    public readonly struct MeleeResult
    {
        public readonly int Damage;
        public readonly float Mana;
        public readonly bool Finisher;
        public bool Hit => Damage > 0;

        public MeleeResult(int damage, float mana = 0, bool finisher = false)
        {
            Damage = damage;
            Mana = mana;
            Finisher = finisher;
        }
    }

    // 由攻击者持有。每次采样结算全部目标，最后统一向攻击者反馈一次。
    public sealed class CombatMelee
    {
        readonly HashSet<int> hits = new();
        IMeleeTarget[] targets;
        uint swing, binding;

        public void Bind(IMeleeTarget[] targets)
        {
            this.targets = targets;
            binding++;
            hits.Clear();
        }

        public MeleeResult Resolve(in MeleeAttack attack)
        {
            if (targets == null || attack.SwingId == 0) return default;
            if (swing != attack.SwingId)
            {
                hits.Clear();
                swing = attack.SwingId;
            }

            uint version = binding;
            int damage = 0;
            float mana = 0;
            bool finisher = false;
            foreach (var target in targets)
            {
                if (target == null) continue;
                bool available = target.TryGetHurtbox(out int id, out var area);
                if (version != binding) return default;
                if (!available || !attack.Area.Intersects(area) || !hits.Add(id)) continue;

                var result = target.Receive(attack);
                // 即使重绑同一数组，也不能把旧场景的反馈作用到新一轮。
                if (version != binding) return default;
                if (!result.Hit)
                {
                    hits.Remove(id);
                    continue;
                }
                damage += result.Damage;
                mana += result.Mana;
                finisher |= result.Finisher;
            }
            return new MeleeResult(damage, mana, finisher);
        }
    }
}
