using System;
using System.Collections.Generic;
using System.IO;
using LittleWitch.Framework;
using LittleWitch.Game;
using LittleWitch.Game.Main;
using LittleWitch.Game.Config;
using LittleWitch.Game.Save;
using LittleWitch.Game.UI;
using LittleWitch.Game.Model;
using NUnit.Framework;
using Page = LittleWitch.Game.Main.MainFlow.Page;

namespace LittleWitch.Tests
{
    public sealed class MainFlowTests
    {
        sealed class Operation : ISceneLoad
        {
            public float Progress => .7f;
            public bool Done { get; set; }
            public string Error { get; set; }
        }

        [Test]
        public void UnscaledLoadingAndMapPriorityThenResetOnlyAfterUnload()
        {
            using var procedure = new Procedure();
            int calls = 0;
            var operation = new Operation();
            using var loader = new SceneLoader(path => { calls++; return operation; });
            var session = new CoreSession();
            bool gone = false;
            var flow = new MainFlow(procedure, loader, session, _ => { }, () => gone);
            Assert.AreEqual(Page.Menu, flow.Current);
            Assert.IsTrue(flow.StartGame());
            Assert.IsFalse(flow.StartGame());
            Assert.IsFalse(flow.Leave());
            Assert.AreEqual(1, calls);
            procedure.Tick(0, .2f);
            Assert.Greater(flow.Progress, 0);
            operation.Done = true;
            procedure.Tick(0, .1f);
            Assert.AreEqual(Page.Loading, flow.Current);
            procedure.Tick(0, .7f);
            Assert.AreEqual(Page.Playing, flow.Current);
            Assert.IsFalse(flow.Pause(true));
            Assert.IsTrue(flow.Pause(false));
            Assert.IsTrue(flow.Resume());
            session.Player.LearnDash();
            session.World.Visit("F13");
            session.World.Set(ModelWorld.Flag.F13Queen);
            session.Vitals.TakeHit();
            session.Checkpoint.Set("F13", "Trial", default);
            Assert.IsFalse(flow.Leave());
            Assert.IsTrue(flow.Pause(false));
            Assert.IsTrue(flow.Leave());
            Assert.IsFalse(flow.StartGame());
            Assert.IsFalse(flow.Resume());
            procedure.Tick(0, 1);
            Assert.IsTrue(session.Player.Dash);
            gone = true;
            procedure.Tick(0, .1f);
            Assert.AreEqual(Page.Menu, flow.Current);
            Assert.IsFalse(session.Player.Dash);
            Assert.IsFalse(session.World.Has(ModelWorld.Flag.F13Queen));
            Assert.AreEqual(0, session.World.VisitCount);
            Assert.AreEqual(session.Player.MaxHealth, session.Vitals.Health);
            Assert.IsNull(session.Checkpoint.Id);
            Assert.IsTrue(flow.StartGame());
            Assert.AreEqual(2, calls);
        }

