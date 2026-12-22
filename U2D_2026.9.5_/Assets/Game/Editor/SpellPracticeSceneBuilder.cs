using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpellPractice
{
    public static class SpellPracticeSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/SpellPractice.unity";

        private const string MaterialFolder = "Assets/Materials/SpellPractice";

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/Materials", "SpellPractice");

            Material floor = MakeMaterial("Platform", new Color(0.27f, 0.35f, 0.42f));
            Material water = MakeMaterial("Water", new Color(0.10f, 0.27f, 0.40f));
            Material waterline = MakeMaterial("Waterline", new Color(0.21f, 0.53f, 0.70f));
            Material ice = MakeMaterial("Ice", new Color(0.7f, 0.95f, 1f));
            Material dummy = MakeMaterial("Target", new Color(0.90f, 0.61f, 0.33f));
            Material defense = MakeMaterial("Shield", new Color(0.38f, 0.82f, 0.99f));
            Material melee = MakeMaterial("Strike", new Color(1f, 0.88f, 0.49f));
            Material hazard = MakeMaterial("Pulse", SpellPracticeArena.HazardColor);
            Material wallSurface = MakeMaterial("Climb Wall", new Color(0.16f, 0.30f, 0.47f));
            Material crackedStone = MakeMaterial("Cracked Floor", new Color(0.71f, 0.48f, 0.27f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var arena = new GameObject("Spell Practice").AddComponent<SpellPracticeArena>();
            var camera = new GameObject("Main Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.gameObject.AddComponent<AudioListener>();
            camera.transform.position = new Vector3(-11.45f, 1.4f, -12f);
            camera.orthographic = true;
            camera.orthographicSize = 4.3f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.095f, 0.14f);

            float crackedLeft = SpellPracticeArena.CrackedFloorX - SpellPracticeArena.CrackedFloorWidth * 0.5f;
            float crackedRight = SpellPracticeArena.CrackedFloorX + SpellPracticeArena.CrackedFloorWidth * 0.5f;
            BuildTrainingFloor(-28f, crackedLeft, floor);
            BuildTrainingFloor(crackedRight, SpellPracticeArena.WaterLeft, floor);
            BoxCollider2D crackedFloor = BuildCrackedFloor(crackedStone, floor, wallSurface);
            Cube("Platform - left ledge", new Vector3(-26f, 0.52f, 0), new Vector3(2.5f, 1.04f, 1f), floor, true);
            BoxCollider2D leftJumpWall = BuildJumpWall(-1, wallSurface, defense);
            BoxCollider2D rightJumpWall = BuildJumpWall(1, wallSurface, defense);
            Cube("Wall jump start mark", new Vector3(SpellPracticeArena.JumpShaftX, -0.055f, -0.53f),
                new Vector3(1.2f, 0.065f, 0.08f), defense);
            var shaftArrow = new GameObject("Arrow toward the wall jump area").transform;
            shaftArrow.SetPositionAndRotation(new Vector3(-13.65f, 0.28f, -0.56f), Quaternion.Euler(0f, 0f, 90f));
            Chevron(shaftArrow, 0f, 0f, 0f, 0.60f, defense);
            Cube("Platform - far bank", new Vector3(13f, -0.46f, 0), new Vector3(6f, 0.92f, 1f), floor, true);
            Cube("Platform - far step", new Vector3(14.5f, 0.49f, 0), new Vector3(2.4f, 0.98f, 1f), floor, true);
            Cube("Practice lane marking", new Vector3(-1.48f, -0.07f, -0.53f), new Vector3(5.95f, 0.08f, 0.025f), hazard);

            float waterWidth = SpellPracticeArena.WaterRight - SpellPracticeArena.WaterLeft;
            float waterX = SpellPracticeArena.WaterLeft + waterWidth * 0.5f;
            float waterY = SpellPracticeArena.WaterSurface;
            Cube("Water", new Vector3(waterX, waterY - 1.3f, 0.48f), new Vector3(waterWidth, 2.6f, 1f), water);
            Cube("Waterline", new Vector3(waterX, waterY - 0.025f, -0.07f), new Vector3(waterWidth, 0.05f, 0.12f), waterline);

            var tiles = new GameObject[16];
            float tileWidth = waterWidth / tiles.Length;
            var iceGroup = new GameObject("Ice segments").transform;
            for (int i = 0; i < tiles.Length; i++)
            {
                float x = SpellPracticeArena.WaterLeft + tileWidth * (i + 0.5f);
                tiles[i] = Cube($"Ice {i + 1:00}", new Vector3(x, waterY, 0), new Vector3(tileWidth, 0.12f, 1f), ice, true);
                tiles[i].transform.SetParent(iceGroup);
                tiles[i].SetActive(false);
            }

            GameObject targetObject = Cube("Target", new Vector3(-8.2f, 0.63f, 0), new Vector3(0.9f, 1.26f, 0.8f), dummy, true);
            var target = targetObject.GetComponent<BoxCollider2D>();
            target.isTrigger = true;
            LocalEffect(targetObject.transform, "Target center", new Vector3(0f, 0.07f, -0.52f), new Vector3(0.39f, 0.31f, 0.09f), melee);
            GameObject emitter = Cube("Practice pulse emitter", new Vector3(1.5f, 0.58f, 0), new Vector3(0.32f, 1.16f, 0.8f), hazard);

            var player = CreatePlayer(-12.2f);
            player.Configure(arena, leftJumpWall, rightJumpWall);
            arena.Configure(player, camera, target, emitter.GetComponent<Renderer>(), tiles, crackedFloor);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.InvalidOperationException("Could not save the Spell Practice scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SPELL_PRACTICE_SCENE_READY");
        }

        private static void BuildTrainingFloor(float left, float right, Material floor)
        {
            Cube("Platform - training floor", new Vector3((left + right) * 0.5f, -0.46f, 0),
                new Vector3(right - left, 0.92f, 1f), floor, true);
        }

        private static BoxCollider2D BuildCrackedFloor(Material stone, Material floor, Material recess)
        {
            float x = SpellPracticeArena.CrackedFloorX;
            float width = SpellPracticeArena.CrackedFloorWidth;
            Cube("Slam pit - lower landing", new Vector3(x, -1.12f, 0f), new Vector3(width, 0.28f, 1f), floor, true);
            Cube("Slam pit - backdrop", new Vector3(x, -0.49f, 0.6f), new Vector3(width, 0.98f, 0.1f), recess);

            var slab = new GameObject("Cracked floor").transform;
            slab.position = new Vector3(x, -0.135f, 0f);
            var collider = slab.gameObject.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(width, 0.27f);
            LocalEffect(slab, "Stone face", Vector3.zero, new Vector3(width, 0.27f, 1f), stone);
            Vector2[] crack =
            {
                new(-1.03f, 0.11f), new(-0.72f, -0.06f), new(-0.43f, 0.035f), new(-0.10f, -0.105f),
                new(0.14f, 0.07f), new(0.48f, -0.028f), new(0.87f, 0.11f)
            };
            for (int i = 1; i < crack.Length; i++)
                Stroke(slab, "Crack", crack[i - 1], crack[i], -0.52f, 0.048f, floor);
            Stroke(slab, "Crack branch", crack[2], new Vector2(-0.38f, 0.125f), -0.52f, 0.042f, floor);
            Stroke(slab, "Crack branch", crack[5], new Vector2(0.59f, -0.125f), -0.52f, 0.042f, floor);
            return collider;
        }

        internal static SpellPracticePlayer CreatePlayer(float x)
        {
            var actor = new GameObject("Little Witch");
            actor.transform.position = new Vector3(x, SpellPracticePlayer.FootOffset, 0f);
            var box = actor.AddComponent<BoxCollider2D>();
            box.size = new Vector2(SpellPracticePlayer.BodyWidth, SpellPracticePlayer.BodyHeight);
            box.offset = Vector2.up * (SpellPracticePlayer.BodyHeight * 0.5f - SpellPracticePlayer.FootOffset);
            AttachVisual(actor.transform);
            var body = actor.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            return actor.AddComponent<SpellPracticePlayer>();
        }

        public static void AttachVisual(Transform player)
        {
            const string path = "Assets/Characters/LittleWitch/Prefabs/LittleWitch.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player);
            visual.transform.localPosition = new Vector3(0f, -SpellPracticePlayer.FootOffset, -0.8f);
        }

        private static void Stroke(Transform parent, string name, Vector2 from, Vector2 to, float z, float thickness, Material material)
        {
            Vector2 midpoint = (from + to) * 0.5f;
            Vector2 direction = to - from;
            Transform line = LocalEffect(parent, name, new Vector3(midpoint.x, midpoint.y, z),
                new Vector3(direction.magnitude, thickness, 0.06f), material);
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }

        private static BoxCollider2D BuildJumpWall(int side, Material surface, Material marking)
        {
            const float bottom = 1.22f;
            float width = SpellPracticeArena.JumpWallWidth;
            float top = SpellPracticeArena.JumpWallTop;
            float x = SpellPracticeArena.JumpShaftX + side * (SpellPracticeArena.JumpWallHalfGap + width * 0.5f);
            string name = side < 0 ? "Wall jump - left wall and landing" : "Wall jump - right wall and landing";
            GameObject wall = Cube(name, new Vector3(x, (bottom + top) * 0.5f, 0f),
                new Vector3(width, top - bottom, 1f), surface, true);
            LocalEffect(wall.transform, "Landing strip", new Vector3(0f, 0.47f, -0.52f),
                new Vector3(1f, 0.06f, 0.07f), marking);
            for (int i = 0; i < 5; i++)
            {
                float y = -0.37f + i * 0.19f;
                LocalEffect(wall.transform, "Grip strip", new Vector3(-side * 0.461f, y, -0.52f),
                    new Vector3(0.047f, 0.085f, 0.07f), marking);
            }

            return wall.GetComponent<BoxCollider2D>();
        }

        private static void Chevron(Transform parent, float x, float y, float z, float width, Material material)
        {
            var stroke = new Vector3(width * 0.65f, width * 0.23f, 0.065f);
            Transform left = LocalEffect(parent, "Grip mark left", new Vector3(x - width * 0.21f, y, z), stroke, material);
            Transform right = LocalEffect(parent, "Grip mark right", new Vector3(x + width * 0.21f, y, z), stroke, material);
            left.localRotation = Quaternion.Euler(0f, 0f, 42f);
            right.localRotation = Quaternion.Euler(0f, 0f, -42f);
        }

        private static Transform LocalEffect(Transform parent, string name, Vector3 point, Vector3 size, Material material)
        {
            GameObject effect = Cube(name, Vector3.zero, size, material);
            effect.transform.SetParent(parent, false);
            effect.transform.localPosition = point;
            return effect.transform;
        }

        private static GameObject Cube(string name, Vector3 point, Vector3 size, Material material, bool solid = false)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(box.GetComponent<BoxCollider>());
            box.name = name;
            box.transform.position = point;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (solid)
                box.AddComponent<BoxCollider2D>();

            return box;
        }

        private static Material MakeMaterial(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
