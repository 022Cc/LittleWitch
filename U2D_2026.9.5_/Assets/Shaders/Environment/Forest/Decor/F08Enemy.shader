Shader "Witch/F08Enemy"
{
    Properties
    {
        [PerRendererData] _MainTex ("小怪", 2D) = "white" {}
        [HideInInspector] _Color ("Color", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnitySprites.cginc"
            v2f vert(appdata_t v)
            {
                // 原物体的缩放也是受击范围。保留它，只给脚底为轴心的外观还原尺寸并对齐底边。
                float2 scale = float2(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21));
                v.vertex.xy /= max(scale, 0.0001);
                v.vertex.y -= 0.5;
                return SpriteVert(v);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = SampleSpriteTexture(i.texcoord);
                // EnemyGroup 在受击期间把原来的橙色切到白色。
                c.rgb = lerp(c.rgb, fixed3(1,1,1), step(0.99, i.color.b));
                c.a *= i.color.a;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
