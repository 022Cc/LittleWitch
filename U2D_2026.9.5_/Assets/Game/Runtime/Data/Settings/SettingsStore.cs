using System;
using LittleWitch.Game.Data.Save;
using UnityEngine;

namespace LittleWitch.Game.Data.Settings
{
    // 独立于进度槽。所有数值按整数百分比或 0/1 保存，离线测试可替换读写函数。
    internal sealed class SettingsStore
    {
        internal enum Item { Master, Music, Effects, Hints, Controls, Count }
        const string TestPrefix = "LittleWitch.TestSettings.";
        readonly string prefix;
        readonly int[] values = new int[(int)Item.Count];
        static SettingsStore current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => current = null;

        internal static SettingsStore Current => current ??= new SettingsStore(PlayerPrefs.GetInt, SaveGame.UsingTestSlot);
        [System.Runtime.CompilerServices.IndexerName("Value")]
        internal int this[Item item] => values[(int)item];
        internal bool Hints => this[Item.Hints] != 0;
        internal bool Controls => this[Item.Controls] != 0;
        internal bool Dirty { get; private set; }

        internal static void ClearTestSettings()
        {
            for (Item item = 0; item < Item.Count; item++) PlayerPrefs.DeleteKey(TestPrefix + item);
            PlayerPrefs.Save();
            if (current?.prefix == TestPrefix) Reset();
        }

        internal SettingsStore(Func<string, int, int> read, bool test = false)
        {
            prefix = test ? TestPrefix : "LittleWitch.Settings.";
            for (Item item = 0; item < Item.Count; item++)
            {
                int max = Maximum(item);
                values[(int)item] = Math.Clamp(read(prefix + item, max), 0, max);
            }
        }

        internal static int Maximum(Item item) => item <= Item.Effects ? 100 : 1;

        internal void Adjust(Item item, int direction)
        {
            int value = this[item];
            int next = Maximum(item) == 1 ? 1 - value : Math.Clamp(value + direction * 5, 0, 100);
            if (value == next) return;
            values[(int)item] = next;
            Dirty = true;
        }

        internal void Set(Item item, int value)
        {
            int clamped = Math.Clamp(value, 0, Maximum(item));
            if (values[(int)item] == clamped) return;
            values[(int)item] = clamped;
            Dirty = true;
        }

        internal void Save() => Save(PlayerPrefs.SetInt, PlayerPrefs.Save);

        internal void Save(Action<string, int> write, Action flush)
        {
            if (!Dirty) return;
            for (Item item = 0; item < Item.Count; item++) write(prefix + item, this[item]);
            flush();
            Dirty = false;
        }
    }
}
