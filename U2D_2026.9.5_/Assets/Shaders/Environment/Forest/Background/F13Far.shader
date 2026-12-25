Shader "Witch/F13Far"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("蘑菇林", 2D) = "white" {}
        [NoScaleOffset] _UpperTex ("F12 林间远景", 2D) = "white" {}
        _Layout ("左、上、宽、高 (H)", Vector) = (99.279,2.654,17.402,10.047)
        _Room ("绘制范围 (H)", Vector) = (97,2.874,22,10.54)
        _ScrollX ("横向滚动比例", Range(0,1)) = 0.937
        _ScrollY ("纵向滚动比例", Range(0,1)) = 0.947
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

            sampler2D _MainTex, _UpperTex;
            float4 _Layout, _Room;
            float _ScrollX, _ScrollY;
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 pt : TEXCOORD1; float2 upper : TEXCOORD2; };

            Varyings vert(float4 vertex : POSITION)
            {
                float2 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos,1)).xy;
                float2 cameraH = _Room.xy + float2(.5 + eye.x, .5 - eye.y) * _Room.zw;
                float2 delta = clamp(cameraH - float2(108.13168,8.116),float2(-5,-4),float2(5,4)) * unity_OrthoParams.w;
                float2 pt = _Room.xy + float2(.5 + vertex.x,.5 - vertex.y) * _Room.zw;
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = (pt - _Layout.xy - delta * (1 - float2(_ScrollX,_ScrollY))) / _Layout.zw;
                o.pt = pt;
                // 沿用 F12 的世界坐标和镜头位移，往返通过缺口时蘑菇始终留在原位。
                float2 move = clamp(cameraH - float2(110,.92),float2(-5,-4),float2(5,4)) * unity_OrthoParams.w;
                o.upper = (pt - float2(99.673,-2.499) - move*float2(.147,.093)) / float2(20.601,8.942);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = tex2D(_MainTex, float2(i.uv.x,1 - i.uv.y));
                float x = i.pt.x, y = i.pt.y;
                c.a *= 1 - smoothstep(11.26,13.40,y);
                if (y > 5.65) return c;

                // 避开两边的实体岩壁，把过渡留在落口内部，保持台面边缘清晰。
                float left = smoothstep(102.84,103.29,x) * (1-smoothstep(104.16,104.46,x));
                float right = smoothstep(106.32,106.78,x) * (1-smoothstep(107.05,108.50,x));
                float rim = max(left,right);
                float level = 3.007 + rim*(.35+.032*sin(8.8*(x-105.4))+.015*sin(24.6*(x-105.3))+.006*sin(47.6*x));
                float edge = max(rim,smoothstep(102.8,103.22,x)*(1-smoothstep(107.3,108.25,x)));
                c.a *= smoothstep(level, level + .277 - .245*edge, y);

                // 沿着斜光延伸雾气。灯藤与树冠在同一张图里，用颜色分开，保留灯藤。
                float dx = x-105.34+.21*(y-3.1);
                float opening = 1 - smoothstep(.94,2.70,abs(dx));
                float depth = 1 - smoothstep(3.12,4.89,y+dx*.13);
                half3 rgb = c.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = LinearToGammaSpace(rgb);
                #endif
                float vine = smoothstep(-.25098,-.10980,rgb.r-rgb.b) * smoothstep(2.985,3.185,y);
                vine *= 1 - smoothstep(.342,.353,i.uv.x)*(1-smoothstep(.113,.131,i.uv.y));
                half3 upper = tex2Dlod(_UpperTex,float4(i.upper.x,1-i.upper.y,0,0)).rgb;
                c.rgb = lerp(c.rgb,upper,opening*depth*(1-vine));
                return c;
            }
            ENDCG
        }
    }
}
