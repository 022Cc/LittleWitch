Shader "Witch/F02Moon"
{
    Properties
    {
        [NoScaleOffset] _MainTex("月亮与树枝", 2D) = "white" {}
        _Clock("预览时间", Float) = 0
        _Since("经过存档点后的秒数", Float) = -1
        [Toggle] _Bounce("地面反光", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Clock, _Since, _Bounce;
            static const float pi=3.14159265;
            struct V {float4 pos:SV_POSITION;float2 p:TEXCOORD0;};
            V vert(float4 v:POSITION){
                V o;
                o.pos=UnityObjectToClipPos(v);
                o.p=v.xy*float2(4.8,lerp(3.6,.82,_Bounce))+float2(0,lerp(1.3,0,_Bounce));
                return o;
            }
            float glow(float2 p,float2 size){
                p/=size;
                return exp2(-1.45*dot(p,p));
            }
            float2 spin(float2 p,float a){
                float s,c;sincos(a,s,c);
                return float2(p.x*c-p.y*s,p.x*s+p.y*c);
            }
            float seg(float2 p,float2 a,float2 b){
                float2 v=b-a;
                return length(p-a-v*saturate(dot(p-a,v)/dot(v,v)));
            }
            float star(float2 p,float size){
                float2 a=abs(p)/size;
                return saturate(1-(a.x+a.y*.76+a.x*a.y*8.0));
            }
            // 各个符号使用不同的枝杈、叶片和菱形。距离单位为角色身高。
            float mark(float2 st,float id){
                float2 h=float2(abs(st.x),st.y);
                float d=seg(st,float2(0,-.053),float2(0,.048));
                float lozenge=abs(dot(abs(st),float2(.82,.572))-.030);
                if(id<.5)return min(lozenge,seg(st,float2(0,.045),float2(0,.071)));
                if(id<1.5)return min(d,seg(h,float2(0,-.005),float2(.035,.031)));
                if(id<2.5)return min(seg(st,float2(.024,.058),float2(-.021,-.05)),
                    min(seg(st,float2(.023,.035),float2(-.031,.008)),seg(st,float2(-.02,-.025),float2(.034,-.004))));
                if(id<3.5)return min(d,min(seg(h,float2(.033,.004),float2(0,.048)),seg(h,float2(0,.005),float2(.031,-.028))));
                if(id<4.5)return min(d,lozenge);
                if(id<5.5)return min(d,seg(h,float2(0,.01),float2(.03,-.018)));
                if(id<6.5)return min(abs(length(st-float2(0,.019))-.029),d);
                return min(seg(h,float2(.032,.037),float2(.001,-.041)),seg(st,float2(-.03,0),float2(.03,0)));
            }
            float stroke(float d,float w,float aa){
                return 1-smoothstep(max(0.,w-aa),w+aa,d);
            }
            float4 frag(V i):SV_Target
            {
                float2 p=i.p;
                float tick=_Clock;
                float t=max(0.,_Since);
                float idle=.5+.5*sin(2.4*tick);
                float power=smoothstep(.02,.52,t)*(1-smoothstep(.92,2.23,t));
                float peak=exp2(-16*(t-.68)*(t-.68))*step(0.,_Since);
                float light=.10+.055*idle+.65*power+.20*peak;
                float3 lilac=float3(.62,.36,1.0),milk=float3(1,.9,1.08);
                float aa=clamp(fwidth(p.x)*.64,.002,.014);
                if(_Bounce>.5){
                    float splash=glow(p,float2(.87,.094))*light;
                    float wash=glow(p-float2(0,.06),float2(1.13,.155))*light;
                    float rim=glow(p,float2(.69,.024))*power;
                    return float4(splash*lilac*.23+wash*float3(.105,.055,.22)+milk*rim*.092,0);
                }

                // 月亮和小星星占图集的独立区域，漂浮时两侧枝条保持原位。
                float bob=.042*sin(tick*1.84)+.044*power;
                float2 centre=float2(0,1.49+bob);
                float2 q=p-centre;
                float2 uv=p/2.8+float2(.5,1.-1127./1254.+.084/2.8);
                float2 src=float2(uv.x,1.-uv.y);
                // 在原图中分别读取树枝和月亮。向上飘动时不拉动右上方的树梢。
                float band=step(.398,src.x)*step(src.x,.609);
                float2 row=src.yy+float2(0,bob/2.8);
                float2 inside=band*step(.234,row)*step(row,.45);
                float4 tree=tex2D(_MainTex,uv);
                tree.a*=1-inside.x;
                float4 orb=tex2D(_MainTex,uv-float2(0,bob/2.8));
                orb.a*=inside.y;
                float lunar=step(.004,orb.a);
                float4 paint=lerp(tree,orb,lunar);
                paint.a=saturate((paint.a-.024)*1.04);
                paint.rgb*=lerp(float3(.78,.86,.96),float3(1.01,1.02,1.04),lunar);

                // 在浅色天空里保留一小片冷色的阴影，让细线和月亮也有轮廓。
                float shade=glow(q,float2(.67,.73));
                float4 col=float4(float3(.06,.025,.215),1)*shade*.72;
                float2 seal=p-float2(0,1.33+.012*sin(tick*1.84));
                float angle=atan2(seal.y,seal.x+.000001);
                float r=length(seal);
                float rot=tick*.057+.66*smoothstep(0,1.9,t);
                float a=angle-rot;
                float sector=2*pi/16.;
                float no=floor(a/sector+.5);
                float2 xy=spin(seal,pi*.5-no*sector-rot);
                float radius=.573+.018*power;
                float local=frac((a+sector*.5)/sector)-.5;
                float dg=mark(xy-float2(0,radius),no-8*floor(no/8));
                float gate=smoothstep(.02,.2,abs(local))*(1-smoothstep(.395,.48,abs(local)));
                float rune=stroke(dg,.0066,aa);
                float letter=stroke(dg,.020,aa*2);
                float ring=stroke(abs(r-radius+.083),.0042,aa)*smoothstep(.047,.09,abs(local))+
                    stroke(abs(r-radius-.084),.0046,aa)*smoothstep(.05,.09,.5-abs(local));
                ring+=stroke(abs(r-radius-.112),.0035,aa)*gate;
                float2 node=float2((.5-abs(local))*radius*sector,r-radius);
                float bead=star(node,.030);
                float wave=(abs(atan2(seal.x,seal.y+.000001))/pi);
                float kindle=smoothstep(wave*.46,wave*.46+.17,t)*(1-smoothstep(1.1,2.03,t));
                float lit=.235+.096*idle+kindle*.63;
                float ink=saturate((letter*.7+exp2(-abs(r-radius)*12.)*.38+ring*.72)*(.30+.42*kindle));
                col=float4(float3(.14,.039,.38),1)*ink+col*(1-ink);
                col.rgb+=(rune+.63*bead)*lit*milk+ring*lit*float3(.73,.61,1.0)*.87;
                col.rgb+=lilac*(.16*letter+.10*exp2(-abs(r-radius)*18.))*lit;
                col.rgb+=glow(q,float2(.25,.25))*lilac*light*.64;
                float echo=abs(r-(.6+.54*smoothstep(.26,1.56,t)));
                col.rgb+=lilac*stroke(echo,.006,aa)*peak*.35;

                // 木质结构盖在符文前，保留枝叶对符文的自然遮挡。
                paint.rgb+=lunar*(.065*idle+.053*peak+.056*power)*float3(.74,.68,1);
                float face=glow(q,float2(.915,1.25));
                paint.rgb+=light*face*float3(.21,.105,.44)*(1-lunar*.73);
                col=paint.a*float4(paint.rgb,1)+col*(1-paint.a);
                col.rgb+=glow(q,float2(.56,.54))*float3(.21,.115,.45)*light*(1-lunar*paint.a*.81);
                col.rgb+=glow(p-float2(0,.56),float2(.30,.86))*power*float3(.215,.133,.38);
                float glint=star(q-float2(.087,.093),.083+.049*peak);
                col.rgb+=glint*milk*(.55+idle*.48+power);

                // 少量星屑从地面升起，随存档亮光渐隐。
                [unroll] for(int k=0;k<20;k++){
                    float f=k*1.;
                    float n=frac(.13+f*.61803);
                    float z=frac(.53+f*.414214);
                    float life=frac(tick*(.094+.126*z)+f*.31767+.26*smoothstep(.0,1.92,t));
                    float2 pos=float2((2*n-1)*(.65+.64*z)+.10*sin(4*life+f),life*(1.34+1.63*z));
                    float2 diff=p-pos;
                    float w=(k%3==0?.052:.024)*(.72+.78*n);
                    float shine=star(diff,w)+glow(diff,w*.32)*.84+glow(diff,w*1.45)*.126;
                    float rise=sin(pi*life);
                    col.rgb+=shine*rise*rise*(k<6?.74:power)*lerp(lilac,milk,n);
                }
                return col;
            }
            ENDCG
        }
    }
}
