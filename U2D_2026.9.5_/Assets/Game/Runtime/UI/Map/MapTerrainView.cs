using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;
using static LittleWitch.Game.World.Room.RoomTracker;
using static LittleWitch.Game.UI.UIOverlay;
using static LittleWitch.Game.World.Region.Forest.ForestUpper;
using static LittleWitch.Game.World.Region.City.CityController;
using static LittleWitch.Game.World.Region.City.CityLift;
using static LittleWitch.Game.UI.Map.MapCanvas;

namespace LittleWitch.Game.UI.Map
{
    internal sealed class MapTerrainView
    {
        readonly MapController state;
        readonly MapCanvas canvas;

        public MapTerrainView(MapController state, MapCanvas canvas)
        {
            this.state = state;
            this.canvas = canvas;
        }

        public void DrawLocator(Rect area)
        {
            var frame = state.Terrain.LocatorFrame(area);
            Vector2 ToMini(Vector2 p) => Rect.NormalizedToPoint(frame,Rect.PointToNormalized(state.Terrain.Area,p));
            Panel(area,MapBase);
            canvas.MapText(area.x + 12,area.y + 16,120,"森林",state.Layout.SceneRooms[0].Color,13);
            if (state.Desert != null)
                canvas.MapText(area.x+64,area.y+16,58,"沙漠",state.Layout.SceneRooms[DesertRoute.First-1].Color,13);
            canvas.MapText(area.xMax - (!state.HasRock ? 108 : 190),area.y + 16,96,"枯水城",state.Layout.SceneRooms[16].Color,13,TextAnchor.MiddleRight);
            if (state.HasRock)
                canvas.MapText(area.xMax-78,area.y+16,66,"岩石圈",state.Layout.SceneRooms[27].Color,13,TextAnchor.MiddleRight);
            foreach (var part in state.Terrain.Geometry.Passages)
            {
                Vector2 min = ToMini(part.rect.min), max = ToMini(part.rect.max);
                Panel(new Rect(min.x,min.y,max.x-min.x+.25f,max.y-min.y+.35f),
                    Color.Lerp(MapBase,state.Layout.SceneRooms[part.room-1].Color,.79f));
            }
            var a = ToMini(state.Unproject(state.Chart.min));
            var b = ToMini(state.Unproject(state.Chart.max));
            var view = Rect.MinMaxRect(a.x-2,a.y-2,b.x+2,b.y+2);
            Panel(view,new Color(1,1,1,.08f));
            GUI.DrawTexture(view,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,MapWhite,1.25f,2);
            Location(ToMini(state.PlayerPoint),4.5f);
            canvas.MapText(area.x,area.yMax - 16,area.width,state.Pad ? "白框是左侧显示的范围" : "点击切换查看位置",MapMuted,13,TextAnchor.MiddleCenter);
        }

        void DrawLift(Rigidbody2D car, float x, float top, float bottom)
        {
            if (!car || !car.gameObject.activeInHierarchy) return;
            var start = state.Project(new Vector2(x,top));
            var end = state.Project(new Vector2(x,bottom));
            if (start.x < state.Chart.xMin - 2 * state.Grid.x || start.x > state.Chart.xMax + 2 * state.Grid.x) return;
            for (float y = start.y; y < end.y; y += 8)
                canvas.Inside(new Rect(start.x-1,y,2,4),Car);
            var b = car.GetComponent<BoxCollider2D>();
            float width = b.size.x * Mathf.Abs(car.transform.lossyScale.x) / H;
            float level = (state.Terrain.OriginY - car.position.y) / H - (car == state.Terrain.TownCar ? .12f : .1f);
            float py = state.Project(new Vector2(x,level)).y;
            float px = start.x - width * state.Grid.x * .5f;
            canvas.Inside(new Rect(px,py-1.5f,width * state.Grid.x,5),Car);
            canvas.Inside(new Rect(px,py-1.5f,width * state.Grid.x,1.35f),MapWhite);
        }

