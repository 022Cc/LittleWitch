using LittleWitch.Framework;
using LittleWitch.Game.Config;
using LittleWitch.Game.Save;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game
{
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class GameEntry : MonoBehaviour
    {
        public static GameEntry Current { get; private set; }
        public SceneClock Clock { get; private set; }
        public GameServices Services { get; private set; }
        internal CoreSession Session { get; private set; }

        // 主角 Awake 早于 AfterSceneLoad。两处装配共用本轮第一次读取的值副本。
        static ConfigPlayer.Values? playerSettings;
        internal static ConfigPlayer.Values PlayerSettings => playerSettings ??= ConfigPlayer.Load();

        ModuleHost host;
        EventChannel<string> sceneEntered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            // 关闭 Domain Reload 时，上一轮的静态字段仍可能存在。
            if (Current != null) Current.StopSession();
            SaveGame.Reset();
            Current = null;
            playerSettings = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Current == null)
                new GameObject("[LittleWitch]").AddComponent<GameEntry>();
        }

        void OnEnable()
        {
            if (Current != null && Current != this)
            {
                Destroy(this);
                return;
            }

            DontDestroyOnLoad(gameObject);
            Current = this;
            try
            {
                Session = new CoreSession(PlayerSettings);
                host = new ModuleHost();
                sceneEntered = new EventChannel<string>();
                Clock = new SceneClock(sceneEntered);
                host.Register(Clock);
                Services = new GameServices(gameObject);
                host.Register(Services);
                host.Initialize();

                SceneManager.activeSceneChanged += OnSceneChanged;
                sceneEntered.Publish(SceneManager.GetActiveScene().name);
            }
            catch
            {
                enabled = false;
                throw;
            }
        }

        void OnSceneChanged(Scene previous, Scene next)
        {
            sceneEntered.Publish(next.name);
            Services.SceneChanged();
        }

        void Update()
        {
            try { host.Tick(Time.deltaTime, Time.unscaledDeltaTime); }
            catch
            {
                enabled = false;
                throw;
            }
        }

        void OnDisable() => StopSession();

        void StopSession()
        {
            if (Current != this) return;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            Current = null;
            Session?.Reset();
            SaveGame.Reset();
            Session = null;
            playerSettings = null;
            Clock = null;
            Services = null;
            sceneEntered = null;
            var closing = host;
            host = null;
            closing?.Dispose();
        }
    }
}
