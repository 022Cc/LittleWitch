using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Settings;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using Page = LittleWitch.Game.Core.CoreGameFlow.Page;

namespace LittleWitch.Game.UI.Main
{
    // 菜单共用设计坐标（1280×720 Expand）、鼠标命中与文案格式化。
    internal static class MainView
    {
        internal static readonly string[] Options = { "总音量", "音乐", "音效" };

        // 1280×720 设计坐标下的设置滑块轨道区间（左端、右端）。
        internal const float SliderMinX = 646f;
        internal const float SliderMaxX = 796f;
        internal const float SettingsControlMinX = 565f;

        internal static int Count(CoreGameFlow flow, bool settings) => settings ? Options.Length + 1 : flow.Current switch
        {
            Page.Menu => flow.HasSave ? 4 : 3,
            Page.Paused => 3,
            Page.Confirm => 2,
            Page.RetryUnload => 1,
            _ => 0
        };

        // 以菜单组自身为原点，水平锚点按实际屏宽定位，间距使用 CanvasScaler 的 Expand 比例。
        internal const float MenuAnchor = .74f;
        internal static Rect MenuRow(int i, bool hasSave) =>
            new Rect(-160, (hasSave ? 301 : 336) + 70 * i, 320, 68);

        internal static Rect Button(Page page, int i) => page switch
        {
            Page.Paused => new Rect(440, 274 + 75 * i, 400, 58),
            Page.Confirm => new Rect(440, 344 + 74 * i, 400, 56),
            Page.RetryUnload => new Rect(440, 384 + 70 * i, 400, 58),
            _ => new Rect(440, 344 + 74 * i, 400, 58)
        };

        internal static Rect Option(int i) => i == Options.Length
            ? new Rect(460, 514, 360, 56)
            : new Rect(392, 262 + 68 * i, 496, 60);

        internal static Vector2 DesignPoint(Vector2 cursor, int width, int height)
        {
            float scale = Mathf.Min(width / 1280f, height / 720f);
            if (scale <= 0) return new Vector2(-1, -1);
            return new Vector2(640, 360) + new Vector2(cursor.x - width * .5f, height * .5f - cursor.y) / scale;
        }

        internal static int Hit(CoreGameFlow flow, bool settings, Vector2 cursor, int width, int height, out int side)
        {
            side = 0;
            float scale = Mathf.Min(width / 1280f, height / 720f);
            if (scale <= 0) return -1;
            var p = new Vector2(640, 360) + new Vector2(cursor.x - width * .5f, height * .5f - cursor.y) / scale;
            if (flow.Current == Page.Menu && !settings) p.x = (cursor.x - width * MenuAnchor) / scale;
            for (int i = 0; i < Count(flow, settings); i++)
            {
                Rect rect = settings ? Option(i) : flow.Current == Page.Menu ? MenuRow(i, flow.HasSave) : Button(flow.Current, i);
                if (!rect.Contains(p)) continue;
                if (settings && i < Options.Length && p.x >= SettingsControlMinX)
                    side = p.x < (SliderMinX + SliderMaxX) * .5f ? -1 : 1;
                return i;
            }
            return -1;
        }

        // 命中设置页音量滑块轨道时直接换算 0..100（步进 5），点两侧 −/+ 仍按 ±5 步进。
        internal static bool TryHitSlider(Vector2 cursor, int width, int height, int row, bool includeOutsideTrack, out int value)
        {
            value = 0;
            if (row < 0 || row >= Options.Length || SettingsStore.Maximum((SettingsStore.Item)row) <= 1) return false;
            float scale = Mathf.Min(width / 1280f, height / 720f);
            if (scale <= 0) return false;
            var p = DesignPoint(cursor, width, height);
            if (!includeOutsideTrack)
            {
                Rect rect = Option(row);
                if (!rect.Contains(p) || p.x < SliderMinX - 6f || p.x > SliderMaxX + 6f) return false;
            }
            float t = Mathf.Clamp01((p.x - SliderMinX) / (SliderMaxX - SliderMinX));
            value = Mathf.RoundToInt(t * 20f) * 5;
            return true;
        }

        internal static string MenuHint(CoreGameFlow flow, PromptDevice device)
        {
            if (flow.LoadFailed && flow.Error != null)
            {
                string[] detail = flow.Error.Split(new[] { '：', '·' }, 3);
                return Brief(detail[0]) + "，请重试" + (detail.Length > 1 ? "\n" + Brief(detail[1].Trim()) : "");
            }
            string error = flow.Error ?? flow.SaveWarning;
            return Brief(error) ?? string.Empty;
        }

        internal static string Brief(string message) =>
            message?.Length > 28 ? message.Substring(0, 27) + "…" : message;

        internal static string Navigation(PromptDevice device, bool back)
        {
            string confirm = device switch
            {
                PromptDevice.PlayStation => "× 确认",
                PromptDevice.Gamepad => "A 确认",
                _ => "回车 确认"
            };
            string cancel = device switch
            {
                PromptDevice.PlayStation => "○ 返回",
                PromptDevice.Gamepad => "B 返回",
                _ => "Esc 返回"
            };
            return "↑ ↓ 选择     " + confirm + (back ? "     " + cancel : "");
        }

        internal static Vector2 CanvasPosition(Rect designRect) =>
            new Vector2(designRect.center.x - 640f, 360f - designRect.center.y);
    }
}
