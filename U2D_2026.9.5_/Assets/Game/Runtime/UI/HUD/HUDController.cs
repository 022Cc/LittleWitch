using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Data.Settings;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.City;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;
using static LittleWitch.Game.UI.UIOverlay;
using static LittleWitch.Game.World.Region.Forest.ForestUpper;

namespace LittleWitch.Game.UI.HUD
{
    internal sealed class HUDController
    {
        readonly UIOverlay overlay;
        readonly RoomTracker rooms;
        readonly Camera sceneCamera;
        readonly PlayerController player;
        readonly ModelPlayer abilities;
        readonly bool hasMenu;
        (PromptDevice, bool, bool, bool, bool) controlState;
        string controlText;
        ForestUpper upper;
        CityController city;
        internal WorldAreas Areas { private get; set; }
        bool hints = true, guide;
        bool branches, hasDash, finished;
        float messageUntil, respawnUntil;
        string message;
        int Room => rooms.Room;
        Vector2 MapPosition => rooms.MapPosition;
        public bool Guide => guide;
        public HUDController(UIOverlay overlay, RoomTracker rooms, Camera camera, PlayerController player)
        {
            this.overlay = overlay;
            this.rooms = rooms;
            sceneCamera = camera;
            this.player = player;
            abilities = CoreEntry.Current.Session.Player;
            hasMenu = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/Main.unity").isLoaded;
        }

        public void Attach(ForestUpper upper, CityController city, bool branches)
        {
            this.upper = upper;
            this.city = city;
            this.branches = branches;
        }

        public void ReadShortcuts()
        {
            if (player.Input.HintsPressed) hints = !hints;
            if (player.Input.DebugPressed) { guide = !guide; Tell(guide ? (upper != null && Room >= 8 ? "显示起跳处和落点" : "原路回桥    按 1 到 15 的顺序跳") : "已隐藏落点"); }
        }

        public void Tell(string text, float duration = 1.6f)
        {
            message = text;
            messageUntil = Time.time + duration;
        }

        internal void Respawn()
        {
            respawnUntil = Time.unscaledTime + .36f;
            Tell("回到存档处");
        }

        static readonly string[] Names = { "出生点", "休息点", "断桥左侧", "桥下通道", "去学冲刺", "学冲刺", "练习冲刺", "断桥右侧", "上层通道", "岔路", "可选奖励", "战前休息点", "蘑菇 Boss",
            "远射队友", "回桥下的路", "桥下近路", "森林入口", "进城通道", "水牢门前",
            "西侧岔路", "沙漠入口", "可选奖励", "魔王屋入口", "东侧通道", "岩石圈入口", "通往升降机", "升降机上层" };
        // F04 -> F03. The guide is only a visual overlay and never moves the player.
        static readonly Vector2[] Landings = {
            new(47.86f,26.1f),new(50.02f,25.1f),new(53.48f,24.25f),new(52.14f,23.36f),
            new(50.26f,22.16f),new(48.86f,20.91f),new(47.38f,19.72f),new(46.77f,18.5f),
            new(48.98f,17.3f),new(51.22f,16.15f),new(50.81f,14.95f),new(53.05f,13.8f),
            new(56.04f,12.65f),new(58.06f,11.52f),new(56.84f,10.4f)
        };

