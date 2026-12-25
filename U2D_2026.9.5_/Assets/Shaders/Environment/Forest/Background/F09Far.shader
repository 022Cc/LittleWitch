Shader "Witch/F09Far"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("上层树林", 2D) = "white" {}
        [NoScaleOffset] _LowerTex ("升降机下层树林", 2D) = "white" {}
        _Layout ("左、上、宽、高 (H)", Vector) = (81.17,-8.04,19.01,14.42)
        _Room ("绘制范围 (H)", Vector) = (75,-10,23.8,14)
        _ScrollX ("横向滚动比例", Range(0,1)) = 0.805
        _ScrollY ("纵向滚动比例", Range(0,1)) = 0.888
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
            sampler2D _MainTex, _LowerTex;
            float4 _Layout, _Room;
            float _ScrollX, _ScrollY;
            struct Varyings { float4 pos : SV_POSITION; float2 pt : TEXCOORD0; float2 uv : TEXCOORD1; float2 lower : TEXCOORD2; };

            Varyings vert(float4 vertex : POSITION)
            {
                float2 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xy;
                float2 cameraH = _Room.xy + (0.5 + float2(eye.x,-eye.y)) * _Room.zw;
                float2 delta = clamp(cameraH - float2(90.9,-1.15),float2(-5,-4),float2(4,5)) * unity_OrthoParams.w;
                float2 shift = delta * (1 - float2(_ScrollX,_ScrollY));
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.pt = _Room.xy + float2(vertex.x+0.5,0.5-vertex.y) * _Room.zw;
                o.uv = (o.pt - _Layout.xy - shift) / _Layout.zw;
                // 与 F08Far 共用升降机处的取景，消除上下两块背景的接缝。
                float2 d = clamp(cameraH - float2(77,8.5),float2(-8.49,-5.6),float2(8.49,0.85)) * unity_OrthoParams.w;
                float2 offset = d * float2(0.21,0.13);
                offset.y += 0.67 * min(0,d.y+1.06);
                o.lower = (o.pt - float2(60.65,2.62) - offset) / float2(33.2,12.295);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 左上预留口外只延伸林雾，避免把纹理边缘拉成直线。
                float u = i.uv.x < 0.08 ? 0.08 + (i.uv.x-0.08)*0.16 : i.uv.x;
                half3 canopy = tex2D(_MainTex, float2(u,1-i.uv.y)).rgb;
                half3 lower = tex2D(_LowerTex, float2(i.lower.x,1-i.lower.y)).rgb;
                half weight = smoothstep(0.25,3.95,i.pt.y)*(1-smoothstep(87,92,i.pt.x));
                return half4(lerp(canopy,lower,weight),1);
            }
            ENDCG
        }
    }
}
