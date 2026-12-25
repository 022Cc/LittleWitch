using LittleWitch.Game.Entity.Player;
using UnityEngine;

namespace LittleWitch.Game.UI.Ability
{
    [CreateAssetMenu(menuName = "Little Witch/Ability Notice", fileName = "Ability")]
    public sealed class AbilityNoticeConfig : ScriptableObject
    {
        public Sprite icon;
        public string abilityName;
        [Tooltip("操作说明，可用 <color=#FFCA66>文字</color> 高亮关键词。")]
        public string instruction;
        public string description;

        [Header("按键提示（留空时只显示操作说明）")]
        public string keyPrefix = "按";
        public string keyboard;
        public string gamepad;
        [Tooltip("留空时沿用通用手柄提示。")]
        public string playStation;

        internal string Key(PromptDevice device) => device switch
        {
            PromptDevice.KeyboardMouse => keyboard,
            PromptDevice.PlayStation when !string.IsNullOrEmpty(playStation) => playStation,
            _ => gamepad
        };
    }
}
