Shader "Witch/TerrainFade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        _Fade ("底端渐隐比例", Range(0.01, 1)) = 0.3
        _TopFade ("顶端渐隐比例", Range(0, 1)) = 0
        [Toggle] _MossOnly ("只保留草沿和垂苔", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment TerrainFrag
            #include "UnitySprites.cginc"
            half _Fade, _TopFade, _MossOnly;
            fixed4 TerrainFrag(v2f input) : SV_Target
            {
                half alpha = smoothstep(0, _Fade, input.texcoord.y);
                alpha *= smoothstep(0, max(_TopFade, 0.0001), 1 - input.texcoord.y);
                fixed4 c = SpriteFrag(input);
                if (_MossOnly > 0.5)
                {
                    // 草沿下方的青灰岩纹淡入地层，留下偏黄绿的垂苔。
                    half moss = smoothstep(0.006, 0.032, min(c.r, c.g) - c.b);
                    moss *= smoothstep(-0.009, 0.001, c.g - c.r) * smoothstep(0.43, 0.63, input.texcoord.y);
                    alpha *= max(moss, smoothstep(0.54, 0.81, input.texcoord.y));
                }
                return c * alpha;
            }
            ENDCG
        }
    }
}
