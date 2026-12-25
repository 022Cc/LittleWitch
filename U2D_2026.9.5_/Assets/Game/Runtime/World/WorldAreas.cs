using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.Entity.Companion;
using LittleWitch.Game.Entity.Enemy;
using LittleWitch.Game.Entity.Interaction;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.UI.Map;
using LittleWitch.Game.World.Checkpoint;
using LittleWitch.Game.World.Region.City;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.World
{
    // 常驻对象只装配一次。区域可以按任意顺序注册和解绑，包括战斗期间完成预载。
    internal sealed class WorldAreas
    {
        readonly WorldController owner;
        readonly RoomTracker rooms;
        readonly PlayerController player;
        readonly CoreSession session;
        readonly CheckpointController checkpoint;
        readonly HUDController hud;
        readonly EnemyGroup mobs = new();
        readonly WorldShotTargets shooting;
        readonly CompanionHeavy heavy;
        readonly CityController city;
        WorldAreaData area, town, rock;
        ForestUpper upper;
        MapTerrainSource terrain;

        internal WorldAreaData Forest => area;
        internal ForestUpper Upper => upper;
        internal CityController City => city;
        internal EnemyGroup Enemies => mobs;
        internal DesertRoute Desert { get; }
        internal RockRoute Rock { get; private set; }
        internal CompanionParty Party { get; }
        internal ForestBridge Bridge { get; }

        internal WorldAreas(WorldController owner, RoomTracker rooms, PlayerController player, CoreSession session,
            CheckpointController checkpoint, HUDController hud, bool split)
        {
            this.owner = owner;
            this.rooms = rooms;
            this.player = player;
            this.session = session;
            this.checkpoint = checkpoint;
            this.hud = hud;
            hud.Areas = this;
            if (split)
            {
                Desert = new DesertRoute { SlamEnemies = mobs.Slam };
                Desert.Bind(session.Player, session.World, hud, checkpoint);
            }
            if (!split && !owner.queenCar) return;
            Bridge = new ForestBridge(session.World, hud);
            shooting = new WorldShotTargets(hud, mobs, Bridge, Desert);
            var settings = ConfigCompanion.Load(out var art);
            // World 的独立根节点不跟随玩家位移。飞行中的三发子弹共享这个坐标系。
            var view = CompanionView.Create(player.gameObject.scene, art);
            var space = new CompanionSpace(player);
            var wall = new InteractionPracticeRock(view, session.World);
            var ranged = new CompanionRanged(player, owner.SceneCamera, hud, shooting.ShotTargets, shooting.HitTarget, view, space, settings);
            heavy = new CompanionHeavy(player, hud, space, wall, view, settings);
            Party = new CompanionParty(player, hud, ranged, heavy, wall);
            city = new CityController(rooms, checkpoint, player, hud, Party, Bridge, session.World, session.Player);
        }

        internal void Connect(MapTerrainSource terrain)
        {
            this.terrain = terrain;
        }

        internal void Attach(WorldArea source)
        {
            if (source.gameObject.scene == owner.gameObject.scene ||
                source.gameObject.scene.GetPhysicsScene2D() != Physics2D.defaultPhysicsScene)
                throw new System.InvalidOperationException("区域需要与 World 共享默认物理场景");
            var indices = owner.Regions.Indices[source.gameObject.scene.path];
            if (source.bounds?.Length != indices.Count || source.worldShift != owner.worldShift)
                throw new System.InvalidOperationException($"区域房间数或原点错误：{source.gameObject.scene.path}");
            for (int local = 0; local < indices.Count; local++)
            {
                int i = indices[local];
                if (source.bounds[local] != owner.bounds[i])
                    throw new System.InvalidOperationException($"区域坐标与 World 不符：{rooms.Id(i + 1)}");
                // 特殊房才要求玩法引用，普通区域只需入口和边界。
                bool missing = rooms.Id(i + 1) switch
                {
                    "F04" => source.desert?.HasBridge != true,
                    "F06" => !source.pickup,
                    "F13" => !source.battle || !source.lift,
                    "F14" => !source.queenCar || !source.ForestGates.bridgeSwitch || !source.ForestGates.bridge,
                    "C03" => !source.prisonDoor || !source.westChain || !source.eastChain || !source.townCar,
                    "R20" => !source.RockObjects.skill || source.RockObjects.east?.Built != true,
                    "D21" => source.desert?.Built != true || !source.desert.Complete,
                    _ => false
                };
                if (missing) throw new System.InvalidOperationException("缺少机关引用：" + rooms.Id(i + 1));
            }
            Bind(source);
        }

        internal void Bind(WorldAreaData source)
        {
            mobs.Attach(source, rooms);
            if (source.pickup)
            {
                area = source;
                area.pickup.SetActive(!session.Player.Dash);
                if (area.battle)
                {
                    area.battle.player = player;
                    area.battle.arenaCamera = owner.SceneCamera;
                }
                if (area.lift)
                {
                    upper = new ForestUpper(rooms, player, area.lift, area.reward, area.hatch, area.waitingQueen,
                        area.battle, checkpoint, mobs, hud, session.World);
                    upper.ResetUpper(rooms.MapPosition);
                }
                city?.Forest(area, upper);
                Desert?.Attach(false, area.desert);
            }
            if (source.prisonDoor)
            {
                town = source;
                city.Town(town);
            }
            if (source.RockObjects.skill)
            {
                rock = source;
                var objects = source.RockObjects;
                Rock = new RockRoute(checkpoint, player, hud, objects.skill, objects.reward,
                    objects.cover, objects.walls, objects.east, session.Player, session.World);
                Rock.ChainChanged += city.ChainChanged;
            }
            if (source.desert?.Built == true) Desert.Attach(true, source.desert);
            terrain?.Attach(source);
            RefreshTargets();
        }

        void RefreshTargets()
        {
            // 邻区可能在蘑菇 Boss 战开始后才就绪。结束战斗时由 ForestUpper 恢复最新的普通目标。
            if (!owner.InBattle) player.ReplaceTargets(mobs.Targets);
            Bridge?.Bind(area);
            shooting?.Bind(city?.Targets, Rock);
            heavy?.Bind(mobs.Enemies, mobs);
            hud.Attach(upper, city, owner.Streaming != null || owner.townCar);
        }

        internal void Detach(WorldArea source)
        {
            terrain.Detach(source);
            mobs.Detach(source);
            if (source.desert?.Built == true) Desert.Attach(true, null);
            if (area == source)
            {
                if (upper?.Riding == true) player.Lift.Cancel();
                if (area.battle)
                {
                    if (owner.InBattle) player.Configure((MushroomBossBattle)null, null, null);
                    area.battle.gameObject.SetActive(false);
                    area.battle.player = null;
                    area.battle.arenaCamera = null;
                }
                Desert.Attach(false, null);
                upper = null;
                area = null;
                city.Forest(null, null);
            }
            if (town == source)
            {
                city.Town(null);
                town = null;
            }
            if (rock == source)
            {
                player.SetClimbWalls(null);
                Rock.ChainChanged -= city.ChainChanged;
                Rock.East?.Unbind();
                Rock = null;
                rock = null;
            }
            RefreshTargets();
        }
    }
}