        string Instruction()
        {
            if (branches && city.Lift.InTown) return city.Lift.Descending ? "正在下到 C11    去熔岩裂谷的升降机还没启动" : "正在回到 C09    向右去岩石圈";
            if (city != null && Room >= 14 && city.Lift.Riding) return "升降机运行中";
            if (upper != null && finished) return "已到 F14 入口    按 1 重新开始";
            if (finished) return "到达 F09 入口    1 重新开始";
            if (Room > DesertRoute.Bottom) return "";
            if (Room >= DesertRoute.First || Room == 4 && Areas.Desert?.Learned == true && MapPosition.y > 24)
                return Areas.Desert.Hint(Room,MapPosition,player.Input.Device != PromptDevice.KeyboardMouse);
            if (Room >= RockRoute.First) return Areas.Rock.Hint(Room, MapPosition, player.Input.Device != PromptDevice.KeyboardMouse);
            if (guide && (Room == 4 || (Room == 3 && MapPosition.y > 11.2f)))
                return "按 1 到 15 的顺序跳回桥面    F2 隐藏落点";
            if (city != null && (Room >= 14 || (Room == 4 && city.Party))) return city.CityHint();
            if (upper != null && Room >= 8) return upper.UpperHint();
            switch (Room)
            {
                case 1: return "向右走    按住空格跳高    J 普攻";
                case 2: return "经过蓝色标记存档    R 返回存档处";
                case 3:
                    if (MapPosition.y > 11.2f)
                    {
                        if (MapPosition.x < 45.2f) return "沿左边跳回桥面";
                        if (hasDash) return "沿薄平台跳回桥上    F2 显示落脚点";
                        return "向左下去找冲刺    F2 看原路返回的落脚点";
                    }
                    return hasDash ? "跑向右侧断桥    跳到最高点再冲刺" : "到断桥往下落    桥下有路";
                case 4: return "向左去 F05    F2 显示跳回断桥的 15 个落脚点";
                case 5: return "向左走    上面跳平台，下面打小怪";
                case 6: return hasDash ? "左 Shift 冲刺    向右去 F07" : "往左上方跳    触碰黄色方块获得冲刺";
                case 7:
                    if (!hasDash) return "向左去 F06 拿冲刺";
                    return MapPosition.y > 17.8f && MapPosition.x > 29 ? "从左边跳回去重试" : "在黄色标记处起跳    到最高点按左 Shift";
                case 8: return "J 普攻或冲刺躲过小怪    从右上方出去";
                default: return "";
            }
        }

        static readonly Vector2[][] UpperMarks = {
            new Vector2[]{ new(70.3f,9.22f),new(78.9f,8.24f),new(LiftX,8.24f) },
            new Vector2[]{ new(89.52f,2.95f),new(95.02f,1.89f),new(93.3f,.8f),new(87.72f,-.18f),
                new(85.04f,-1.26f),new(87.65f,-2.34f),new(93.9f,-2.34f) },
            new Vector2[]{ new(103.59f,-3.44f),new(101.74f,-4.53f),new(104.68f,-5.63f) },
            new Vector2[]{ new(106.95f,-6.73f),new(109.82f,-7.8f),new(105.01f,-8.65f) },
            new Vector2[]{ new(110.13f,2.9f),new(106.8f,2) },
        };
        void UpperGuide(float w, float h, float scale)
        {
            if (Room > 12) return;
            var points = UpperMarks[Room - 8];
            for (int i = 0; i < points.Length; i++)
            {
                var a = sceneCamera.WorldToScreenPoint(rooms.Point(points[i].x, points[i].y));
                float x = a.x / scale, y = h - a.y / scale;
                if (x < 16 || x > w - 16 || y < 80 || y > h - 96) continue;
                var r = new Rect(x - 15, y - 15, 30, 30);
                Panel(r, Gold);
                overlay.TextAt(r, (i + 1).ToString(), Ink, 19, TextAnchor.MiddleCenter);
            }
        }

