using System;
using System.Globalization;
using System.IO;
using System.Linq;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.Editor
{
    public static class MushroomBossBuilder
    {
        const string Root = "Assets/Characters/MushroomQueen/";
        const string ScenePath = "Assets/Scenes/MushroomQueen.unity";

        static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + path);
            if (!sprite) throw new InvalidDataException("Missing Mushroom Boss sprite " + path);
            return sprite;
        }

        static float Number(string n) => float.Parse(n, CultureInfo.InvariantCulture);

        // Source CSVs use seconds for the attack clips and milliseconds for stun and finale.
        static MushroomBossDance.Clip Read(string file, string layer, int sprite = 0, int start = 1,
            int duration = 2, string effect = null, int fx = -1, string stage = null, bool millis = false)
        {
            var rows = File.ReadLines(Root + "Timing/" + file + ".csv").Skip(1)
                .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Split(','))
                .Where(row => stage == null || row[1] == stage).ToArray();
            var frames = new MushroomBossDance.Frame[rows.Length];
            // Wave is a standalone effect track, with no character frame.
            string mainFolder = (layer == "Wave" ? "Effects/" : "Sprites/") + layer + "/";
            float origin = Number(rows[0][start]), scale = millis ? 0.001f : 1;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                string name = Path.GetFileName(row[sprite]);
                string fxName = fx < 0 ? name.Replace("dive_", "dive_fx_") : Path.GetFileName(row[fx]);
                frames[i] = new MushroomBossDance.Frame
                {
                    time = (Number(row[start]) - origin) * scale,
                    body = Load(mainFolder + name),
                    effect = effect != null && fxName.Length > 0 ? Load("Effects/" + effect + "/" + fxName) : null,
                    offset = file == "Dive" || file == "LowJump" ? new Vector2(Number(row[3]), Number(row[4])) :
                        file == "Combo" ? new Vector2(Number(row[3]), Number(row[5])) :
                        file == "Retreat" ? new Vector2(Number(row[3]), 0) :
                        layer == "Brake" ? new Vector2(Number(row[6]) - Number(rows[0][6]), 0) : Vector2.zero
                };
            }
            return new MushroomBossDance.Clip
            {
                frames = frames,
                endOffset = frames.Last().offset + (file == "Retreat" || file == "Combo"
                    ? Vector2.right * Number(rows.Last()[4]) : Vector2.zero),
                duration = frames.Last().time + Number(rows.Last()[duration]) * scale
            };
        }

        static MushroomBossDance.Clip Stun(string name) => Read(name, name, 2, 4, 5, "Stars_" + name, 3, millis: true);

        static void BakeP0(MushroomBossDance dance)
        {
            dance.lowJump = Read("LowJump", "Dive");
            dance.retreat = Read("Retreat", "Retreat");
            dance.combo = Read("Combo", "Combo");
            dance.comboWave = Read("ComboWave", "Wave", duration: 3);
            var arcs = File.ReadAllLines(Root + "Timing/ComboArc.csv").Skip(1).ToArray();
            for (int i = 0; i < arcs.Length; i++)
            {
                var row = arcs[i].Split(',');
                if (!Mathf.Approximately(Number(row[1]), dance.combo.frames[i].time))
                    throw new InvalidDataException("Combo arc out of sync at " + i);
                dance.combo.frames[i].effect = Load("Effects/" + (row[0].StartsWith("arc") ? "Arc/" : "Fade/") + row[0]);
            }
            var wave = File.ReadLines(Root + "Timing/ComboWave.csv").Skip(1).First().Split(',');
            dance.comboImpact = Number(wave[2]);
            dance.comboWaveX = Number(wave[4]) / MushroomBossDance.Ppu;
            if (arcs.Length != 23 || dance.combo.frames.Length != 54 || dance.lowJump.frames.Length != 43 ||
                dance.retreat.frames.Length != 16 || dance.comboWave.frames.Length != 20 ||
                !Mathf.Approximately(dance.combo.frames[44].time, dance.comboImpact) ||
                !Mathf.Approximately(dance.comboImpact, 2.15f) ||
                !Mathf.Approximately(dance.combo.duration, 2.79f) ||
                !Mathf.Approximately(dance.combo.endOffset.x, 1008) ||
                !Mathf.Approximately(dance.lowJump.endOffset.x, 1620) ||
                !Mathf.Approximately(dance.retreat.endOffset.x, -268.8f))
                throw new InvalidDataException("P0 timeline does not match the approved animation.");
        }

        [MenuItem("Tools/Mushroom Boss/Refresh dance timelines")]
        public static void Bake()
        {
            var dance = AssetDatabase.LoadAssetAtPath<MushroomBossDance>(Root + "Dance.asset");
            if (!dance)
            {
                dance = ScriptableObject.CreateInstance<MushroomBossDance>();
                AssetDatabase.CreateAsset(dance, Root + "Dance.asset");
            }
            dance.idle = Read("Idle", "Idle");
            dance.walk = Read("Walk", "Walk");
            dance.hit = Read("Hit", "Hit");
            dance.spinUp = Read("Spin", "Spin", 2, 4, 5, "Arc", 3, "spin_up");
            dance.spin = Read("Spin", "Spin", 2, 4, 5, "Arc", 3, "spin_fast");
            dance.brake = Read("Spin", "Brake", 2, 4, 5, "Fade", 3, "recover");
            dance.stomp = Read("Stomp", "Stomp");
            dance.wave = Read("Wave", "Wave", duration: 3);
            dance.dive = Read("Dive", "Dive", effect: "Trail");
            dance.stumble = Stun("01_失衡");
            dance.dizzy = Stun("02_眩晕循环");
            dance.recover = Stun("03_恢复");
            dance.death = Read("Death", "Death", 3, 0, 1, "Spores", 4, millis: true);
            BakeP0(dance);
            EditorUtility.SetDirty(dance);
            AssetDatabase.SaveAssets();
        }

        static SpriteRenderer Layer(string name, int order, Transform parent = null)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            if (parent) renderer.transform.SetParent(parent, false);
            return renderer;
        }

        static BoxCollider2D Box(string name, Vector2 position, Vector2 size)
        {
            var box = new GameObject(name).AddComponent<BoxCollider2D>();
            box.transform.position = position;
            box.size = size;
            return box;
        }

        public static void CreateScene()
        {
            Bake();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var battle = new GameObject("Mushroom Boss Battle").AddComponent<MushroomBossBattle>();
            WitchComboBuilder.Bake();
            battle.melee = WitchComboBuilder.Art;
            battle.dance = AssetDatabase.LoadAssetAtPath<MushroomBossDance>(Root + "Dance.asset");
            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.gameObject.AddComponent<AudioListener>();
            camera.orthographic = true;
            camera.orthographicSize = 4.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.02f, 0.09f);
            camera.transform.position = new Vector3(0, 2.75f, -10);
            battle.arenaCamera = camera;

            var stage = Layer("Moonlit ballroom", -100);
            stage.sprite = Load("Stage.png");
            stage.transform.position = new Vector3(0, 2.75f, 2);
            stage.transform.localScale = Vector3.one * (16.12f / stage.sprite.bounds.size.x);
            battle.stage = stage;
            Box("Stage", new Vector2(0, -0.5f), new Vector2(18, 1));
            var leftWall = Box("Left boundary", new Vector2(-7.85f, 4), new Vector2(1, 10));
            var rightWall = Box("Right boundary", new Vector2(7.85f, 4), new Vector2(1, 10));
            var queen = Layer("Mushroom Boss", -5);
            queen.sprite = battle.dance.idle.frames[0].body;
            queen.flipX = true;
            queen.transform.position = new Vector3(3.25f, 559f / MushroomBossDance.Ppu);
            battle.queen = queen;
            battle.effects = Layer("Arcs, stars and spores", -3, queen.transform);
            battle.wave = Layer("Thorn wave", 2);

            battle.player = SpellPracticeSceneBuilder.CreatePlayer(-3.25f);
            battle.player.Configure(battle, leftWall, rightWall);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Could not save " + ScenePath);
            Debug.Log("QUEEN_SCENE_READY");
        }

        [MenuItem("Tools/Mushroom Boss/Build P0 Windows demo")]
        public static void BuildWindows()
        {
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/MushroomQueen_P0/MushroomQueen_P0.exe",
                BuildTarget.StandaloneWindows64, BuildOptions.CompressWithLz4);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException(report.summary.result.ToString());
        }
    }
}
