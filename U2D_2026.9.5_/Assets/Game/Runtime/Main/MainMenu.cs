using System;
using LittleWitch.Framework;
using LittleWitch.Game.Config;
using LittleWitch.Game.Save;
using LittleWitch.Game.UI;
using SpellPractice;
using UnityEngine;
using UnityEngine.SceneManagement;
using Page = LittleWitch.Game.Main.MainFlow.Page;

namespace LittleWitch.Game.Main
{
    // 只挂在 Main。入口、会话和每帧流程更新仍由 GameEntry 提供。
    [DefaultExecutionOrder(-500)]
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField] Texture2D forest;
        [SerializeField] Texture2D witch;
        Camera menuCamera;
        AudioListener listener;
        MainFlow flow;
        CoreSession session;
        MainView view;
        ForestRoute route;
        AsyncOperation unloading;
        int choice;
        MainInput input;
        string areaPath;
        bool settings, saveSettingsFailed;
        float enteredAt;
        Page previous;
        bool fadeIn;
        bool quitting;
        float resumeScale;
        bool resumeAudio;

        void OnEnable()
        {
            quitting = false;
            input = new MainInput();
            view = new MainView(forest, witch);
            if (flow?.Current == Page.Loading)
            {
                SceneManager.sceneLoaded += Loaded;
                var pending = SceneManager.GetSceneByPath(areaPath);
                if (pending.isLoaded) Loaded(pending, LoadSceneMode.Additive);
            }
        }

        void Bind(GameEntry entry)
        {
            session = entry.Session;
            menuCamera = GetComponent<Camera>();
            listener = GetComponent<AudioListener>();
            var services = entry.Services;
            var loader = services.Own(new SceneLoader(UnitySceneLoad.BeginArea));
            // 热重载后丢失的是流程对象。先退掉旧区域，绝不把空会话写回存档。
            bool recover = !string.IsNullOrEmpty(areaPath) && SceneManager.GetSceneByPath(areaPath).IsValid();
            if (!recover) areaPath = ConfigScene.Load();
            flow = new MainFlow(services.Procedure, loader, session, Enter, Unloaded, areaPath,
                () => (SaveGame.HasSave, SaveGame.LoadError), SaveGame.TryPrepare, SaveGame.TrySave);
            if (recover) flow.RecoverArea();
        }

        internal void RefreshSave()
        {
            if (flow?.Current != Page.Menu) return;
            flow.RefreshSave();
            if (!settings) choice = 0;
        }

        void Enter(Page page)
        {
            choice = 0;
            settings = false;
            enteredAt = Time.unscaledTime;
            fadeIn = previous == Page.Loading || previous == Page.Returning;
            session.GameplayBlocked = true;
            SceneManager.sceneLoaded -= Loaded;
            switch (page)
            {
                case Page.Menu:
                    route = null;
                    menuCamera.enabled = listener.enabled = true;
                    Time.timeScale = 1;
                    AudioListener.pause = false;
                    break;
                case Page.Loading:
                    resumeScale = 1;
                    resumeAudio = false;
                    Time.timeScale = 0;
                    SceneManager.sceneLoaded += Loaded;
                    break;
                case Page.Paused:
                    resumeScale = Time.timeScale;
                    resumeAudio = AudioListener.pause;
                    Time.timeScale = 0;
                    AudioListener.pause = true;
                    break;
                case Page.Returning:
                    unloading = null;
                    Time.timeScale = 0;
                    if (flow.Error != null) Debug.LogWarning(flow.Error);
                    break;
                case Page.RetryUnload:
                    Debug.LogWarning(flow.Error);
                    break;
            }
            previous = page;
        }

        void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || scene.path != areaPath) return;
            // sceneLoaded 介于 Awake/OnEnable 和 Start 之间。区域创建的临时物体随区域卸载。
            SceneManager.sceneLoaded -= Loaded;
            route = FindFirstObjectByType<ForestRoute>();
            if (!route || route.gameObject.scene != scene) return;
            if (SceneManager.SetActiveScene(scene)) menuCamera.enabled = listener.enabled = false;
        }

        bool Unloaded()
        {
            if (unloading != null && !unloading.isDone) return false;
            if (string.IsNullOrEmpty(areaPath)) return true;
            var area = SceneManager.GetSceneByPath(areaPath);
            if (!area.IsValid()) return true;
            if (!area.isLoaded) return unloading != null;
            if (unloading != null || !SceneManager.SetActiveScene(gameObject.scene))
                throw new InvalidOperationException("Cannot leave " + area.path);
            unloading = SceneManager.UnloadSceneAsync(area)
                ?? throw new InvalidOperationException("Cannot unload " + area.path);
            return false;
        }

        void Update()
        {
            // 编辑器在菜单中重载脚本后不会再次调用 Start，等待入口重新装配。
            if (flow == null || GameEntry.Current?.Session != session)
            {
                var entry = GameEntry.Current;
                if (!entry || entry.Services == null) return;
                Bind(entry);
            }
            Page page = flow.Current;
            bool readingMap = page == Page.Playing && route && route.ReadingMap;
            input.Read(page == Page.Menu && !settings, page == Page.Paused ||
                page == Page.Playing && !readingMap && !session.GameplayBlocked);
            if (page == Page.Playing)
            {
                if (session.GameplayBlocked)
                {
                    // 淡入和确认帧结束后再恢复输入与原命中停顿。
                    if (fadeIn && Age < .25f) return;
                    session.GameplayBlocked = false;
                    Time.timeScale = resumeScale;
                    AudioListener.pause = resumeAudio;
                }
                if (input.Pause) flow.Pause(readingMap);
                return;
            }

            int count = MainView.Count(flow, settings);
            if (count == 0 || fadeIn && Age < .2f) return;
            if (input.Back || input.Pause)
            {
                if (settings) CloseSettings(saveSettingsFailed);
                else if (page == Page.Confirm) flow.CancelNew();
                else if (page == Page.Paused) flow.Resume();
                return;
            }

            int adjust = input.Adjust;
            bool confirm = input.Confirm;
            if (input.Move != 0) choice = (choice + input.Move + count) % count;
            if (input.Pointing)
            {
                int hit = MainView.Hit(flow, settings, input.Cursor, Screen.width, Screen.height, out int side);
                if (hit >= 0 && (input.Click || input.Move == 0 && !confirm))
                {
                    choice = hit;
                    if (input.Click)
                    {
                        adjust = side;
                        confirm = true;
                    }
                }
            }

            if (settings)
            {
                if (choice == (int)UISettings.Item.Count)
                {
                    if (confirm) CloseSettings();
                    return;
                }
                var item = (UISettings.Item)choice;
                if (adjust == 0 && (!confirm || UISettings.Maximum(item) > 1)) return;
                var prefs = UISettings.Current;
                prefs.Adjust(item, adjust);
                if (item <= UISettings.Item.Effects) prefs.Apply(GameEntry.Current.Services.Audio);
                return;
            }
            if (!confirm) return;
            switch (page)
            {
                case Page.Menu:
                    if (choice == count - 1) OpenSettings();
                    else if (!flow.StartGame(flow.HasSave && choice == 0)) choice = 0;
                    break;
                case Page.Confirm:
                    if (choice == 0) flow.CancelNew();
                    else if (!input.Click || Age >= .25f) flow.ConfirmNew();
                    break;
                case Page.Paused:
                    if (choice == 0) flow.Resume();
                    else if (choice == 1) OpenSettings();
                    else flow.Leave();
                    break;
                case Page.RetryUnload:
                    flow.Leave();
                    break;
            }
        }

        void OpenSettings()
        {
            settings = true;
            choice = 0;
            saveSettingsFailed = false;
        }

        void CloseSettings(bool keepInMemory = false)
        {
            try
            {
                if (!keepInMemory) UISettings.Current.Save();
            }
            catch (Exception e)
            {
                saveSettingsFailed = true;
                Debug.LogWarning(e.Message);
                return;
            }
            settings = false;
            choice = flow.Current == Page.Menu ? MainView.Count(flow, false) - 1 : 1;
        }

        float Age => Time.unscaledTime - enteredAt;

        void OnGUI()
        {
            if (flow == null || Event.current.type != EventType.Repaint) return;
            float fade = fadeIn ? 1 - Mathf.SmoothStep(0, 1, Age / .25f) : 0;
            if (flow.Current == Page.Playing && fade <= 0) return;
            if (flow.Current == Page.Loading) fade = Mathf.InverseLerp(.78f, 1, flow.Progress);
            if (flow.Current == Page.Returning) fade = Mathf.Clamp01(Age / .2f);
            view.Draw(flow, choice, settings, saveSettingsFailed, input.Device, fade);
        }

        void OnApplicationQuit() => quitting = true;

        void OnDisable()
        {
            SceneManager.sceneLoaded -= Loaded;
            if (settings) CloseSettings();
            view?.Dispose();
            // 域重载会丢失区域的普通 C# 对象，Awake/Start 不会补跑。
            // 在旧对象仍可清理时停下本入口加载的区域，新域由 Bind 回收它。
            if (!quitting && enabled && gameObject.activeInHierarchy && route &&
                route.gameObject.scene.isLoaded && route.gameObject.scene.path == areaPath)
            {
                foreach (var root in route.gameObject.scene.GetRootGameObjects())
                    if (root.activeSelf) root.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (session == null) return;
            session.GameplayBlocked = false;
            Time.timeScale = 1;
            AudioListener.pause = false;
        }
    }
}
