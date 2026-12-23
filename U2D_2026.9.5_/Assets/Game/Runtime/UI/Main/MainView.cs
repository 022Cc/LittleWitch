using System;
using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.Data.Settings;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using Page = LittleWitch.Game.Core.CoreGameFlow.Page;

namespace LittleWitch.Game.UI.Main
{
    internal sealed class MainView : IDisposable
    {
        readonly Texture2D cover;
        readonly Font text, title;
        GUIStyle label;
        static readonly Color Gold = new Color32(248, 199, 116, 255);
        static readonly Color Cream = new Color32(255, 243, 212, 255);
        static readonly Color Ink = new Color32(18, 24, 51, 255);
        static readonly Color Plum = new Color32(54, 36, 76, 253);
        static float Scale => Mathf.Min(Screen.width / 1280f, Screen.height / 720f);

        internal MainView(Texture2D cover)
        {
            this.cover = cover;
            text = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial" }, 28);
            title = Font.CreateDynamicFontFromOSFont(new[] { "KaiTi", "STKaiti", "SimSun", "Microsoft YaHei", "PingFang SC", "Noto Serif CJK SC" }, 90);
        }

        static readonly string[] Options = { "总音量", "音乐", "音效", "路线提示", "按键提示" };

        internal static int Count(CoreGameFlow flow, bool settings) => settings ? Options.Length + 1 : flow.Current switch
        {
            Page.Menu => flow.HasSave ? 3 : 2,
            Page.Paused => 3,
            Page.Confirm => 2,
            Page.RetryUnload => 1,
            _ => 0
        };

        static Rect Button(Page page, int i) => page switch
        {
            Page.Paused => new Rect(474, 274 + 75 * i, 332, 58),
            Page.Confirm => new Rect(474, 344 + 74 * i, 332, 56),
            _ => new Rect(237, 402 + 70 * i, 296, 58)
        };

        static Rect Option(int i) => i == Options.Length ? new Rect(492, 506, 296, 54) :
            new Rect(398, 193 + 59 * i, 484, 51);

        internal static int Hit(CoreGameFlow flow, bool settings, Vector2 cursor, int width, int height, out int side)
        {
            side = 0;
            float scale = Mathf.Min(width / 1280f, height / 720f);
            if (scale <= 0) return -1;
            var p = new Vector2(640, 360) + new Vector2(cursor.x - width * .5f, height * .5f - cursor.y) / scale;
            for (int i = 0; i < Count(flow, settings); i++)
            {
                Rect rect = settings ? Option(i) : Button(flow.Current, i);
                if (!rect.Contains(p)) continue;
                if (settings && i < Options.Length && p.x >= 565) side = p.x < 720 ? -1 : 1;
                return i;
            }
            return -1;
        }

