Shader "Witch/F12Far"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("蘑菇林", 2D) = "white" {}
        _Layout ("左、上、宽、高 (H)", Vector) = (99.673,-2.499,20.601,8.942)
        _Room ("绘制范围 (H)", Vector) = (102,-2,16,7.65)
        _ScrollX ("横向滚动比例", Range(0,1)) = 0.853
        _ScrollY ("纵向滚动比例", Range(0,1)) = 0.907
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
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float y : TEXCOORD1; };

            Varyings vert(float4 vertex : POSITION)
            {
                float2 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos,1)).xy;
                float2 cameraH = _Room.xy + float2(.5 + eye.x, .5 - eye.y) * _Room.zw;
                float2 delta = clamp(cameraH - float2(110,.92),float2(-5,-4),float2(5,4)) * unity_OrthoParams.w;
                float2 pt = _Room.xy + float2(.5 + vertex.x,.5 - vertex.y) * _Room.zw;
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = (pt - _Layout.xy - delta * (1 - float2(_ScrollX,_ScrollY))) / _Layout.zw;
                o.y = pt.y;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // 上沿透出 F10 的光，落口下方渐隐，保留 F13 的战斗背景。
                half4 c = tex2D(_MainTex, float2(i.uv.x,1 - i.uv.y));
                c.a *= smoothstep(.147,.33,i.uv.y) * (1 - smoothstep(4.21,5.65,i.y));
                return c;
            }
            ENDCG
        }
    }
}
