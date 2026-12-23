using System;
using System.Linq;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LittleWitch.EditorTools
{
    // 森林保留裂地和五个标记。沙漠独立创建，世界坐标不变。
    public sealed class DesertBuilder
    {
        const float H = PlayerController.H;
        readonly Color sand = new Color32(129,86,61,255), dark = new Color32(74,53,48,255);
        readonly Color edge = new Color32(239,184,115,255), ledge = new Color32(135,221,235,255);
        readonly Color gold = new Color32(255,208,79,255), closed = new Color32(170,125,224,255);
        readonly Color orange = new Color32(250,130,58,255);
        readonly SerializedProperty bounds, desert;
        readonly Vector2 shift;
        readonly Sprite sprite;
        readonly Transform root;
        Transform room;

        [MenuItem("Little Witch/Build Desert Well")]
        public static void Create()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || scene.path != "Assets/Scenes/Forest.unity")
                throw new InvalidOperationException("请先打开已保存的 Forest。");
            var so = new SerializedObject(WorldAreaData.InScene(scene));
            if (so.FindProperty("bounds").arraySize != 16 || GameObject.Find("Desert") || System.IO.File.Exists(ConfigScene.DefaultDesert))
                throw new InvalidOperationException("需要 16 间房的森林，且 Desert.unity 尚未创建。");
            var blocks = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BoxCollider2D>(true));
            var floor = blocks.Single(b => b.name.StartsWith("break ",StringComparison.Ordinal) && b.transform.parent.name == "F04");
            var marks = floor.transform.parent.GetComponentsInChildren<SpriteRenderer>()
                .Where(s => s.name == "Lock" && floor.bounds.Contains(s.transform.position)).ToArray();
            if (marks.Length != 5) throw new InvalidOperationException("请检查 F04 裂地的标记。");
            var field = so.FindProperty("desert");
            field.FindPropertyRelative("bridgeFloor").objectReferenceValue = floor;
            var refs = field.FindPropertyRelative("bridgeMarks");
            refs.arraySize = marks.Length;
            for (int i = 0; i < marks.Length; i++) refs.GetArrayElementAtIndex(i).objectReferenceValue = marks[i].gameObject;

            var sand = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var entry = new GameObject("Desert").AddComponent<WorldArea>();
            SceneManager.MoveGameObjectToScene(entry.gameObject, sand);
            var target = new SerializedObject(entry);
            target.FindProperty("worldShift").vector2Value = so.FindProperty("worldShift").vector2Value;
            var builder = new DesertBuilder(target, floor.GetComponent<SpriteRenderer>().sprite);
            builder.Build();
            target.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(sand, ConfigScene.DefaultDesert))
                throw new System.IO.IOException(ConfigScene.DefaultDesert);
            SceneManager.SetActiveScene(scene);
            EditorSceneManager.CloseScene(sand, true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new System.IO.IOException(scene.path);
            LittleWitch.Game.Editor.EditorWorldTerrain.Rebuild();
        }

        DesertBuilder(SerializedObject so, Sprite sprite)
        {
            this.sprite = sprite;
            bounds = so.FindProperty("bounds");
            desert = so.FindProperty("desert");
            shift = so.FindProperty("worldShift").vector2Value;
            root = ((WorldArea)so.targetObject).transform;
        }

        void Bind(string field,Object value) => desert.FindPropertyRelative(field).objectReferenceValue = value;

        void Build()
        {
            Room("D01",102,20.35f,113.4f,33.9f);
            Wall(102,20.35f,113.4f,21.91f);
            Wall(102,21.91f,102.45f,28.1f);
            Ground(107.18f,24.44f,113.4f,33.9f);
            Ground(102,30.8f,107.18f,33.9f);
            Steps(105.4f,107.18f,25.5f,5,1.06f);
            Box("D11",107.86f,24.42f,109.37f,24.62f,closed);
            for (int i=0;i<3;++i) Box("Folded",108.05f,24.74f+i*.18f,109.18f,24.82f+i*.18f,closed);
            Box("Save",110.82f,23.48f,111.02f,24.27f,ledge);
            Box("Save",110.54f,23.78f,111.3f,23.97f,ledge);

            Room("D02",77,28.1f,102,35.45f);
            Wall(77,28.1f,82.4f,28.49f);
            Wall(86,28.1f,92.15f,29.41f);
            Wall(97.7f,28.1f,102,28.47f);
            Ground(77,30.8f,81.6f,35.45f);
            Ground(81.6f,31.85f,85.3f,35.45f);
            Ground(85.3f,32.9f,93.95f,35.45f);
            Ground(93.95f,31.85f,97.42f,35.45f);
            Ground(97.42f,30.8f,102,35.45f);
            Thin(87.6f,31.85f,91.55f);

            Room("D03",56,28.1f,77,44);
            Wall(56,28.1f,65.05f,35.15f);
            Wall(65.05f,28.1f,66.3f,33.38f);
            Wall(66.3f,28.1f,77,28.45f);
            Ground(70.5f,30.8f,77,44);
            Steps(68.74f,70.5f,31.83f,4,1.03f);
            Ground(66.36f,35.95f,70.5f,44);
            Ground(64.81f,36.98f,66.36f,44);
            Ground(63.32f,38.02f,64.81f,44);
            Ground(56,39.05f,60.75f,44);
            Ground(63.08f,39.05f,63.32f,44);
            Thin(60.75f,40.1f,61.8f);
            Ground(60.75f,41.15f,63.08f,44);
            Box("D09",60.75f,41.12f,63.08f,41.34f,closed);

            Room("D04",42,36,56,44);
            Wall(42,36,51.15f,36.34f);
            Wall(53.1f,36,56,36.34f);
            Bind("exitCover",Block("F04",51.15f,36,53.1f,36.28f,orange).gameObject);
            Ground(42,39.05f,48.25f,44);
            Ground(50.65f,39.05f,56,44);
            // The switch releases the ceiling. Leave a level, walkable floor under it.
            Bind("support",Ground(48.25f,39.05f,50.65f,44));
            Bind("supportMark",Plate("supportMark",48.25f,39.05f));
            Ladder("returnSteps",51.21f,52.24f,35.9f,3,1.05f);

            Room("D05",14,31,42,42);
            Wall(14,31,23.28f,34.57f);
            Wall(23.28f,31,38,32.1f);
            Wall(38,36,42,36.34f);
            Block("D06",14,34.57f,14.35f,38,closed);
            Ground(14,38,30,42);
            Ground(33.6f,38,37.5f,42);
            Ground(37.5f,39.05f,42,42);
            Steps(31.98f,33.6f,39.05f,3,1.05f);

            Room("D08",21,42,35,51);
            Wall(21,42,30,43.26f);
            Wall(21,43.26f,21.44f,51);
            Wall(21.44f,46.4f,23.52f,51);
            Wall(23.52f,43.26f,23.95f,44.87f);
            Wall(23.52f,45.63f,23.95f,51);
            Wall(33.6f,42,35,46.4f);
            Ground(26.35f,46.4f,35,51);
            Steps(31.98f,33.6f,42.2f,4,1.05f);
            Bind("aim",Box("Aim",27.58f,46.32f,28.32f,46.4f,gold));
            Bind("latch",Box("Latch",22.55f,44.9f,23.25f,45.6f,gold));
            Bind("lid",Block("Lid",23.95f,46.4f,26.35f,46.7f,gold).gameObject);
            Ladder("ladder",24.05f,25.25f,47.45f,7,1.05f);

            Room("D21",21,51,39.75f,60);
            Wall(21,51,23.95f,52.1f);
            Wall(26.35f,51,39.75f,52.1f);
            Block("D22",21,52.1f,21.35f,54.8f,closed);
            Ground(21,54.8f,29.3f,60);
            Ground(31.7f,54.8f,34.7f,60);
            Bind("skill",Box("Slam",27.27f,53.95f,27.87f,54.55f,gold));
            Bind("bottomPlate",Plate("bottomPlate",29.3f,54.8f).AddComponent<BoxCollider2D>());
            Steps(29.3f,30.14f,55.85f,2,1.05f);
            Ground(29.3f,57.95f,31.7f,60);
            Box("D24",29.3f,57.92f,31.7f,58.14f,closed);
            Bind("sidePlate",Plate("sidePlate",34.7f,54.8f).AddComponent<BoxCollider2D>());
            Thin(34.7f,55.85f,35.54f);
            Wall(37.1f,54.8f,39.75f,55.22f);
            Wall(39.52f,52.1f,39.75f,54.8f);
            Block("D15",39.52f,55.22f,39.75f,56.9f,closed);
            Ground(34.7f,56.9f,39.75f,60);
        }

        void Room(string id,float l,float t,float r,float b)
        {
            room = new GameObject(id).transform;
            room.SetParent(root);
            int i = bounds.arraySize++;
            bounds.GetArrayElementAtIndex(i).rectValue = Rect.MinMaxRect(l,t,r,b);
        }

        GameObject Box(string id,float l,float t,float r,float b,Color color,int order = -8)
        {
            var go = new GameObject(id);
            go.transform.SetParent(room);
            go.transform.position = shift + new Vector2((l+r)/2,36-(t+b)/2)*H;
            go.transform.localScale = new Vector3((r-l)*H,(b-t)*H,1);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return go;
        }

        BoxCollider2D Block(string id,float l,float t,float r,float b,Color color) =>
            Box(id,l,t,r,b,color,-12).AddComponent<BoxCollider2D>();

        void Wall(float l,float t,float r,float b) => Block("Wall",l,t,r,b,dark);

        BoxCollider2D Ground(float l,float t,float r,float b)
        {
            var ground = Block("Ground",l,t,r,b,sand);
            Box("Edge",l,t,r,t+.075f,edge,-10);
            return ground;
        }

        GameObject Plate(string field,float x,float y)
        {
            var plate = Box(field,x,y,x+2.4f,y+.17f,orange,-9);
            for (int i=0;i<4;i++)
            {
                float start = x+.35f+.53f*i;
                var mark = Box("Crack",start,y,start+.09f,y+.17f,dark);
                mark.transform.SetParent(plate.transform);
            }
            return plate;
        }

        void Thin(float l,float y,float r)
        {
            var box = Block("Platform",l,y,r,y+.12f,ledge);
            box.usedByEffector = true;
            var effector = box.gameObject.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.surfaceArc = 154;
            Box("Edge",l,y,r,y+.035f,Color.white,-9);
        }

        void Steps(float l,float r,float y,int count,float step)
        {
            for (int i=0;i<count;++i) Thin(l,y+i*step,r);
        }

        void Ladder(string field,float l,float r,float y,int count,float step)
        {
            var parent = room;
            room = new GameObject(field).transform;
            room.SetParent(parent);
            float end = y+(count-1)*step;
            Box("Rail",l,y-.5f,l+.055f,end+.3f,dark,-13);
            Box("Rail",r-.055f,y-.5f,r,end+.3f,dark,-13);
            Steps(l,r,y,count,step);
            Bind(field,room.gameObject);
            room.gameObject.SetActive(false);
            room = parent;
        }
    }
}
