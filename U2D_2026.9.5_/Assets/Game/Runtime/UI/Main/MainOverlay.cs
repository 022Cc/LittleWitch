using System;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.Data.Settings;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using UnityEngine.UI;
using Page = LittleWitch.Game.Core.CoreGameFlow.Page;

namespace LittleWitch.Game.UI.Main
{
    // 暂停菜单、设置、开始新游戏确认与返回过场的统一 uGUI 浮层。
    // 全程使用未缩放时间驱动动画，确保 Time.timeScale == 0 时笔刷与光蝶依然流畅运转。
    public sealed class MainOverlay : MonoBehaviour
    {
        [Serializable]
        internal struct OptionRow
        {
            public RectTransform root;
            public Text label;
            public Shadow labelShadow;
            public Text minusText;
            public Shadow minusShadow;
            public Text plusText;
            public Shadow plusShadow;
            public RectTransform sliderGroup;
            public Image sliderTrack;
            public Image sliderFill;
            public RectTransform sliderThumb;
            public Image sliderThumbImage;
            public Text valueText;
            public Shadow valueShadow;
        }

        [Header("Backdrop & Framing")]
        [SerializeField] CanvasGroup panelGroup;
        [SerializeField] CanvasGroup contentGroup;
        [SerializeField] RawImage vignette;
        [SerializeField] Image solidBackdrop;
        [SerializeField] RawImage settingsFrame;
        [SerializeField] RawImage divider;
        [SerializeField] RawImage dividerBottom;
        [SerializeField] Text title;
        [SerializeField] Text subtitle;
        [SerializeField] Text notice;
        [SerializeField] Text navigation;

        [Header("Selection Brush & Butterfly")]
        [SerializeField] RawImage stroke;
        [SerializeField] RawImage outgoing;
        [SerializeField] RawImage butterfly;

        [Header("Buttons & Settings")]
        [SerializeField] Text[] buttons;
        [SerializeField] Shadow[] buttonShadows;
        [SerializeField] OptionRow[] settingsRows;

        [Header("Returning Curtain")]
        [SerializeField] Image curtain;
        [SerializeField] Text returningText;

        [Header("Palette")]
        [SerializeField] Color cream = new Color32(246, 239, 226, 255);
        [SerializeField] Color ink = new Color32(27, 38, 40, 255);
        [SerializeField] Color noticeNormal = new Color32(214, 207, 194, 214);
        [SerializeField] Color noticeWarn = new Color32(243, 206, 128, 245);
        [SerializeField] Color navColor = new Color32(226, 220, 208, 128);
        [SerializeField] Color sliderTrackLight = new Color32(214, 206, 186, 86);
        [SerializeField] Color sliderFillLight = new Color32(236, 216, 158, 244);
        [SerializeField] Color sliderThumbLight = new Color32(255, 244, 200, 255);
        [SerializeField] Color sliderTrackDark = new Color32(27, 42, 46, 76);
        [SerializeField] Color sliderFillDark = new Color32(27, 46, 50, 238);
        [SerializeField] Color sliderThumbDark = new Color32(24, 42, 46, 255);

        const float Fps = 30f;
        const int EnterFrames = 10, LoopFrames = 120, ExitFrames = 9;
        const float PageFadeDuration = .16f;
        const float ContentFadeDuration = .12f;

        static readonly Vector2 ButtonBrushSize = new(412f, 96f);
        static readonly Vector2 SettingsRowBrushSize = new(576f, 88f);
        static readonly Vector2 SaveButtonBrushSize = new(372f, 90f);
        static readonly Vector2 ButtonButterflyOffset = new(-146f, 22f);
        static readonly Vector2 SettingsButterflyOffset = new(-204f, 22f);
        static readonly Vector2 SaveButterflyOffset = new(-130f, 20f);

        enum Mode { None, Paused, Confirm, Settings, RetryUnload, Returning }

        Mode mode = Mode.None;
        int selected = -1;
        bool interrupted;
        Vector2 start, destination;
        double openedAt, contentEnteredAt, changedAt, butterflyEpoch;
        bool hasEpoch;

        internal bool Ready => panelGroup && contentGroup && vignette && settingsFrame && divider && dividerBottom &&
            title && stroke && outgoing && butterfly && buttons != null && buttons.Length >= 3 &&
            settingsRows != null && settingsRows.Length == MainView.Options.Length &&
            curtain && returningText;

        void OnDisable()
        {
            mode = Mode.None;
            selected = -1;
            hasEpoch = false;
        }

