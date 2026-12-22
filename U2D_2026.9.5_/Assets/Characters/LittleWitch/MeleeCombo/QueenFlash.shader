Shader "Witch/QueenFlash"
{
    Properties { [PerRendererData] _MainTex ("Sprite", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Varyings { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings vert(float4 vertex:POSITION, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(vertex);
                o.uv = uv;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                return half4(1,0.97,0.94,tex2D(_MainTex,i.uv).a*0.84);
            }
            ENDHLSL
        }
    }
}
