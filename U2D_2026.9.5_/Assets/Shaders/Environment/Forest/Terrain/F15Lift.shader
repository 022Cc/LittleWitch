Shader "Witch/F15Lift"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("木板和藤绳", 2D) = "white" {}
        [NoScaleOffset] _WheelTex ("铜轮和固定座", 2D) = "white" {}
        _AnchorY ("轮轴世界坐标 Y", Float) = -7.095832
        _Height ("一个身高的世界长度", Float) = 1.36458333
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
            #include "UnityCG.cginc"

            sampler2D _MainTex, _WheelTex;
            float _AnchorY, _Height;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float below : TEXCOORD1;
                float mount : TEXCOORD2;
            };

            Varyings vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, float4 part : COLOR)
            {
                Varyings o;
                float3 world = mul(unity_ObjectToWorld, vertex).xyz;
                o.uv = uv;
                o.mount = part.r;
                o.below = _AnchorY - world.y;
                // 木板和藤绳跟随原刚体。固定座和轮轴抵消升降位移，只让左右轮反向转动。
                if (part.r > .5)
                {
                    float travel = _AnchorY - 3.66 * _Height - unity_ObjectToWorld._m13;
                    world.y += travel;
                    o.below = 1;
                    // G 为转向，BA 为轮上各顶点在单位正方形中的位置。
                    float angle = (2 * part.g - 1) * travel / (.167 * _Height);
                    float2 d = (part.ba - .5) * (.434 * _Height);
                    float s, c;
                    sincos(angle, s, c);
                    world.xy += float2(c*d.x - s*d.y, s*d.x + c*d.y) - d;
                }
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(i.below);
                if (i.mount > .5) return tex2D(_WheelTex, i.uv);
                return tex2D(_MainTex, i.uv);
            }
            ENDCG
        }
    }
}
