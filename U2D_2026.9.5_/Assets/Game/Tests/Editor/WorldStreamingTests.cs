using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using NUnit.Framework;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using LittleWitch.Game.World.Streaming;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;
using static LittleWitch.Game.World.WorldTerrain;

namespace LittleWitch.Tests
{
    public sealed class WorldStreamingTests
    {
        const string Csv = "header\n" +
            "A01,A,start,,0,0,1,2,3,,B01 / B02,,V01\n" +
            "B01,B,one,,1,0,1,1,1,A01,,,\n" +
            "B02,B,two,,1,1,1,1,1,A01,,,\n" +
            "V01,new,virtual,,0,2,1,1,2,,V02,A01,\n" +
            "V02,planned,later,,1,2,1,1,1,V01,,,";
        static readonly string[] Ids = { "A01", "B01", "B02", "V01" };
        static readonly Rect[] Bounds = { new(0,0,20,20), new(20,0,12,10), new(20,10,12,10), new(0,20,20,35) };
        static ConfigScene.Region[] Mapping() => new ConfigScene.Region[]
        {
            new() { region = "A", path = "Assets/A.unity" },
            new() { region = "B", path = "Assets/B.unity" },
            new() { region = "new", path = "Assets/Virtual.unity" }
        };

        static StreamingRegions Build(ConfigScene.Region[] mapping, string csv = Csv) =>
            new(new RoomLayout(csv, Ids), Bounds, ConfigScene.DefaultWorld, mapping, new ConfigScene.Lock[0]);

        [Test]
        public void TwoNeighborsWithTwoEntrancesAndVirtualAreaNeedOnlyThreeScenes()
        {
            var regions = Build(Mapping());
            Assert.AreEqual(3, regions.Portals.Count);
            var paths = new HashSet<string>();
            regions.Demand(0, new Vector2(15,15), new Rect(10,10,5,5), paths);
            CollectionAssert.AreEquivalent(new[] { "Assets/A.unity", "Assets/B.unity", "Assets/Virtual.unity" }, paths);
            Assert.AreEqual(3, regions.Index("V01"));
            Assert.Throws<System.FormatException>(() => regions.Index("V02"));
            regions.Demand(1, new Vector2(25,5), new Rect(20,0,10,10), paths);
            Assert.AreEqual(2, paths.Count);
            Assert.IsFalse(paths.Contains("Assets/Virtual.unity"));
        }

        [Test]
        public void RejectBadOwnershipAndAsymmetricOrMisalignedExits()
        {
            var mapping = Mapping();
            mapping[2].region = "missing";
            Assert.Throws<System.FormatException>(() => Build(mapping));
            mapping[2].region = "A";
            Assert.Throws<System.FormatException>(() => Build(mapping));
            mapping = Mapping();
            mapping[2].path = mapping[1].path;
            Assert.Throws<System.FormatException>(() => Build(mapping));
            Assert.Throws<System.FormatException>(() => new RoomLayout(Csv, new[] { "A01", "A01" }));
            Assert.Throws<System.FormatException>(() => Build(Mapping(), Csv.Replace("V02,A01,", "V02,,")));
            Assert.Throws<System.FormatException>(() => Build(Mapping(), Csv.Replace("B01 / B02,,V01", "B01 / B02 / V01,,")
                .Replace(",,V02,A01,", ",A01,V02,,")));
        }