        void CityLabels(float w, float h, float scale)
        {
            if (Room > DesertRoute.Bottom || Room < 14 || city?.Lift.Riding == true) return;
            void Label(float px, float py, string name, Color color)
            {
                if (Room >= RockRoute.First && Mathf.Abs(MapPosition.x-px) < .98f &&
                    Mathf.Abs(MapPosition.y-.5f-py) < .72f) return;
                var pos = sceneCamera.WorldToScreenPoint(rooms.Point(px, py));
                float x = pos.x / scale, y = h - pos.y / scale;
                if (x < 52 || x > w - 52 || y < 84 || y > h - 97) return;
                float halfWidth = name.Length == 1 ? 15 : 72;
                var r = new Rect(x - halfWidth, y - 15, halfWidth * 2, 30);
                Panel(r, Ink);
                overlay.TextAt(r, name, color, 16, TextAnchor.MiddleCenter);
            }
            var east = Areas.Rock?.East;
            if (Room >= DesertRoute.First) Areas.Desert.Labels(Room,Label);
            else if (Room < RockRoute.First) city.Labels(Label);
            else if (Room == RockRoute.First)
            {
                Label(205.55f,6.7f,east == null ? "↑ R15 待建" : "↑ R15 水道入口",Gold);
                Label(214.69f,8.51f,east == null ? "R16 待建" : east.Open ? "↑ R16 吊梯" : "松开东链放梯",Gold);
                Label(202.3f,11.1f,"存档",Accent);
                Label(209.25f,11.4f,Areas.Rock.Unlocked ? "↓ R18" : "蹬墙后开通",Gold);
            }
            else if (Room == 29)
            {
                Label(224.14f,11.33f,"↓ R17 下层",Accent);
                if (guide) Label(221.35f,11.9f,"起跳",Gold);
            }
            else if (Room == RockRoute.Well)
            {
                Label(237.75f,11.36f,"↓ R20  井底",Gold);
                Label(243.86f,11.36f,east == null ? "R04 待建" : "R04 →",Gold);
                Label(241.3f,3.72f,east == null ? "↑ R13 待建" : "↑ R13",Gold);
                Label(241.1f,17.72f,"↓ R20",Gold);
            }
            else if (Room == RockRoute.Bottom)
            {
                if (!Areas.Rock.Unlocked) Label(236.3f,24.16f,"抓墙与蹬墙跳",Gold);
                else Label(236.3f,26.45f,"↓ R21 需要碎岩",Gold);
                Label(231.84f,22.1f,"← R19",Accent);
                Label(241.6f,22.36f,"↑ R03",Accent);
            }
            else if (Room == 32 && !Areas.Rock.Collected) Label(220.5f,23.25f,"奖励",Gold);
            else if (Room == 33) Label(209.25f,16.1f,"↑ R01 营地",Accent);
            else if (Room == 34) Label(224.13f,18.1f,"↑ R02",Accent);
            else if (east != null)
            {
                switch (Room)
                {
                    case RockEast.Fork:
                        if (east.UpperAvailable) Label(267.75f,9.05f,"↑ R09 奖励",Gold);
                        Label(272.5f,10.14f,"R06 →",Accent);
                        break;
                    case RockEast.Shaft:
                        Label(275.55f,-.99f,"← R08 东链",Accent);
                        Label(282.65f,-.99f,east.RightAvailable ? "R07 奖励 →" : "R07 →",Gold);
                        Label(276.99f,9.08f,Areas.Rock.Unlocked ? "↑ 蹬墙跳" : "先去 R20",Gold);
                        break;
                    case RockEast.RightPrize when east.RightAvailable: Label(294.35f,-2.05f,"奖励",Gold); break;
                    case RockEast.UpperPrize when east.UpperAvailable: Label(263.1f,6.08f,"奖励",Gold); break;
                    case RockEast.Chain:
                        Label(248.15f,-3.11f,"↑ R11 二段跳",Accent);
                        Label(253,-2.8f,east.Open ? "东链已松开" : "远射锁扣",east.Open ? Accent : Gold);
                        break;
                    case RockEast.AboveWell:
                        Label(233.7f,-4.77f,"← R14 水道",Accent);
                        Label(233.7f,.26f,"← R16 吊梯",Accent);
                        Label(243.88f,-.98f,"R10 东链 →",Gold);
                        break;
                    case RockEast.WaterPath: Label(212.74f,-4.73f,east.Open ? "← R15" : "松开东链开门",Gold); break;
                    case RockEast.North: Label(201.82f,-4.97f,"↑ A10 需要北闸",Gold); break;
                    case RockEast.Ladder: Label(213.9f,.08f,east.Open ? "↓ R01 营地" : "松开东链放梯",Gold); break;
                }
            }
        }

        string RockStatus()
        {
            var rock = Areas.Rock;
            string status = !rock.Unlocked ? "前往 R20 学蹬墙跳" :
                rock.East == null ? "已学会蹬墙跳    在两面黄墙间交替起跳" :
                rock.East.Open ? "东链已松开    吊梯已放下" : "蹬墙跳已学会    去 R10 松开东链";
            if (player.Input.Device != PromptDevice.KeyboardMouse) return status;
            return status + "     K 营地    L 井底" + (rock.East != null ? "    T 竖井    Y 东链" : "");
        }

