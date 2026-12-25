Shader "Witch/F10Far"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("岔路树林", 2D) = "white" {}
        [NoScaleOffset] _LeftTex ("左侧 F09 树林", 2D) = "white" {}
        _Layout ("远景左、上、宽、高 (H)", Vector) = (94.52,-11.72,24.62,12.53)
        _Room ("绘制范围 (H)", Vector) = (98.8,-10.93,25.2,13.81)
        _ScrollX ("横向滚动比例", Range(0,1)) = 0.86
        _ScrollY ("纵向滚动比例", Range(0,1)) = 0.89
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
            #include "UnityCG.cginc"
            sampler2D _MainTex, _LeftTex;
            float4 _Layout, _Room;
            float _ScrollX, _ScrollY;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 pt : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float2 left : TEXCOORD2;
            };

            Varyings vert(float4 vertex : POSITION)
            {
                float2 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xy;
                float2 cameraH = _Room.xy + (0.5 + float2(eye.x,-eye.y)) * _Room.zw;
                float2 delta = clamp(cameraH - float2(108,-3.22),float2(-6,-4),float2(6,4)) * unity_OrthoParams.w;
                float2 shift = delta * (1 - float2(_ScrollX,_ScrollY));
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.pt = _Room.xy + float2(vertex.x+0.5,0.5-vertex.y) * _Room.zw;
                o.uv = (o.pt - _Layout.xy - shift) / _Layout.zw;
                // 入口两边使用相同的 F09 远景坐标与滚动范围。
                float2 prev = clamp(cameraH - float2(90.9,-1.15),float2(-5,-4),float2(4,5)) * unity_OrthoParams.w;
                o.left = (o.pt - float2(81.17,-8.04) - prev * float2(0.195,0.112)) / float2(19.01,14.42);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 把底部的薄雾延伸至下层木板，保留远处花朵的原始比例。
                float y = i.uv.y - max(0, i.uv.y - 0.884) * 0.74;
                half3 mist = tex2D(_MainTex, float2(i.uv.x,1-y)).rgb;
                half3 prev = tex2D(_LeftTex, float2(i.left.x,1-i.left.y)).rgb;
                half blend = smoothstep(98.8,100.96,i.pt.x);
                // 在相邻房间的落脚处外淡出，露出 F12 的地面。
                float bottom = 1.97 + 0.91 * smoothstep(108.3,111.4,i.pt.x);
                half alpha = smoothstep(-10.93,-9.49,i.pt.y) * (1-smoothstep(bottom-0.54,bottom,i.pt.y));
                return half4(lerp(prev,mist,blend),alpha);
            }
            ENDCG
        }
    }
}