        internal void Present(CoreGameFlow flow, int choice, bool settings, bool saveFailed,
            PromptDevice device, float returningFade)
        {
            double now = Time.unscaledTimeAsDouble;
            if (!hasEpoch)
            {
                butterflyEpoch = now;
                hasEpoch = true;
            }

            Mode next = ResolveMode(flow.Current, settings);
            bool switchedMode = next != mode;
            if (switchedMode)
            {
                if (mode == Mode.None) openedAt = now;
                contentEnteredAt = now;
                selected = -1;
                outgoing.enabled = false;
                mode = next;
            }

            // 返回黑幕独立叠加，保留底层画面自然淡出。
            bool showCurtain = flow.Current == Page.Returning && returningFade > 0f;
            curtain.enabled = showCurtain;
            if (showCurtain) curtain.color = new Color(0f, 0f, 0f, Mathf.Clamp01(returningFade));
            bool showReturningLabel = flow.Current == Page.Returning && returningFade >= .99f;
            returningText.enabled = showReturningLabel;
            if (showReturningLabel)
            {
                float pulse = .78f + .22f * Mathf.Sin((float)(now * 3.2));
                returningText.color = new Color(cream.r, cream.g, cream.b, pulse);
            }

            if (mode == Mode.Returning)
            {
                if (switchedMode && openedAt == now)
                {
                    panelGroup.alpha = 0f;
                    contentGroup.alpha = 0f;
                }
                return;
            }

            float panelAlpha = Mathf.SmoothStep(0f, 1f, (float)((now - openedAt) / PageFadeDuration));
            float contentAlpha = Mathf.SmoothStep(0f, 1f, (float)((now - contentEnteredAt) / ContentFadeDuration));
            panelGroup.alpha = panelAlpha;
            contentGroup.alpha = contentAlpha;

            bool isRetry = mode == Mode.RetryUnload;
            solidBackdrop.enabled = isRetry;
            vignette.enabled = !isRetry;
            if (vignette.enabled)
            {
                FitVignette();
                // 设置页背后保留较柔和的暗化森林背景，突出居中深墨青卡片。
                vignette.color = mode == Mode.Settings ? new Color(1f, 1f, 1f, .55f) : Color.white;
            }
            settingsFrame.enabled = mode == Mode.Settings;
            dividerBottom.enabled = mode == Mode.Settings;

            switch (mode)
            {
                case Mode.Paused:
                    LayoutPaused(flow, choice, device, now, switchedMode);
                    break;
                case Mode.Confirm:
                    LayoutConfirm(flow, choice, device, now, switchedMode);
                    break;
                case Mode.Settings:
                    LayoutSettings(choice, saveFailed, device, now, switchedMode);
                    break;
                case Mode.RetryUnload:
                    LayoutRetryUnload(choice, device, now, switchedMode);
                    break;
            }
        }

        static Mode ResolveMode(Page page, bool settings)
        {
            if (page == Page.Returning) return Mode.Returning;
            if (page == Page.RetryUnload) return Mode.RetryUnload;
            if (settings) return Mode.Settings;
            return page switch
            {
                Page.Paused => Mode.Paused,
                Page.Confirm => Mode.Confirm,
                _ => Mode.None
            };
        }

        void FitVignette()
        {
            // 与 MainHome 一致：按长边铺满任意宽高比，四周暗角始终贴合屏幕边缘。
            float ratio = Mathf.Max(1, Screen.width) * 9f / (Mathf.Max(1, Screen.height) * 16f);
            vignette.rectTransform.localScale = Vector3.one * Mathf.Max(ratio, 1f / ratio);
        }

        void LayoutPaused(CoreGameFlow flow, int choice, PromptDevice device, double now, bool reset)
        {
            SetTitle("游戏暂停", 172f, 48);
            SetDivider(124f, 360f, 14f);
            subtitle.enabled = false;
            SetSettingsRowsVisible(false);

            string leaveLabel = flow.Error != null ? "重试保存并返回"
                : SaveGame.IsDebug ? "返回主菜单" : "保存并返回主菜单";
            SetButton(0, "继续游戏", MainView.Button(Page.Paused, 0), choice == 0);
            SetButton(1, "设置", MainView.Button(Page.Paused, 1), choice == 1);
            SetButton(2, leaveLabel, MainView.Button(Page.Paused, 2), choice == 2);

            string fallback = SaveGame.IsDebug ? "调试局不会写入存档" : "保存返回后，下次从检查点出发";
            SetNotice(MainView.Brief(flow.Error) ?? fallback, -164f, flow.Error != null ? noticeWarn : noticeNormal);
            SetNavigation(MainView.Navigation(device, true), -296f);

            Rect activeRect = MainView.Button(Page.Paused, Mathf.Clamp(choice, 0, 2));
            UpdateSelection(choice, MainView.CanvasPosition(activeRect), ButtonBrushSize, ButtonButterflyOffset, now, reset);
        }

