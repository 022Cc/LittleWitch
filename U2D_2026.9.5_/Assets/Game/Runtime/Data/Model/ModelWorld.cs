using System.Collections.Generic;

namespace LittleWitch.Game.Data.Model
{
    internal sealed class ModelWorld
    {
        // 用房号和具名事件标识进度，不使用场景数组下标或 Unity 实例 ID。
        public enum Flag
        {
            F02Saved = 1, F11Reward = 2, F12Rested = 3, F13Queen = 4, F14Bridge = 5, F16Shortcut = 6,
            C03Saved = 7, C03WestChain = 8, C03EastChain = 9, C06Door = 10, C06Reward = 11,
            R19Reward = 12, R07Reward = 13, R09Reward = 14,
            D08Ladder = 15, D04Shortcut = 16, D21Bottom = 17, D21Side = 18,
            F14PracticeRock = 101
        }

        readonly HashSet<string> visited = new();
        readonly HashSet<Flag> flags = new();
        internal IEnumerable<string> VisitedRooms => visited;
        internal IEnumerable<Flag> Flags => flags;
        internal int Revision { get; private set; }

        public int VisitCount => visited.Count;
        public bool Visited(string room) => visited.Contains(room);
        public void Visit(string room)
        {
            if (!string.IsNullOrEmpty(room) && visited.Add(room)) Revision++;
        }

        public bool Has(Flag id) => flags.Contains(id);
        public void Set(Flag id, bool value = true)
        {
            if (value ? flags.Add(id) : flags.Remove(id)) Revision++;
        }

        public void Clear()
        {
            Revision++;
            visited.Clear();
            flags.Clear();
        }
    }
}
