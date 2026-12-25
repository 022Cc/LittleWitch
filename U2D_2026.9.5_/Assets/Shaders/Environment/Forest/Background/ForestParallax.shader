Shader "Witch/ForestParallax"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("图层", 2D) = "white" {}
        _ScrollX ("横向滚动比例", Range(0, 1)) = 0.78
        _ScrollY ("纵向滚动比例", Range(0, 1)) = 0.93
        _Opacity ("不透明度", Range(0, 1)) = 0.82
        _Layout ("左、上、宽、高 (H)", Vector) = (0, 0, 20, 9)
        _Columns ("原图起止列 (像素)", Vector) = (0, 1870, 0, 0)
        _Room ("房间宽、高、左侧偏移、远景过渡宽度 (H)", Vector) = (20, 9, 0, 0)
        _Source ("相邻远景左上角 (H)、每单位对应的 H、使用顶点透明度", Vector) = (0, 0, 0, 0)
        _FadeLeft ("左侧渐隐比例", Range(0, 1)) = 0
        _FadeBottom ("底部渐隐比例", Range(0, 1)) = 0
        [Toggle(_DISTANT)] _Distant ("不透明远景", Float) = 0
        _Mist ("远景雾色", Color) = (0.6784, 0.7765, 0.7725, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _DISTANT
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Layout, _Columns, _Room, _Source;
            float _ScrollX, _ScrollY, _Opacity, _FadeLeft, _FadeBottom;
            half4 _Mist;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float roomX : TEXCOORD1; half mask : TEXCOORD2; };

            Varyings vert(float4 vertex : POSITION, float4 color : COLOR)
            {
                // 相邻两间可共用同一个视差原点，分别裁到各自的房间边界。
                float2 room = max(_Room.xy, 0.001);
                const float spawnViewY = 5.5;
                float2 corner = float2(vertex.x + 0.5, 0.5 - vertex.y);
                float2 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xy;
                float2 halfView = float2(length(unity_WorldToObject[0].xyz), length(unity_WorldToObject[1].xyz))
                    / max(abs(float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11)), 0.0001);
                #if defined(_DISTANT)
                    // 接缝网格按实际尺寸铺设。转换到相邻远景的坐标，让两边用同一处镜头位置计算视差。
                    if (_Source.z > 0)
                    {
                        float2 scale = _Source.z / room;
                        corner = vertex.xy * float2(1, -1) * scale - _Source.xy / room;
                        eye = eye * scale - (_Source.xy / room + 0.5) * float2(1, -1);
                        halfView *= scale;
                    }
                #endif
                // 镜头左边贴着出生点时保留原构图。纵向位移受可见余量限制，避免看向上下时露边。
                float dx = max(0, eye.x + 0.5 - halfView.x + _Room.z / room.x);
                float margin = max(0, 0.5 - halfView.y);
                float dy = clamp(0.5 - eye.y - spawnViewY / room.y, -margin, margin);
                float2 shift = float2(dx, dy) * (1 - float2(_ScrollX, _ScrollY)) * room * unity_OrthoParams.w;
                float2 origin = shift + _Layout.xy - float2(_Room.z, 0);
                float2 size = max(_Layout.zw, 0.001);
                float2 roomPos = corner * room;
                #if !defined(_DISTANT)
                    // 中景只绘制当前房间中的可见部分。
                    roomPos = clamp(origin + size * corner, 0, room);
                    vertex.xy = (roomPos / room - 0.5) * float2(1, -1);
                #endif
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.mask = (_Source.z > 0 || _Source.w > 0) ? color.a : 1;
                o.roomX = roomPos.x;
                o.uv = (roomPos - origin) / size;
                o.uv.y = 1 - o.uv.y;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                #if defined(_DISTANT)
                    // 门外、侧边的延伸部分折回取样，避免把图片边缘拉成色带。
                    if (_Source.z > 0 || _Source.w > 0) uv.x = 1 - abs(1 - abs(uv.x));
                #endif
                float x = lerp(_Columns.x, _Columns.y, uv.x) * _MainTex_TexelSize.x;
                half4 c = tex2D(_MainTex, float2(x, uv.y));
                #if defined(_DISTANT)
                    half alpha = _Room.w > 0 ? 1 - smoothstep(0, max(_Room.w, 0.001), i.roomX) : 1;
                    return half4(lerp(_Mist.rgb, c.rgb, _Opacity), alpha * i.mask);
                #else
                    float left = (_FadeLeft > 0) ? smoothstep(0.035, 0.035 + max(0.001, _FadeLeft), uv.x) : 1;
                    float bottom = smoothstep(0, max(0.001, _FadeBottom), uv.y);
                    return half4(c.rgb, c.a * _Opacity * left * bottom);
                #endif
            }
            ENDCG
        }
    }
}
