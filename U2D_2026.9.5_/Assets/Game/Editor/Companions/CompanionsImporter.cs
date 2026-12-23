using UnityEditor;
using UnityEngine;

namespace LittleWitch.Game.Editor
{
    // 运行时按固定格子切 Sprite，导入时必须保留原始像素和透明边缘。
    internal sealed class CompanionsImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Characters/Companions/") || !assetPath.EndsWith(".png")) return;
            var texture = (TextureImporter)assetImporter;
            texture.textureType = TextureImporterType.Default;
            texture.maxTextureSize = 4096;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.alphaIsTransparency = true;
            texture.isReadable = false;
            texture.mipmapEnabled = false;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            // 桌面 BC7 共用色彩与透明度端点，透明扩色区会出现灰块。BC3 独立编码透明度。
            // 默认平台已有的高质量压缩由图集配置决定，重导入时保留。桌面格式在下方单独指定。
            if (texture.textureCompression != TextureImporterCompression.CompressedHQ)
                texture.textureCompression = TextureImporterCompression.Compressed;
            var desktop = texture.GetPlatformTextureSettings("Standalone");
            desktop.name = "Standalone";
            desktop.overridden = true;
            desktop.maxTextureSize = 4096;
            desktop.format = TextureImporterFormat.DXT5;
            texture.SetPlatformTextureSettings(desktop);
        }
    }
}
