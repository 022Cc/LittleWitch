Shader "Witch/F08Far"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("林间远景", 2D) = "white" {}
        _Room ("宽、高、左侧过渡起止位置 (H)", Vector) = (30,14.4,1.35,5.65)
        _Layout ("左、上、宽、高 (H)", Vector) = (-1.35,4.02,33.2,12.295)
        _ScrollX ("横向滚动比例", Range(0,1)) = 0.79
        _ScrollY ("纵向滚动比例", Range(0,1)) = 0.87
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
            sampler2D _MainTex;
            float4 _Layout, _Room;
            float _ScrollX, _ScrollY;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float x : TEXCOORD1; };
            Varyings vert(float4 v : POSITION)
            {
                // 两块网格共用房间原点。进入 F09 时继续上移远景，盖住升降机上站。
                float2 pt = float2(v.x + 0.5, 0.5 - v.y) * _Room.xy;
                float2 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xy;
                float2 delta = clamp(float2(eye.x,-eye.y)*_Room.xy - float2(0,2.7),
                                     float2(-8.49,-5.6),float2(8.49,0.85)) * unity_OrthoParams.w;
                float2 shift = delta * (1 - float2(_ScrollX,_ScrollY));
                shift.y += 0.67 * min(0,delta.y + 1.06);
                Varyings o;
                o.pos = UnityObjectToClipPos(v);
                o.uv = (pt-_Layout.xy-shift)/_Layout.zw;
                o.uv.y = 1 - o.uv.y;
                o.x = pt.x;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                // F03 的岸边延伸到 F08 内 6 H，先露出旧岸，再逐渐显示新树林。
                return half4(tex2D(_MainTex,i.uv).rgb, smoothstep(_Room.z,_Room.w,i.x));
            }
            ENDCG
        }
    }
}
