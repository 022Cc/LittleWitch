using LittleWitch.Game.Combat;
using LittleWitch.Game.Config;
using UnityEngine;
using static SpellPractice.ForestRooms;

namespace SpellPractice
{
    internal sealed class ForestEnemies
    {
        readonly ConfigEnemy.Values settings = ConfigEnemy.Load();
        readonly ConfigCombat.Values staff = ConfigCombat.Load();
        readonly ForestTarget[] targets;
        readonly RaycastHit2D[] obstacles = new RaycastHit2D[16];
        double immuneUntil;

        public IMeleeTarget[] Targets => targets;
        internal int FirstDamage => staff.FirstDamage;

        public ForestEnemies(Transform[] enemies, Transform guard, Transform eastGuard)
        {
            targets = new ForestTarget[enemies.Length];
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemy = enemies[i];
                if (enemy) targets[i] = new ForestTarget(this, enemy, i, enemy == guard || enemy == eastGuard);
            }
        }

        // 机关与敌人共用射击列表。只接受本关注册的敌人，短暂无敌仍允许瞄准。
        ForestTarget Find(Transform enemy)
        {
            if (enemy)
                foreach (var target in targets)
                    if (target != null && target.Enemy == enemy) return target;
            return null;
        }

        internal bool CanTarget(Transform enemy) => Find(enemy)?.Alive == true;

        internal bool TryHit(Transform enemy, int damage, int facing, float knockbackH = 0f, int armorBreak = 0)
        {
            var target = Find(enemy);
            return target != null && target.Hit(damage, facing, knockbackH, armorBreak).Hit;
        }

        public void Respawn()
        {
            immuneUntil = Time.timeAsDouble + settings.RespawnProtection;
            foreach (var target in targets) target?.Respawn();
        }

        public bool HitPlayer(SpellPracticePlayer player, ForestHud hud)
        {
            double now = Time.timeAsDouble;
            foreach (var target in targets)
            {
                if (target == null || !target.Alive) continue;
                target.Move(now);
                if (now < immuneUntil || player.DodgeInvulnerable || target.Recoiling(now)) continue;
                if (!player.HitBounds.Intersects(target.Box)) continue;
                immuneUntil = now + settings.ContactProtection;
                if (player.ApplyDamage()) return true;
                hud.Tell($"碰到小怪    {player.Input.AttackHint} 普攻", .9f);
            }
            return false;
        }

        // 只在未致死且有击退时扫一次。略收小检测框，避免贴地误判。
        float PushDistance(Bounds box, int facing, float distance)
        {
            Vector2 size = box.size * .95f;
            int count = Physics2D.BoxCast(box.center, size, 0, Vector2.right * facing,
                new ContactFilter2D { useTriggers = false }, obstacles, distance);
            for (int i = 0; i < count; i++)
            {
                var hit = obstacles[i];
                if (hit.rigidbody && hit.rigidbody.bodyType == RigidbodyType2D.Dynamic) continue;
                if (hit.collider.usedByEffector) continue;
                distance = Mathf.Min(distance, hit.distance);
            }
            return distance;
        }

        // 白盒敌人沿用原 Transform，巡逻位置和受击位移只在这里写入。
        sealed class ForestTarget : IMeleeTarget
        {
            readonly ForestEnemies group;
            readonly CombatReceiver receiver = new();
            readonly Vector3 home;
            readonly int index;
            readonly bool guard;
            readonly SpriteRenderer sprite;
            readonly Color color;
            double flashUntil;
            CombatKnockback push;

            public Transform Enemy { get; }
            public bool Alive => Enemy && Enemy.gameObject.activeInHierarchy && receiver.Health > 0;
            public Bounds Box => new(Enemy.position, Enemy.lossyScale);
            ConfigEnemy.Values Settings => group.settings;

            public ForestTarget(ForestEnemies group, Transform enemy, int index, bool guard)
            {
                this.group = group;
                this.index = index;
                this.guard = guard;
                Enemy = enemy;
                home = enemy.position;
                sprite = enemy.GetComponent<SpriteRenderer>();
                if (sprite) color = sprite.color;
                ResetHealth();
            }

            void ResetHealth() => receiver.Reset(guard ? Settings.GuardHealth : Settings.Health,
                guard ? Settings.GuardArmor : Settings.Armor);

            public void Respawn()
            {
                if (!Enemy) return;
                ResetHealth();
                flashUntil = 0;
                push = default;
                Enemy.position = home;
                if (sprite) sprite.color = color;
                Enemy.gameObject.SetActive(true);
            }

            public bool Recoiling(double now) => push.Recoiling(now);

            public void Move(double now)
            {
                if (flashUntil > 0 && now >= flashUntil)
                {
                    if (sprite) sprite.color = color;
                    flashUntil = 0;
                }
                if (guard && !push.Active) return;
                var rest = home;
                if (!guard)
                    rest.x += H * Settings.PatrolRange * Mathf.Sin((float)now * Settings.PatrolRate + index);
                Enemy.position = push.Sample(now, rest);
            }

            public bool TryGetHurtbox(out int id, out Bounds area)
            {
                id = 0;
                area = default;
                if (!Alive || !receiver.CanReceive(Time.timeAsDouble)) return false;
                id = Enemy.GetInstanceID();
                area = Box;
                return true;
            }

            public MeleeResult Receive(in MeleeAttack attack)
            {
                var staff = group.staff;
                return Hit(attack.Heavy ? staff.SecondDamage : staff.FirstDamage, attack.Facing,
                    attack.Heavy ? staff.SecondPush : staff.FirstPush, 0);
            }

            public MeleeResult Hit(int damage, int facing, float knockbackH, int armorBreak)
            {
                if (!Alive || (facing != -1 && facing != 1) || !float.IsFinite(knockbackH) || knockbackH < 0)
                    return default;
                double now = Time.timeAsDouble;
                int actual = receiver.Receive(damage, armorBreak, now, Settings.Protection);
                if (actual == 0) return default;
                if (receiver.Health == 0)
                {
                    Enemy.gameObject.SetActive(false);
                    return new MeleeResult(actual);
                }

                if (sprite && Settings.Flash > 0)
                {
                    sprite.color = Color.white;
                    flashUntil = now + Settings.Flash;
                }
                if (receiver.Armor == 0 && knockbackH > 0)
                {
                    float distance = group.PushDistance(Box, facing, knockbackH * H);
                    push.Begin(Enemy.position, facing * distance, now, Settings.PushTime, Settings.ReturnTime);
                }
                return new MeleeResult(actual);
            }
        }
    }
}