        public void Draw(float w, float h, float scale, bool dash, bool complete)
        {
            hasDash = dash;
            finished = complete;
            if (guide && (Room == 3 || Room == 4))
            {
                for (int i = 0; i < Landings.Length; i++)
                {
                    var m = Landings[i];
                    var anchor = sceneCamera.WorldToScreenPoint(rooms.Point(m.x, m.y));
                    float x = anchor.x / scale, y = h - anchor.y / scale;
                    if (x < 16 || x > w - 16 || y < 16 || y > h - 16) continue;
                    if (hints && (y > h - 96 || y < 80)) continue;
                    Panel(new Rect(x - 16, y - 16, 32, 32), Gold);
                    overlay.TextAt(new Rect(x - 16, y - 16, 32, 32), (i + 1).ToString(), Ink, 20, TextAnchor.MiddleCenter);
                }
            }
            if (upper != null && guide && Room >= 8) UpperGuide(w, h, scale);
            var prefs = SettingsStore.Current;
            if ((city != null || Room >= DesertRoute.First) && (guide || hints && prefs.Hints)) CityLabels(w, h, scale);
            if (hints)
            {
                Header(w);
                if (Areas.Party != null)
                {
                    if (abilities.RangedCompanion) Companion(272, false, !abilities.HeavySelected);
                    if (abilities.HeavyCompanion) Companion(abilities.RangedCompanion ? 451 : 272,
                        true, abilities.HeavySelected || !abilities.RangedCompanion);
                }
            }

            // 临时反馈（包括存档失败）不能被路线提示开关吞掉。
            bool notice = Time.time < messageUntil;
            string line = notice ? message : hints && prefs.Hints ? Instruction() : "";
            string controls = hints && prefs.Controls ? (guide ? Shortcuts() : Controls()) : "";
            bool first = !string.IsNullOrEmpty(line), second = !string.IsNullOrEmpty(controls);
            if (first || second)
            {
                float height = first && second ? 64 : 42;
                float y = h - 16 - height;
                Panel(new Rect(20, y, w - 40, height), Ink);
                if (first) Center(new Rect(36, y, w - 72, second ? 36 : height), DeviceText(line), notice ? Gold : Color.white, 19);
                if (second) Center(new Rect(36, first ? y + 32 : y, w - 72, first ? 27 : height), controls, Accent, 16);
            }
            if (Time.unscaledTime < respawnUntil)
            {
                float opacity = Mathf.SmoothStep(0, 1, (respawnUntil - Time.unscaledTime) / .36f);
                Panel(new Rect(0, 0, w, h), new Color(.035f, .045f, .1f, opacity));
            }
        }

        void Center(Rect rect, string text, Color color, int size) =>
            overlay.TextAt(rect, text, color, size, TextAnchor.MiddleCenter);

        void Header(float w)
        {
            string title = Room > DesertRoute.Bottom ? rooms.Layout.SceneRooms[Room - 1].Name : Room >= DesertRoute.First ? DesertRoute.Rooms[Room - DesertRoute.First].name :
                Room >= RockRoute.First ? RockRoute.Rooms[Room - RockRoute.First].name : Names[Room - 1];
            Panel(new Rect(20, 18, 240, 46), Ink);
            Panel(new Rect(20, 18, 5, 46), Accent);
            Center(new Rect(27, 18, 230, 46), $"{rooms.Id(Room)}   {title}", Accent, 19);

            float left = w - 374;
            Panel(new Rect(left, 18, 354, 46), Ink);
            if (player.MaxHealth > 5)
                Center(new Rect(left, 18, 126, 46), $"生命 {player.Health}/{player.MaxHealth}", Color.white, 16);
            else
                for (int i = 0; i < player.MaxHealth; i++)
                    Panel(new Rect(left + 14 + i * 21, 34, 15, 15),
                        i < player.Health ? new Color32(255, 133, 123, 255) : Color.gray);
            Center(new Rect(left + 126, 18, 108, 46), $"魔力 {player.Mana:0.#}/{player.MaxMana:0.#}", Accent, 15);
            Center(new Rect(left + 234, 18, 120, 46), hasDash ?
                (player.DodgeReady >= .999f ? "冲刺可用" : "冲刺冷却") : "未学冲刺", hasDash ? Gold : Color.gray, 17);
            if (hasDash) Panel(new Rect(left + 248, 54, 92 * Mathf.Clamp01(player.DodgeReady), 3), Gold);
            if (abilities.WallJump || abilities.Slam)
            {
                string text = abilities.WallJump ? (abilities.Slam ? "蹬墙跳    下砸" : "蹬墙跳") : "下砸";
                var rect = new Rect(left - 158, 18, 146, 46);
                Panel(rect, Ink);
                Center(rect, text, Accent, 17);
            }
        }

