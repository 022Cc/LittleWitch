using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    public sealed class WitchComboImport : AssetPostprocessor
    {
        internal const string Root = "Assets/Characters/LittleWitch/MeleeCombo/";
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root) || !assetPath.EndsWith(".png")) return;
            var texture = (TextureImporter)assetImporter;
            texture.textureType = TextureImporterType.Sprite;
            texture.spriteImportMode = SpriteImportMode.Single;
            texture.spritePixelsPerUnit = 96;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.mipmapEnabled = false;
            texture.alphaIsTransparency = true;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            texture.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            // Idle's 60px pivot plus 39px of transparent padding on this canvas.
            settings.spritePivot = new Vector2(99f / 288, 14f / 176);
            texture.SetTextureSettings(settings);
        }
    }
}
