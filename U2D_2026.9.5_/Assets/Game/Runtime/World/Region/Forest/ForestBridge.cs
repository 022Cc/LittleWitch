using LittleWitch.Game.Data.Model;
using LittleWitch.Game.UI.HUD;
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
            (folded, bridge, shortcut, bridgeSwitch, shortcutSwitch) = forest ? forest.ForestGates : default;
            ApplyProgress();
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

        void ShowBridge(bool open)
        {
            if (!bridge) return;
            folded.SetActive(!open);
            bridge.SetActive(open);
            bridgeSwitch.GetComponent<SpriteRenderer>().color = open ? Accent : Gold;
        }

        void ShowShortcut(bool open)
        {
            if (!shortcut) return;
            shortcut.SetActive(!open);
            shortcutSwitch.GetComponent<SpriteRenderer>().color = open ? Accent : Gold;
        }

        internal bool Hit(Transform hit)
        {
            if (hit == bridgeSwitch)
            {
                SetBridge(true);
                hud.Tell("吊桥已放下    向右进入枯水城");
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
