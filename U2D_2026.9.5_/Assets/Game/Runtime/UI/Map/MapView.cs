using LittleWitch.Game.UI;
using UnityEngine;
using static LittleWitch.Game.UI.UIOverlay;
using static LittleWitch.Game.UI.Map.MapCanvas;

namespace LittleWitch.Game.UI.Map
{
    internal sealed class MapView
    {
        readonly MapController state;
        readonly MapCanvas canvas;
        readonly MapTerrainView local;
        static readonly string[] Directions = { "左", "右", "上", "下" };

        public MapView(MapController state, UIOverlay overlay)
        {
            this.state = state;
            canvas = new MapCanvas(state, overlay);
            local = new MapTerrainView(state, canvas);
        }

        // Empty parts of the 150-room plan, in design state.Grid units.
        static Vector2 RegionLabel(char code) => code switch
        {
            'F' => new(4.1f, 10.3f), 'C' => new(24.8f, 9), 'M' => new(27.94f, 29),
            'D' => new(15f, 22.05f), 'R' => new(52f, 18.5f), 'A' => new(24.5f, 4.15f),
            'L' => new(51.5f, 39.5f), 'W' => new(13.0f, 41.44f),
            _ => new(-10,-10)
        };

        void DrawChart()
        {
            Panel(state.Chart, MapPaper);
            var backgroundGrid = new Color32(22, 42, 60, 255);
            for (int i = 0; i <= state.Layout.Size.x; i += 4)
                canvas.Inside(new Rect(state.Project(new Vector2(i, 0)).x,state.Chart.y,1,state.Chart.height), backgroundGrid);
            for (int i = 0; i <= state.Layout.Size.y; i += 4)
                canvas.Inside(new Rect(state.Chart.x,state.Project(new Vector2(0, i)).y,state.Chart.width,1), backgroundGrid);

            Vector2 pin = state.Project(state.MapPin);
            foreach (var cell in state.Layout.Rooms)
            {
                var rect = new Rect(state.Project(cell.Area.min) + Vector2.one, cell.Area.size * state.Grid - Vector2.one * 2);
                if (!state.Chart.Overlaps(rect)) continue;
                bool current = cell == state.CurrentCell;
                bool selected = cell == state.Inspected;
                bool seen = cell.Built && state.Visited(cell.SceneIndex + 1);
                Color line = current ? Pin : selected ? MapWhite : cell.Built ? cell.Color :
                    Color.Lerp(MapPaper, cell.Color, .41f);
                float thickness = current || selected ? 2.4f : cell.Built ? 1.45f : 1;
                canvas.Inside(rect, line);
                var fill = new Rect(rect.x + thickness, rect.y + thickness, rect.width - 2 * thickness, rect.height - 2 * thickness);
                canvas.Inside(fill, Color.Lerp(MapPaper, cell.Color, current ? .61f : seen ? .46f : cell.Built ? .22f : .095f));
                if (rect.width < 23 || rect.height < 16) continue;
                bool full = rect.width > cell.Name.Length * 14 + 14 && rect.height > 46 && state.Zoom > 1.4f;
                int font = rect.width > 42 ? 14 : 11;
                float ty = rect.center.y - (full ? 9 : 0);
                bool visible = state.Chart.Contains(rect.min) && state.Chart.Contains(rect.max);
                if (!visible || !cell.Built && state.Zoom < 1.15f) continue;
                if (current && rect.height > 44)
                {
                    bool top = pin.y >= rect.center.y;
                    float space = top ? pin.y - rect.y : rect.yMax - pin.y;
                    if (space < 54) full = false;
                    ty = top ? rect.y + 14 : rect.yMax - (full ? 33 : 14);
                }
                if (current && Mathf.Abs(ty - pin.y) < 17 && Mathf.Abs(rect.center.x - pin.x) < 24) continue;
                var ink = cell.Built ? MapWhite : Color.Lerp(MapMuted, cell.Color, .45f);
                canvas.MapText(rect.x, ty, rect.width, cell.Id, ink, font, TextAnchor.MiddleCenter, cell.Built);
                if (full && (!current || Mathf.Abs(ty + 19 - pin.y) >= 17))
                    canvas.MapText(rect.x, ty + 19, rect.width, cell.Name, ink, 13, TextAnchor.MiddleCenter);
            }

            foreach (var exit in state.Layout.Doors)
            {
                Vector2 p = state.Project(exit.Center);
                bool built = exit.From.Built && exit.To.Built;
                bool near = exit.From == state.Inspected || exit.To == state.Inspected;
                bool locked = state.Barrier(exit).Length != 0;
                float len = near ? 10 : built ? 7 : 4;
                Vector2 size = exit.Side == 1 ? new Vector2(7,len) : new Vector2(len,7);
                Color color = built || near ? (locked ? Gold : built ? MapWhite : MapMuted) : new Color32(73,94,110,255);
                canvas.Inside(new Rect(p - size * .5f, size), color);
                if (locked && (near || built)) canvas.Inside(new Rect(p.x-1.5f,p.y-1.5f,3,3), MapBase);
            }
            if (state.Zoom <= 1.01f)
            {
                foreach (var region in state.Layout.Regions)
                {
                    var p = state.Project(RegionLabel(region.Id[0]));
                    canvas.MapText(p.x - 47, p.y, 94, region.Region, region.Color, 14, TextAnchor.MiddleCenter, true);
                }
            }
            canvas.DrawMapPin(pin);
        }

