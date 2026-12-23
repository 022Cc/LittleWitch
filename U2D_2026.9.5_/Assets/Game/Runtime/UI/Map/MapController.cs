using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;
using System;
using static LittleWitch.Game.Data.Model.ModelWorld;
using UnityEngine.InputSystem;

namespace LittleWitch.Game.UI.Map
{
    internal sealed class MapController
    {
        readonly RoomTracker rooms;
        readonly WorldAreas areas;
        readonly Rect[] bounds;
        readonly HUDController hud;
        readonly ModelPlayer abilities;
        public MapTerrainSource Terrain { get; }
        public MapController(RoomTracker rooms, Rect[] bounds, MapTerrainSource terrain, WorldAreas areas,
            HUDController hud, ModelPlayer abilities)
        {
            this.rooms = rooms;
            this.areas = areas;
            this.abilities = abilities;
            this.bounds = bounds;
            Terrain = terrain;
            this.hud = hud;
        }

        public int Room => rooms.Room;
        public int Count => rooms.Count;
        public int LabelCount => Count;
        public bool HasRock => Count >= RockRoute.First;
        public bool WallJump => abilities.WallJump;
        public bool Has(Flag flag) => rooms.World.Has(flag);
        public DesertRoute Desert => areas.Desert;
        public Rect RoomBounds(int index) => bounds[index];
        public RoomLayout Layout => map;
        public RoomLayout.Cell Inspected => inspected;
        public bool IsOpen => mapOpen;
        public bool Pad => mapPad;
        public float Zoom => zoom;
        public bool Local => terrainView;
        public Rect Chart => chart;
        public Vector2 Grid => grid;
        public int VisitCount => rooms.VisitCount;
        public bool Visited(int index) => rooms.Visited(index);

        // Text anchors, independent of the room rectangles. Keep the landing surfaces clear.
        static readonly Vector2[] MapLabels = {
            new(10, 2.9f), new(29, 2.9f), new(52, 2.7f), new(39.6f, 31.35f),
            new(30, 30), new(7.0f, 27.15f), new(28.1f, 12.1f), new(72.2f, 3.4f),
            new(91, -8.75f), new(108, -1.45f), new(108, -13.35f), new(119.9f, 2.3f),
            new(108, 6.2f), new(106.6f, 18.35f), new(94, 19.5f), new(69, 27.15f),
            new(124, 9.2f), new(139, 10.9f), new(154, 6.5f), new(141, 26.7f),
            new(122.6f, 19.45f), new(127.5f, 33.9f), new(153.85f, 30.8f), new(174, 6.85f),
            new(190.2f, 4.5f), new(192.5f, 20.5f), new(189.6f, 34.5f)
        };
        public static Rect CloseRect(float w) => new(w - 179, 23, 153, 40);
        public static Rect FocusRect(float w) => new(w - 338, 23, 145, 40);

        public bool LabelBox(int i, Vector2 pin, out Rect box, out bool full)
        {
            var p = Project(i >= DesertRoute.Bottom ? bounds[i].center : i < MapLabels.Length ? MapLabels[i] : i >= DesertRoute.First-1 ?
                DesertRoute.Rooms[i+1-DesertRoute.First].label : RockRoute.Rooms[i-MapLabels.Length].label);
            full = grid.x > 12 && i != 25 && i != 9 && i != 11;
            float width = full ? 50 + 14 * map.SceneRooms[i].Name.Length : 38;
            box = new Rect(p.x-width/2,p.y-11,width,22);
            return chart.Contains(box.min) && chart.Contains(box.max) &&
                (Mathf.Abs(p.y-pin.y) >= 25 || Mathf.Abs(p.x-pin.x) >= width/2 + 14);
        }

        RoomLayout.Cell PickLabel(Vector2 cursor)
        {
            var pin = Project(PlayerPoint);
            for (int i = 0; i < LabelCount; i++)
                if (LabelBox(i,pin,out var box,out _) && box.Contains(cursor)) return map.SceneRooms[i];
            return null;
        }

        RoomLayout map;
        RoomLayout.Cell inspected;
        bool mapOpen, mapPad, dragging, terrainView;
        int mapClosedFrame = -1;
        float mapScaleBeforeOpen, zoom = 1;
        Vector2 mapCenter, dragStart, dragCenter;
        Rect chart;
        Vector2 grid;
        public RoomLayout.Cell CurrentCell => map.SceneRooms[Room - 1];
        // Map coordinates grow downwards and MapPosition tracks the feet.
        public Vector2 PlayerPoint => rooms.MapPosition - Vector2.up * (PlayerController.BodyHeight * .5f / H);
        public Vector2 LocalPoint => Rect.PointToNormalized(bounds[Room - 1], PlayerPoint);
        public Vector2 MapPin => terrainView ? PlayerPoint : Rect.NormalizedToPoint(CurrentCell.Area, LocalPoint);
        public bool AtPlayer => terrainView && inspected == CurrentCell && chart.Contains(Project(PlayerPoint));

