using System;
using LittleWitch.Framework;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.Data.Settings;
using LittleWitch.Game.World;
using UnityEngine;
using Page = LittleWitch.Game.Core.CoreGameFlow.Page;

namespace LittleWitch.Game.UI.Main
{
    // 只挂在 Main。入口、会话和每帧流程更新仍由 CoreEntry 提供。
    [DefaultExecutionOrder(-500)]
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField] Texture2D cover;
        Camera menuCamera;
        AudioListener listener;
        CoreGameFlow flow;
        CoreSession session;
        MainView view;
        WorldController route;
        int choice;
        MainInput input;
        string areaPath, worldPath;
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
            view = new MainView(cover);
        }

        void Bind(CoreEntry entry)
        {
            session = entry.Session;
            menuCamera = GetComponent<Camera>();
            listener = GetComponent<AudioListener>();
            var services = entry.Services;
            var maps = services.Maps;
            var loader = services.Own(new SceneLoader(path =>
            {
                var request = maps.Begin(path, Loaded);
                areaPath = request.Path;
                worldPath = request.WorldPath;
                return request;
            }));
            // 热重载后丢失的是流程对象。先退掉旧区域，绝不把空会话写回存档。
            bool recover = !string.IsNullOrEmpty(areaPath);
            bool Unloaded()
            {
                bool done = recover ? maps.Recover(gameObject.scene, areaPath, worldPath) : maps.Unload(gameObject.scene);
                if (!done) return false;
                recover = false;
                areaPath = worldPath = null;
                return true;
            }
            flow = new CoreGameFlow(services.Procedure, loader, session, Enter, Unloaded, ConfigScene.Load,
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
                    break;
                case Page.Paused:
                    resumeScale = Time.timeScale;
                    resumeAudio = AudioListener.pause;
                    Time.timeScale = 0;
                    AudioListener.pause = true;
                    break;
                case Page.Returning:
                    Time.timeScale = 0;
                    if (flow.Error != null) Debug.LogWarning(flow.Error);
                    break;
                case Page.RetryUnload:
                    Debug.LogWarning(flow.Error);
                    break;
            }
            previous = page;
        }

        void Loaded(WorldController entrance)
        {
            route = entrance;
            menuCamera.enabled = listener.enabled = false;
        }

        void Update()
        {
            // 编辑器在菜单中重载脚本后不会再次调用 Start，等待入口重新装配。
            if (flow == null || CoreEntry.Current?.Session != session)
            {
                var entry = CoreEntry.Current;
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
                if (choice == (int)SettingsStore.Item.Count)
                {
                    if (confirm) CloseSettings();
                    return;
                }
                var item = (SettingsStore.Item)choice;
                if (adjust == 0 && (!confirm || SettingsStore.Maximum(item) > 1)) return;
                var prefs = SettingsStore.Current;
                prefs.Adjust(item, adjust);
                if (item <= SettingsStore.Item.Effects) CoreServices.ApplyVolumes(CoreEntry.Current.Services.Audio, prefs);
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
                if (!keepInMemory) SettingsStore.Current.Save();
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
            if (settings) CloseSettings();
            view?.Dispose();
            // 域重载会丢失区域的普通 C# 对象，Awake/Start 不会补跑。
            // 在旧对象仍可清理时停下本入口加载的区域，新域由 Bind 回收它。
            if (!quitting && enabled && gameObject.activeInHierarchy && route &&
                route.gameObject.scene.isLoaded && route.gameObject.scene.path == worldPath)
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