        void DrawInset(Rect area)
        {
            Panel(area, MapBase);
            if (!state.Inspected.Built)
            {
                canvas.MapText(area.x,area.center.y-13,area.width,"规划中的房间",state.Inspected.Color,19,TextAnchor.MiddleCenter,true);
                canvas.MapText(area.x,area.center.y+16,area.width,"本次试玩还不能进入",MapMuted,14,TextAnchor.MiddleCenter);
                return;
            }
            var room = state.RoomBounds(state.Inspected.SceneIndex);
            float factor = Mathf.Min((area.width - 22) / room.width, (area.height - 22) / room.height);
            var frame = new Rect(area.center - room.size * factor / 2, room.size * factor);
            Panel(frame, ChartInk);
            foreach (var part in state.Terrain.Geometry.Passages)
            {
                if (part.room != state.Inspected.SceneIndex + 1) continue;
                var r = new Rect(frame.min + (part.rect.min - room.min) * factor, part.rect.size * factor + Vector2.one * .4f);
                Panel(r,Color.Lerp(ChartInk,state.Inspected.Color,.52f));
            }
            void Detail(Rect rect, Color color)
            {
                if (!room.Overlaps(rect)) return;
                Vector2 a = Vector2.Max(room.min,rect.min);
                Vector2 b = Vector2.Min(room.max,rect.max);
                var r = new Rect(frame.min + (a-room.min) * factor, (b-a) * factor);
                r.height = Mathf.Max(1.6f,r.height);
                Panel(r,color);
            }
            foreach (var item in state.Terrain.Platforms) Detail(item,Ledge);
            foreach (var item in state.Terrain.Gates) Detail(item,BarrierColor);
            if (state.Inspected == state.CurrentCell)
            {
                var p = Rect.NormalizedToPoint(frame, state.LocalPoint);
                Location(p, 6.3f);
            }
        }

