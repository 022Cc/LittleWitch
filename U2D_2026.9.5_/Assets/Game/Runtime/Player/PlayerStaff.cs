using UnityEngine;

namespace SpellPractice
{
    // 没有女王组件的场景也能引用同一份动作资源，无需改场景或复制帧。
    public sealed class PlayerStaff : ScriptableObject
    {
        public WitchCombo combo;
    }
}
