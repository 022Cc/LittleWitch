using System.Linq;
using LittleWitch.Game.Combat;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Enemy;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Room;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Tests
{
    public sealed class FireflyTests
    {
        const string Forest = "Assets/Scenes/Forest.unity";
        const float Step = 1f / 30;
        Scene preview;
        RoomTracker rooms;
        EnemyFirefly fly;
        Bounds player;
        int kills;

        [SetUp]
        public void Open()
        {
            if (SceneManager.GetSceneByPath(Forest).isLoaded) Assert.Ignore("Forest 已打开");
            preview = EditorSceneManager.OpenPreviewScene(Forest);
            Assert.AreNotEqual(Physics2D.defaultPhysicsScene, preview.GetPhysicsScene2D());
            var area = WorldArea.Find(preview);
            rooms = new RoomTracker(area.worldShift, area.bounds, true, null, null);
            var room = preview.GetRootGameObjects().Single(r => r.name == "F06");
            fly = EnemySpawn.Firefly(room);
            kills = 0;
            fly.Bind(ConfigEnemy.Load(), ConfigCombat.Load(), rooms, () => kills++);
            player = new Bounds(rooms.Feet(13, 18.7f), new Vector3(.84f, 1, 0));
        }

        [TearDown]
        public void Close()
        {
            if (preview.isLoaded && EditorSceneManager.IsPreviewScene(preview))
                EditorSceneManager.ClosePreviewScene(preview);
        }

        void Lock()
        {
            for (int i = 0; i < 60 && !fly.warning.sprite; i++)
                Assert.IsFalse(fly.Advance(Step, player, true));
            Assert.AreEqual(fly.warningFrames[0], fly.warning.sprite);
        }

        [Test]
        public void NoTrackingThroughFloorOrAtPickupAndNoHomingAfterLock()
        {
            var safe = player;
            safe.center = rooms.Feet(14.9f, 26.1f);
            fly.Advance(2, safe, true);
            Assert.IsFalse(fly.warning.sprite);
            Assert.IsFalse(fly.Visible);
            float pickupX = rooms.ToMap(WorldArea.Find(preview).pickup.transform.position).x;
            safe.center = rooms.Feet(pickupX, 18.56f);
            fly.Advance(2, safe, true);
            Assert.IsFalse(fly.warning.sprite);
            Lock();
            safe.center = rooms.Feet(15.5f, 18.7f);
            Assert.IsFalse(fly.Advance(1, safe, true));
            Assert.AreEqual(fly.bulbFrames[0], fly.bulb.sprite);
            Assert.That(fly.bulb.transform.position.x, Is.EqualTo(player.center.x).Within(.01f));
            Assert.IsFalse(fly.Advance(.6f, safe, true));
            Assert.IsTrue(fly.burst.sprite || fly.smoke.sprite);
        }

        [Test]
        public void HighDeathWaitsForGroundEvenAfterDelay()
        {
            var settings = ConfigEnemy.Load();
            // 保持 F06 地面锚点，单独抬高初始姿势，覆盖高于正常巡逻带的下落。
            settings.FireflyHome = new Vector2(12, 18.7f);
            settings.PatrolHeight = 3.63f;
            fly.Bind(settings, ConfigCombat.Load(), rooms, () => kills++);
            player.center = rooms.Feet(12, 18.7f);
            fly.Advance(0, player, true);
            Assert.AreEqual(settings.FireflyHealth, fly.Strike(settings.FireflyHealth, 1).Damage);
            Assert.AreEqual(0, fly.FrameDelta);
            Assert.IsFalse(fly.Advance(.7f, player, true));
            Assert.IsTrue(fly.bulb.sprite);
            Assert.IsTrue(fly.Advance(.15f, player, true));
            Assert.IsFalse(fly.bulb.sprite);
        }

        [Test]
        public void UppercutDuringChargeSurvivesAndReleasesBeforeSecondHitKills()
        {
            var settings = ConfigEnemy.Load();
            // EditMode 的 Advance 只推进投灯动画，两个挥击在同一 Unity 帧内模拟。
            settings.Protection = 0;
            fly.Bind(settings, ConfigCombat.Load(), rooms, () => kills++);
            Lock();
            Assert.IsTrue(fly.TryGetHurtbox(out _, out var box));
            Assert.AreEqual(2, fly.Receive(new MeleeAttack(1, false, 10, 1, box)).Damage);
            Assert.IsTrue(fly.Visible);
            Assert.AreEqual(0, kills);
            Assert.IsTrue(fly.tail.sprite);
            Assert.IsFalse(fly.bulb.sprite);
            Assert.IsFalse(fly.Advance(29 * Step, player, true));
            Assert.IsTrue(fly.warning.sprite);
            Assert.IsFalse(fly.bulb.sprite);
            Assert.IsFalse(fly.Advance(Step, player, true));
            Assert.AreEqual(fly.bulbFrames[0], fly.bulb.sprite);
            Assert.IsTrue(fly.TryGetHurtbox(out _, out box));
            Assert.AreEqual(2, fly.Receive(new MeleeAttack(2, true, 26, 1, box)).Damage);
            Assert.AreEqual(1, kills);
            Assert.IsFalse(fly.Visible);
            Assert.IsFalse(fly.Advance(14 * Step, player, true));
            Assert.IsTrue(fly.Advance(Step, player, true));
        }

        [Test]
        public void FireflyPatrolIsIndependentOfGroundEnemies()
        {
            var settings = ConfigEnemy.Load();
            Assert.AreEqual(4, settings.FireflyHealth);
            Assert.AreEqual(4.2f, settings.FireflySpeed);
            Assert.AreEqual(2.6f, settings.FireflyPatrolRate);
            Assert.AreEqual(1.65f, settings.PatrolRate);
            settings.FireflyPatrolRate = 0;
            settings.PatrolRate = 0;
            settings = ConfigEnemy.Values.Validate(settings);
            Assert.AreEqual(2.6f, settings.FireflyPatrolRate);
            fly.Bind(settings, ConfigCombat.Load(), rooms, () => kills++);
            player.center = rooms.Feet(10, 18.7f);
            fly.Advance(Step, player, true);
            float dx = settings.FireflyHome.x - rooms.ToMap(fly.aim.position).x;
            Assert.That(dx / Step, Is.EqualTo(1.195f).Within(.005f));
        }

        [TestCase(.89f, true, true)]
        [TestCase(.91f, true, false)]
        [TestCase(.2f, false, false)]
        public void RadiusUsesNearestPlayerEdgeOnlyAtDetonation(float edge, bool vulnerable, bool expected)
        {
            Lock();
            player.center += Vector3.right * (player.extents.x + edge * RoomTracker.H);
            Assert.IsFalse(fly.Advance(44 * Step, player, true));
            Assert.AreEqual(expected, fly.Advance(Step, player, vulnerable));
            Assert.IsFalse(fly.Advance(.5f, player, true));
        }

        [Test]
        public void TwoCyclesResolveExactlyOnceEach()
        {
            int damage = 0, drops = 0;
            for (int i = 0; i < 240; i++)
            {
                if (fly.Advance(Step, player, true)) damage++;
                if (fly.bulb.sprite == fly.bulbFrames[0]) drops++;
                Assert.IsTrue(fly.body.sprite);
                Assert.IsFalse(fly.tail.sprite && fly.bulb.sprite);
            }
            Assert.AreEqual(2, damage);
            Assert.AreEqual(2, drops);
        }

        // 从锁定开始数。原稿 076 离体，160 仍是残光，161 恢复完整尾灯。
        [TestCase(0, 21)]
        [TestCase(29, 21)]
        [TestCase(30, 15)]
        [TestCase(35, 10)]
        [TestCase(114, 0)]
        [TestCase(115, 21)]
        public void DeathPreservesOwnershipAndFuse(int elapsed, int due)
        {
            Lock();
            for (int i = 0; i < elapsed; i++) fly.Advance(Step, player, false);
            int lethal = ConfigEnemy.Load().FireflyHealth;
            Assert.AreEqual(lethal, fly.Strike(lethal, 1).Damage);
            Assert.IsFalse(fly.Visible);
            Assert.IsFalse(fly.Strike(2, 1).Hit);
            Assert.AreEqual(1, kills);
            Assert.IsFalse(fly.tail.sprite);
            Assert.AreEqual(due != 0, fly.bulb.sprite != null);
            for (int n = 1; n <= 120 && fly.isActiveAndEnabled; n++)
            {
                Assert.AreEqual(n == due, fly.Advance(Step, player, true), "tick " + n);
                if (n < 96) Assert.IsTrue(fly.body.sprite);
                if (n == 50)
                    Assert.That(fly.animator.transform.position.y, Is.EqualTo(rooms.Point(13, 18.7f).y + 59f / 292).Within(.005f));
            }
            Assert.IsFalse(fly.isActiveAndEnabled);
        }
    }
}
