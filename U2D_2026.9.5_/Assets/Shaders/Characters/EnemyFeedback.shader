Shader "LittleWitch/EnemyFeedback"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _Flash ("Flash", Range(0,1)) = 0
        [PerRendererData] _FlashColor ("Flash Color", Color) = (1,1,1,1)
        [PerRendererData] _Dissolve ("Dissolve", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half _Flash, _Dissolve;
            fixed4 _FlashColor;
            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
                fixed4 color : COLOR;
            };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.color = v.color;
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.rgb = lerp(c.rgb, _FlashColor.rgb, _Flash);
                // 同一世界坐标使用同一阈值，让四个死亡图层一起消散。
                float2 cell = floor(i.world * 64);
                float noise = frac(52.982 * frac(dot(cell, float2(.06711056, .00583715))));
                c.a *= saturate((noise - _Dissolve * 1.08) * 12.5 + 1);
                return c;
            }
            ENDCG
        }
    }
}
