using System.IO;
using UnityEditor;
using UnityEngine;

namespace SpellPractice
{
    public static class WitchComboBuilder
    {
        const string Root = WitchComboImport.Root;
        const string Path = Root + "WitchCombo.asset";
        // Retime each approved group without changing its relative holds or layer pairing.
        static readonly int[] First = { 0, 5, 8, 13, 17, 20, 23, 29, 34, 37 };
        static readonly int[] Beat = { 0, 70, 100, 200, 320, 390, 440, 580, 700, 780 };

        static Sprite Load(string folder, string name)
        {
            string path = Root + folder + "/" + name;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite || sprite.rect.size != new Vector2(288,176) || sprite.pixelsPerUnit != 96 ||
                Vector2.Distance(sprite.pivot,new Vector2(99,14)) > 0.01f)
                throw new InvalidDataException("Check sprite and pivot " + path);
            return sprite;
        }

        [MenuItem("Tools/Mushroom Queen/Refresh witch combo")]
        public static void Bake()
        {
            var rows = File.ReadAllLines(Root + "Timing.csv");
            if (rows.Length != 38) throw new InvalidDataException("Expected 37 combo rows");
            var art = AssetDatabase.LoadAssetAtPath<WitchCombo>(Path);
            if (!art) art = ScriptableObject.CreateInstance<WitchCombo>();
            var body = new Sprite[37];
            var arc = new Sprite[37];
            var starts = new int[38];
            for (int i = 0; i < body.Length; i++)
            {
                var row = rows[i+1].Split(',');
                if (row[1] != $"combo_{i:00}.png" || row[8] != row[1] || row[7] != "161" ||
                    int.Parse(row[2]) != starts[i]) throw new InvalidDataException(rows[i+1]);
                body[i] = Load("Body",row[1]);
                arc[i] = Load("Arc",row[8]);
                starts[i+1] = starts[i] + int.Parse(row[3]);
            }
            art.body = body;
            art.arc = arc;
            art.flashShader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "QueenFlash.shader");
            if (!art.flashShader) throw new InvalidDataException("Missing flash shader");
            art.startsMs = new int[37];
            for (int b=0; b<Beat.Length-1; b++)
            {
                int from=First[b], to=First[b+1];
                for (int i=from; i<to; i++)
                    art.startsMs[i] = Mathf.RoundToInt(Mathf.Lerp(Beat[b], Beat[b+1],
                        Mathf.InverseLerp(starts[from],starts[to],starts[i])));
            }
            if (!AssetDatabase.Contains(art)) AssetDatabase.CreateAsset(art,Path);
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log("WITCH_COMBO_READY " + AssetDatabase.AssetPathToGUID(Path));
        }

        public static WitchCombo Art => AssetDatabase.LoadAssetAtPath<WitchCombo>(Path);
    }
}
