using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.City;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.UI.UIOverlay;
using static LittleWitch.Game.World.Region.Forest.ForestUpper;

namespace LittleWitch.Game.UI.HUD
{
    // 正式游玩画面由 uGUI 的 HUDHealth、PromptView、AbilityNotice 承担。
    // 这里仅保留回存档点的短暂黑幕过渡，以及编辑器下按 F2 手动开启的落点调试标。
    internal sealed class HUDController
    {
        readonly UIOverlay overlay;
        readonly RoomTracker rooms;
        readonly Camera sceneCamera;
        readonly PlayerController player;
        ForestUpper upper;
        internal WorldAreas Areas { private get; set; }
        bool guide;
        float respawnUntil;
        int Room => rooms.Room;
        public bool Guide => guide;

        public HUDController(UIOverlay overlay, RoomTracker rooms, Camera camera, PlayerController player)
        {
            this.overlay = overlay;
            this.rooms = rooms;
            sceneCamera = camera;
            this.player = player;
        }

        public void Attach(ForestUpper upper, CityController city, bool branches)
        {
            this.upper = upper;
        }

        public void ReadShortcuts()
        {
#if UNITY_EDITOR
            if (player.Input.DebugPressed) guide = !guide;
#endif
        }

        public void Tell(string text, float duration = 1.6f) { }

        internal void Respawn()
        {
            respawnUntil = Time.unscaledTime + .36f;
        }

        internal void PrepareEntry(bool dash) { }

#if UNITY_EDITOR
        // F04 -> F03. The guide is only a visual overlay and never moves the player.
        static readonly Vector2[] Landings = {
            new(47.86f,26.1f),new(50.02f,25.1f),new(53.48f,24.25f),new(52.14f,23.36f),
            new(50.26f,22.16f),new(48.72f,20.91f),new(47.38f,19.72f),new(48.01f,18.5f),
            new(49.38f,17.3f),new(51.22f,16.15f),new(50.81f,14.95f),new(53.05f,13.8f),
            new(56.04f,12.65f),new(58.06f,11.52f),new(56.84f,10.4f)
        };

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
#endif

        public void Draw(float w, float h, float scale, bool dash, bool complete, bool canRest)
        {
#if UNITY_EDITOR
            if (guide && (Room == 3 || Room == 4))
            {
                for (int i = 0; i < Landings.Length; i++)
                {
                    var m = Landings[i];
                    var anchor = sceneCamera.WorldToScreenPoint(rooms.Point(m.x, m.y));
                    float x = anchor.x / scale, y = h - anchor.y / scale;
                    if (x < 16 || x > w - 16 || y < 16 || y > h - 16) continue;
                    Panel(new Rect(x - 16, y - 16, 32, 32), Gold);
                    overlay.TextAt(new Rect(x - 16, y - 16, 32, 32), (i + 1).ToString(), Ink, 20, TextAnchor.MiddleCenter);
                }
            }
            if (upper != null && guide && Room >= 8) UpperGuide(w, h, scale);
#endif
            if (Time.unscaledTime < respawnUntil)
            {
                float opacity = Mathf.SmoothStep(0, 1, (respawnUntil - Time.unscaledTime) / .36f);
                Panel(new Rect(0, 0, w, h), new Color(.035f, .045f, .1f, opacity));
            }
        }
    }
}
