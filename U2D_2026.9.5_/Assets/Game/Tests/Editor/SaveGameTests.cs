using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Checkpoint;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using UnityEngine;
using Interaction = LittleWitch.Game.World.Checkpoint.CheckpointController.Interaction;
using System;
using System.IO;
using System.Linq;
using LittleWitch.Framework;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public sealed class SaveGameTests
    {
        string root;
        CoreSession session;
        SaveSlot slot;
        SlotStorage disk;
        string Folder => Path.Combine(root, "LittleWitch", "Verification");
        string Primary => Path.Combine(Folder, "slot-0.sav");

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "WitchProgress-" + Guid.NewGuid().ToString("N"));
            session = new CoreSession();
            slot = new SaveSlot(root, true);
            disk = new SlotStorage(Folder, 1);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        void StartGame()
        {
            Assert.IsTrue(slot.Prepare(session, false, out _));
            session.Checkpoint.Set("F01", "Spawn", WorldController.Starts[0]);
            session.World.Visit("F01");
            Assert.IsTrue(slot.Save(session, true, out _));
        }

        [Test]
        public void RestoreAllProgressAndResetTransientVitals()
        {
            StartGame();
            var p = session.Player;
            p.RestoreLimits(9, 5.5f);
            p.LearnDash();
            p.LearnWallJump();
            p.LearnSlam();
            p.RecruitCompanion();
            p.RecruitHeavy();
            p.SelectHeavy(true);
            session.Vitals.TakeHit();
            Assert.IsFalse(session.Vitals.TryCast());
            foreach (ModelWorld.Flag flag in Enum.GetValues(typeof(ModelWorld.Flag))) session.World.Set(flag);
            foreach (string id in new[] { "C03", "F13", "R20", "D21" }) session.World.Visit(id);
            session.Checkpoint.Set("D21", "Slam", DesertRoute.Skill);
            Assert.IsTrue(slot.Save(session, true, out _));

            var next = new CoreSession();
            var nextSlot = new SaveSlot(root, true);
            Assert.IsTrue(nextSlot.Inspect(out _));
            Assert.IsTrue(nextSlot.Prepare(next, true, out _));
            Assert.AreEqual(SaveRecord.Encode(session), SaveRecord.Encode(next));
            Assert.AreEqual("D21.Slam", next.Checkpoint.Id);
            Assert.AreEqual(DesertRoute.Skill, next.Checkpoint.Position);
            Assert.AreEqual(9, next.Vitals.Health);
            Assert.AreEqual(5.5f, next.Vitals.Mana);
            Assert.AreEqual(5.5f, next.Player.MaxMana);
            Assert.IsFalse(next.Vitals.TryCast());
            Assert.IsTrue(next.Player.HeavySelected && next.Player.HeavyCompanion && next.Player.RangedCompanion);
            Assert.IsTrue(next.Player.Dash && next.Player.WallJump && next.Player.Slam);
            Assert.IsTrue(next.World.Has(ModelWorld.Flag.F14PracticeRock));
            Assert.IsTrue(next.World.Has(ModelWorld.Flag.F13Queen));
            Assert.IsTrue(next.World.Visited("R20"));
            Assert.IsTrue(nextSlot.Prepare(next, false, out _));
            Assert.AreEqual(5, next.Vitals.Health);
            Assert.AreEqual(3f, next.Vitals.Mana);
            Assert.IsFalse(next.Player.HeavySelected || next.Player.HeavyCompanion);
            Assert.IsNull(next.Checkpoint.Id);
        }

        [Test]
        public void DirectPlayUnfinishedLoadAndTrialResetLeavePriorFileAlone()
        {
            Assert.IsTrue(slot.Save(session, true, out _));
            Assert.IsFalse(Directory.Exists(root));
            StartGame();
            session.Player.LearnDash();
            Assert.IsTrue(slot.Save(session, false, out _));
            var before = File.ReadAllBytes(Primary);
            Assert.IsTrue(slot.Prepare(session, false, out _));
            session.Checkpoint.Set("F01", "Spawn", default);
            Assert.IsTrue(slot.Save(session, false, out _));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(Primary));
            session.Reset();
            session.Checkpoint.Set("F13", "Trial", default);
            Assert.IsTrue(slot.Save(session, true, out _));
            Assert.IsTrue(slot.Save(session, false, out _));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(Primary));
        }

        [Test]
        public void ProtectBrokenOrNewerFilesAndRetryAfterWriteError()
        {
            StartGame();
            var bytes = File.ReadAllBytes(Primary);
            session.World.Visit("F03");
            File.WriteAllBytes(Primary, new byte[] { 7 });
            Assert.IsFalse(slot.Save(session, true, out var error));
            Assert.IsNotEmpty(error);
            Assert.IsFalse(slot.Inspect(out _));
            Assert.IsFalse(slot.Prepare(session, true, out _));
            Assert.IsTrue(session.World.Visited("F03"));
            Assert.AreEqual(1, File.ReadAllBytes(Primary).Length);
            File.WriteAllBytes(Primary, bytes);
            Assert.IsTrue(slot.Save(session, false, out _));
            Assert.AreEqual(SlotStatus.Ok, disk.Read(1, out var backup));
            StringAssert.DoesNotContain("F03", backup);
            new SlotStorage(Folder, 2).Write(0, "newer");
            Assert.IsFalse(slot.Prepare(session, true, out error));
            StringAssert.Contains("版本", error);
            Assert.IsFalse(slot.Prepare(session, false, out _));
            Assert.AreEqual(SlotStatus.VersionMismatch, disk.Read(0, out _));
        }

        [Test]
        public void ConfirmedNewGamePreservesDamagedBytesAndWaitsForEntry()
        {
            Directory.CreateDirectory(Folder);
            byte[] broken = { 1, 2, 3 };
            File.WriteAllBytes(Primary, broken);
            Assert.IsTrue(slot.Prepare(session, false, out _));
            CollectionAssert.AreEqual(broken, File.ReadAllBytes(Primary));
            session.Checkpoint.Set("F01", "Spawn", default);
            Assert.IsTrue(slot.Save(session, true, out _));
            CollectionAssert.AreEqual(broken, File.ReadAllBytes(Directory.GetFiles(Folder, "*.damaged").Single()));
            Assert.IsTrue(slot.Inspect(out _));
        }

        [Test]
        public void TestCleanupNeverDeletesNormalProgress()
        {
            var normal = new SaveSlot(root, false);
            Assert.IsTrue(normal.Prepare(session, false, out _));
            session.Checkpoint.Set("F01", "Spawn", default);
            Assert.IsTrue(normal.Save(session, true, out _));
            session.Player.LearnDash();
            Assert.IsTrue(normal.Save(session, true, out _));
            var progress = Path.Combine(root, "LittleWitch", "Progress");
            var main = File.ReadAllBytes(Path.Combine(progress, "slot-0.sav"));
            var backup = File.ReadAllBytes(Path.Combine(progress, "slot-1.sav"));
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Primary, "broken");
            var unrelated = Primary + ".other.damaged";
            File.WriteAllText(unrelated, "other");
            StartGame();
            session.World.Visit("R02");
            Assert.IsTrue(slot.Save(session, true, out _));
            SaveSlot.ClearTest(root);
            CollectionAssert.AreEqual(new[] { unrelated }, Directory.GetFiles(Folder));
            CollectionAssert.AreEqual(main, File.ReadAllBytes(Path.Combine(progress, "slot-0.sav")));
            CollectionAssert.AreEqual(backup, File.ReadAllBytes(Path.Combine(progress, "slot-1.sav")));
            Assert.IsFalse(slot.Inspect(out _));
            Assert.AreEqual(SlotStatus.Missing, disk.Read(1, out _));
            normal = new SaveSlot(root, false);
            Assert.IsTrue(normal.Inspect(out _));
            Assert.IsTrue(normal.Prepare(session, true, out _));
            Assert.IsFalse(session.World.Visited("R02"));
            Assert.IsTrue(session.Player.Dash);
        }

        [Test]
        public void FailedWriteWaitsForExplicitRetry()
        {
            Assert.IsTrue(slot.Prepare(session, false, out _));
            session.Checkpoint.Set("F01", "Spawn", default);
            Directory.CreateDirectory(root);
            string obstacle = Path.Combine(root, "LittleWitch");
            File.WriteAllText(obstacle, "occupied");
            Assert.IsFalse(slot.Save(session, true, out var error));
            Assert.IsNotEmpty(error);
            File.Delete(obstacle);
            Assert.IsTrue(slot.Save(session, true, out _));
            Assert.IsFalse(File.Exists(Primary));
            Assert.IsTrue(slot.Save(session, false, out _));
            Assert.IsTrue(slot.Inspect(out _));
        }

        [Test]
        public void ManualRestChecksUnchangedSlotAndCanRetryAfterFailure()
        {
            StartGame();
            var original = File.ReadAllBytes(Primary);
            File.WriteAllBytes(Primary, new byte[] { 7 });
            Assert.IsFalse(slot.Save(session, true, out var error, manualRest: true));
            Assert.IsNotEmpty(error);
            File.WriteAllBytes(Primary, original);
            session.Checkpoint.Set("F02", "Rest", default);
            Assert.IsTrue(slot.Save(session, true, out _));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(Primary));
            Assert.IsTrue(slot.Save(session, true, out _, manualRest: true));
            Assert.AreEqual(SlotStatus.Ok, disk.Read(0, out var raw));
            StringAssert.StartsWith("F02.Rest|", raw);
            session.Reset();
            Assert.IsFalse(slot.Owns(session));
        }

        [TestCase(2, "F02.Rest")]
        [TestCase(12, "F12.Rest")]
        [TestCase(19, "C03.Rest")]
        [TestCase(RockRoute.First, "R01.Rest")]
        [TestCase(DesertRoute.First, "D01.Rest")]
        public void RestRequiresFreshPressInRangeAndWorksAgainWithoutLeaving(int room, string id)
        {
            StartGame();
            session.World.Set(ModelWorld.Flag.F13Queen);
            var rooms = new RoomTracker(default, new Rect[DesertRoute.Bottom], true, null, session.World);
            var controller = new CheckpointController(session.Checkpoint, session.Vitals);
            Assert.IsTrue(CheckpointController.TryPosition(id, out var p));
            int revision = session.World.Revision;
            session.Vitals.TakeHit();
            Assert.AreEqual(Interaction.None, controller.Interact(rooms, room, p + Vector2.right * 2, true));
            Assert.AreEqual(Interaction.Prompt, controller.Interact(rooms, room, p, false));
            Assert.AreEqual("F01.Spawn", session.Checkpoint.Id);
            Assert.AreEqual(revision, session.World.Revision);
            Assert.AreEqual(4, session.Vitals.Health);
            Assert.AreEqual(Interaction.Rested, controller.Interact(rooms, room, p, true));
            Assert.AreEqual(id, session.Checkpoint.Id);
            Assert.AreEqual(p, controller.Position);
            Assert.AreEqual(5, session.Vitals.Health);
            Assert.AreEqual(room == 2, session.World.Has(ModelWorld.Flag.F02Saved));
            Assert.AreEqual(room == 12, session.World.Has(ModelWorld.Flag.F12Rested));
            Assert.AreEqual(room == 19, session.World.Has(ModelWorld.Flag.C03Saved));
            session.Vitals.TakeHit();
            Assert.AreEqual(Interaction.Prompt, controller.Interact(rooms, room, p, false));
            Assert.AreEqual(4, session.Vitals.Health);
            Assert.AreEqual(Interaction.Rested, controller.Interact(rooms, room, p, true));
            Assert.AreEqual(5, session.Vitals.Health);
            Assert.AreEqual(Interaction.None, controller.Interact(rooms, room, p + Vector2.right * 2, false));
        }

        [Test]
        public void SplitForestHasNoInvisibleLegacyRest()
        {
            var layout = new RoomLayout("header\nF01,F,start,,0,0,1,1,1,,,,\nF02,F,rest,,1,0,1,1,1,,,,",
                new[] { "F01", "F02" });
            var rooms = new RoomTracker(default, new Rect[2], true, null, session.World, layout);
            var controller = new CheckpointController(session.Checkpoint, session.Vitals);
            Assert.IsTrue(CheckpointController.TryPosition("F02.Rest", out var p));
            Assert.AreEqual(Interaction.None, controller.Interact(rooms, 2, p, true));
            Assert.IsNull(session.Checkpoint.Id);
            Assert.IsFalse(session.World.Has(ModelWorld.Flag.F02Saved));
        }

        [Test]
        public void FreshGameAndContinueDisableDebugVitals()
        {
            session.Vitals.DebugHealth = session.Vitals.DebugMana = true;
            StartGame();
            Assert.IsFalse(session.Vitals.DebugHealth || session.Vitals.DebugMana);
            session.Vitals.DebugHealth = session.Vitals.DebugMana = true;
            Assert.IsTrue(slot.Prepare(session, true, out _));
            Assert.IsFalse(session.Vitals.DebugHealth || session.Vitals.DebugMana);
        }

        [Test]
        public void MoonSitesKeepSeparateIdsAfterLegacyF02Save()
        {
            disk.Write(0, "F02.Rest|5|3|0|F01,F02|1");
            Assert.IsTrue(slot.Prepare(session, true, out _));
            Assert.AreEqual("F02.Rest", session.Checkpoint.Id);
            Assert.IsTrue(session.World.Has(ModelWorld.Flag.F02Saved));
            session.Checkpoint.Set("F02", "Moon.East", default);
            Assert.IsTrue(slot.Save(session, true, out _));
            var restored = new CoreSession();
            Assert.IsTrue(new SaveSlot(root, true).Prepare(restored, true, out _));
            Assert.AreEqual("F02.Moon.East", restored.Checkpoint.Id);
            Assert.IsTrue(restored.World.Has(ModelWorld.Flag.F02Saved));
        }

        [TestCase("F02.Moon.|5|3|0||")]
        [TestCase("F02.Moon.Bad.ID|5|3|0||")]
        [TestCase("Z99.Moon.East|5|3|0||")]
        [TestCase("R20.Trial|5|3|0||")]
        [TestCase("F01.Spawn|0|3|0||")]
        [TestCase("F01.Spawn|99|NaN|0||")]
        [TestCase("F01.Spawn|5|3|32||")]
        [TestCase("F01.Spawn|5|3|0|R12|")]
        [TestCase("F01.Spawn|5|3|0|R20|10203")]
        [TestCase("F01.Spawn|5|3|0|R20|4,4")]
        public void BadPayloadWithValidEnvelopeCannotMutateSession(string raw)
        {
            session.Player.LearnDash();
            disk.Write(0, raw);
            Assert.IsFalse(slot.Inspect(out var warning));
            Assert.IsNotEmpty(warning);
            Assert.IsFalse(slot.Prepare(session, true, out _));
            Assert.IsTrue(session.Player.Dash);
        }

        [Test]
        public void ResolveOfficialCheckpointsOnlyAndKeepModelChangesObservable()
        {
            foreach (var id in new[] { "F01.Spawn", "F02.Rest", "F06.Dash", "F12.Rest", "F14.Companion",
                "C03.Rest", "R01.Rest", "R20.Skill", "D01.Rest", "D21.Slam" })
                Assert.IsTrue(CheckpointController.TryPosition(id, out _), id);
            Assert.IsFalse(CheckpointController.TryPosition("R03.Junction", out _));
            StartGame();
            int revision = session.World.Revision;
            session.World.Visit("F01");
            Assert.AreEqual(revision, session.World.Revision);
            session.World.Set(ModelWorld.Flag.F14PracticeRock);
            session.World.Set(ModelWorld.Flag.F14PracticeRock);
            Assert.AreEqual(revision + 1, session.World.Revision);
            session.Player.SelectHeavy(true);
            Assert.IsFalse(session.Player.HeavySelected);
            session.Vitals.TakeHit();
            session.Vitals.DebugHealth = session.Vitals.DebugMana = true;
            Assert.IsFalse(session.Vitals.TakeHit());
            Assert.IsFalse(session.Vitals.TryCast());
            Assert.AreEqual(5, session.Vitals.Health);
            Assert.AreEqual(3f, session.Vitals.Mana);
        }
    }
}
