using System;
using LittleWitch.Framework;
using LittleWitch.Game.Entity.Interaction;
using LittleWitch.Game.Manager.Event;
using LittleWitch.Game.UI.Ability;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.UI.Main;
using LittleWitch.Game.UI.Prompt;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LittleWitch.Game.Manager.UI
{
    // 模态面板使用返回栈，交互提示独立复用。只释放本管理器创建的实例。
    internal sealed class UIManager : IDisposable
    {
        readonly PanelStack<GameObject> stack;
        readonly ResourceCache<Object> resources;
        readonly IDisposable acquired;
        GameObject modal;
        MainHome home;
        MainLoading loading;
        MainOverlay overlay;
        ResourceRequest loadingPrefab;
        HUDHealth health;
        bool healthUnavailable;
        PromptView prompt;
        bool promptUnavailable;
        float previousScale;
        bool previousAudio, disposed;
        int closedFrame = -1;

        public UIManager(EventManager events, PanelStack<GameObject> stack, ResourceCache<Object> resources)
        {
            this.stack = stack;
            this.resources = resources;
            acquired = events.Subscribe(OnAbilityAcquired);
        }

        public bool Blocking => modal || closedFrame == Time.frameCount;

        // 主页由 Main 的流程控制，不占用游戏内的模态返回栈。
        internal MainHome ShowHome()
        {
            if (!home)
            {
                var prefab = resources.Load<GameObject>("Main/MainHome");
                home = Object.Instantiate(prefab.GetComponent<MainHome>());
            }
            if (!home.gameObject.activeSelf) home.gameObject.SetActive(true);
            return home;
        }

        internal void HideHome()
        {
            if (home && home.gameObject.activeSelf) home.gameObject.SetActive(false);
        }

        // 首屏提交后再请求。材质和三张贴图由 prefab 直接引用，随它一起异步读入。
        // 不注册完成回调，退出 Main 后不会从已释放的管理器创建面板。
        internal void PrepareLoading()
        {
            if (disposed || loading) return;
            loadingPrefab ??= UnityEngine.Resources.LoadAsync<GameObject>("Main/MainLoading");
            if (!loadingPrefab.isDone) return;
            var prefab = loadingPrefab.asset as GameObject;
            if (!prefab) return;
            loading = Object.Instantiate(prefab.GetComponent<MainLoading>());
            loading.gameObject.SetActive(false);
            loadingPrefab = null;
        }

        // 从 Main 创建，须跨越 World 激活时的 Clear，直至原有的入场淡入结束。
        internal MainLoading ShowLoading()
        {
            if (!loading)
            {
                var prefab = loadingPrefab?.asset as GameObject ?? resources.Load<GameObject>("Main/MainLoading");
                loadingPrefab = null;
                loading = Object.Instantiate(prefab.GetComponent<MainLoading>());
            }
            if (!loading.gameObject.activeSelf) loading.gameObject.SetActive(true);
            return loading;
        }

        internal bool LoadingPrepared => loading;
        internal bool LoadingVisible => loading && loading.isActiveAndEnabled;

        internal void HideLoading()
        {
            if (loading && loading.gameObject.activeSelf) loading.gameObject.SetActive(false);
        }

        // 暂停/设置/确认/返回浮层跨越区域卸载，不随场景切换销毁，仅在会话结束时释放。
        internal MainOverlay ShowOverlay()
        {
            if (disposed) return null;
            if (!overlay)
            {
                var prefab = resources.Load<GameObject>("Main/MainOverlay");
                if (!prefab || !prefab.TryGetComponent<MainOverlay>(out var view) || !view.Ready)
                {
                    Debug.LogWarning("菜单浮层预制体或引用不完整。");
                    return null;
                }
                overlay = Object.Instantiate(view);
                if (Application.isPlaying) Object.DontDestroyOnLoad(overlay.gameObject);
            }
            if (!overlay.gameObject.activeSelf) overlay.gameObject.SetActive(true);
            return overlay;
        }

        internal void HideOverlay()
        {
            if (overlay && overlay.gameObject.activeSelf) overlay.gameObject.SetActive(false);
        }

        void ReleaseHome()
        {
            HideHome();
            if (home) Object.Destroy(home.gameObject);
            home = null;
        }

        // 生命栏与交互提示一样由当前场景复用，不参与返回栈或输入互斥。
        internal void PresentHealth(int current, int maximum)
        {
            if (disposed || healthUnavailable) return;
            if (!health)
            {
                var prefab = resources.Load<GameObject>("HUD/Health");
                if (!prefab || !prefab.TryGetComponent<HUDHealth>(out var view) || !view.Ready)
                {
                    healthUnavailable = true;
                    Debug.LogWarning("生命栏预制体或引用不完整。");
                    return;
                }
                health = Object.Instantiate(view);
            }
            if (!health.gameObject.activeSelf) health.gameObject.SetActive(true);
            health.Present(current, maximum);
        }

        internal void HideHealth()
        {
            if (health && health.gameObject.activeSelf) health.gameObject.SetActive(false);
        }

        void ReleaseHealth()
        {
            HideHealth();
            if (health) Object.Destroy(health.gameObject);
            health = null;
            healthUnavailable = false;
        }

        // 提示不入返回栈。第一次可见时才实例化，离开交互区只隐藏。
        internal void PresentPrompt(in InteractionPrompt state)
        {
            if (disposed || state.Alpha <= 0 || Blocking || stack.Top)
            {
                HidePrompt();
                return;
            }
            if (!prompt)
            {
                if (promptUnavailable) return;
                var prefab = resources.Load<GameObject>("InteractionPrompt/InteractionPrompt");
                if (!prefab || !prefab.TryGetComponent<PromptView>(out var view) || !view.Ready)
                {
                    promptUnavailable = true;
                    Debug.LogWarning("交互提示预制体或引用不完整，跳过显示。");
                    return;
                }
                prompt = Object.Instantiate(view);
            }
            if (!prompt.gameObject.activeSelf) prompt.gameObject.SetActive(true);
            prompt.Present(state);
        }

        internal void HidePrompt()
        {
            if (prompt && prompt.gameObject.activeSelf) prompt.gameObject.SetActive(false);
        }

        void ReleasePrompt()
        {
            HidePrompt();
            if (prompt) Object.Destroy(prompt.gameObject);
            prompt = null;
            promptUnavailable = false;
        }

        void OnAbilityAcquired(AbilityAcquired message) => Show(message.Id);

        public bool Show(AbilityId id)
        {
            if (disposed || Blocking) return false;
            return Show(resources.Load<AbilityNoticeConfig>($"Ability/{id}"));
        }

        public bool Show(AbilityNoticeConfig config)
        {
            if (disposed || Blocking) return false;
            var prefab = resources.Load<GameObject>("Ability/AbilityNotice");
            if (!config || !config.icon || string.IsNullOrWhiteSpace(config.abilityName) || !prefab ||
                !prefab.TryGetComponent<AbilityNotice>(out var notice) || !notice.enabled ||
                !prefab.TryGetComponent<AbilityView>(out var view) || !view.Ready ||
                !prefab.TryGetComponent<Canvas>(out var layer) || !layer.enabled)
            {
                Debug.LogWarning("能力获得界面或配置不完整，已跳过显示。");
                return false;
            }

            var root = Object.Instantiate(prefab);
            try
            {
                root.SetActive(false);
                var canvas = root.GetComponent<Canvas>();
                var previous = stack.Top;
                if (previous && previous.TryGetComponent<Canvas>(out var below))
                    canvas.sortingOrder = Math.Max(canvas.sortingOrder, below.sortingOrder + 1);
                root.GetComponent<AbilityNotice>().Bind(config, this);
                previousScale = Time.timeScale;
                previousAudio = AudioListener.pause;
                modal = root;
                Time.timeScale = 0;
                AudioListener.pause = true;
                if (stack.Open(root))
                {
                    HidePrompt();
                    return true;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            if (modal == root) CloseModal();
            else Object.Destroy(root);
            return false;
        }

        public bool Back() => !disposed && stack.Back();

        public void CloseModal()
        {
            if (!modal) return;
            var panel = modal;
            stack.Close(panel);
            Release(panel);
        }

        // PanelStack.Open 暂时遮住旧顶层时，旧面板仍是 Top。返回或清空则已出栈。
        internal void Hidden(GameObject panel)
        {
            if (stack.Top != panel) Release(panel);
        }

        internal void Destroyed(GameObject panel)
        {
            if (!ReferenceEquals(modal, panel)) return;
            stack.Close(panel);
            Restore();
        }

        void Release(GameObject panel)
        {
            if (!ReferenceEquals(modal, panel)) return;
            Restore();
            Object.Destroy(panel);
        }

        void Restore()
        {
            modal = null;
            closedFrame = Time.frameCount;
            Time.timeScale = previousScale;
            AudioListener.pause = previousAudio;
        }

        internal void Clear()
        {
            ReleaseHome();
            ReleaseHealth();
            ReleasePrompt();
            stack.Clear();
            if (modal) Release(modal);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            acquired.Dispose();
            HideLoading();
            loadingPrefab = null;
            if (loading) Object.Destroy(loading.gameObject);
            loading = null;
            HideOverlay();
            if (overlay) Object.Destroy(overlay.gameObject);
            overlay = null;
            ReleaseHome();
            ReleaseHealth();
            ReleasePrompt();
            CloseModal();
        }
    }
}
