using System;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Framework;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.Data.Settings;
using LittleWitch.Game.Manager.UI;
using LittleWitch.Game.World;
using UnityEngine;
using Page = LittleWitch.Game.Core.CoreGameFlow.Page;

namespace LittleWitch.Game.UI.Main
{
    // 只挂在 Main。入口、会话和每帧流程更新仍由 CoreEntry 提供。
    [DefaultExecutionOrder(-500)]
    public sealed class MainMenu : MonoBehaviour
    {
        bool readyToLoad, suggestedEntry;
        int homeFrames;
        Camera menuCamera;
        AudioListener listener;
        CoreGameFlow flow;
        CoreSession session;
        UIManager panels;
        AudioService sound;
        WorldController route;
        int choice;
        int draggingSlider = -1;
        MainInput input;
        string areaPath, worldPath;
        bool settings, saveSettingsFailed;
        float enteredAt, entranceTime;
        Page previous;
        bool fadeIn;
        bool quitting;
        float resumeScale;
        bool resumeAudio;

        void OnEnable()
        {
            quitting = false;
            draggingSlider = -1;
            input = new MainInput();
        }

        void Bind(CoreEntry entry)
        {
            session = entry.Session;
            menuCamera = GetComponent<Camera>();
            listener = GetComponent<AudioListener>();
            var services = entry.Services;
            panels = services.Panels;
            homeFrames = 0;
            sound = services.Audio;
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
                () => (SaveGame.HasSave, SaveGame.LoadError), SaveGame.TryPrepare, SaveGame.TrySave,
                () => readyToLoad);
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
            readyToLoad = false;
            choice = 0;
            draggingSlider = -1;
            settings = false;
            enteredAt = Time.unscaledTime;
            entranceTime = 0;
            fadeIn = previous == Page.Loading || previous == Page.Returning;
            session.GameplayBlocked = true;
            switch (page)
            {
                case Page.Menu:
                    suggestedEntry = false;
                    if (previous == Page.Confirm && flow.HasSave) choice = 1;
                    route = null;
                    menuCamera.enabled = listener.enabled = true;
                    Time.timeScale = 1;
                    AudioListener.pause = false;
                    sound.Home();
                    break;
                case Page.Starting:
                    CoreEntry.Current.Services.Maps.PrepareEntry(session.Checkpoint.RoomId ?? "F01", true);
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
                    // 卸载 World 会跨多帧，在区域开始释放前把监听交还主页。
                    if (route && route.SceneCamera && route.SceneCamera.TryGetComponent<AudioListener>(out var worldListener))
                        worldListener.enabled = false;
                    listener.enabled = true;
                    sound.Home();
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
            if (page == Page.Playing && route && route.ModalBlocked)
            {
                // 清除手柄 Menu 键的待定短按，不把弹窗中的松开事件传给暂停菜单。
                input.Read(false, false);
                return;
            }
            bool readingMap = page == Page.Playing && route && route.ReadingMap;
            bool entering = page == Page.Playing && session.GameplayBlocked && fadeIn;
            input.Read(page == Page.Menu && !settings || entering, page == Page.Paused ||
                page == Page.Playing && !readingMap && !session.GameplayBlocked);
            if (page == Page.Playing)
            {
                if (session.GameplayBlocked)
                {
                    // 淡入和确认帧结束后再恢复输入与原命中停顿。
                    // 场景激活偶尔阻塞一整段淡入时间。仅在这种长帧限制补时，保证全彩帧实际送显。
                    if (fadeIn) entranceTime += Mathf.Min(Time.unscaledDeltaTime, .08f);
                    if (fadeIn && (entranceTime < .25f || input.Confirm || input.Click || input.Pause || input.Back)) return;
                    session.GameplayBlocked = false;
                    Time.timeScale = resumeScale;
                    AudioListener.pause = resumeAudio;
                }
                if (input.Pause && flow.Pause(readingMap)) sound.Play(AudioCue.Confirm);
                return;
            }

            int count = MainView.Count(flow, settings);
            if (!settings || !input.Drag) draggingSlider = -1;
            if (count == 0 || fadeIn && Age < .2f) return;
            if (input.Back || input.Pause)
            {
                draggingSlider = -1;
                if (settings || page is Page.Confirm or Page.Paused) sound.Play(AudioCue.Back);
                if (settings) CloseSettings(saveSettingsFailed);
                else if (page == Page.Confirm) flow.CancelNew();
                else if (page == Page.Paused) flow.Resume();
                return;
            }

            if (settings && draggingSlider >= 0 && input.Drag)
            {
                if (MainView.TryHitSlider(input.Cursor, Screen.width, Screen.height, draggingSlider, true, out int dragged))
                    ApplySliderValue((SettingsStore.Item)draggingSlider, dragged);
                return;
            }

            int previousChoice = choice;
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
                        if (settings && MainView.TryHitSlider(input.Cursor, Screen.width, Screen.height, hit, false, out int clicked))
                        {
                            draggingSlider = hit;
                            ApplySliderValue((SettingsStore.Item)hit, clicked);
                            return;
                        }
                        adjust = side;
                        confirm = true;
                    }
                }
            }

            if (choice != previousChoice && !confirm && adjust == 0) sound.Play(AudioCue.Select);
            if (settings)
            {
                if (choice == MainView.Options.Length)
                {
                    if (confirm)
                    {
                        sound.Play(AudioCue.Back);
                        CloseSettings();
                    }
                    return;
                }
                var item = (SettingsStore.Item)choice;
                if (adjust == 0 && (!confirm || SettingsStore.Maximum(item) > 1)) return;
                var prefs = SettingsStore.Current;
                int before = prefs[item];
                prefs.Adjust(item, adjust);
                if (before == prefs[item]) return;
                if (item <= SettingsStore.Item.Effects) CoreServices.ApplyVolumes(sound, prefs);
                sound.Play(AudioCue.Adjust);
                return;
            }
            if (!confirm || page == Page.Confirm && choice != 0 && input.Click && Age < .25f) return;
            bool back = choice == 0 && (page is Page.Confirm or Page.Paused);
            sound.Play(back ? AudioCue.Back : AudioCue.Confirm);
            switch (page)
            {
                case Page.Menu:
                    if (choice == count - 1)
                    {
                        if (!Application.isEditor) Application.Quit();
                    }
                    else if (choice == count - 2) OpenSettings();
                    else if (!flow.StartGame(flow.HasSave && choice == 0)) choice = 0;
                    break;
                case Page.Confirm:
                    if (choice == 0) flow.CancelNew();
                    else flow.ConfirmNew();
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

        void ApplySliderValue(SettingsStore.Item item, int value)
        {
            var prefs = SettingsStore.Current;
            int before = prefs[item];
            prefs.Set(item, value);
            if (before == prefs[item]) return;
            if (item <= SettingsStore.Item.Effects) CoreServices.ApplyVolumes(sound, prefs);
            sound.Play(AudioCue.Adjust);
        }

        void OpenSettings()
        {
            settings = true;
            choice = 0;
            draggingSlider = -1;
            saveSettingsFailed = false;
        }

        void CloseSettings(bool keepInMemory = false)
        {
            draggingSlider = -1;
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
            choice = flow.Current == Page.Menu ? MainView.Count(flow, false) - 2 : 1;
        }

        float Age => Time.unscaledTime - enteredAt;
        float FadeIn => fadeIn ? 1 - Mathf.SmoothStep(0, 1, Age / .25f) : 0;
        void LateUpdate()
        {
            if (flow?.Current is Page.Menu or Page.Confirm or Page.Starting)
            {
                readyToLoad = panels.ShowHome().Present(flow, choice, input.Device, settings, FadeIn);
                if (homeFrames < 4) homeFrames++;
                if (homeFrames >= 4 || flow.Current == Page.Starting) panels.PrepareLoading();
                // 先提交主页，再准备过场。只有新游戏是唯一入口时才提前读取出生区。
                if (panels.LoadingPrepared && flow.Current == Page.Menu && !settings &&
                    !suggestedEntry && flow.Error == null)
                {
                    suggestedEntry = true;
                    CoreEntry.Current.Services.Maps.PrepareEntry(flow.HasSave || flow.SaveWarning != null ? null : "F01");
                }
            }
            else panels?.HideHome();

            if (flow == null) return;
            bool entering = flow.Current == Page.Playing && fadeIn && entranceTime < .25f;
            if (flow.Current == Page.Loading || entering)
                panels.ShowLoading().Present(flow.Progress, flow.MapReady, entering, entering ? entranceTime : Age);
            else panels.HideLoading();

            bool showOverlay = settings || flow.Current is Page.Paused or Page.Confirm or Page.Returning or Page.RetryUnload;
            if (showOverlay)
            {
                float returningFade = flow.Current == Page.Returning ? (flow.LoadFailed ? 1f : Mathf.Clamp01(Age / .2f)) : 0f;
                panels.ShowOverlay()?.Present(flow, choice, settings, saveSettingsFailed, input.Device, returningFade);
            }
            else panels.HideOverlay();
        }

        void OnApplicationQuit() => quitting = true;

        void OnDisable()
        {
            panels?.HideHome();
            panels?.HideLoading();
            panels?.HideOverlay();
            if (settings) CloseSettings();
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