        static bool ToggleMap => Keyboard.current?.tabKey.wasPressedThisFrame == true ||
            Gamepad.current?.leftStickButton.wasPressedThisFrame == true;

        // Also block the opening and closing frames, regardless of the player/route Update order.
        internal bool ReadingMap => (mapOpen || mapClosedFrame == Time.frameCount || ToggleMap);

        public void CloseMap()
        {
            if (!mapOpen) return;
            mapOpen = false;
            dragging = false;
            mapClosedFrame = Time.frameCount;
            Time.timeScale = mapScaleBeforeOpen;
        }

        void OpenMap()
        {
            if (map == null)
            {
                var data = CoreEntry.Current.Services.Resources.Load<TextAsset>("WorldRooms");
                if (!data) { hud.Tell("找不到地图文件 WorldRooms.csv"); return; }
                var ids = new string[bounds.Length];
                for (int i = 0; i < ids.Length; i++) ids[i] = rooms.Id(i + 1);
                map = rooms.Layout ?? new RoomLayout(data.text, ids);
            }
            if (areas.Party.Aiming) areas.Party.Cancel();
            rooms.UpdateRoom();
            mapPad = Gamepad.current?.leftStickButton.wasPressedThisFrame == true;
            Terrain.Capture(PlayerPoint);
            mapScaleBeforeOpen = Time.timeScale;
            Time.timeScale = 0;
            mapOpen = true;
            FocusMap(true);
        }

        void FocusMap(bool local)
        {
            terrainView = local;
            zoom = 1;
            mapCenter = local ? FramePosition(PlayerPoint) : map.Size * .5f;
            dragging = false;
            inspected = CurrentCell;
        }

        // Keep the paths above and below the player in view, even near the top of a shaft.
        Vector2 FramePosition(Vector2 point)
        {
            float top = point.y, bottom = point.y;
            foreach (var room in bounds)
            {
                if (point.x < room.xMin || point.x >= room.xMax) continue;
                top = Mathf.Min(top,room.yMin);
                bottom = Mathf.Max(bottom,room.yMax);
            }
            point.y = Mathf.MoveTowards(point.y,(top + bottom) / 2,9f);
            return point;
        }

        void ViewRoom(RoomLayout.Cell cell)
        {
            inspected = cell;
            if (!cell.Built || terrainView) return;
            FocusMap(true);
            inspected = cell;
            if (cell != CurrentCell) mapCenter = FramePosition(bounds[cell.SceneIndex].center);
        }

        public void SizeChart(float width, float height)
        {
            chart = new Rect(28, 90, width - 394, height - 197);
            Rect limit;
            if (terrainView)
            {
                grid = Vector2.one * (Mathf.Min(chart.height / 40, chart.width / 60) * zoom);
                limit = Terrain.Area;
                limit.min -= Vector2.one * 2.25f;
                limit.max += Vector2.one * 2.25f;
            }
            else
            {
                float unit = Mathf.Min((chart.width - 28) / (map.Size.x * 1.18f), (chart.height - 24) / map.Size.y);
                grid = new Vector2(unit * 1.18f, unit) * zoom;
                limit = new Rect(Vector2.zero, map.Size);
            }
            Vector2 extent = Vector2.Min(chart.size / grid, limit.size) * .5f;
            mapCenter = Vector2.Max(limit.min + extent, Vector2.Min(mapCenter, limit.max - extent));
        }

        RoomLayout.Cell PickRoom(Vector2 pos)
        {
            if (terrainView)
            {
                int id = rooms.RoomAt(pos);
                return id > 0 ? map.SceneRooms[id - 1] : null;
            }
            foreach (var cell in map.Rooms)
                if (cell.Area.Contains(pos)) return cell;
            return null;
        }

        void ZoomMap(int step, Vector2 cursor, bool wheel)
        {
            dragging = false;
            if (!terrainView && step > 0)
            {
                var target = wheel ? PickRoom(Unproject(cursor)) : inspected;
                if (target != null && target.Built)
                {
                    ViewRoom(target);
                    return;
                }
            }
            if (terrainView && step < 0 && zoom <= .56f)
            {
                FocusMap(false);
                return;
            }
            float next = Mathf.Clamp(zoom * (step > 0 ? 1.35f : 1 / 1.35f), terrainView ? .55f : 1, 4.5f);
            Vector2 anchor = wheel ? Unproject(cursor) : AtPlayer ? PlayerPoint : mapCenter;
            mapCenter = anchor + (mapCenter - anchor) * (zoom / next);
            zoom = next;
        }

        public Vector2 Project(Vector2 point) => chart.center + (point - mapCenter) * grid;
        public Vector2 Unproject(Vector2 screen) => mapCenter + (screen - chart.center) / grid;

