using LittleWitch.Game.Data.Config;
using System;
using LittleWitch.Framework;

namespace LittleWitch.Game.Core
{
    // 由 CoreServices 的 Procedure 驱动。切换只在当前步骤允许的边界发生。
    internal sealed class CoreGameFlow
    {
        internal enum Page { Menu, Confirm, Starting, Loading, Playing, Paused, Returning, RetryUnload }
        internal delegate bool Prepare(CoreSession session, bool resume, out string error);
        internal delegate bool Save(CoreSession session, out string error);

        sealed class Step : IState
        {
            readonly Action enter;
            readonly Action<float> update;

            public Step(Action enter, Action<float> update)
            {
                this.enter = enter;
                this.update = update;
            }

            public void Enter() => enter();
            public void Tick(float delta, float unscaled) => update?.Invoke(unscaled);
            public void Exit() { }
        }

        readonly Procedure procedure;
        readonly SceneLoader loader;
        readonly CoreSession session;
        readonly Func<bool> unloaded;
        readonly Action<Page> changed;
        readonly Func<(bool available, string warning)> inspect;
        readonly Prepare prepare;
        readonly Save save;
        readonly Func<string> areaPath;
        readonly Func<bool> readyToLoad;
        float elapsed;
        bool accepted;
        const float MinimumDisplay = .85f;

        internal Page Current { get; private set; }
        internal string Error { get; private set; }
        internal bool HasSave { get; private set; }
        internal string SaveWarning { get; private set; }
        internal bool LoadFailed { get; private set; }
        internal float Progress => Math.Min(loader.Progress, elapsed / MinimumDisplay);
        internal bool MapReady => accepted && !loader.Loading && loader.Error == null;

        internal CoreGameFlow(Procedure procedure, SceneLoader loader, CoreSession session,
            Action<Page> changed, Func<bool> unloaded, Func<string> areaPath = null,
            Func<(bool, string)> inspect = null, Prepare prepare = null, Save save = null,
            Func<bool> readyToLoad = null)
        {
            this.procedure = procedure;
            this.loader = loader;
            this.session = session;
            this.changed = changed;
            this.unloaded = unloaded;
            this.areaPath = areaPath;
            this.inspect = inspect;
            this.prepare = prepare;
            this.save = save;
            this.readyToLoad = readyToLoad;
            Add(Page.Menu);
            Add(Page.Confirm);
            Add(Page.Starting, _ =>
            {
                if (readyToLoad()) Go(Page.Loading);
            });
            Add(Page.Loading, Load);
            Add(Page.Playing);
            Add(Page.Paused);
            Add(Page.Returning, Return);
            Add(Page.RetryUnload);
            Go(Page.Menu);
        }

        void Add(Page page, Action<float> tick = null) =>
            procedure.Add(page.ToString(), new Step(() => Enter(page), tick));

        void Enter(Page page)
        {
            Current = page;
            if (page == Page.Menu)
            {
                session.Reset();
                RefreshSave();
            }
            changed(page);
            if (page == Page.Returning) elapsed = 0;
            if (page != Page.Loading) return;
            Error = null;
            LoadFailed = false;
            elapsed = 0;
            try
            {
                string path = areaPath == null ? ConfigScene.DefaultPath : areaPath();
                if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException("地图配置无效：路径为空");
                accepted = loader.TryLoad(path);
            }
            catch (Exception e)
            {
                accepted = false;
                Error = e.Message;
            }
        }

        void Load(float dt)
        {
            elapsed += dt;
            if (accepted) loader.Poll();
            if (accepted && loader.Loading || elapsed < MinimumDisplay) return;
            if (MapReady) Go(Page.Playing);
            else
            {
                LoadFailed = true;
                Error ??= loader.Error ?? "未能发起地图加载";
                Go(Page.Returning);
            }
        }

        void Return(float dt)
        {
            elapsed += dt;
            if (elapsed < .2f) return;
            try
            {
                if (unloaded()) Go(Page.Menu);
            }
            catch (Exception e)
            {
                Error = e.Message;
                Go(Page.RetryUnload);
            }
        }

        bool Go(Page page) => procedure.Go(page.ToString());

        internal void RecoverArea()
        {
            if (Current == Page.Menu) Go(Page.Returning);
        }

        internal void RefreshSave()
        {
            if (Current == Page.Menu && inspect != null) (HasSave, SaveWarning) = inspect();
        }

        internal bool StartGame(bool resume = false)
        {
            if (Current != Page.Menu) return false;
            LoadFailed = false;
            Error = null;
            RefreshSave();
            if (resume && !HasSave)
            {
                Error = SaveWarning ?? "没有可继续的存档";
                return false;
            }
            if (!resume && (HasSave || !string.IsNullOrEmpty(SaveWarning))) return Go(Page.Confirm);
            return Begin(resume);
        }

        internal bool ConfirmNew() => Current == Page.Confirm && Begin(false);
        internal bool CancelNew() => Current == Page.Confirm && Go(Page.Menu);

        bool Begin(bool resume)
        {
            if (prepare != null && !prepare(session, resume, out string error))
            {
                Error = error ?? "未能准备游戏，请重试";
                if (Current == Page.Confirm) Go(Page.Menu);
                else RefreshSave();
                return false;
            }
            // 准备成功后即锁定本次选择。等主页提交全黑画面，再启动可能同步阻塞的地图加载。
            return Go(readyToLoad == null ? Page.Loading : Page.Starting);
        }

        internal bool Pause(bool readingMap) => Current == Page.Playing && !readingMap && Go(Page.Paused);
        internal bool Resume()
        {
            if (Current != Page.Paused) return false;
            Error = null;
            return Go(Page.Playing);
        }

        internal bool Leave()
        {
            // 卸载重试时区域可能已经部分释放，禁止再次写档。
            if (Current == Page.RetryUnload)
            {
                if (!LoadFailed) Error = null;
                return Go(Page.Returning);
            }
            if (Current != Page.Paused) return false;
            if (save != null && !save(session, out string error))
            {
                Error = error ?? "保存失败，请重试";
                return false;
            }
            Error = null;
            return Go(Page.Returning);
        }
    }
}
