Shader "Witch/ForestForeground"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("透明图集", 2D) = "white" {}
        _Region ("图集左、上、右、下 (像素)", Vector) = (0, 0, 1536, 1024)
        _Layout ("左、上、宽、高 (H)", Vector) = (0, 0, 20, 9)
        _Room ("房间宽、高、初始镜头高度、接续左房宽度 (H)", Vector) = (20, 9, 5.5, 0)
        _ScrollX ("横向滚动比例", Range(0, 1.5)) = 1.18
        _ScrollY ("纵向滚动比例", Range(0, 1.2)) = 1.04
        _FadeBottom ("底部渐隐比例", Range(0, 1)) = 0
        _FadeRight ("右侧渐隐比例", Range(0, 1)) = 0
        _RoomFade ("房间边缘渐隐宽度，左、上、右、下 (H)", Vector) = (0,0,0,0)
        _Softness ("柔化程度", Range(0, 2)) = 0.6
        _Tint ("颜色与不透明度", Color) = (1, 1, 1, 1)
        [Toggle(_BARK_ON)] _Bark ("替换主干树皮", Float) = 0
        [NoScaleOffset] _BarkTex ("树皮图集", 2D) = "black" {}
        _BarkTint ("树皮颜色与混合比例", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _BARK_ON
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Region, _Layout, _Room, _RoomFade;
            float _ScrollX, _ScrollY, _FadeBottom, _FadeRight, _Softness;
            half4 _Tint;
            #if defined(_BARK_ON)
                sampler2D _BarkTex;
                half4 _BarkTint;

                // 按 F01 左树的局部坐标选中主干和向右上方延伸的粗枝，保留原图轮廓与叶片。
                half BarkMask(float2 p, half4 tree)
                {
                    float trunk = (1 - smoothstep(0.17, 0.225, p.x)) * smoothstep(0.21, 0.35, p.y);
                    float width = lerp(0.115, 0.035, smoothstep(0.15, 0.78, p.x));
                    float d = abs(p.y + 0.51 * p.x - 0.386);
                    float limb = (1 - smoothstep(width, width + 0.034, d)) * (1 - smoothstep(0.74, 0.86, p.x));
                    float ivy = abs(p.y + p.x * 0.66 - 0.67);
                    float twig = abs(p.y + p.x * 0.35 - 0.48) + max(0.08 - p.x, 0);
                    half clear = smoothstep(0.026, 0.082, min(ivy, twig));
                    half green = (tree.g - dot(tree.rb, half2(0.75, 0.25))) / max(tree.g, 0.097);
                    half leaf = smoothstep(0.07, 0.23, green) * (1 - smoothstep(0.67, 0.75, p.y));
                    return max(trunk, limb) * clear * (1 - leaf);
                }
            #endif
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 edgeDistance : TEXCOORD1; };

            Varyings vert(float4 vertex : POSITION)
            {
                // 与远景共用房间左上角和出生点机位。离开房间后停止偏移。
                float2 room = max(_Room.xy, 0.001);
                float2 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xy;
                float2 halfView = float2(length(unity_WorldToObject[0].xyz), length(unity_WorldToObject[1].xyz))
                    / max(abs(float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11)), 0.0001);
                float dx = clamp(eye.x + 0.5 - halfView.x, 0, max(0, 1 - 2 * halfView.x)) * room.x;
                // 横跨房间的前景在左右两侧保持完全相同的偏移。
                if (_Room.w > 0)
                    dx = clamp((eye.x + 0.5 - halfView.x) * room.x + _Room.w, 0, max(0, _Room.w - 2 * halfView.x * room.x));
                float dy = clamp((0.5 - eye.y) * room.y - _Room.z, -2.5, 1.5);
                float2 origin = _Layout.xy - float2(_Room.w, 0) + float2(dx, dy) * (1 - float2(_ScrollX, _ScrollY)) * unity_OrthoParams.w;
                float2 size = max(_Layout.zw, 0.001);

                // 裁剪到本房间，同时保留图集上对应的取样范围。
                float2 corner = float2(vertex.x + 0.5, 0.5 - vertex.y);
                float2 roomPos = clamp(origin + size * corner, 0, room);
                vertex.xy = (roomPos / room - 0.5) * float2(1, -1);
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                // 图集边缘可能在房间之外，按实际裁剪位置收掉被切断的叶片。
                o.edgeDistance = float4(roomPos, room - roomPos) / max(_RoomFade, 0.0001);
                o.uv = (roomPos - origin) / size;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = lerp(_Region.xy, _Region.zw, i.uv) * _MainTex_TexelSize.xy;
                half4 c = tex2Dbias(_MainTex, float4(uv.x, 1 - uv.y, 0, _Softness));
                #if defined(_BARK_ON)
                    half4 bark = tex2Dbias(_BarkTex, float4(uv.x, 1 - uv.y, 0, _Softness));
                    half mask = BarkMask(i.uv, c) * smoothstep(0.62, 0.96, min(c.a, bark.a));
                    c.rgb = lerp(c.rgb, bark.rgb * _BarkTint.rgb, mask * _BarkTint.a);
                #endif
                half edge = _FadeRight > 0 ? smoothstep(0.025, 0.025 + max(_FadeRight, 0.001), 1 - i.uv.x) : 1;
                // 斜枝末端淡入林雾，保留上方蜗牛的完整轮廓。
                edge *= _FadeBottom > 0 ? smoothstep(0.025, 0.025 + max(_FadeBottom, 0.001), 1 - i.uv.y) : 1;
                half4 fade = smoothstep(0, 1, i.edgeDistance);
                edge *= fade.x * fade.y * fade.z * fade.w;
                c.a = saturate((c.a - 0.02) * 1.04) * edge;
                return c * _Tint;
            }
            ENDCG
        }
    }
}