        void MarkItem(Vector2 point)
        {
            var p = state.Project(point - Vector2.up * .7f);
            canvas.Inside(new Rect(p.x-4,p.y-4,8,8),Gold);
        }

        void DrawSave(Vector2 point)
        {
            Vector2 p = state.Project(point - Vector2.up * .87f);
            if (!state.Chart.Contains(p) || Vector2.Distance(p,state.Project(state.PlayerPoint)) < 22) return;
            canvas.Inside(new Rect(p.x-7,p.y-2,14,4),SaveColor);
            canvas.Inside(new Rect(p.x-2,p.y-7,4,14),SaveColor);
        }

        void DrawRoomNames(Vector2 pin)
        {
            for (int i = 0; i < state.LabelCount; i++)
            {
                if (!state.LabelBox(i,pin,out var box,out bool full)) continue;
                var cell = state.Layout.SceneRooms[i];
                bool here = cell == state.CurrentCell;
                bool focus = cell == state.Inspected;
                string label = full ? cell.Id + "  " + cell.Name : cell.Id;
                Color color = here ? Pin : focus ? MapWhite : Color.Lerp(MapWhite,cell.Color,.63f);
                Rounded(box, here || focus ? color : ChartInk, 4);
                canvas.MapText(box.x,box.center.y,box.width,label,here || focus ? MapBase : color,13,TextAnchor.MiddleCenter,true);
            }
        }

