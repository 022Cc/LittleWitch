using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpellPractice;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.EditorTools
{
    // Build once into a separate playable scene. All blocks remain editable in the hierarchy.
    public sealed class RockBuilder
    {
        const string Path = "Assets/Scenes/ForestF01ToR20.unity";
        const float H = SpellPracticePlayer.H;
        readonly List<BoxCollider2D> grips = new();
        readonly List<Rect> areas = new();
        readonly Color stone = new Color32(81,74,117,255), ceiling = new Color32(53,49,82,255);
        readonly Color top = new Color32(185,175,228,255), ledge = new Color32(149,220,232,255);
        readonly Color gold = new Color32(255,199,93,255), violet = new Color32(176,122,232,255);
        Transform root, room;
        Vector2 shift;
        Sprite sprite;
        GameObject skill, prize, cover;

        [MenuItem("Little Witch/Build Rock R01 to R20")]
        public static void Create()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.isDirty || scene.name != "ForestF01ToC11" || File.Exists(Path))
                throw new InvalidOperationException("需要打开已保存的 ForestF01ToC11，且目标场景尚未创建。");
            var route = UnityEngine.Object.FindFirstObjectByType<ForestRoute>();
            var stop = UnityEngine.Object.FindObjectsByType<BoxCollider2D>(FindObjectsSortMode.None)
                .Single(b => b.name == "R01" && b.transform.parent.name == "C09");
            var so = new SerializedObject(route);
            if (so.FindProperty("bounds").arraySize != 27) throw new InvalidOperationException("请检查房间清单。");
            if (!EditorSceneManager.SaveScene(scene,Path)) throw new IOException(Path);
            new RockBuilder().Build(so,stop);
            new RockBuilder().BuildEast(so);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(Path);
        }

        [MenuItem("Little Witch/Extend Rock to R10")]
        public static void Extend()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.isDirty || scene.path != Path)
                throw new InvalidOperationException("请先打开已保存的 ForestF01ToR20。");
            var so = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<ForestRoute>());
            new RockBuilder().BuildEast(so);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException(Path);
        }

        void BuildEast(SerializedObject so)
        {
            var bounds = so.FindProperty("bounds");
            root = GameObject.Find("Rock").transform;
            if (bounds.arraySize != 34 || root.Find("R04"))
                throw new InvalidOperationException("仅限尚未接入东链的 34 间房场景。");
            shift = so.FindProperty("worldShift").vector2Value;
            sprite = root.Find("R03/R04").GetComponent<SpriteRenderer>().sprite;
            string[] exits = {"R03/R04","R03/R13","R01/R15","R01/R16"};
            var stops = exits.Select(path => root.Find(path).gameObject).ToArray();
            var roof = root.Find("R01").GetComponentsInChildren<BoxCollider2D>().Single(box =>
                Mathf.Abs((box.transform.position.x-shift.x)/H - 213.55f)<.01f &&
                Mathf.Abs(box.transform.localScale.x/H - 4.9f)<.01f);
            roof.gameObject.SetActive(false);
            foreach (var stop in stops) stop.SetActive(false);
            var east = so.FindProperty("rockEast");
            RightBranch(east);
            EastChain(east);
            ReturnLadder(east);
            int from = bounds.arraySize;
            bounds.arraySize += areas.Count;
            for (int i=0;i<areas.Count;i++) bounds.GetArrayElementAtIndex(from+i).rectValue = areas[i];
            var walls = so.FindProperty("rockWalls");
            from = walls.arraySize;
            walls.arraySize += grips.Count;
            for (int i=0;i<grips.Count;i++) walls.GetArrayElementAtIndex(from+i).objectReferenceValue = grips[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        GameObject Item(float x,float floor)
        {
            var obj = Box("Reward",x-.23f,floor-.97f,x+.23f,floor-.51f,new Color32(104,245,199,255),-4);
            obj.transform.rotation = Quaternion.Euler(0,0,45);
            return obj;
        }

        void RightBranch(SerializedProperty east)
        {
            Room("R04",245,8,260.5f,16);
            Solid(245,8,247.3f,10.14f);
            Solid(247.3f,8,250,9.04f);
            Solid(250,8,254,8.19f);
            Solid(254,8,256.9f,9.05f);
            Solid(256.9f,8,260.5f,9.92f);
            Solid(245,12.78f,248.72f,16,true);
            Solid(248.72f,11.73f,251.15f,16,true);
            Solid(251.15f,10.68f,253.53f,16,true);
            Solid(253.53f,11.73f,255.3f,16,true);
            Solid(255.3f,12.78f,260.5f,16,true);
            Room("R05",260.5f,8,274,16);
            Solid(260.5f,8,265.6f,9.92f);
            Solid(269.88f,8,274,9.02f);
            Solid(260.5f,12.78f,267.2f,16,true);
            Solid(267.2f,11.72f,274,16,true);
            Thin(266.1f,10.67f,267.94f);
            Thin(267.95f,9.62f,269.72f);
            Thin(265.83f,8.57f,267.76f);
            // The two pairs are offset. The ledge in between is safe to stand on.
            Room("R06",274,-4.4f,284,16);
            Solid(274,-4.4f,278,-2.36f);
            Solid(278,-4.4f,282.3f,-3.47f);
            Solid(282.3f,-4.4f,284,-2.11f);
            Grip(274,.55f,279,4.54f,true,true);
            Grip(281.1f,.55f,284,4.54f,false,true);
            Grip(274,6.32f,275.9f,9.82f,true,true);
            Grip(278,6.32f,284,9.82f,false,true);
            Solid(274,11.72f,284,16,true);
            Solid(283.5f,4.54f,284,6.32f);
            Solid(283.5f,9.82f,284,11.72f);
            Thin(275.97f,10.69f,277.35f);
            Thin(279.65f,5.29f,281.03f);
            Room("R07",284,-4.4f,297,6.32f);
            Solid(284,-4.4f,286.32f,-2.11f);
            Solid(286.32f,-4.4f,291.43f,-2.73f);
            Solid(291.43f,-4.4f,296.35f,-3.15f);
            Solid(296.35f,-4.4f,297,6.32f);
            Solid(284,.55f,286.54f,6.32f,true);
            Solid(286.54f,1.6f,288.84f,6.32f,true);
            Solid(288.84f,.55f,290.75f,6.32f,true);
            Solid(290.75f,1.6f,293,6.32f,true);
            Solid(293,-.5f,296.35f,6.32f,true);
            Thin(291.47f,.58f,292.93f);
            east.FindPropertyRelative("rightReward").objectReferenceValue = Item(294.35f,-.5f);
            Room("R08",261,-6,274,4.8f);
            Solid(261,-6,264.53f,-2.34f);
            Solid(264.53f,-6,270.43f,-3.43f);
            Solid(270.43f,-6,274,-2.36f);
            Solid(261,.55f,265.19f,4.8f,true);
            Solid(269.81f,.55f,274,4.8f,true);
            Solid(265.19f,2.65f,269.81f,4.8f,true);
            Thin(265.21f,1.6f,266.54f);
            Thin(268.46f,1.6f,269.79f);
            Box("Jump",264.58f,.49f,265.03f,.55f,gold,-7);
            Box("Jump",269.98f,.49f,270.43f,.55f,gold,-7);
            Room("R09",260.5f,4.8f,274,8);
            Solid(260.5f,4.8f,261.2f,8);
            Solid(261.2f,4.8f,274,5.02f);
            Solid(261.2f,7.53f,265.6f,8,true);
            Solid(269.88f,7.53f,274,8,true);
            Solid(272,5.02f,274,7.53f);
            Thin(267.72f,7.53f,269.88f);
            east.FindPropertyRelative("upperReward").objectReferenceValue = Item(263.1f,7.53f);
        }

        void EastChain(SerializedProperty east)
        {
            Room("R10",245,-8.75f,261,4.8f);
            Solid(245,-8.75f,246.8f,-2.43f);
            Stop("R11",246.8f,-5.34f,249.42f,-5.05f);
            Solid(249.42f,-8.75f,251.36f,-3.34f);
            Solid(251.36f,-8.75f,254.64f,-4.56f);
            Solid(254.64f,-8.75f,258.65f,-3.34f);
            Solid(258.65f,-8.75f,261,-2.34f);
            Solid(245,.55f,247.63f,4.8f,true);
            Solid(247.63f,-.50f,250.03f,4.8f,true);
            Solid(250.03f,.55f,255.97f,4.8f,true);
            Solid(255.97f,-.50f,258.37f,4.8f,true);
            Solid(258.37f,.55f,261,4.8f,true);
            // R11 is reserved for double jump. The underside can be walked under.
            Thin(246.83f,-2.66f,248.31f);
            var blue = new Color32(89,230,205,255);
            var line = new Color32(162,137,97,255);
            var hanging = new GameObject("Taut chain").transform;
            hanging.SetParent(room);
            for (int i=0; i<8; i++)
            {
                float half = i%2 == 0 ? .058f : .135f, y = -4.56f + .32f*i;
                Box("Link",253-half,y,253+half,y+.29f,line,-7).transform.SetParent(hanging);
            }
            Box("Aim",248.15f,-.56f,249.51f,-.5f,gold,-7).transform.SetParent(hanging);
            Box("Aim",256.49f,-.56f,257.85f,-.5f,gold,-7).transform.SetParent(hanging);
            var latch = Box("East latch",252.7f,-1.95f,253.3f,-1.35f,gold,-4);
            latch.transform.rotation=Quaternion.Euler(0,0,45);
            var released = new GameObject("Loose chain").transform;
            released.SetParent(room);
            for (int i=0;i<8;i++)
            {
                float x=252.02f+i*.25f, y=.26f+.14f*Mathf.Sin(i*.94f);
                Box("Link",x,y-.055f,x+.23f,y+.055f,blue,-6).transform.SetParent(released);
            }
            released.gameObject.SetActive(false);
            east.FindPropertyRelative("latch").objectReferenceValue = latch;
            east.FindPropertyRelative("hanging").objectReferenceValue = hanging.gameObject;
            east.FindPropertyRelative("released").objectReferenceValue = released.gameObject;

            Room("R13",232,-8.75f,245,2.6f);
            Solid(232,-8.75f,237.13f,-6.12f);
            Solid(237.13f,-8.75f,240,-4.65f);
            Solid(240,-8.75f,245,-2.43f);
            Solid(232,-3.5f,234.54f,-1.12f,true);
            Solid(232,1.55f,239.6f,2.6f,true);
            Grip(239.6f,1.55f,240.25f,2.6f,true,true);
            Grip(242.35f,1.55f,243.03f,2.6f,false,true);
            Solid(243.03f,1.55f,244.12f,2.6f,true);
            Solid(244.12f,.55f,245,2.6f,true);
            Thin(235.23f,.52f,237.03f);
            Thin(237.08f,-.51f,239.05f);
            Thin(234.85f,-1.52f,236.69f);
            Thin(236.05f,-2.52f,237.82f);
            Room("R14",211.1f,-8.75f,232,-1.25f);
            Solid(211.1f,-8.75f,214.1f,-6.1f);
            Solid(214.1f,-8.75f,218.24f,-7.24f);
            Solid(218.24f,-8.75f,225.56f,-6.6f);
            Solid(225.56f,-8.75f,229.68f,-5.38f);
            Solid(229.68f,-8.75f,232,-6.12f);
            Solid(211.1f,-3.5f,214.8f,-1.25f,true);
            Solid(214.8f,-4.54f,217.16f,-1.25f,true);
            Solid(217.16f,-3.5f,220.76f,-1.25f,true);
            Solid(220.76f,-2.46f,229.15f,-1.25f,true);
            Solid(229.15f,-3.5f,232,-1.25f,true);
            Thin(222.18f,-3.52f,224.06f);
            east.FindPropertyRelative("waterGate").objectReferenceValue = Gate("Water gate",211.1f,-6.1f,211.4f,-3.5f);
        }

        GameObject Gate(string id,float l,float t,float r,float b)
        {
            var obj = Stop(id,l,t,r,b);
            obj.GetComponent<SpriteRenderer>().color = new Color32(244,138,85,255);
            return obj;
        }

        void ReturnLadder(SerializedProperty east)
        {
            Room("R15",198.6f,-8.75f,211.1f,5.88f);
            Solid(198.6f,-8.75f,200.19f,5.88f);
            Solid(200.19f,-8.75f,201.19f,-6.1f);
            Stop("A10",201.19f,-7.82f,203.43f,-7.53f);
            Solid(203.43f,-8.75f,211.1f,-6.1f);
            Solid(206.7f,-3.5f,211.1f,5.88f,true);
            Solid(200.19f,4.14f,204.4f,5.88f,true);
            Thin(205.31f,5.17f,206.67f);
            Thin(202.28f,3.05f,204.06f);
            Thin(200.32f,1.96f,202.23f);
            Thin(202.02f,.87f,203.68f);
            Thin(204.14f,-.22f,206.45f);
            Thin(202.5f,-1.31f,204.15f);
            Thin(201.09f,-2.4f,202.72f);
            Thin(203.37f,-3.5f,205.07f);
            Room("R16",211.1f,-1.25f,232,5.88f);
            Solid(211.1f,-1.25f,212.45f,5.88f);
            Solid(212.45f,-1.25f,232,-1.08f);
            Solid(215.72f,1.55f,222.1f,5.88f,true);
            Solid(222.1f,2.34f,226.45f,5.88f,true);
            Solid(226.45f,1.55f,232,5.88f,true);
            Solid(216,5.88f,232,8);
            Thin(214.3f,2.57f,215.72f);
            Thin(214.3f,3.59f,215.72f);
            Thin(214.3f,4.61f,215.72f);
            east.FindPropertyRelative("ladderGate").objectReferenceValue = Gate("Ladder gate",212.45f,5.64f,215.72f,5.88f);
            room = root.Find("R01");
            Solid(211.1f,5.88f,212.45f,7.27f);
            Solid(215.72f,5.88f,216,9.73f);
            // Leave a clear descent on the left of the old camp platforms.
            foreach (Transform part in room)
            {
                if (part.name != "Platform" && part.name != "Edge") continue;
                float height = 36 - (part.position.y-shift.y)/H;
                if (height < 7.2f || height > 9.6f) continue;
                part.position = new Vector3(shift.x+205.99f*H,part.position.y,part.position.z);
                part.localScale = new Vector3(1.36f*H,part.localScale.y,1);
            }
            Thin(205.31f,6.2f,206.67f);
            Thin(211.12f,11.77f,212.96f);
            Thin(211.84f,10.75f,213.05f);
            room = new GameObject("Ladder").transform;
            room.SetParent(root.Find("R16"));
            for (int i=0;i<4;i++) Thin(214.3f,5.63f+i*1.02f,215.72f);
            var rail = new Color32(93,158,182,255);
            foreach (float x in new[]{214.48f,215.54f}) Box("Rail",x,2.57f,x+.05f,9.68f,rail,-16);
            room.gameObject.SetActive(false);
            east.FindPropertyRelative("steps").objectReferenceValue = room.gameObject;
        }

        void Build(SerializedObject so,BoxCollider2D stop)
        {
            shift = so.FindProperty("worldShift").vector2Value;
            sprite = stop.GetComponent<SpriteRenderer>().sprite;
            HideEntrance(stop);
            root = new GameObject("Rock").transform;
            Entry();
            Well();
            ReturnPath();
            var bounds = so.FindProperty("bounds");
            int from = bounds.arraySize;
            bounds.arraySize += areas.Count;
            for (int i=0;i<areas.Count;i++) bounds.GetArrayElementAtIndex(from+i).rectValue = areas[i];
            var walls = so.FindProperty("rockWalls");
            walls.arraySize = grips.Count;
            for (int i=0;i<grips.Count;i++) walls.GetArrayElementAtIndex(i).objectReferenceValue = grips[i];
            so.FindProperty("rockSkill").objectReferenceValue = skill;
            so.FindProperty("rockReward").objectReferenceValue = prize;
            so.FindProperty("rockCover").objectReferenceValue = cover;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void HideEntrance(BoxCollider2D stop)
        {
            stop.gameObject.SetActive(false);
            foreach (Transform part in stop.transform.parent)
                if (part.name=="Stripe" && Mathf.Abs(part.position.x-stop.transform.position.x)<.18f)
                    part.gameObject.SetActive(false);
        }

        void Room(string name,float l,float t,float r,float b)
        {
            room = new GameObject(name).transform;
            room.SetParent(root);
            areas.Add(Rect.MinMaxRect(l,t,r,b));
        }

        GameObject Box(string name,float l,float t,float r,float b,Color color,int order=-12)
        {
            var go = new GameObject(name);
            go.transform.SetParent(room);
            go.transform.position = shift + new Vector2((l+r)/2,36-(t+b)/2)*H;
            go.transform.localScale = new Vector3((r-l)*H,(b-t)*H,1);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return go;
        }

        BoxCollider2D Solid(float l,float t,float r,float b,bool floor=false)
        {
            var go=Box((floor?"Floor ":"Rock ")+l+", "+t,l,t,r,b,floor ? stone : ceiling);
            if (floor) Box("Surface",l,t,r,t+.056f,top,-10);
            return go.AddComponent<BoxCollider2D>();
        }

        void Grip(float l,float t,float r,float b,bool right,bool floor=false)
        {
            grips.Add(Solid(l,t,r,b,floor));
            float edge = right ? r-.068f : l;
            Box("Climb",edge,t,edge+.068f,b,gold,-8);
            for (float y=t+.22f; y<b-.1f; y+=.42f)
                Box("Mark",edge+(right?-.105f:0),y,edge+.068f+(right?0:.105f),y+.044f,gold,-8);
        }

        void Thin(float l,float y,float r)
        {
            var go = Box("Platform",l,y,r,y+.13f,ledge);
            var box=go.AddComponent<BoxCollider2D>();
            box.usedByEffector = true;
            var effector=go.AddComponent<PlatformEffector2D>();
            effector.useOneWay=true;
            effector.surfaceArc=154;
            Box("Edge",l,y,r,y+.04f,new Color32(220,255,255,255),-9);
        }

        GameObject Stop(string id,float l,float t,float r,float b)
        {
            var obj=Box(id,l,t,r,b,violet,-9);
            obj.AddComponent<BoxCollider2D>();
            return obj;
        }

        void Entry()
        {
            Room("R01",198.6f,5.88f,216,16);
            Solid(198.6f,5.88f,201,10.08f);
            Solid(201,5.88f,204.4f,8.9f);
            Stop("R15",204.4f,5.88f,206.7f,6.2f);
            Thin(204.4f,7.23f,205.9f);
            Thin(205.14f,8.31f,206.7f);
            Thin(204.3f,9.39f,205.8f);
            Thin(205.4f,10.47f,207.1f);
            Thin(204.3f,11.55f,206.04f);
            Solid(206.7f,5.88f,211.1f,8.45f);
            Solid(211.1f,5.88f,216,7.27f);
            Stop("R16",215.72f,7.27f,216,9.73f);
            Solid(213.05f,9.73f,216,10.13f,true);
            Solid(198.6f,12.78f,206.9f,16,true);
            Grip(206.9f,12.78f,208.2f,18.7f,true,true);
            cover=Stop("R18 cover",208.2f,12.78f,210.3f,13.03f);
            Grip(210.3f,12.78f,211.8f,17.26f,false,true);
            Solid(211.8f,12.78f,216,16,true);
            var blue = new Color32(93,198,255,255);
            Box("Save",202.20f,11.71f,202.4f,12.52f,blue,-5);
            Box("Save",201.9f,12.01f,202.7f,12.21f,blue,-5);
            Room("R02",216,8,232,16);
            Solid(216,8,219,10.13f);
            Solid(219,8,222,9.57f);
            Solid(222,8,226.48f,8.74f);
            Solid(226.48f,8,229.2f,9.31f);
            Solid(229.2f,8,232,10.02f);
            Solid(216,12.78f,221.8f,16,true);
            Solid(226.48f,12.78f,232,16,true);
            Box("Jump",221.12f,12.72f,221.58f,12.78f,gold,-7);
            Box("Jump",226.72f,12.72f,227.18f,12.78f,gold,-7);
            Thin(222.18f,13.74f,223.72f);
            Thin(224.37f,14.76f,226.3f);
            Thin(222.62f,15.78f,224.42f);
        }

        void Well()
        {
            Room("R03",232,2.6f,245,20.8f);
            Solid(232,2.6f,236,10.02f);
            Solid(236,2.6f,239.6f,8.63f);
            Grip(239.6f,2.6f,240.25f,10.92f,true);
            Stop("R13",240.25f,2.6f,242.35f,2.88f);
            Grip(242.35f,2.6f,243.03f,10.92f,false);
            Solid(243.03f,2.6f,245,10.14f);
            Thin(240.11f,11.7f,242.54f);
            Stop("R04",244.7f,10.14f,245,12.78f);
            Solid(232,12.78f,235.4f,20.8f,true);
            Grip(235.4f,12.78f,236.7f,18,true,true);
            Solid(235.4f,18,239.45f,20.8f,true);
            Grip(238.8f,12.78f,245,16.61f,false,true);
            Solid(244.25f,16.61f,245,19.05f);
            Grip(239.45f,19.05f,240.6f,23.38f,true,true);
            Grip(242.7f,19.05f,245,24.75f,false,true);

            Room("R20",229,20.8f,245,29.4f);
            Solid(229,20.8f,236,21.08f);
            Grip(232.9f,21.08f,234.32f,24.35f,false);
            Solid(234.32f,21.08f,239.45f,22.55f);
            Solid(232.9f,25.8f,235.1f,29.4f,true);
            Stop("R21",235.1f,25.8f,237.5f,26.06f);
            Solid(235.1f,26.06f,237.5f,29.4f);
            Solid(237.5f,25.8f,239.8f,29.4f,true);
            Solid(239.8f,24.75f,245,29.4f,true);
            Solid(230.8f,25.8f,232.9f,29.4f,true);
            Grip(229,23.15f,230.8f,29.4f,true,true);
            skill=Box("Wall jump",236.03f,24.83f,236.57f,25.37f,gold,-4);
        }

        void ReturnPath()
        {
            Room("R19",210,20.8f,229,29.4f);
            Grip(228.1f,23.15f,229,29.4f,false,true);
            Solid(225.3f,20.8f,229,21.08f);
            Grip(224.6f,21.08f,226,24.35f,true);
            Solid(215.5f,20.8f,225.3f,22.07f);
            Solid(210,20.8f,212,25.8f);
            Solid(210,25.8f,219.3f,29.4f,true);
            Solid(219.3f,24.8f,221.7f,29.4f,true);
            Solid(221.7f,25.8f,228.1f,29.4f,true);
            prize=Box("Reward",220.27f,23.83f,220.73f,24.29f,new Color32(104,245,199,255),-4);
            prize.transform.rotation=Quaternion.Euler(0,0,45);
            Thin(212.25f,24.76f,213.79f);
            Thin(213.73f,23.72f,215.35f);
            Thin(212.2f,22.68f,213.75f);
            Thin(213.69f,21.64f,215.35f);
            Room("R18",202,16,216,20.8f);
            Solid(202,16,206.9f,18.7f);
            Solid(202,18.7f,211.5f,20.8f,true);
            Solid(211.5f,19.75f,212,20.8f,true);
            Solid(215.5f,19.75f,216,20.8f,true);
            Solid(211.8f,16,216,16.73f);
            Thin(212.17f,20.60f,213.75f);
            Room("R17",216,16,232,20.8f);
            Solid(216,16,221.8f,16.73f);
            Solid(226.48f,16,229.06f,16.73f);
            Solid(229.06f,16,232,19.75f);
            Solid(216,19.75f,232,20.8f,true);
            Thin(224.08f,16.8f,225.9f);
            Thin(222.54f,17.82f,224.31f);
            Thin(220.95f,18.84f,222.74f);
        }
    }
}
