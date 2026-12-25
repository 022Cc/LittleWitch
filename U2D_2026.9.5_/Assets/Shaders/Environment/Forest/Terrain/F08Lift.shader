Shader "Witch/F08Lift"
{
    Properties
    {
        _MainTex ("木台和绳索", 2D) = "white" {}
        _AnchorY ("绳索上端世界坐标 Y", Float) = 12.506408
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _AnchorY;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float below : TEXCOORD1; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                // 绳索随原有刚体移动，超过上方固定点的部分收进横梁。
                o.below = _AnchorY - mul(unity_ObjectToWorld, v.vertex).y;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(i.below);
                return tex2D(_MainTex, i.uv);
            }
            ENDCG
        }
    }
}
