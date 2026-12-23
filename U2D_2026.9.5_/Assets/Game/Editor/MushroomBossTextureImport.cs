using LittleWitch.Game.Entity.Boss.MushroomBoss;
using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    // Keep the original PNG outside Assets at full resolution. Match all canvases
    // at 320 source pixels per world unit, including the oversized effects.
    public sealed class MushroomBossTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Characters/MushroomQueen/") || !assetPath.EndsWith(".png"))
                return;

            var importer = (TextureImporter)assetImporter;
            importer.GetSourceTextureWidthAndHeight(out int w, out _);
            bool stage = assetPath.EndsWith("/Stage.png");
            int size = stage ? 4096 : w == 2048 ? 1024 : 512;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            // Unity preserves the original Sprite rect in world space when downsampling.
            importer.spritePixelsPerUnit = MushroomBossDance.Ppu;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = size;
            importer.textureCompression = stage ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }
    }
}
