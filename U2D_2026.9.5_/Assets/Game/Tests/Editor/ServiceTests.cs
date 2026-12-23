using LittleWitch.Game.Core;
using System;
using System.Collections.Generic;
using LittleWitch.Framework;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public class ServiceTests
    {
        sealed class Load : ISceneLoad
        {
            public float Progress { get; set; }
            public bool Done { get; set; }
            public string Error { get; set; }
        }

        [Test]
        public void SceneLoadRejectsOverlapAndReportsProgress()
        {
            int calls = 0;
            var operation = new Load { Progress = 0.4f };
            var loader = new SceneLoader(name => { calls++; return operation; });
            Assert.IsTrue(loader.TryLoad("forest"));
            loader.Poll();
            Assert.AreEqual(0.4f, loader.Progress);
            Assert.IsFalse(loader.TryLoad("forest"));
            Assert.IsFalse(loader.TryLoad("boss"));
            Assert.AreEqual(1, calls);
            operation.Done = true;
            loader.Poll();
            Assert.IsFalse(loader.Loading);
            Assert.AreEqual(1, loader.Progress);
            Assert.IsNull(loader.Error);
            Assert.IsTrue(loader.TryLoad("boss"));
            loader.Dispose();
            Assert.IsFalse(loader.Loading);
            Assert.Throws<ObjectDisposedException>(() => loader.TryLoad("forest"));
        }

        [Test]
        public void SceneLoadCanRetryAfterMissingThrowOrAsynchronousFailure()
        {
            var operation = new Load { Error = "failed" };
            using var loader = new SceneLoader(name => name switch
            {
                "missing" => null,
                "throw" => throw new InvalidOperationException("start"),
                _ => operation
            });
            Assert.IsFalse(loader.TryLoad("missing"));
            Assert.IsNotNull(loader.Error);
            Assert.IsFalse(loader.TryLoad("throw"));
            Assert.AreEqual("start", loader.Error);
            Assert.IsTrue(loader.TryLoad("valid"));
            loader.Poll();
            Assert.AreEqual("failed", loader.Error);
            Assert.IsFalse(loader.Loading);
            operation.Error = null;
            operation.Done = true;
            Assert.IsTrue(loader.TryLoad("valid"));
            loader.Poll();
            Assert.IsNull(loader.Error);
            Assert.AreEqual(1, loader.Progress);
        }

        [Test]
        public void ResourceMissesAreRetriedAndReleaseOnlyDropsRequestedType()
        {
            int calls = 0;
            using var assets = new ResourceCache<object>((path, type) =>
            {
                calls++;
                if (calls == 1) return null;
                return type == typeof(string) ? "text" : new object();
            });
            Assert.IsNull(assets.Load<object>("example"));
            var first = assets.Load<object>("example");
            Assert.AreSame(first, assets.Load<object>("example"));
            Assert.AreEqual("text", assets.Load<string>("example"));
            Assert.AreEqual(3, calls);
            Assert.IsTrue(assets.Release<object>("example"));
            Assert.IsFalse(assets.Release<object>("example"));
            Assert.AreNotSame(first, assets.Load<object>("example"));
            Assert.AreEqual("text", assets.Load<string>("example"));
            Assert.AreEqual(4, calls);
        }

        [Test]
        public void StaleResourceIsNotReturnedAfterInvalidation()
        {
            object invalid = null;
            var assets = new ResourceCache<object>((path, type) => new object(), o => o != invalid);
            invalid = assets.Load<object>("icon");
            Assert.AreNotSame(invalid, assets.Load<object>("icon"));
            assets.Dispose();
            Assert.Throws<ObjectDisposedException>(() => assets.Load<object>("icon"));
        }

        [Test]
        public void PanelsHideRevealCloseAndClearWithoutDestroyingOwners()
        {
            var log = new List<string>();
            var ui = new PanelStack<string>((p, visible) => log.Add((visible ? "+" : "-") + p));
            ui.Open("map");
            ui.Open("items");
            Assert.IsFalse(ui.Open("map"));
            Assert.IsTrue(ui.Back());
            Assert.AreEqual("map", ui.Top);
            ui.Open("stats");
            Assert.IsTrue(ui.Close("map"));
            Assert.AreEqual("stats", ui.Top);
            ui.Dispose();
            Assert.IsNull(ui.Top);
            Assert.IsFalse(ui.Back());
            CollectionAssert.AreEqual(new[] { "+map", "-map", "+items", "-items", "+map", "-map", "+stats", "-stats" }, log);
        }

        [Test]
        public void CloseUsesTheRegisteredPanelWhenKeysCompareEqual()
        {
            var shown = new List<string>();
            using var ui = new PanelStack<string>((panel, visible) => { if (visible) shown.Add(panel); });
            ui.Open("first");
            ui.Open("second");
            Assert.IsTrue(ui.Close(new string("second".ToCharArray())));
            CollectionAssert.AreEqual(new[] { "first", "second", "first" }, shown);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BackRevealsMapWhenDetailsWereDestroyed(bool readTopFirst)
        {
            var log = new List<string>();
            bool destroyed = false;
            using var ui = new PanelStack<string>((p, visible) => log.Add((visible ? "+" : "-") + p),
                p => !destroyed || p != "details");
            ui.Open("map");
            ui.Open("details");
            destroyed = true;
            if (readTopFirst) Assert.AreEqual("map", ui.Top);
            Assert.IsTrue(ui.Back());
            Assert.AreEqual("map", ui.Top);
            CollectionAssert.AreEqual(new[] { "+map", "-map", "+details", "+map" }, log);
            Assert.IsTrue(ui.Back());
            Assert.IsNull(ui.Top);
            Assert.AreEqual("-map", log[log.Count - 1]);
        }

        [Test]
        public void BackSkipsDestroyedPanelAndGuardsActivationCallbacks()
        {
            var destroyed = new HashSet<string>();
            PanelStack<string> ui = null;
            ui = new PanelStack<string>((panel, visible) => Assert.IsFalse(ui.Open("nested")),
                panel => panel != null && !destroyed.Contains(panel));
            ui.Open("map");
            ui.Open("stats");
            ui.Open("items");
            destroyed.Add("stats");
            ui.Back();
            Assert.AreEqual("map", ui.Top);
            ui.Clear();
            Assert.IsNull(ui.Top);
        }

        [Test]
        public void SessionReleasesRemainingOwnersEvenIfCleanupFails()
        {
            var host = new ModuleHost();
            var services = new CoreServices(null);
            host.Register(services);
            host.Initialize();
            var timer = services.Timers.After(1, () => { });
            var pool = services.Own(new ObjectPool<object>(() => new object(), 1,
                destroy: _ => throw new InvalidOperationException()));
            pool.Rent();
            pool.Rent();
            Assert.AreEqual(2, Assert.Throws<AggregateException>(host.Dispose).Flatten().InnerExceptions.Count);
            Assert.IsFalse(timer.Pending);
        }
    }
}
