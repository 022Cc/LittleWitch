using System;
using System.Collections.Generic;
using System.IO;
using LittleWitch.Framework;
using NUnit.Framework;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.Data.Settings;
using LittleWitch.Game.Manager.Resource;
using LittleWitch.Game.UI.Main;
using Page = LittleWitch.Game.Core.CoreGameFlow.Page;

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

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void DepartureWaitsForPreparationAndBlackFrameOnce(bool hasSave, bool resume)
        {
            using var procedure = new Procedure();
            int preparations = 0, loads = 0;
            bool black = false;
            bool Prepare(CoreSession session, bool continuing, out string error)
            {
                Assert.AreEqual(resume, continuing);
                preparations++;
                error = preparations == 1 ? "暂时无法读取" : null;
                return error == null;
            }
            using var loader = new SceneLoader(path => { loads++; return new Operation { Done = true }; });
            var flow = new CoreGameFlow(procedure, loader, new CoreSession(), _ => { }, () => true,
                inspect: () => (hasSave, hasSave ? null : "存档损坏"), prepare: Prepare, readyToLoad: () => black);
            if (!resume)
            {
                Assert.IsTrue(flow.StartGame());
                Assert.AreEqual(Page.Confirm, flow.Current);
                Assert.IsTrue(flow.CancelNew());
                Assert.AreEqual(0, preparations);
            }
            bool Begin() => resume ? flow.StartGame(true) : flow.StartGame() && flow.ConfirmNew();
            Assert.IsFalse(Begin());
            Assert.AreEqual(Page.Menu, flow.Current);
            Assert.IsTrue(Begin());
            procedure.Tick(5, 5);
            Assert.AreEqual(Page.Starting, flow.Current);
            Assert.IsFalse(flow.StartGame());
            Assert.IsFalse(flow.ConfirmNew());
            Assert.IsFalse(flow.CancelNew());
            Assert.AreEqual(2, preparations);
            Assert.AreEqual(0, loads);
            black = true;
            procedure.Tick(0, .02f);
            Assert.AreEqual(Page.Loading, flow.Current);
            procedure.Tick(0, 1);
            Assert.AreEqual(Page.Playing, flow.Current);
            Assert.AreEqual(1, loads);
        }

        [Test]
        public void CorrectedMapPathIsReadAgainAndFailureDoesNotSave()
        {
            using var procedure = new Procedure();
            const string missing = "Assets/Scenes/Missing.unity";
            string configured = missing;
            int reads = 0, saves = 0;
            bool Save(CoreSession session, out string error) { saves++; error = null; return true; }
            using var loader = new SceneLoader(path => new Operation
            {
                Done = true,
                Error = path == ConfigScene.DefaultPath ? null : "检查地图路径失败：" + path
            });
            var flow = new CoreGameFlow(procedure, loader, new CoreSession(), _ => { }, () => true,
                () => { reads++; return configured; }, save: Save);
            Assert.IsTrue(flow.StartGame());
            procedure.Tick(0, 1);
            procedure.Tick(0, 1);
            Assert.AreEqual(Page.Menu, flow.Current);
            StringAssert.Contains(missing, flow.Error);
            configured = "";
            Assert.IsTrue(flow.StartGame());
            procedure.Tick(0, 1);
            procedure.Tick(0, 1);
            StringAssert.Contains("路径为空", flow.Error);
            configured = ConfigScene.DefaultPath;
            Assert.IsTrue(flow.StartGame());
            procedure.Tick(0, 1);
            Assert.AreEqual(Page.Playing, flow.Current);
            Assert.IsNull(flow.Error);
            Assert.AreEqual(3, reads);
            Assert.AreEqual(0, saves);
        }

        [Test]
        public void WorldFailureNamesWorldAndDoesNotBindArea()
        {
            IEnumerator<float> Load(ResourceSceneLoad request)
            {
                request.Stage = "加载场景";
                yield return .35f;
                throw new InvalidOperationException("World 未加载");
            }
            using var request = new ResourceSceneLoad(ConfigScene.DefaultPath,
                _ => Assert.Fail("不应提前绑定区域"), Load, ConfigScene.DefaultWorld);
            request.Poll();
            Assert.IsFalse(request.Done);
            request.Poll();
            Assert.IsTrue(request.Done);
            StringAssert.Contains(ConfigScene.DefaultWorld, request.Error);
            StringAssert.DoesNotContain(ConfigScene.DefaultPath, request.Error);
            request.Unregister();
        }

        [Test]
        public void ResourceRequestWaitsForBindingAndReportsItsFailureOnce()
        {
            int checks = 0;
            IEnumerator<float> Load(ResourceSceneLoad request)
            {
                yield return .95f;
                request.Stage = "绑定地图";
                checks++;
                throw new InvalidOperationException("缺少入口");
            }
            using var request = new ResourceSceneLoad(ConfigScene.DefaultPath, _ => { }, Load);
            using var loader = new SceneLoader(_ => request);
            Assert.IsTrue(loader.TryLoad(ConfigScene.DefaultPath));
            request.Poll();
            loader.Poll();
            Assert.IsTrue(loader.Loading);
            Assert.AreEqual(.95f, loader.Progress);
            request.Poll();
            loader.Poll();
            Assert.IsFalse(loader.Loading);
            StringAssert.Contains("绑定地图失败", loader.Error);
            StringAssert.Contains(ConfigScene.DefaultPath, loader.Error);
            request.Poll();
            Assert.AreEqual(1, checks);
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
            var flow = new CoreGameFlow(procedure, loader, session, _ => { }, () => gone);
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
                var flow = new CoreGameFlow(procedure, loader, session, _ => { }, () => true, () => path,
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
            var flow = new CoreGameFlow(procedure, loader, new CoreSession(), _ => { }, () => true,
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
            var flow = new CoreGameFlow(procedure, loader, session, _ => { },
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
            var prefs = new SettingsStore(Read);
            Assert.IsTrue(prefs.Hints && prefs.Controls);
            for (int i = 0; i < 30; i++) prefs.Adjust(SettingsStore.Item.Master, -1);
            prefs.Adjust(SettingsStore.Item.Music, -1);
            prefs.Adjust(SettingsStore.Item.Effects, 1);
            prefs.Adjust(SettingsStore.Item.Hints, 1);
            prefs.Adjust(SettingsStore.Item.Controls, -1);
            void Write(string key, int value) => values[key] = value;
            Assert.Throws<IOException>(() => prefs.Save(Write, () => throw new IOException()));
            Assert.IsTrue(prefs.Dirty);
            int flushes = 0;
            prefs.Save(Write, () => flushes++);
            prefs.Save(Write, () => flushes++);
            Assert.AreEqual(1, flushes);
            var loaded = new SettingsStore(Read);
            Assert.AreEqual(0, loaded[SettingsStore.Item.Master]);
            Assert.AreEqual(95, loaded[SettingsStore.Item.Music]);
            Assert.AreEqual(100, loaded[SettingsStore.Item.Effects]);
            Assert.IsFalse(loaded.Hints);
            Assert.IsFalse(loaded.Controls);
            Assert.AreEqual(100, new SettingsStore(Read, true)[SettingsStore.Item.Master]);
            Assert.IsTrue(new SettingsStore((_, _) => 999).Controls);
            Assert.AreEqual(0, new SettingsStore((_, _) => -1)[SettingsStore.Item.Music]);
        }

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        [TestCase(1440, 900)]
        [TestCase(2560, 1080)]
        [TestCase(1024, 768)]
        public void MouseOnlyHitsTheVisiblePanel(int width, int height)
        {
            using var procedure = new Procedure();
            using var loader = new SceneLoader(_ => new Operation { Done = true });
            bool hasSave = false;
            var flow = new CoreGameFlow(procedure, loader, new CoreSession(), _ => { }, () => true,
                inspect: () => (hasSave, null));
            int side = 0;
            int Hit(float x, float y, bool settings = false)
            {
                float scale = Math.Min(width / 1280f, height / 720f);
                var cursor = new UnityEngine.Vector2(width / 2f + (x - 640) * scale, height / 2f - (y - 360) * scale);
                return MainView.Hit(flow, settings, cursor, width, height, out side);
            }
            float menu = 640 + .24f * width / Math.Min(width / 1280f, height / 720f);
            Assert.AreEqual(3, MainView.Count(flow, false));
            Assert.AreEqual(-1, Hit(385, 325));
            Assert.AreEqual(0, Hit(menu - 135, 370));
            Assert.AreEqual(1, Hit(menu, 440));
            Assert.AreEqual(2, Hit(menu + 135, 510));
            Assert.AreEqual(-1, Hit(menu, 580));

            hasSave = true;
            flow.RefreshSave();
            Assert.AreEqual(4, MainView.Count(flow, false));
            Assert.AreEqual(-1, Hit(385, 335));
            Assert.AreEqual(0, Hit(menu, 335));
            Assert.AreEqual(1, Hit(menu, 405));
            Assert.AreEqual(2, Hit(menu, 475));
            Assert.AreEqual(3, Hit(menu, 545));
            Assert.AreEqual(-1, Hit(menu, 615));
            Assert.AreEqual(-1, Hit(720, 405));
            Assert.AreEqual(-1, Hit(385, 501, true));
            Assert.AreEqual(0, Hit(600, 292, true));
            Assert.AreEqual(-1, side);
            Assert.AreEqual(1, Hit(840, 360, true));
            Assert.AreEqual(1, side);
            Assert.AreEqual(2, Hit(721, 428, true));
            Assert.AreEqual(MainView.Options.Length, Hit(640, 542, true));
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

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        [TestCase(2560, 1080)]
        public void SettingsSliderMapsCursorAcrossResolutions(int width, int height)
        {
            UnityEngine.Vector2 Cursor(float x, float y)
            {
                float scale = Math.Min(width / 1280f, height / 720f);
                return new UnityEngine.Vector2(width / 2f + (x - 640f) * scale, height / 2f - (y - 360f) * scale);
            }
            Assert.IsFalse(MainView.TryHitSlider(Cursor(600f, 292f), width, height, 0, false, out _));
            Assert.IsFalse(MainView.TryHitSlider(Cursor(840f, 292f), width, height, 0, false, out _));
            Assert.IsTrue(MainView.TryHitSlider(Cursor(MainView.SliderMinX, 292f), width, height, 0, false, out int zero));
            Assert.AreEqual(0, zero);
            Assert.IsTrue(MainView.TryHitSlider(Cursor((MainView.SliderMinX + MainView.SliderMaxX) * .5f, 292f), width, height, 0, false, out int mid));
            Assert.AreEqual(50, mid);
            Assert.IsTrue(MainView.TryHitSlider(Cursor(MainView.SliderMaxX, 292f), width, height, 0, false, out int full));
            Assert.AreEqual(100, full);
            Assert.IsFalse(MainView.TryHitSlider(Cursor(720f, 542f), width, height, 3, false, out _));
        }

        [Test]
        public void RecoveryUnloadsStaleAreaWithoutSavingAnEmptySession()
        {
            using var procedure = new Procedure();
            using var loader = new SceneLoader(_ => null);
            int unloads = 0;
            bool Unexpected(CoreSession _, out string error) => throw new InvalidOperationException();
            var flow = new CoreGameFlow(procedure, loader, new CoreSession(), _ => { },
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
            var flow = new CoreGameFlow(procedure, loader, new CoreSession(), _ => { },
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
