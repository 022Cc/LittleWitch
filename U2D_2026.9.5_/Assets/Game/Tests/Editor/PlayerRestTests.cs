using System;
using System.IO;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.Entity.Interaction;
using LittleWitch.Game.World.Checkpoint;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using NUnit.Framework;
using UnityEngine;
using Phase = LittleWitch.Game.Entity.Player.PlayerRest.Phase;

namespace LittleWitch.Tests
{
    public sealed class PlayerRestTests
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void BriefMoveWhileSittingQueuesOneRise(int fps)
        {
            var rest = new PlayerRest();
            rest.Begin(false);
            int seated = 0, frames = 0;
            for (int i = 1; i <= 3 * fps; ++i)
            {
                if (i == fps) rest.Begin(false);
                if (rest.Advance(1f / fps, i == 3))
                {
                    ++seated;
                    Assert.AreEqual(Math.Ceiling(1.05 * fps), i);
                    Assert.AreEqual(Phase.Rise, rest.Pose);
                }
                if (rest.Active) frames++;
            }
            Assert.AreEqual(1, seated);
            Assert.AreEqual(Math.Ceiling(1.85 * fps), frames + 1);
            Assert.IsFalse(rest.Active);
        }

        [Test]
        public void PauseDoesNotQueueMapInputOrAdvanceLoop()
        {
            var rest = new PlayerRest();
            rest.Begin(false);
            Assert.IsFalse(rest.Advance(.9, false));
            Assert.IsFalse(rest.Advance(0, true));
            Assert.IsTrue(rest.Advance(.15, false));
            for (int i = 0; i < 100; ++i) Assert.IsFalse(rest.Advance(.125, false));
            Assert.AreEqual(Phase.Loop, rest.Pose);
            Assert.AreEqual(.5f, rest.Seconds, .0001f);
            Assert.IsFalse(rest.Advance(.01, true));
            Assert.AreEqual(Phase.Rise, rest.Pose);
            Assert.AreEqual(0, rest.Seconds);
            Assert.IsFalse(rest.Advance(.79, true));
            Assert.IsFalse(rest.Advance(0, true));
            Assert.IsTrue(rest.Active);
            Assert.IsFalse(rest.Advance(.01, true));
            Assert.IsFalse(rest.Active);
        }

        [TestCase(.52, true)]
        [TestCase(1.06, false)]
        [TestCase(1.60, true)]
        public void CancellationDropsPendingMovementAndOldClock(double time, bool held)
        {
            var rest = new PlayerRest();
            rest.Begin(held);
            rest.Advance(time, false);
            rest.Cancel();
            Assert.IsFalse(rest.Advance(.8, true));
            Assert.IsFalse(rest.Active);
            rest.Begin(false);
            Assert.AreEqual(0, rest.Seconds);
            Assert.IsTrue(rest.Advance(1.05, false));
            Assert.AreEqual(Phase.Loop, rest.Pose);
        }

        [TestCase(2, "F02.Rest")]
        [TestCase(12, "F12.Rest")]
        [TestCase(19, "C03.Rest")]
        [TestCase(RockRoute.First, "R01.Rest")]
        [TestCase(DesertRoute.First, "D01.Rest")]
        public void OnlySeatedEdgeHealsAndCommitsToIsolatedSlot(int room, string id)
        {
            string root = Path.Combine(Path.GetTempPath(), "WitchRest-" + Guid.NewGuid().ToString("N"));
            try
            {
                var game = new CoreSession();
                var slot = new SaveSlot(root, true);
                Assert.IsTrue(slot.Prepare(game, false, out _));
                game.Checkpoint.Set("F01", "Spawn", default);
                game.World.Set(ModelWorld.Flag.F13Queen);
                game.Vitals.TakeHit();
                var rooms = new RoomTracker(default, new Rect[DesertRoute.Bottom], true, null, game.World);
                var point = new CheckpointController(game.Checkpoint, game.Vitals);
                Assert.IsTrue(CheckpointController.TryPosition(id, out var p));
                var choices = new InteractionController();
                var feet = rooms.Point(p.x, p.y);
                choices.Begin(room, feet);
                Assert.IsFalse(point.Collect(choices, rooms, room, p + Vector2.right * 2, true));
                Assert.IsFalse(choices.TryUse(0, true, false, true, false));
                choices.Begin(room, feet);
                Assert.IsTrue(point.Collect(choices, rooms, room, p, false));
                Assert.IsNull(choices.Current.Source);
                choices.Begin(room, feet);
                Assert.IsTrue(point.Collect(choices, rooms, room, p, true));
                Assert.AreSame(point, choices.Current.Source);
                Assert.AreEqual(feet, choices.Current.Point);
                Assert.AreEqual(InteractionKey.Up, choices.Current.Key);
                Assert.AreEqual("休息", choices.Current.Text);
                Assert.IsFalse(choices.TryUse(1, false, false, true, false));
                Assert.IsTrue(choices.TryUse(2, true, false, true, false));
                Assert.IsFalse(choices.TryUse(2, true, false, true, false));
                var rest = new PlayerRest();
                rest.Begin(false);
                int commits = 0;
                for (int i = 1; i <= 800; ++i)
                {
                    bool commit = rest.Advance(.01, false);
                    var result = point.Interact(rooms, room, p, commit);
                    if (i < 105)
                    {
                        Assert.AreEqual("F01.Spawn", game.Checkpoint.Id);
                        Assert.AreEqual(game.Vitals.MaxHealth - 1, game.Vitals.Health);
                    }
                    if (result != CheckpointController.Interaction.Rested) continue;
                    Assert.AreEqual(105, i);
                    Assert.AreEqual(game.Vitals.MaxHealth, game.Vitals.Health);
                    Assert.IsTrue(slot.Save(game, true, out var error, manualRest: true), error);
                    commits++;
                    game.Vitals.TakeHit();
                }
                Assert.AreEqual(1, commits);
                Assert.AreEqual(game.Vitals.MaxHealth - 1, game.Vitals.Health);
                var loaded = new CoreSession();
                Assert.IsTrue(new SaveSlot(root, true).Prepare(loaded, true, out _));
                Assert.AreEqual(id, loaded.Checkpoint.Id);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