        public bool MapControls()
        {
            if (ToggleMap)
            {
                if (mapOpen) CloseMap();
                else OpenMap();
                return true;
            }
            if (!mapOpen) return false;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            if (kb?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                CloseMap();
                return true;
            }
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            if (scale <= 0) return true;
            float w = Screen.width / scale, h = Screen.height / scale;
            SizeChart(w, h);
            Vector2 cursor = mouse == null ? Vector2.zero : mouse.position.ReadValue();
            cursor = new Vector2(cursor.x, Screen.height - cursor.y) / scale;
            bool clicked = mouse?.leftButton.wasPressedThisFrame == true;
            if (clicked && CloseRect(w).Contains(cursor)) { CloseMap(); return true; }
            if (kb?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true ||
                (clicked && FocusRect(w).Contains(cursor)))
            {
                FocusMap(!AtPlayer);
                return true;
            }
            if (clicked && terrainView && MapTerrainSource.LocatorArea(w,h).Contains(cursor))
            {
                mapCenter = Terrain.LocatorPosition(cursor,w,h);
                var target = PickRoom(mapCenter);
                if (target != null) inspected = target;
                dragging = false;
                return true;
            }

            float scroll = mouse != null && chart.Contains(cursor) ? mouse.scroll.ReadValue().y : 0;
            int step = Math.Sign(scroll);
            if (kb?.equalsKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true) step = 1;
            if (kb?.minusKey.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true) step = -1;
            if (step != 0)
            {
                ZoomMap(step, cursor, scroll != 0);
                return true;
            }
            Vector2 velocity = pad == null ? Vector2.zero : pad.rightStick.ReadValue();
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed) velocity.x--;
                if (kb.rightArrowKey.isPressed) velocity.x++;
                if (kb.downArrowKey.isPressed) velocity.y--;
                if (kb.upArrowKey.isPressed) velocity.y++;
            }
            mapCenter += new Vector2(velocity.x,-velocity.y) * (520 * Time.unscaledDeltaTime) / grid;
            if (clicked && chart.Contains(cursor))
            {
                dragging = true;
                dragStart = cursor;
                dragCenter = mapCenter;
            }
            if (dragging)
            {
                Vector2 delta = cursor - dragStart;
                if (delta.sqrMagnitude > 16) mapCenter = dragCenter - delta / grid;
                if (mouse == null || !mouse.leftButton.isPressed)
                {
                    dragging = false;
                    if (delta.sqrMagnitude <= 16 && chart.Contains(cursor))
                    {
                        var cell = (terrainView ? PickLabel(cursor) : null) ?? PickRoom(Unproject(cursor));
                        if (cell != null) ViewRoom(cell);
                    }
                }
            }
            return true;
        }

        // Report actual mechanism state separately from the design's traversal requirement.
        public string Barrier(RoomLayout.Exit exit)
        {
            string a = exit.From.Id, b = exit.To.Id;
            if ((a == "D08" || b == "D08") && exit.Requirement == "队友①远射")
                return Desert?.WellOpen == true ? "" : "远射放梯";
            if ((a == "D04" || b == "D04") && exit.Requirement == "空中下砸")
                return Desert?.Shortcut == true ? "" : abilities.Slam ? "砸开地板" : "空中下砸";
            if (a == "D21" || b == "D21")
            {
                if (a == "D24" || b == "D24") return Desert?.BottomOpen == true ? "" : "下砸开路";
                if (a == "D15" || b == "D15") return Desert?.SideOpen == true ? "" : "下砸开路";
            }
            if ((a == "C03" && b == "C12") || (a == "C12" && b == "C03"))
                return Has(Flag.C03WestChain) && Has(Flag.C03EastChain) ? "" : Has(Flag.C03WestChain) ? "还需松开东链" : Has(Flag.C03EastChain) ? "还需松开西链" : "松开两条锁链";
            if (exit.Requirement == "抓墙与蹬墙跳") return WallJump ? "" : "蹬墙跳";
            if (exit.Requirement == "松开东链") return Has(Flag.C03EastChain) ? "" : "松开东链";
            if (a=="R20" && b=="R03" && !WallJump) return "先学蹬墙跳";
            if (exit.Requirement == "闪避冲刺") return abilities.Dash ? "" : "冲刺";
            if (exit.Requirement == "击败蘑菇 Boss") return Has(Flag.F13Queen) ? "" : "击败蘑菇 Boss";
            if (exit.Requirement != "队友①远射") return exit.Requirement;
            if (!abilities.RangedCompanion) return "远射";
            if (a == "F04" || b == "F04") return !areas.Bridge.ShortcutOpen ? "从 F16 开门" : "";
            if (a == "C01" || b == "C01") return areas.Bridge.BridgeOpen ? "" : "从 F14 放桥";
            return "";
        }
    }
}
