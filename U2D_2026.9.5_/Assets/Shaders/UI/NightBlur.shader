Shader "Hidden/LittleWitch/AbilityNight"
{
    Properties { _MainTex ("Scene", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Crop;

            // 只计算一次全幅虚化。以推近后的画面坐标计算靛蓝暗角。
            float4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 p = (uv - _Crop.xy) / _Crop.zw;
                p.y = 1 - p.y;
                // ScreenCapture 在 D3D 上返回从左上角开始的屏幕行。
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1 - uv.y;
                #endif
                float2 stepUV = abs(_MainTex_TexelSize.xy) * _MainTex_TexelSize.z * .0019;
                float3 color = 0;
                const float k[5] = { 1, 4, 6, 4, 1 };
                [unroll] for (int y = 0; y < 5; y++)
                [unroll] for (int x = 0; x < 5; x++)
                    color += tex2D(_MainTex, uv + float2(x-2,y-2)*stepUV).rgb * (k[x]*k[y]/256);
                #ifndef UNITY_COLORSPACE_GAMMA
                color = LinearToGammaSpace(color);
                #endif
                color = lerp(dot(color, float3(.213,.715,.072)), color, .74);
                float4 shade = lerp(float4(11,16,35,176), float4(12,23,45,189), saturate(p.y/.65));
                shade = lerp(shade, float4(17,25,50,181), saturate((p.y-.65)/.35)) / 255;
                color = lerp(color, shade.rgb, shade.a);
                float edge = length((p - float2(.5,.51)) / float2(.5,.51)) * .7071;
                color = lerp(color, float3(7,16,32)/255, .62 * smoothstep(.24,1.04,edge));
                float center = length((p - float2(.5,.39)) / float2(.32,.64));
                color = lerp(color, float3(31,26,55)/255, .67 * (1-smoothstep(.2,.98,center)));
                #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(color);
                #endif
                return float4(color,1);
            }
            ENDCG
        }
    }
}