        void LayoutConfirm(CoreGameFlow flow, int choice, PromptDevice device, double now, bool reset)
        {
            SetTitle("开始新游戏？", 160f, 46);
            SetDivider(112f, 340f, 14f);
            SetSettingsRowsVisible(false);

            string warn = MainView.Brief(flow.SaveWarning) ?? "新进度保存后将覆盖原存档。";
            subtitle.enabled = true;
            subtitle.text = warn;
            subtitle.fontSize = flow.SaveWarning == null ? 21 : 18;
            subtitle.color = noticeWarn;
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, 62f);

            SetButton(0, "取消", MainView.Button(Page.Confirm, 0), choice == 0);
            SetButton(1, "确认新游戏", MainView.Button(Page.Confirm, 1), choice == 1);
            buttons[2].gameObject.SetActive(false);

            notice.enabled = false;
            SetNavigation(MainView.Navigation(device, true), -296f);

            Rect activeRect = MainView.Button(Page.Confirm, Mathf.Clamp(choice, 0, 1));
            UpdateSelection(choice, MainView.CanvasPosition(activeRect), ButtonBrushSize, ButtonButterflyOffset, now, reset);
        }

        void LayoutSettings(int choice, bool saveFailed, PromptDevice device, double now, bool reset)
        {
            SetTitle("设置", 172f, 46);
            SetDivider(124f, 396f, 10f);
            dividerBottom.rectTransform.anchoredPosition = new Vector2(0f, -132f);
            dividerBottom.rectTransform.sizeDelta = new Vector2(396f, 10f);
            subtitle.enabled = false;
            SetSettingsRowsVisible(true);

            var prefs = SettingsStore.Current;
            int count = MainView.Options.Length;
            for (int i = 0; i < count; i++)
            {
                var item = (SettingsStore.Item)i;
                PresentSettingsRow(i, MainView.Options[i], prefs[item], choice == i);
            }

            // 复用 buttons[0] 作为底部「保存并返回」/「重试保存」按钮。
            SetButton(0, saveFailed ? "重试保存" : "保存并返回", MainView.Option(count), choice == count);
            buttons[1].gameObject.SetActive(false);
            buttons[2].gameObject.SetActive(false);

            if (saveFailed)
                SetNotice("设置未保存，可重试或按返回暂时使用", -222f, noticeWarn);
            else
                notice.enabled = false;
            SetNavigation("← → 调整     " + MainView.Navigation(device, true), -298f);

            bool onSave = choice == count;
            Rect activeRect = MainView.Option(Mathf.Clamp(choice, 0, count));
            Vector2 brushSize = onSave ? SaveButtonBrushSize : SettingsRowBrushSize;
            Vector2 butterflyOffset = onSave ? SaveButterflyOffset : SettingsButterflyOffset;
            UpdateSelection(choice, MainView.CanvasPosition(activeRect), brushSize, butterflyOffset, now, reset);
        }

        void LayoutRetryUnload(int choice, PromptDevice device, double now, bool reset)
        {
            SetTitle("返回受阻", 148f, 46);
            SetDivider(100f, 320f, 14f);
            SetSettingsRowsVisible(false);

            subtitle.enabled = true;
            subtitle.text = "地图未能卸载，请重试";
            subtitle.fontSize = 21;
            subtitle.color = noticeNormal;
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, 46f);

            SetButton(0, "重试返回", MainView.Button(Page.RetryUnload, 0), true);
            buttons[1].gameObject.SetActive(false);
            buttons[2].gameObject.SetActive(false);

            notice.enabled = false;
            SetNavigation(MainView.Navigation(device, false), -296f);

