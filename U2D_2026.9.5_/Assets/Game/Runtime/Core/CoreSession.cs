using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Player;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("LittleWitch.Tests")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("LittleWitch.Game.Editor")]

namespace LittleWitch.Game.Core
{
    // 一次 Play 的主线进度。场景只借用模型，不把场景对象带到下一次加载。
    internal sealed class CoreSession
    {
        public ModelPlayer Player { get; }
        public PlayerVitals Vitals { get; }
        public ModelWorld World { get; } = new();
        public ModelCheckpoint Checkpoint { get; } = new();
        internal bool GameplayBlocked { get; set; }
        internal int Generation { get; private set; }

        public CoreSession() : this(ConfigPlayer.Values.Defaults) { }

        public CoreSession(in ConfigPlayer.Values settings)
        {
            Player = new ModelPlayer(settings);
            Vitals = new PlayerVitals(Player);
        }

        public void Reset()
        {
            Generation++;
            Player.Reset();
            Vitals.Restore();
            World.Clear();
            Checkpoint.Clear();
        }
    }
}