        void DrawDetails(float w, float h)
        {
            float x = w - 344;
            var cell = state.Inspected;
            Panel(new Rect(x,state.Chart.y,316,state.Chart.height+46), MapPaper);
            x += 18;
            canvas.MapText(x,113,172,cell.Region+"   /   "+cell.Id,cell.Color,16,TextAnchor.MiddleLeft,true);
            string status = cell == state.CurrentCell ? "你在这里" : !cell.Built ? "未搭建" :
                state.Visited(cell.SceneIndex + 1) ? "已走过" : "还没去过";
            canvas.MapText(x+168,113,112,status,cell == state.CurrentCell ? Pin : MapMuted,15,TextAnchor.MiddleRight);
            canvas.MapText(x,150,280,cell.Name,MapWhite,24,TextAnchor.MiddleLeft,true);
            var preview = MapTerrainSource.LocatorArea(w,h);
            if (state.Local) local.DrawLocator(preview);
            else DrawInset(preview);
            float y = preview.yMax + 26;
            canvas.MapText(x,y,143,"房间出口",MapWhite,17,TextAnchor.MiddleLeft,true);
            canvas.MapText(x+126,y,154,"共 "+cell.Exits.Count+" 处",MapMuted,14,TextAnchor.MiddleRight);
            y += 18;
            foreach (var exit in cell.Exits)
            {
                Panel(new Rect(x,y,280,1), MapRule);
                var target = exit.To;
                string barrier = state.Barrier(exit);
                bool ready = target.Built && cell.Built && barrier.Length == 0;
                string condition = ready ? "可通行" : barrier.Length == 0 ? "未搭建" : barrier;
                canvas.MapText(x,y+20,25,Directions[exit.Side],MapMuted,14);
                canvas.MapText(x+26,y+20,44,target.Id,target.Color,15,TextAnchor.MiddleLeft,true);
                string title = target.Region != cell.Region ? target.Region : target.Name;
                canvas.MapText(x+72,y+20,108,title,MapWhite,title.Length > 6 ? 13 : 15);
                canvas.MapText(x+166,y+20,114,condition,ready ? Accent : barrier.Length > 0 ? Gold : MapMuted,
                    condition.Length > 7 ? 12 : 14,TextAnchor.MiddleRight);
                y += 40;
            }
        }

        public void DrawMap(float w, float h)
        {
            state.SizeChart(w,h);
            Panel(new Rect(0,0,w,h),MapBase);
            canvas.MapText(28,42,150,"世界地图",MapWhite,29,TextAnchor.MiddleLeft,true);
            Panel(new Rect(184,25,1,35),MapRule);
            Location(new Vector2(212,43),7);
            canvas.MapText(232,42,535,state.CurrentCell.Region+"   /   "+state.CurrentCell.Id+"   "+state.CurrentCell.Name,Pin,20,TextAnchor.MiddleLeft,true);
            canvas.MapText(w-545,42,184,"已走过  "+state.VisitCount+" / "+state.Count+" 间",MapMuted,16,TextAnchor.MiddleRight);
            var focus = MapController.FocusRect(w);
            var close = MapController.CloseRect(w);
            Rounded(focus,MapRule,6);
            Rounded(close,Accent,6);
            string action = state.AtPlayer ? "看全图" : state.Local ? "回到自己" : "看地形";
            canvas.MapText(focus.x,43,focus.width,(state.Pad ? "A    " : "空格   ")+action,MapWhite,16,TextAnchor.MiddleCenter,true);
            canvas.MapText(close.x,43,close.width,state.Pad ? "B    返回游戏" : "Tab   返回游戏",MapBase,16,TextAnchor.MiddleCenter,true);
            if (state.Local) local.DrawTerrain();
            else
            {
                DrawChart();
                float span = state.Chart.width/state.Layout.Regions.Count;
                for (int i = 0; i < state.Layout.Regions.Count; i++)
                {
                    var region = state.Layout.Regions[i];
                    float x = state.Chart.x + span*i + 4;
                    Rounded(new Rect(x,state.Chart.yMax+17,11,11),region.Color,2);
                    canvas.MapText(x+18,state.Chart.yMax+22,span-18,region.Region,MapMuted,15);
                }
            }
            DrawDetails(w,h);
            Panel(new Rect(28,h-59,w-56,1), MapRule);
            canvas.MapText(28,h-30,635,state.Pad ? "右摇杆  移动     LB / RB  缩放     A  定位或全图" :
                "点击房间查看出口     拖动平移     滚轮缩放     空格定位或看全图",MapMuted,15);
            canvas.MapText(w-580,h-30,552,state.Local ? "亮色是所在房间     右图白框是当前视野" :
                "亮色可试玩     暗色未搭建     白色通路     黄色有条件",MapWhite,15,TextAnchor.MiddleRight);
        }
    }
}