            Rect activeRect = MainView.Button(Page.RetryUnload, 0);
            UpdateSelection(0, MainView.CanvasPosition(activeRect), ButtonBrushSize, ButtonButterflyOffset, now, reset);
        }

        void SetTitle(string text, float y, int size)
        {
            title.text = text;
            title.fontSize = size;
            title.rectTransform.anchoredPosition = new Vector2(0f, y);
        }

        void SetDivider(float y, float width, float height)
        {
            divider.rectTransform.anchoredPosition = new Vector2(0f, y);
            divider.rectTransform.sizeDelta = new Vector2(width, height);
        }

        void SetNotice(string text, float y, Color color)
        {
            notice.enabled = !string.IsNullOrEmpty(text);
            notice.text = text;
            notice.color = color;
            notice.rectTransform.anchoredPosition = new Vector2(0f, y);
        }

        void SetNavigation(string text, float y)
        {
            navigation.enabled = !string.IsNullOrEmpty(text);
            navigation.text = text;
            navigation.color = navColor;
            navigation.rectTransform.anchoredPosition = new Vector2(0f, y);
        }

        void SetButton(int index, string text, Rect designRect, bool active)
        {
            var caption = buttons[index];
            caption.gameObject.SetActive(true);
            caption.text = text;
            caption.color = active ? ink : cream;
            caption.rectTransform.anchoredPosition = MainView.CanvasPosition(designRect);
            caption.rectTransform.sizeDelta = designRect.size;
            if (buttonShadows != null && index < buttonShadows.Length && buttonShadows[index])
                buttonShadows[index].enabled = !active;
        }

        void SetSettingsRowsVisible(bool visible)
        {
            for (int i = 0; i < settingsRows.Length; i++)
                settingsRows[i].root.gameObject.SetActive(visible);
        }

        void PresentSettingsRow(int index, string caption, int value, bool active)
        {
            ref var row = ref settingsRows[index];
            Rect designRect = MainView.Option(index);
            row.root.anchoredPosition = MainView.CanvasPosition(designRect);
            row.root.sizeDelta = designRect.size;

            Color primary = active ? ink : cream;
            row.label.text = caption;
            row.label.color = primary;
            if (row.labelShadow) row.labelShadow.enabled = !active;

            row.minusText.color = primary;
            row.plusText.color = primary;
            if (row.minusShadow) row.minusShadow.enabled = !active;
            if (row.plusShadow) row.plusShadow.enabled = !active;

            float ratio = Mathf.Clamp01(value / 100f);
            row.sliderTrack.color = active ? sliderTrackDark : sliderTrackLight;
            row.sliderFill.color = active ? sliderFillDark : sliderFillLight;
            row.sliderFill.fillAmount = ratio;
            row.sliderThumbImage.color = active ? sliderThumbDark : sliderThumbLight;

            float trackWidth = row.sliderGroup.sizeDelta.x;
            row.sliderThumb.anchoredPosition = new Vector2((ratio - .5f) * trackWidth, 0f);
            row.valueText.text = value + "%";
            row.valueText.color = primary;
            if (row.valueShadow) row.valueShadow.enabled = !active;
        }

        void UpdateSelection(int choice, Vector2 center, Vector2 brushSize, Vector2 butterflyOffset, double now, bool reset)
        {
            bool layout = reset || selected < 0;
            if (layout || selected != choice)
            {
                outgoing.enabled = !layout;
                if (!layout)
                {
                    outgoing.rectTransform.anchoredPosition = stroke.rectTransform.anchoredPosition;
                    outgoing.rectTransform.sizeDelta = stroke.rectTransform.sizeDelta;
                    outgoing.uvRect = stroke.uvRect;
                    interrupted = (now - changedAt) * Fps < EnterFrames;
                }
                selected = choice;
                changedAt = now;
                stroke.rectTransform.anchoredPosition = center + new Vector2(4f, -1f);
                stroke.rectTransform.sizeDelta = brushSize;
                destination = center + butterflyOffset;
                start = layout ? destination : butterfly.rectTransform.anchoredPosition;
            }

            AnimateBrushAndButterfly(now);
        }

        void AnimateBrushAndButterfly(double now)
        {
            float elapsed = (float)((now - changedAt) * Fps);
            int frame = Mathf.Max(0, (int)elapsed);

            if (outgoing.enabled)
            {
                outgoing.enabled = frame < (interrupted ? 4 : ExitFrames);
                if (interrupted)
                    outgoing.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - elapsed / 4f));
                else if (outgoing.enabled)
                {
                    outgoing.color = Color.white;
                    outgoing.uvRect = Cell(EnterFrames + LoopFrames + frame, 7, 20);
                }
            }

            int brush = frame < EnterFrames ? frame : EnterFrames + (frame - EnterFrames) % LoopFrames;
            stroke.uvRect = Cell(brush, 7, 20);
            butterfly.uvRect = Cell((int)((now - butterflyEpoch) * Fps) % 240, 16, 15);

            float t = Mathf.SmoothStep(0f, 1f, elapsed / EnterFrames);
            Vector2 p = Vector2.Lerp(start, destination, t);
            float arc = Mathf.Min(22f, Mathf.Abs(start.y - destination.y) * .3f);
            p.x -= Mathf.Max(0f, arc + start.x - destination.x) * 4f * t * (1f - t);
            // 停驻后保持轻柔悬浮感，即使在 TimeScale == 0 的暂停状态下也有灵动呼吸。
            float hover = Mathf.Sin((float)((now - butterflyEpoch) * 2.4)) * 2.4f * t;
            p.y += hover;
            butterfly.rectTransform.anchoredPosition = p;
        }

        static Rect Cell(int frame, int columns, int rows) =>
            new Rect((frame % columns) / (float)columns, 1f - (frame / columns + 1f) / rows, 1f / columns, 1f / rows);
    }
}
