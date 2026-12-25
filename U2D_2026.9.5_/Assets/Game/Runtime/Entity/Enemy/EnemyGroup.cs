using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Room;
using UnityEngine;
using System.Collections.Generic;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.Entity.Enemy
{
    internal sealed class EnemyGroup
    {
        readonly ConfigEnemy.Values settings = ConfigEnemy.Load();
        readonly ConfigCombat.Values staff = ConfigCombat.Load();
        readonly List<ForestTarget> targets = new();
        EnemySnail snail;
        EnemyFirefly firefly;
        const int FireflyIndex = -2;
        const int SnailIndex = -1; // 独立于场景内从零开始的白盒下标。
        readonly RaycastHit2D[] obstacles = new RaycastHit2D[16];
        double immuneUntil;

        public IMeleeTarget[] Targets
        {
            get
            {
                var list = new List<IMeleeTarget>(targets);
                if (snail) { list.Add(snail.Body); list.Add(snail.Shell); }
                if (firefly) list.Add(firefly);
                return list.ToArray();
            }
        }
        internal Transform[] Enemies
        {
            get
            {
                var list = targets.ConvertAll(t => t.Enemy);
                if (snail) { list.Add(snail.Body.Aim); list.Add(snail.Shell.Aim); }
                if (firefly) list.Add(firefly.aim);
                return list.ToArray();
            }
        }
        internal int FirstDamage => staff.FirstDamage;
        // 跨卸载保留本轮击杀，用场景路径和本地出生序号区分不同区域的同号敌人。
        readonly HashSet<(string, int)> defeated = new();

        internal void Attach(WorldAreaData source, RoomTracker rooms)
        {
            GameObject room = null, upper = null;
            var scene = source.gameObject.scene;
            if (source.pickup)
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name == "F05") room = root;
                    if (root.name == "F06") upper = root;
                }
            if (upper && !firefly)
            {
                var id = (scene.path, FireflyIndex);
                firefly = EnemySpawn.Firefly(upper);
                firefly.Bind(settings, staff, rooms, () => defeated.Add(id));
                if (defeated.Contains(id)) firefly.gameObject.SetActive(false);
            }
            Vector2 home = rooms.Point(settings.SnailHome.x, settings.SnailHome.y);
            var enemies = source.enemies;
            for (int i = 0; i < (enemies?.Length ?? 0); i++)
            {
                var enemy = enemies[i];
                if (!enemy) continue;
                // F05 两个旧白盒正好处在扑咬轨迹上。只调整本次生成位置，保留场景登记与击杀编号。
                if (room && enemy.parent == room.transform && enemy.name == "Enemy" &&
                    enemy != source.guard && enemy != source.eastGuard && !enemy.GetComponent<EnemySpawn>())
                {
                    var point = enemy.position;
                    float distance = settings.SnailPatrolGap * H;
                    if (Mathf.Abs(point.x - home.x) < distance && Mathf.Abs(point.y - home.y) < H)
                    {
                        point.x = home.x + Mathf.Sign(point.x - home.x) * distance;
                        enemy.position = point;
                    }
                }
                targets.Add(new ForestTarget(this, enemy, i, enemy == source.guard || enemy == source.eastGuard));
                if (defeated.Contains((enemy.gameObject.scene.path, i))) enemy.gameObject.SetActive(false);
            }
            if (!room || snail) return;
            var key = (scene.path, SnailIndex);
            snail = EnemySpawn.Snail(room, home);
            snail.Bind(settings, staff, () => defeated.Add(key));
            if (defeated.Contains(key)) snail.gameObject.SetActive(false);
        }

        internal void Detach(WorldAreaData source)
        {
            if (firefly && firefly.gameObject.scene == source.gameObject.scene)
            {
                firefly.gameObject.SetActive(false);
                firefly = null;
            }
            if (snail && snail.gameObject.scene == source.gameObject.scene)
            {
                snail.gameObject.SetActive(false);
                snail = null;
            }
            targets.RemoveAll(t => !t.Enemy || t.Enemy.gameObject.scene == source.gameObject.scene);
        }

        internal bool Slam(Vector2 point) =>
            (snail && snail.Slam(point, settings.SlamRadius * H)) |
            (firefly && firefly.Slam(point, settings.SlamRadius * H));

        // 机关与敌人共用射击列表。只接受本关注册的敌人，短暂无敌仍允许瞄准。
        ForestTarget Find(Transform enemy)
        {
            if (enemy)
                foreach (var target in targets)
                    if (target != null && target.Enemy == enemy) return target;
            return null;
        }

        internal bool CanTarget(Transform enemy) =>
            firefly && firefly.aim == enemy ? firefly.Visible :
            snail && snail.PartAt(enemy) is EnemySnail.Part part ? part.Visible : Find(enemy)?.Alive == true;

        internal bool TryHit(Transform enemy, int damage, int facing, float knockbackH = 0f, int armorBreak = 0,
            bool punch = false)
        {
            if (firefly && firefly.aim == enemy) return firefly.Strike(damage, facing).Hit;
            if (snail && snail.PartAt(enemy) is EnemySnail.Part part)
                return part.Strike(damage, facing, punch).Hit;
            var target = Find(enemy);
            return target != null && target.Hit(damage, facing, knockbackH, armorBreak).Hit;
        }

        public void Respawn()
        {
            defeated.Clear();
            immuneUntil = Time.timeAsDouble + settings.RespawnProtection;
            foreach (var target in targets) target?.Respawn();
            if (snail) snail.Restart();
            if (firefly) firefly.Restart();
        }

        public bool HitPlayer(PlayerController player, HUDController hud)
        {
            double now = Time.timeAsDouble;
            if (firefly && firefly.isActiveAndEnabled &&
                firefly.Advance(firefly.FrameDelta, player.HitBounds, now >= immuneUntil && !player.DodgeInvulnerable))
            {
                immuneUntil = now + settings.ContactProtection;
                if (player.ApplyDamage(immuneUntil)) return true;
            }
            if (snail && snail.isActiveAndEnabled &&
                snail.Advance(Time.deltaTime, player.HitBounds, now >= immuneUntil && !player.DodgeInvulnerable))
            {
                immuneUntil = now + settings.ContactProtection;
                if (player.ApplyDamage(immuneUntil)) return true;
            }
            foreach (var target in targets)
            {
                if (target == null || !target.Enemy || !target.Enemy.gameObject.activeInHierarchy) continue;
                bool canHurt = now >= immuneUntil && !player.DodgeInvulnerable;
                var hit = target.Advance(now, player.HitBounds, canHurt);
                if (hit == PlayerHit.None) continue;
                immuneUntil = now + settings.ContactProtection;
                if (player.ApplyDamage(immuneUntil)) return true;
                if (hit == PlayerHit.Contact)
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

        enum PlayerHit { None, Contact, Quill }

        // 白盒敌人沿用原 Transform，巡逻位置和受击位移只在这里写入。
        sealed class ForestTarget : IMeleeTarget
        {
            readonly EnemyGroup group;
            readonly CombatReceiver receiver = new();
            readonly Vector3 home;
            readonly int index;
            readonly bool guard;
            readonly EnemyHedgehog hedgehog;
            readonly SpriteRenderer sprite;
            readonly Color color;
            double flashUntil;
            CombatKnockback push;

            public Transform Enemy { get; }
            public bool Alive => Enemy && Enemy.gameObject.activeInHierarchy && receiver.Health > 0;
            public Bounds Box => new(Enemy.position, Enemy.lossyScale);
            ConfigEnemy.Values Settings => group.settings;

            public ForestTarget(EnemyGroup group, Transform enemy, int index, bool guard)
            {
                this.group = group;
                this.index = index;
                this.guard = guard;
                Enemy = enemy;
                home = enemy.position;
                if (!guard && enemy.TryGetComponent(out EnemySpawn spawn) && spawn.prefab)
                {
                    hedgehog = spawn.Create();
                    hedgehog.Restart(enemy, home);
                }
                sprite = enemy.GetComponent<SpriteRenderer>();
                if (sprite) color = sprite.color;
                ResetHealth();
            }

            void ResetHealth() => receiver.Reset(hedgehog ? Settings.HedgehogHealth : guard ? Settings.GuardHealth : Settings.Health,
                hedgehog ? 0 : guard ? Settings.GuardArmor : Settings.Armor);

            public void Respawn()
            {
                if (!Enemy) return;
                ResetHealth();
                flashUntil = 0;
                push = default;
                Enemy.position = home;
                if (sprite) sprite.color = color;
                Enemy.gameObject.SetActive(true);
                if (hedgehog) hedgehog.Restart(Enemy, home);
            }

            public PlayerHit Advance(double now, Bounds player, bool canHurt)
            {
                // 刺猬本体只用于受击。已离背的飞刺在本体死亡后仍需独立判伤。
                if (hedgehog)
                    return hedgehog.Advance(Time.deltaTime, player, canHurt) ? PlayerHit.Quill : PlayerHit.None;
                if (!Alive) return PlayerHit.None;
                Move(now);
                return canHurt && !push.Recoiling(now) && player.Intersects(Box)
                    ? PlayerHit.Contact : PlayerHit.None;
            }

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
                if (hedgehog)
                {
                    var point = Box.ClosestPoint(attack.Area.center);
                    if (!Alive || hedgehog.Blocked(attack.SwingId, point)) return default;
                    return Hit(attack.Heavy ? staff.SecondDamage : staff.FirstDamage, attack.Facing,
                        0, 0, attack.Heavy, point);
                }
                return Hit(attack.Heavy ? staff.SecondDamage : staff.FirstDamage, attack.Facing,
                    attack.Heavy ? staff.SecondPush : staff.FirstPush, 0);
            }

            public MeleeResult Hit(int damage, int facing, float knockbackH, int armorBreak,
                bool heavy = false, Vector3? point = null)
            {
                if (!Alive || (facing != -1 && facing != 1) || !float.IsFinite(knockbackH) || knockbackH < 0)
                    return default;
                double now = Time.timeAsDouble;
                int actual = receiver.Receive(damage, armorBreak, now, Settings.Protection);
                if (actual == 0) return default;
                if (hedgehog)
                {
                    if (receiver.Health == 0) group.defeated.Add((Enemy.gameObject.scene.path, index));
                    hedgehog.Hit(receiver.Health == 0, heavy, facing, point ?? Enemy.position);
                    return new MeleeResult(actual);
                }
                if (receiver.Health == 0)
                {
                    group.defeated.Add((Enemy.gameObject.scene.path, index));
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