        public void DrawTerrain()
        {
            Panel(state.Chart,ChartInk);
            var backdrop = new Color32(19, 37, 53, 255);
            for (int x = 0; x < state.Terrain.Area.xMax; x += 5)
                canvas.Inside(new Rect(state.Project(new Vector2(x,0)).x,state.Chart.y,1,state.Chart.height),backdrop);
            for (int row = -15; row < state.Terrain.Area.yMax; row += 5)
                canvas.Inside(new Rect(state.Chart.x,state.Project(new Vector2(0,row)).y,state.Chart.width,1),backdrop);
            var visible = new Rect(state.Unproject(state.Chart.min),state.Chart.size/state.Grid);
            foreach (var part in state.Terrain.Geometry.Passages)
            {
                if (!visible.Overlaps(part.rect)) continue;
                var cell = state.Layout.SceneRooms[part.room-1];
                float blend = part.room == state.Room ? .49f : cell == state.Inspected ? .42f : state.Visited(part.room) ? .34f : .24f;
                var rect = new Rect(state.Project(part.rect.min),part.rect.size * state.Grid + Vector2.one * .45f);
                canvas.Inside(rect,Color.Lerp(ChartInk,cell.Color,blend));
            }
            foreach (var edge in state.Terrain.Geometry.Edges)
            {
                if (!visible.Overlaps(edge.rect)) continue;
                var color = state.Layout.SceneRooms[edge.room-1].Color;
                float line = edge.floor ? 2.3f : 1.35f;
                var rect = new Rect(state.Project(edge.rect.min) - Vector2.one * (line/2),edge.rect.size * state.Grid + Vector2.one * line);
                canvas.Inside(rect,edge.floor ? Color.Lerp(color,MapWhite,.46f) : color);
            }
            foreach (var wall in state.Terrain.ClimbWalls)
            {
                if (!visible.Overlaps(wall)) continue;
                foreach (var edge in state.Terrain.Geometry.Edges)
                {
                    float x = edge.rect.x;
                    if (edge.rect.width > 0 || (Mathf.Abs(x-wall.xMin) > .01f && Mathf.Abs(x-wall.xMax) > .01f)) continue;
                    float start = Mathf.Max(wall.yMin,edge.rect.yMin), end = Mathf.Min(wall.yMax,edge.rect.yMax);
                    if (end <= start) continue;
                    var p = state.Project(new Vector2(x,start));
                    canvas.Inside(new Rect(p.x-1.4f,p.y,2.8f,(end-start)*state.Grid.y),Gold);
                }
            }
            foreach (var platform in state.Terrain.Platforms)
            {
                if (!visible.Overlaps(platform)) continue;
                var p = state.Project(platform.min);
                float width = platform.width * state.Grid.x;
                canvas.Inside(new Rect(p.x,p.y,width,Mathf.Max(3,platform.height * state.Grid.y)),Ledge);
            }
            foreach (var gate in state.Terrain.Gates)
            {
                var size = Vector2.Max(gate.size * state.Grid,Vector2.one * 3);
                canvas.Inside(new Rect(state.Project(gate.min),size),BarrierColor);
            }
            DrawLift(state.Terrain.Lift,LiftX,UpperY,LowerY);
            DrawLift(state.Terrain.PathCar,86.8f,18.10f,24.10f);
            DrawLift(state.Terrain.QueenCar,108.13168f,state.Terrain.QueenTop,16f);
            DrawLift(state.Terrain.TownCar,TownCarX,TownTop,TownBottom);
            DrawSave(new Vector2(28.6f,10.4f));
            DrawSave(Rest);
            DrawSave(TownSave);
            if (state.Desert != null)
            {
                DrawSave(DesertRoute.Save);
                if (state.Desert.Learned) DrawSave(DesertRoute.Skill);
                else MarkItem(DesertRoute.Skill);
            }
            if (state.HasRock)
            {
                DrawSave(RockRoute.Save);
                if (state.WallJump) DrawSave(RockRoute.Skill);
                else MarkItem(RockRoute.Skill);
                if (!state.Has(Flag.R19Reward)) MarkItem(RockRoute.Prize);
                if (state.Count >= RockEast.Ladder)
                {
                    if (!state.Has(Flag.R07Reward)) MarkItem(RockEast.RightItem);
                    if (!state.Has(Flag.R09Reward)) MarkItem(RockEast.UpperItem);
                    if (!state.Has(Flag.C03EastChain)) MarkItem(RockEast.Switch + Vector2.up * .7f);
                }
            }
            Vector2 pin = state.Project(state.PlayerPoint);
            DrawRoomNames(pin);
            canvas.DrawMapPin(pin);

            float y = state.Chart.yMax + 23;
            int entries = state.Desert != null ? 10 : !state.HasRock ? 7 : 9;
            float space = state.Chart.width / entries;
            for (int i = 0; i < entries; i++)
            {
                float x = state.Chart.x + i * space + 3;
                Color color = i switch { 0 => Pin, 1 => Ledge, 2 => Car, 3 => SaveColor, 4 => BarrierColor,
                    5 => state.Layout.SceneRooms[0].Color, 6 => state.Layout.SceneRooms[16].Color, 7 => state.Layout.SceneRooms[27].Color,
                    9 => state.Layout.SceneRooms[DesertRoute.First-1].Color, _ => Gold };
                if (i == 0) Location(new Vector2(x+8,y),5.5f);
                if (i == 1 || i == 2) Panel(new Rect(x,y-2,17,4),color);
                if (i == 2) for (int k = -1; k <= 1; k += 2) Panel(new Rect(x+7,y+6*k-2,2,4),color);
                if (i == 3)
                {
                    Panel(new Rect(x+6,y-7,4,14),color);
                    Panel(new Rect(x+1,y-2,14,4),color);
                }
                if (i == 4 || i == 8) Panel(new Rect(x+6,y-7,5,14),color);
                if (i >= 5 && i < 8 || i == 9) Rounded(new Rect(x+1,y-6,13,12),color,2);
                string text = i switch { 0 => "当前位置", 1 => "薄平台", 2 => "升降机", 3 => "存档点",
                    4 => "尚未打开", 5 => "森林", 6 => "枯水城", 7 => "岩石圈", 9 => "沙漠", _ => "蹬墙" };
                canvas.MapText(x+24,y,space-25,text,MapMuted,15);
            }
        }
    }
}