        [Test]
        public void ContinueRestoresBeforeLoadAndFailedReplacementKeepsOriginal()
        {
            string root = Path.Combine(Path.GetTempPath(), "WitchMenu" + Guid.NewGuid().ToString("N"));
            try
            {
                var slot = new SaveSlot(root, true);
                var session = new CoreSession();
                Assert.IsTrue(slot.Prepare(session, false, out var error), error);
                session.Player.LearnDash();
                session.World.Visit("F06");
                session.Checkpoint.Set("F06", "Dash", default);
                Assert.IsTrue(slot.Save(session, true, out error), error);
                using var procedure = new Procedure();
                int attempts = 0;
                string target = null, checkpoint = null;
                using var loader = new SceneLoader(path =>
                {
                    target = path;
                    checkpoint = session.Checkpoint.Id;
                    return ++attempts == 1 ? null : new Operation { Done = true };
                });
                const string path = "Assets/Scenes/ForestF01F08.unity";
                var flow = new MainFlow(procedure, loader, session, _ => { }, () => true, path,
                    () => (slot.Inspect(out var issue), issue), slot.Prepare);
                Assert.IsTrue(flow.HasSave);
                Assert.IsTrue(flow.StartGame());
                Assert.AreEqual(Page.Confirm, flow.Current);
                Assert.IsFalse(flow.StartGame(true));
                Assert.IsTrue(flow.CancelNew());
                Assert.AreEqual(0, attempts);
                Assert.IsTrue(flow.StartGame());
                Assert.IsTrue(flow.ConfirmNew());
                Assert.IsFalse(flow.ConfirmNew());
                Assert.IsNull(checkpoint);
                procedure.Tick(0, 1);
                procedure.Tick(0, 1);
                Assert.IsTrue(flow.LoadFailed);
                Assert.IsTrue(flow.HasSave);
                Assert.IsTrue(flow.StartGame(true));
                Assert.AreEqual("F06.Dash", checkpoint);
                Assert.AreEqual(path, target);
                procedure.Tick(0, 1);
                Assert.AreEqual(Page.Playing, flow.Current);
                Assert.IsTrue(session.Player.Dash);
                Assert.IsTrue(session.World.Visited("F06"));
                Assert.AreEqual(2, attempts);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [Test]
        public void MissingDamagedAndUnreadableSavesCannotSilentlyStart()
        {
            using var procedure = new Procedure();
            int loads = 0;
            using var loader = new SceneLoader(_ => { loads++; return null; });
            bool available = false;
            string warning = null;
            bool Reject(CoreSession s, bool resume, out string error)
            {
                error = "读取失败";
                return false;
            }
            var flow = new MainFlow(procedure, loader, new CoreSession(), _ => { }, () => true,
                inspect: () => (available, warning), prepare: Reject);
            Assert.IsFalse(flow.StartGame(true));
            warning = "存档损坏";
            Assert.IsTrue(flow.StartGame());
            Assert.AreEqual(Page.Confirm, flow.Current);
            Assert.IsFalse(flow.ConfirmNew());
            Assert.AreEqual(Page.Menu, flow.Current);
            warning = null;
            available = true;
            Assert.IsFalse(flow.StartGame(true));
            Assert.AreEqual("读取失败", flow.Error);
            Assert.AreEqual(0, loads);
        }

        [Test]
        public void FailedSaveStaysPausedAndUnloadRetryDoesNotWriteTwice()
        {
            using var procedure = new Procedure();
            using var loader = new SceneLoader(_ => new Operation { Done = true });
            var session = new CoreSession();
            int saves = 0, unloads = 0;
            bool TrySave(CoreSession s, out string error)
            {
                error = ++saves == 1 ? "保存失败" : null;
                return error == null;
            }
            var flow = new MainFlow(procedure, loader, session, _ => { },
                () => ++unloads == 1 ? throw new InvalidOperationException("busy") : true, save: TrySave);
            flow.StartGame();
            procedure.Tick(0, 1);
            session.Player.LearnDash();
            flow.Pause(false);
            Assert.IsFalse(flow.Leave());
            procedure.Tick(0, 3);
            Assert.AreEqual(0, unloads);
            Assert.AreEqual(Page.Paused, flow.Current);
            Assert.AreEqual("保存失败", flow.Error);
            Assert.IsTrue(session.Player.Dash);
            Assert.IsTrue(flow.Leave());
            procedure.Tick(0, 1);
            Assert.AreEqual(Page.RetryUnload, flow.Current);
            Assert.IsTrue(flow.Leave());
            procedure.Tick(0, 1);
            Assert.AreEqual(2, saves);
            Assert.AreEqual(Page.Menu, flow.Current);
            Assert.IsFalse(session.Player.Dash);
        }

        [Test]
        public void SettingsClampPersistAndKeepTestKeysSeparate()
        {
            var values = new Dictionary<string, int>();
            int Read(string key, int fallback) => values.TryGetValue(key, out var value) ? value : fallback;
            var prefs = new UISettings(Read);
            Assert.IsTrue(prefs.Hints && prefs.Controls);
            for (int i = 0; i < 30; i++) prefs.Adjust(UISettings.Item.Master, -1);
            prefs.Adjust(UISettings.Item.Music, -1);
            prefs.Adjust(UISettings.Item.Effects, 1);
            prefs.Adjust(UISettings.Item.Hints, 1);
            prefs.Adjust(UISettings.Item.Controls, -1);
            void Write(string key, int value) => values[key] = value;
            Assert.Throws<IOException>(() => prefs.Save(Write, () => throw new IOException()));
            Assert.IsTrue(prefs.Dirty);
            int flushes = 0;
            prefs.Save(Write, () => flushes++);
            prefs.Save(Write, () => flushes++);
            Assert.AreEqual(1, flushes);
            var loaded = new UISettings(Read);
            Assert.AreEqual(0, loaded[UISettings.Item.Master]);
            Assert.AreEqual(95, loaded[UISettings.Item.Music]);
            Assert.AreEqual(100, loaded[UISettings.Item.Effects]);
            Assert.IsFalse(loaded.Hints);
            Assert.IsFalse(loaded.Controls);
            Assert.AreEqual(100, new UISettings(Read, true)[UISettings.Item.Master]);
            Assert.IsTrue(new UISettings((_, _) => 999).Controls);
            Assert.AreEqual(0, new UISettings((_, _) => -1)[UISettings.Item.Music]);
        }

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        [TestCase(2560, 1080)]
        [TestCase(1024, 768)]
        public void MouseOnlyHitsTheVisiblePanel(int width, int height)
        {
            using var procedure = new Procedure();
            using var loader = new SceneLoader(_ => new Operation { Done = true });
            var flow = new MainFlow(procedure, loader, new CoreSession(), _ => { }, () => true,
                inspect: () => (true, null));
            int side = 0;
            int Hit(float x, float y, bool settings = false)
            {
                float scale = Math.Min(width / 1280f, height / 720f);
                var cursor = new UnityEngine.Vector2(width / 2f + (x - 640) * scale, height / 2f - (y - 360) * scale);
                return MainView.Hit(flow, settings, cursor, width, height, out side);
            }
            Assert.AreEqual(0, Hit(385, 431));
            Assert.AreEqual(1, Hit(385, 501));
            Assert.AreEqual(2, Hit(385, 571));
            Assert.AreEqual(-1, Hit(385, 501, true));
            Assert.AreEqual(0, Hit(600, 218, true));
            Assert.AreEqual(-1, side);
            Assert.AreEqual(1, Hit(840, 277, true));
            Assert.AreEqual(1, side);
            Assert.AreEqual((int)UISettings.Item.Count, Hit(640, 530, true));
            flow.StartGame();
            Assert.AreEqual(-1, Hit(385, 501));
            Assert.AreEqual(0, Hit(640, 370));
            Assert.AreEqual(1, Hit(640, 449));
            flow.ConfirmNew();
            Assert.AreEqual(-1, Hit(640, 449));
            procedure.Tick(0, 1);
            flow.Pause(false);
            Assert.AreEqual(0, Hit(640, 302));
            Assert.AreEqual(1, Hit(640, 378));
            Assert.AreEqual(2, Hit(640, 453));
        }

        [Test]
        public void RecoveryUnloadsStaleAreaWithoutSavingAnEmptySession()
        {
            using var procedure = new Procedure();
            using var loader = new SceneLoader(_ => null);
            int unloads = 0;
            bool Unexpected(CoreSession _, out string error) => throw new InvalidOperationException();
            var flow = new MainFlow(procedure, loader, new CoreSession(), _ => { },
                () => ++unloads == 1, save: Unexpected);
            flow.RecoverArea();
            Assert.AreEqual(Page.Returning, flow.Current);
            Assert.IsFalse(flow.StartGame());
            procedure.Tick(0, 1);
            Assert.AreEqual(1, unloads);
            Assert.AreEqual(Page.Menu, flow.Current);
        }

        [Test]
        public void InvalidMapCannotLoadMenuOrTraverseDirectories()
        {
            Assert.AreEqual(ConfigScene.DefaultPath, ConfigScene.Validate(ConfigScene.DefaultPath));
            Assert.IsNull(ConfigScene.Validate(null));
            Assert.IsNull(ConfigScene.Validate("Assets/Scenes/Main.unity"));
            Assert.IsNull(ConfigScene.Validate("Assets/Other/../Scenes/Main.unity"));
            Assert.IsNull(ConfigScene.Validate("Scenes/Forest.unity"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FailedLoadOrActivationAndUnloadCanRetry(bool unavailable)
        {
            using var procedure = new Procedure();
            var operation = new Operation { Done = true, Error = "activation failed" };
            using var loader = new SceneLoader(path => unavailable ? null : operation);
            bool failed = true;
            var flow = new MainFlow(procedure, loader, new CoreSession(), _ => { },
                () => failed ? throw new InvalidOperationException("busy") : true);
            flow.StartGame();
            procedure.Tick(0, 1);
            Assert.AreEqual(Page.Returning, flow.Current);
            procedure.Tick(0, 1);
            Assert.AreEqual(Page.RetryUnload, flow.Current);
            Assert.IsFalse(flow.StartGame());
            failed = false;
            Assert.IsTrue(flow.Leave());
            procedure.Tick(0, 1);
            Assert.AreEqual(Page.Menu, flow.Current);
            Assert.IsNotNull(flow.Error);
            unavailable = false;
            operation.Error = null;
            Assert.IsTrue(flow.StartGame());
            procedure.Tick(0, 1);
            Assert.IsNull(flow.Error);
            Assert.AreEqual(Page.Playing, flow.Current);
        }
    }
}
