using LittleWitch.Game.Core;
using System;
using LittleWitch.Framework;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public class SceneClockTests
    {
        [Test]
        public void EachSubscriptionOwnsOneCallbackAndChannelsAreLocal()
        {
            var events = new EventChannel<int>();
            int sum = 0;
            Action<int> add = n => sum += n;
            var first = events.Subscribe(add);
            var second = events.Subscribe(add);
            events.Publish(1);
            first.Dispose();
            first.Dispose();
            events.Publish(2);
            new EventChannel<int>().Publish(10);
            second.Dispose();
            events.Publish(100);
            Assert.AreEqual(4, sum);
        }

        [Test]
        public void SceneClockHandlesPauseReentryAndShutdown()
        {
            var scenes = new EventChannel<string>();
            using var host = new ModuleHost();
            var clock = new CoreSceneClock(scenes);
            host.Register(clock);
            host.Initialize();
            scenes.Publish("ForestF01F13");
            host.Tick(0.25f, 0.5f);
            host.Tick(0, 1);
            Assert.AreEqual(0.25, clock.GameSeconds);
            Assert.AreEqual(1.5, clock.UnscaledSeconds);
            scenes.Publish("ForestF01F13");
            Assert.AreEqual(2, clock.Visits);
            Assert.AreEqual(0, clock.GameSeconds);
            Assert.AreEqual(0, clock.UnscaledSeconds);
            host.Dispose();
            scenes.Publish("MushroomQueen");
            Assert.AreEqual("ForestF01F13", clock.SceneName);
            Assert.AreEqual(2, clock.Visits);
        }

        [Test]
        public void RuntimeAssembliesHaveOneWayReferences()
        {
            var framework = typeof(ModuleHost).Assembly;
            var game = typeof(CoreSceneClock).Assembly;
            Assert.AreSame(game, typeof(LittleWitch.Game.Entity.Player.PlayerController).Assembly);
            Assert.AreSame(game, typeof(LittleWitch.Game.Entity.Player.PlayerVisual).Assembly);
            Assert.AreSame(game, typeof(LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossBattle).Assembly);
            Assert.AreSame(game, typeof(LittleWitch.Game.World.WorldController).Assembly);
            Assert.AreSame(game, typeof(LittleWitch.Game.World.Region.Practice.PracticeArena).Assembly);
            Assert.AreEqual("LittleWitch.Framework", framework.GetName().Name);
            Assert.AreEqual("LittleWitch.Game", game.GetName().Name);
            foreach (var reference in framework.GetReferencedAssemblies())
            {
                Assert.AreNotEqual(game.GetName().Name, reference.Name);
                Assert.IsFalse(reference.Name.StartsWith("Unity") || reference.Name.StartsWith("Assembly-CSharp"));
            }
            var references = Array.ConvertAll(game.GetReferencedAssemblies(), a => a.Name);
            CollectionAssert.Contains(references, framework.GetName().Name);
            foreach (var reference in references)
                Assert.IsFalse(reference.StartsWith("Assembly-CSharp") || reference.StartsWith("UnityEditor"), reference);
        }
    }
}
