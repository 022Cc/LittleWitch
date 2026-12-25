Shader "LittleWitch/UI/MainLoading"
{
    Properties
    {
        [PerRendererData] _MainTex ("Night forest", 2D) = "black" {}
        _Flowers ("Painted strip", 2D) = "black" {}
        _FlowerMap ("Flower data (linear)", 2D) = "black" {}
        _Painter ("Painter", 2D) = "black" {}
        [HideInInspector] _Tile ("Column, row, left, top", Vector) = (1,2,766,671)
        [HideInInspector] _Brush ("Tip, light, contact", Vector) = (801,870,0,0)
        [HideInInspector] _Range ("Color front, exposure, opacity", Vector) = (800,800,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Flowers, _FlowerMap, _Painter;
            float4 _Tile, _Brush, _Range;
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Vertex v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Mirror the margins of the backdrop only. The actor always uses unmirrored pixels.
                float2 uv = 1 - abs(frac(i.uv * .5) * 2 - 1);
                uv.y = i.uv.y > 1 ? 1 - .22 * (1 - uv.y) : uv.y;
                float2 p = float2(i.uv.x, 1 - i.uv.y) * float2(1672,941);
                half3 bg = tex2D(_MainTex, uv).rgb;
                float2 band = float2(uv.x, uv.y * (941.0 / 160.0));
                half3 data = tex2D(_FlowerMap, band).rgb;
                half3 painted = tex2D(_Flowers, band).rgb;
                // R is constant across each flower. The narrow band contains every changed pixel.
                float x = data.r * 1672;
                float inside = min(x - _Range.x, _Range.y - x);
                float amount = step(.001, data.r) * _Brush.w * smoothstep(-2, 9, inside);
                float light = saturate(1 - abs(inside - 13) / 62) * data.b;
                half3 flowers = lerp(bg, painted + half3(.32,.21,.064) * light, amount);
                float2 local = p - _Tile.zw;
                float2 cell = clamp(local, .5, 255.5) / 256;
                float2 tileUV = (_Tile.xy + cell) * .125;
                half4 actor = tex2D(_Painter, float2(tileUV.x,1 - tileUV.y));
                float2 foot = (local - float2(144,232)) / float2(85,12);
                float shadow = .52 * (1 - smoothstep(0,1,length(foot)));
                half3 scene = lerp(flowers * (1 - shadow), actor.rgb, actor.a);
                // Keep the low foreground petals, leaving the stepping feet and brush readable.
                scene = lerp(scene, flowers, data.g * smoothstep(898, 910, p.y));
                float2 b = p - _Brush.xy;
                float d = dot(b,b);
                float pulse = _Brush.z;
                float halo = exp(-d / (95 + 300 * pulse)) * (.09 + .29 * pulse);
                float hot = exp(-d / 22) * (.41 + .59 * pulse);
                float spark = pulse * exp(-d / 107) * exp(-min(b.x*b.x,b.y*b.y) / 1.9);
                scene += half3(1,.49,.08) * halo + half3(1,.79,.31) * hot + half3(1,.92,.61) * spark;
                float margin = max(max(-i.uv.x, i.uv.x - 1), i.uv.y - 1);
                return half4(scene * _Range.z * (1 - .6 * smoothstep(0,.27,margin)), _Range.w);
            }
            ENDCG
        }
    }
}