        [Test]
        public void RegisteredRoomsUseRealSceneEdgesAndIgnorePlannedNeighbors()
        {
            var root = System.Environment.GetEnvironmentVariable("LITTLEWITCH_TEST_ASSETS") ?? "Assets";
            string Read(string path) => System.IO.File.ReadAllText(System.IO.Path.Combine(root, path));
            string yaml = Read("Scenes/World.unity");
            string config = Read("Resources/Config/Scene/Scene.asset");
            string Name(Group group) => Regex.Unescape(group.Value.Trim().Trim('"'));
            var ids = Regex.Matches(yaml, @"(?m)^  - ([A-Z]\d\d)\s*$").Cast<Match>()
                .Select(m => m.Groups[1].Value).ToArray();
            var layout = new RoomLayout(Read("Resources/WorldRooms.csv"), ids);
            var boss = layout.SceneRooms.Single(c => c.Id == "F13");
            var next = layout.SceneRooms.Single(c => c.Id == "F14");
            Assert.AreEqual("蘑菇 Boss", boss.Name);
            Assert.AreEqual("击败蘑菇 Boss", boss.Exits.Single(e => e.To == next).Requirement);
            Assert.AreEqual("击败蘑菇 Boss", next.Exits.Single(e => e.To == boss).Requirement);
            var roomBounds = Regex.Match(yaml, @"(?ms)^  bounds:.*?(?=^  worldShift:)").Value;
            var rects = Regex.Matches(roomBounds, @"(?m)^    x: (\S+)\s+y: (\S+)\s+width: (\S+)\s+height: (\S+)")
                .Cast<Match>().Select(m =>
                {
                    float Value(int i) => float.Parse(m.Groups[i].Value, System.Globalization.CultureInfo.InvariantCulture);
                    return new Rect(Value(1), Value(2), Value(3), Value(4));
                }).ToArray();
            var mapping = Regex.Matches(config, @"- region: (.+)\s+path: (\S+)").Cast<Match>()
                .Select(m => new ConfigScene.Region { region = Name(m.Groups[1]), path = Name(m.Groups[2]) }).ToArray();
            var locks = Regex.Matches(config, @"- requirement: (.+)\s+flag: (\d+)").Cast<Match>()
                .Select(m => new ConfigScene.Lock { requirement = Name(m.Groups[1]), flag = (Flag)int.Parse(m.Groups[2].Value) }).ToArray();
            var graph = new StreamingRegions(layout, rects, ConfigScene.DefaultWorld, mapping, locks);
            Assert.GreaterOrEqual(layout.Rooms.Count, 150);
            for (int i = 1; i <= DesertRoute.Bottom; i++) Assert.AreEqual(RoomTracker.RoomId(i), ids[i-1]);
            var original = graph.Portals.Where(p => p.A < 52 && p.B < 52).ToArray();
            Assert.AreEqual(4, original.Length);
            void Edge(string from, string to, Flag flag)
            {
                var link = original.Single(p => ids[p.A] == from && ids[p.B] == to);
                Assert.AreEqual(flag, link.Flag);
            }
            Edge("F14", "C01", Flag.F14Bridge);
            Edge("F04", "D04", Flag.D04Shortcut);
            Edge("C09", "R01", 0);
            Edge("D01", "C05", 0);
            var needed = new HashSet<string>();
            graph.Demand(graph.Index("C05"), new Vector2(115,24), new Rect(110,19,11,10), needed);
            CollectionAssert.IsSubsetOf(new[] { "F14", "D01", "C05" }.Select(id => graph.Paths[graph.Index(id)]), needed);
            graph.Demand(graph.Index("R20"), RockRoute.Skill, new Rect(231,22,10,7), needed);
            Assert.AreEqual(1, needed.Count);
        }

        [Test]
        public void MapUsesSharedShortcutFlagEvenWithNoSceneLoaded()
        {
            var world = new ModelWorld();
            var map = new WorldTerrain();
            map.shapes.Add(new Shape { kind = Kind.Gate, flag = Flag.D04Shortcut });
            map.shapes.Add(new Shape { kind = Kind.Gate, flag = Flag.D04Shortcut });
            map.shapes.Add(new Shape { kind = Kind.Platform, flag = Flag.D04Shortcut, whenSet = true });
            map.shapes.Add(new Shape { kind = Kind.Wall });
            var gates = new List<Rect>();
            var platforms = new List<Rect>();
            var walls = new List<Rect>();
            map.Capture(world, false, walls, new List<Rect>(), platforms, gates);
            Assert.AreEqual(2, gates.Count);
            Assert.AreEqual(0, platforms.Count);
            Assert.AreEqual(1, walls.Count);
            gates.Clear();
            walls.Clear();
            world.Set(Flag.D04Shortcut);
            int revision = world.Revision;
            map.Capture(world, false, walls, new List<Rect>(), platforms, gates);
            Assert.AreEqual(0, gates.Count);
            Assert.AreEqual(1, platforms.Count);
            Assert.AreEqual(1, walls.Count);
            Assert.AreEqual(revision, world.Revision);
            Assert.AreEqual(0, world.VisitCount);
        }
    }
}