        internal void Draw(CoreGameFlow flow, int choice, bool settings, bool failed, PromptDevice device, float fade)
        {
            float s = Scale;
            if (s <= 0) return;
            int depth = GUI.depth;
            var prev = GUI.matrix;
            var old = GUI.color;
            try
            {
                GUI.depth = -100;
                GUI.color = Color.white;
                GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width * .5f - 640 * s, Screen.height * .5f - 360 * s),
                    Quaternion.identity, new Vector3(s, s, 1));
                var screen = new Rect(0, 0, Screen.width / s, Screen.height / s) { center = new Vector2(640, 360) };
                label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(), wordWrap = false };
                if (flow.Current != Page.Paused && flow.Current != Page.Playing && flow.Current != Page.Returning)
                    Cover(screen, flow, choice, settings, device);
                if (settings) Settings(screen, choice, failed, device);
                else if (flow.Current == Page.Paused) Pause(screen, flow, choice, device);
                else if (flow.Current == Page.Confirm) Confirm(screen, choice, flow.SaveWarning);
                if (fade > 0) Box(screen, new Color(.035f, .045f, .1f, fade));
                if (flow.Current == Page.Returning && fade >= 1) Text(640, 360, "正在返回主菜单…", 23, Cream);
            }
            finally { GUI.matrix = prev; GUI.depth = depth; GUI.color = old; }
        }

        void Cover(Rect screen, CoreGameFlow flow, int choice, bool settings, PromptDevice device)
        {
            GUI.DrawTexture(screen, cover, ScaleMode.ScaleAndCrop);
            const float x = 385;
            if (settings || flow.Current == Page.Confirm) return;
            if (flow.Current == Page.Loading)
            {
                Text(x, 411, "正在进入地图…", 24, Ink);
                Box(new Rect(x - 148, 449, 296, 5), Ink);
                float progress = flow.Progress;
                Box(new Rect(x - 148, 449, 296 * progress, 5), Gold);
                Star(new Vector2(x - 148 + 296 * progress, 451), 9, Cream);
                return;
            }
            if (flow.Current == Page.RetryUnload)
            {
                DrawButton(Button(Page.RetryUnload, 0), "重试返回", true);
                Text(x, 501, "地图未能卸载，请重试", 18, Ink);
                return;
            }
            int row = 0;
            if (flow.HasSave) DrawButton(Button(Page.Menu, row++), "继续游戏", choice == 0);
            DrawButton(Button(Page.Menu, row), "新游戏", choice == row);
            DrawButton(Button(Page.Menu, row + 1), "设置", choice == row + 1);
            if (flow.LoadFailed && flow.Error != null)
            {
                string[] detail = flow.Error.Split(new[] { '：', '·' }, 3);
                Text(x, 574 + row * 70, Brief(detail[0]) + "，请重试", 17, Ink);
                if (detail.Length > 1) Text(x, 599 + row * 70, detail[1].Trim(), 15, Ink);
                return;
            }
            string error = flow.Error ?? flow.SaveWarning;
            Text(x, 574 + row * 70, Brief(error) ?? Navigation(device, false), 17, Ink);
        }

        static string Brief(string message) => message?.Length > 28 ? message.Substring(0, 27) + "…" : message;

        static string Navigation(PromptDevice device, bool back)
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

        void Panel(Rect screen, string caption, float top, float width, float bottom)
        {
            Box(screen, new Color(.025f, .032f, .1f, .69f));
            Box(new Rect(640 - width / 2, top, width, bottom - top), Gold);
            Box(new Rect(642 - width / 2, top + 2, width - 4, bottom - top - 4), Ink);
            Text(640, top + 53, caption, 43, Cream, true);
            Rule(640, top + 99, 145);
        }

        void Confirm(Rect screen, int choice, string warning)
        {
            Panel(screen, "开始新游戏？", 156, 540, 520);
            Text(640, 298, Brief(warning) ?? "新进度保存后将覆盖原存档。", warning == null ? 22 : 17, Gold);
            DrawButton(Button(Page.Confirm, 0), "取消", choice == 0);
            DrawButton(Button(Page.Confirm, 1), "确认新游戏", choice == 1);
        }

        void Pause(Rect screen, CoreGameFlow flow, int choice, PromptDevice device)
        {
            Panel(screen, "游戏暂停", 132, 530, 596);
            DrawButton(Button(Page.Paused, 0), "继续游戏", choice == 0);
            DrawButton(Button(Page.Paused, 1), "设置", choice == 1);
            DrawButton(Button(Page.Paused, 2), flow.Error != null ? "重试保存并返回" :
                SaveGame.IsDebug ? "返回主菜单" : "保存并返回主菜单", choice == 2);
            string notice = SaveGame.IsDebug ? "调试局不会写入存档" : "保存返回后，下次从检查点出发";
            Text(640, 520, Brief(flow.Error) ?? notice, 17, Gold);
            Text(640, 556, Navigation(device, true), 16, Cream);
        }

        void Settings(Rect screen, int choice, bool failed, PromptDevice device)
        {
            Panel(screen, "设置", 64, 562, 646);
            for (int i = 0; i < Options.Length; i++)
            {
                var item = (SettingsStore.Item)i;
                Rect rect = Option(i);
                float y = rect.center.y;
                bool active = i == choice;
                var color = active ? Ink : Cream;
                Box(rect, active ? Cream : Plum);
                Text(480, y, Options[i], 21, color);
                int value = SettingsStore.Current[item];
                bool volume = SettingsStore.Maximum(item) > 1;
                if (volume)
                {
                    Box(new Rect(647, y + 13, 146, 3), new Color(.52f, .45f, .54f));
                    Box(new Rect(647, y + 13, 1.46f * value, 3), active ? Plum : Gold);
                }
                Text(600, y, volume ? "−" : "‹", 26, color);
                Text(720, volume ? y - 5 : y, volume ? value + "%" : value == 1 ? "开启" : "关闭", 19, color);
                Text(840, y, volume ? "+" : "›", 26, color);
            }
            DrawButton(Option(Options.Length), failed ? "重试保存" : "保存并返回", choice == Options.Length);
            Text(640, 599, failed ? "设置未保存，可重试或按返回暂时使用" :
                "← → 调整     " + Navigation(device, true), 16, failed ? Gold : Cream);
        }

        void DrawButton(Rect r, string caption, bool selected)
        {
            Box(r, Gold);
            Box(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), selected ? Cream : Plum);
            if (selected)
            {
                Star(new Vector2(r.x + 31, r.center.y), 10, Plum);
                Star(new Vector2(r.xMax - 31, r.center.y), 10, Plum);
            }
            Text(r.center.x, r.center.y - 1, caption, 25, selected ? Ink : Cream);
        }

        void Text(float x, float y, string message, int size, Color color, bool heading = false)
        {
            label.font = heading ? title : text;
            label.fontSize = size;
            label.fontStyle = heading ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = color;
            GUI.Label(new Rect(x - 270, y - size, 540, 2 * size), message, label);
        }

        static void Rule(float x, float y, float span)
        {
            Box(new Rect(x - span, y, span - 19, 1), Gold);
            Box(new Rect(x + 19, y, span - 19, 1), Gold);
            Star(new Vector2(x, y), 11, Gold);
        }

        static void Star(Vector2 p, float r, Color color)
        {
            Box(new Rect(p.x - r, p.y - 1, r * 2, 2), color);
            Box(new Rect(p.x - 1, p.y - r, 2, r * 2), color);
            Box(new Rect(p.x - r * .29f, p.y - r * .29f, r * .58f, r * .58f), color);
        }

        static void Box(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(text);
            UnityEngine.Object.Destroy(title);
        }
    }
}
