using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;
using static LittleWitch.Game.UI.UIOverlay;

namespace LittleWitch.Game.World.Region.Forest
{
    internal sealed class ForestBridge
    {
        readonly ModelWorld world;
        readonly HUDController hud;
        GameObject folded, bridge, shortcut;
        Transform bridgeSwitch, shortcutSwitch;
        ForestBridgeView view;
        float framing, frameSpeed;
        bool atDeck;
        internal Transform BridgeTarget => BridgeOpen ? null : bridgeSwitch;
        internal Transform ShortcutTarget => ShortcutOpen ? null : shortcutSwitch;
        public bool BridgeOpen => world.Has(Flag.F14Bridge);
        public bool ShortcutOpen => world.Has(Flag.F16Shortcut);

        internal ForestBridge(ModelWorld world, HUDController hud)
        {
            this.world = world;
            this.hud = hud;
        }

        internal void Bind(WorldAreaData forest)
        {
            var previous = bridge;
            (folded, bridge, shortcut, bridgeSwitch, shortcutSwitch) = forest ? forest.ForestGates : default;
            // 邻区预载也会刷新目标。仍是同一座桥时保留进行中的放桥动作。
            if (bridge != previous || !bridge)
            {
                framing = frameSpeed = 0;
                atDeck = false;
                if (view) view.Pose(BridgeOpen); // 解绑时取消旧场景的触地回调。
                view = bridge ? ForestBridgeView.Attach(folded, bridge, bridgeSwitch) : null;
                ShowBridge(BridgeOpen);
            }
            ShowShortcut(ShortcutOpen);
        }

        public void ApplyProgress()
        {
            ShowBridge(BridgeOpen);
            ShowShortcut(ShortcutOpen);
        }

        public void SetBridge(bool open)
        {
            world.Set(Flag.F14Bridge, open);
            ShowBridge(open);
        }

        internal bool Lowering => BridgeOpen && bridge && !bridge.activeSelf;

        // 只混合本帧的跟随结果。黄标、绳结和右轴同框，上方固定销避开房名栏。
        internal void GuideCamera(Camera camera, RoomTracker rooms, bool standing, bool riding)
        {
            if (rooms.Room != 14 || !view)
            {
                framing = frameSpeed = 0;
                atDeck = false;
                return;
            }
            if (Time.deltaTime <= 0) return;
            var p = rooms.MapPosition;
            // 从桥下跳起经过相同高度时，落到岸上再引导。过桥时保留短跳的地面基线。
            if (riding || p.y > 16.18f || p.y < 14.3f) atDeck = false;
            else if (standing && Mathf.Abs(p.y - 16) < .15f) atDeck = true;
            float enter = Mathf.InverseLerp(108.15f, 109.35f, p.x);
            float leave = Mathf.InverseLerp(118.5f, 114.4f, p.x);
            float target = atDeck ? Mathf.SmoothStep(0, 1, enter * leave) : 0;
            framing = Mathf.SmoothDamp(framing, target, ref frameSpeed, atDeck ? .185f : .135f);
            if (framing < .0001f && p.y <= 16.05f) return;

            float half = camera.orthographicSize * camera.aspect / RoomTracker.H;
            float centerX = Mathf.Min(114.72f, p.x + half - .85f);
            var focus = (Vector3)rooms.Point(centerX, 14.21f);
            var normal = camera.transform.position;
            focus.z = normal.z;
            var frame = Vector3.Lerp(normal, focus, framing);
            if (p.y > 16.05f)
            {
                // 跌到下层时脚底留在提示栏上方，回跳时镜头不越过坑底的土层。
                float lowest = rooms.Point(0, 17.48f).y;
                float highest = rooms.Point(0, p.y - 2).y;
                frame.y = Mathf.Clamp(frame.y, lowest, Mathf.Max(lowest, highest));
            }
            camera.transform.position = frame;
        }

        void ShowBridge(bool open)
        {
            if (!bridge) return;
            folded.SetActive(!open);
            bridge.SetActive(open);
            if (view) view.Pose(open);
            else bridgeSwitch.GetComponent<SpriteRenderer>().color = open ? Accent : Gold;
        }

        void Land()
        {
            if (view) bridge.SetActive(true);
            else ShowBridge(true);
            CoreEntry.Audio?.Play(AudioCue.BridgeLand);
            hud.Tell("吊桥已放下    向右进入枯水城");
        }

        void ShowShortcut(bool open)
        {
            if (!shortcut) return;
            shortcut.SetActive(!open);
            shortcutSwitch.GetComponent<SpriteRenderer>().color = open ? Accent : Gold;
        }

        internal bool Hit(Transform hit)
        {
            if (!hit) return false;
            if (hit == bridgeSwitch)
            {
                if (BridgeOpen) return false;
                // 第一发立即消耗目标并存入进度。桥面和通行提示要等落板。
                world.Set(Flag.F14Bridge);
                CoreEntry.Audio?.Play(AudioCue.Latch);
                folded.SetActive(false);
                CoreEntry.Audio?.Play(AudioCue.Creak);
                if (view)
                {
                    hud.Tell("藤绳断了    等桥落下");
                    view.Release(Land);
                }
                else Land();
            }
            else if (hit == shortcutSwitch)
            {
                world.Set(Flag.F16Shortcut);
                ShowShortcut(true);
                hud.Tell("近路已打开    从下面走回 F04");
            }
            else return false;
            return true;
        }
    }
}
