using UnityEngine;

namespace LittleWitch.Game.Entity.Player
{
    public sealed class PlayerComboAnimation : ScriptableObject
    {
        public Sprite[] body, arc;
        public Sprite lowerStaff, tuckStaff;
        public Sprite runFront, runBack;
        public Shader flashShader;
        public int[] startsMs;

        public int Frame(float ms)
        {
            int i = 0;
            while (i + 1 < startsMs.Length && startsMs[i + 1] <= ms) i++;
            return i;
        }
    }
}
