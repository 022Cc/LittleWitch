using System;
using System.Collections.Generic;
using System.IO;
using LittleWitch.Framework;
using LittleWitch.Game.Data.Settings;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Manager.Event;
using LittleWitch.Game.Manager.Resource;
using LittleWitch.Game.Manager.UI;
using UnityEngine;
using Asset = UnityEngine.Object;

namespace LittleWitch.Game.Core
{
    // 每次 Play 一份。未使用的服务既不创建，也不调用 Unity API。
    public sealed class CoreServices : IModule
    {
        readonly GameObject owner;
        readonly Action<Exception> reportTimerError;
        readonly Stack<IDisposable> owned = new();
        bool active;
        TimerQueue timers, sceneTimers;
        Procedure procedure;
        SceneLoader scenes;
        ResourceService maps;
        ResourceCache<Asset> resources;
        PanelStack<GameObject> ui;
        EventManager events;
        UIManager panels;
        AudioService audio;
        SlotStorage storage;

        public CoreServices(GameObject owner, Action<Exception> reportTimerError = null)
        {
            this.owner = owner;
            this.reportTimerError = reportTimerError ?? Debug.LogException;
        }

        public TimerQueue Timers => Get(ref timers, () => new TimerQueue());

        // 按活动场景单独释放，避免把旧队列留在会话的 owned 栈里。
        public TimerQueue SceneTimers
        {
            get
            {
                RequireActive();
                return sceneTimers ??= new TimerQueue();
            }
        }

        public Procedure Procedure => Get(ref procedure, () => new Procedure());
        public SceneLoader Scenes => Get(ref scenes, () => new SceneLoader(ResourceUnitySceneLoad.Begin));
        internal ResourceService Maps => Get(ref maps, () => new ResourceService());
        public ResourceCache<Asset> Resources => Get(ref resources,
            () => new ResourceCache<Asset>(UnityEngine.Resources.Load, asset => asset != null));
        public PanelStack<GameObject> UI => Get(ref ui,
            () => new PanelStack<GameObject>((panel, visible) => panel.SetActive(visible), panel => panel != null));
        internal EventManager Events => Get(ref events, () => new EventManager());
        internal UIManager Panels => Get(ref panels, () => new UIManager(Events, UI, Resources));
        public AudioService Audio => Get(ref audio, () =>
        {
            var settings = SettingsStore.Current;
            var service = new AudioService(owner);
            ApplyVolumes(service, settings);
            return service;
        });

        internal static void ApplyVolumes(AudioService service, SettingsStore settings)
        {
            service.MasterVolume = settings[SettingsStore.Item.Master] / 100f;
            service.MusicVolume = settings[SettingsStore.Item.Music] / 100f;
            service.EffectsVolume = settings[SettingsStore.Item.Effects] / 100f;
        }

        public SlotStorage Storage
        {
            get
            {
                RequireActive();
                if (storage != null) return storage;
                var root = Application.persistentDataPath;
                if (string.IsNullOrEmpty(root)) throw new NotSupportedException("No persistent data path.");
                return storage = new SlotStorage(Path.Combine(root, "LittleWitch"), 1);
            }
        }

        T Get<T>(ref T service, Func<T> create) where T : class, IDisposable
        {
            RequireActive();
            return service ??= Own(create());
        }

        // 用于会话级的对象池和独立状态机。短生命周期对象由调用者自行释放。
        public T Own<T>(T item) where T : class, IDisposable
        {
            RequireActive();
            owned.Push(item ?? throw new ArgumentNullException(nameof(item)));
            return item;
        }

        void RequireActive()
        {
            if (!active) throw new InvalidOperationException("Session is not running.");
        }

        void IModule.Initialize() => active = true;

        void IModule.Tick(float deltaTime, float unscaledDeltaTime)
        {
            scenes?.Poll();
            maps?.Poll();
            timers?.Tick(deltaTime, unscaledDeltaTime, reportTimerError);
            sceneTimers?.Tick(deltaTime, unscaledDeltaTime, reportTimerError);
            procedure?.Tick(deltaTime, unscaledDeltaTime);
            audio?.Tick(unscaledDeltaTime);
        }

        // 由 CoreEntry 的 activeSceneChanged 回调通知。
        public void SceneChanged()
        {
            try
            {
                if (panels != null) panels.Clear();
                else ui?.Clear();
            }
            finally { ReleaseSceneTimers(); }
        }

        void ReleaseSceneTimers()
        {
            sceneTimers?.Dispose();
            sceneTimers = null;
        }

        void IDisposable.Dispose()
        {
            active = false;
            ReleaseSceneTimers();
            List<Exception> errors = null;
            while (owned.Count > 0)
            {
                try { owned.Pop().Dispose(); }
                catch (Exception e) { (errors ??= new List<Exception>()).Add(e); }
            }
            if (errors != null) throw new AggregateException(errors);
        }
    }
}
