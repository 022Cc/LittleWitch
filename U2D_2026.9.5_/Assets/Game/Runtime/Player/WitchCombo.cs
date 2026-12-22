using UnityEngine;

namespace SpellPractice
{
    public sealed class WitchCombo : ScriptableObject
    {
        public Sprite[] body, arc;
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