        void Companion(float left, bool heavy, bool selected)
        {
            var rect = new Rect(left, 18, 170, 46);
            Panel(rect, Ink);
            if (selected) Panel(new Rect(left, 61, 170, 3), Gold);
            string name = (selected ? "当前 " : "") + (heavy ? "重拳" : "远射");
            float seconds = Areas.Party.Cooldown(heavy);
            Center(new Rect(left + 3, 18, 88, 44), name, selected ? Gold : Color.white, 17);
            Center(new Rect(left + 91, 18, 75, 44), seconds > 0 ? $"{Mathf.Ceil(seconds * 10) / 10:0.0} 秒" : "就绪",
                seconds > 0 ? Color.white : Accent, 16);
        }

        string Controls()
        {
            var input = player.Input;
            var state = (input.Device, hasDash, abilities.Slam, abilities.RangedCompanion, abilities.HeavyCompanion);
            if (controlText != null && controlState == state) return controlText;
            controlState = state;
            bool keyboard = input.Device == PromptDevice.KeyboardMouse;
            bool ps = input.Device == PromptDevice.PlayStation;
            string keys = keyboard ? "空格 跳跃" : ps ? "× 跳跃" : "A 跳跃";
            keys += $"    {input.AttackHint} 普攻";
            if (hasDash) keys += keyboard ? "    Shift 冲刺" : ps ? "    R1 冲刺" : "    RB 冲刺";
            if (abilities.Slam) keys += $"    {input.SlamHint} 下砸";
            if (abilities.RangedCompanion || abilities.HeavyCompanion) keys += $"    {input.CastHint} 召唤";
            if (abilities.RangedCompanion && abilities.HeavyCompanion) keys += $"    {input.CycleHint} 切换";
            if (branches) keys += keyboard ? "    Tab 地图" : "    按左摇杆 地图";
            keys += keyboard ? "    R 回存档处    F1 提示    F2 落点" :
                ps ? "    长按 Options 回存档处" : "    长按 Menu 回存档处";
            if (hasMenu)
                keys += keyboard ? "    Esc 暂停" : ps ? "    Options 暂停" : "    Menu 暂停";
            return controlText = keys;
        }

        string Shortcuts()
        {
            if (player.Input.Device != PromptDevice.KeyboardMouse) return Controls();
            if (Room >= DesertRoute.First) return "U 沙漠入口    I 井口    O 井底";
            if (Room >= RockRoute.First) return RockStatus();
            return city?.CityShortcuts() ?? upper?.Shortcuts() ?? "1–8 选房间    9 带冲刺回断桥";
        }

        string DeviceText(string line)
        {
            if (player.Input.Device == PromptDevice.KeyboardMouse) return line;
            bool ps = player.Input.Device == PromptDevice.PlayStation;
            return line.Replace("空格", ps ? "×" : "A").Replace("左 Shift", ps ? "R1" : "RB")
                .Replace("J 普攻", player.Input.AttackHint + " 普攻").Replace("F2 ", "R3 ")
                .Replace("R 返回", ps ? "长按 Options 返回" : "长按 Menu 返回")
                .Replace(" RT ", " " + player.Input.CastHint + " ").Replace("↓ + X", player.Input.SlamHint);
        }
    }
}
