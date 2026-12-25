using NUnit.Framework;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World.Checkpoint;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;

namespace LittleWitch.Tests
{
    public class CoreSessionTests
    {
        [Test]
        public void VitalsClampAtZeroAndMaxAndSpendWholeMana()
        {
            var v = new PlayerVitals(practice: true);
            Assert.AreEqual(5, v.Health);
            for (int i = 0; i < 4; i++) Assert.IsFalse(v.TakeHit());
            Assert.IsTrue(v.TakeHit());
            Assert.IsTrue(v.TakeHit());
            Assert.AreEqual(0, v.Health);
            for (int i = 0; i < 3; i++) Assert.IsTrue(v.TryCast());
            v.RecoverMana(.5f);
            Assert.IsFalse(v.TryCast());
            v.Heal();
            Assert.AreEqual(5, v.Health);
            Assert.AreEqual(.5f, v.Mana);
            v.RecoverMana(10);
            Assert.AreEqual(3, v.Mana);
            Assert.IsTrue(v.TryCast());
            v.DebugMana = true;
            Assert.IsTrue(v.TryCast());
            Assert.AreEqual(3, v.Mana);
        }

        [Test]
        public void WorldRejectsSpendingAndRecoveryEvenWithRoomBelowSavedCap()
        {
            var session = new CoreSession();
            var combat = new PlayerCombat();
            combat.Bind(session.Vitals);
            session.Player.RestoreLimits(5, 6.5f);
            Assert.IsFalse(session.Vitals.UsesMana);
            Assert.IsFalse(session.Vitals.TryCast());
            Assert.AreEqual(3f, session.Vitals.Mana);
            combat.Reward(.5f);
            combat.Recover();
            session.Vitals.RecoverMana(1f);
            Assert.AreEqual(3f, session.Vitals.Mana);
            Assert.AreEqual(6.5f, session.Vitals.MaxMana);
        }

        [Test]
        public void EncounterResetAndCheckpointSelectionDoNotHeal()
        {
            var session = new CoreSession();
            var checkpoint = new CheckpointController(session.Checkpoint, session.Vitals);
            var combat = new PlayerCombat();
            combat.Bind(session.Vitals);
            session.Vitals.TakeHit();
            Assert.IsFalse(session.Vitals.TryCast());
            checkpoint.Set("F12", "Rest", ForestUpper.Rest);
            combat.Reset();
            Assert.AreSame(session.Vitals, combat.Vitals);
            Assert.AreEqual(4, combat.Vitals.Health);
            Assert.AreEqual(3, combat.Vitals.Mana);
            combat.Vitals.TakeHit();
            session.World.Set(Flag.F13Queen);
            Assert.AreEqual(3, session.Vitals.Health);
            checkpoint.Set("F12", "Rest", ForestUpper.Rest, true);
            Assert.AreEqual(5, combat.Vitals.Health);
            Assert.AreEqual(3, combat.Vitals.Mana);
        }

        [Test]
        public void RebindKeepsProgressAndPracticeUsesLocalVitals()
        {
            var s = new CoreSession();
            s.Player.LearnDash();
            s.Player.RecruitCompanion();
            s.Player.LearnWallJump();
            s.Vitals.TakeHit();
            s.Checkpoint.Set("R20", "Skill", RockRoute.Skill);
            var practice = new PlayerCombat();
            practice.Bind(new PlayerVitals(practice: true));
            Assert.IsTrue(practice.Vitals.TryCast());
            Assert.AreEqual(2f, practice.Vitals.Mana);
            practice.Vitals.Restore();
            Assert.AreEqual(3f, practice.Vitals.Mana);
            Assert.AreEqual(4, s.Vitals.Health);
            var next = new PlayerCombat();
            next.Bind(s.Vitals);
            var point = new CheckpointController(s.Checkpoint, next.Vitals);
            Assert.AreEqual(4, next.Vitals.Health);
            Assert.AreEqual(RockRoute.Skill, point.Position);
            Assert.AreEqual("R20.Skill", s.Checkpoint.Id);
            Assert.IsTrue(s.Player.WallJump && s.Player.RangedCompanion && s.Player.Dash);
        }

        [Test]
        public void RoomIdentitySurvivesDifferentMapSizesAndRockOrder()
        {
            var world = new ModelWorld();
            var full = new RoomTracker(default, new Rect[DesertRoute.Bottom], true, null, world);
            var shortMap = new RoomTracker(default, new Rect[8], false, null, world);
            world.Visit("F06");
            world.Visit("F06");
            world.Visit("R20");
            world.Visit("R10");
            Assert.AreEqual(3, world.VisitCount);
            Assert.AreEqual(1, shortMap.VisitCount);
            Assert.IsFalse(shortMap.Contains("R20"));
            Assert.IsFalse(shortMap.Visited(31));
            Assert.IsTrue(full.Visited(RockRoute.Bottom));
            Assert.IsTrue(full.Visited(RockEast.Chain));
            Assert.IsFalse(full.Visited(20));
            Assert.IsTrue(full.Contains("R20"));
            world.Visit("D21");
            Assert.IsTrue(full.Visited(DesertRoute.Bottom));
            Assert.IsFalse(shortMap.Contains("D21"));
            Assert.AreEqual("D08",RoomTracker.RoomId(DesertRoute.Well));
            Assert.AreEqual("D04",RoomTracker.RoomId(DesertRoute.Bridge));
        }

        [Test]
        public void TrialResetClearsAllProgressWithoutBreakingSceneBindings()
        {
            var s = new CoreSession();
            var world = s.World;
            var player = s.Player;
            var vitals = s.Vitals;
            var point = s.Checkpoint;
            player.LearnDash();
            player.LearnWallJump();
            player.LearnSlam();
            player.RecruitCompanion();
            world.Visit("C03");
            foreach (Flag id in System.Enum.GetValues(typeof(Flag))) world.Set(id);
            world.Set(Flag.C03WestChain, false);
            Assert.IsTrue(world.Has(Flag.C03EastChain));
            Assert.IsFalse(world.Has(Flag.C03WestChain));
            point.Set("R03", "Junction", RockEast.Junction);
            vitals.TakeHit();
            Assert.IsFalse(vitals.TryCast());
            s.Reset();
            Assert.IsFalse(player.Dash || player.WallJump || player.Slam || player.RangedCompanion);
            Assert.AreEqual(0, world.VisitCount);
            foreach (Flag id in System.Enum.GetValues(typeof(Flag))) Assert.IsFalse(world.Has(id), id.ToString());
            Assert.IsNull(point.Id);
            Assert.IsNull(point.RoomId);
            Assert.AreEqual(5, vitals.Health);
            Assert.AreEqual(3, vitals.Mana);
            Assert.AreSame(vitals, s.Vitals);
            Assert.AreSame(world, s.World);
        }

        [Test]
        public void NewGameDoesNotInheritLastRun()
        {
            var old = new CoreSession();
            old.Player.LearnDash();
            old.World.Set(Flag.F13Queen);
            old.Vitals.TakeHit();
            var current = new CoreSession();
            Assert.IsFalse(current.Player.Dash);
            Assert.IsFalse(current.World.Has(Flag.F13Queen));
            Assert.AreEqual(5, current.Vitals.Health);
            Assert.AreEqual(4, old.Vitals.Health);
        }
    }
}
