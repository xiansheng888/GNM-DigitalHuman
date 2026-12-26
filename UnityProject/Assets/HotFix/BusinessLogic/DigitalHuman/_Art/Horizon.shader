Shader "GNM/Horizon" {
Properties { _Rise("Framing",Float)=0 _Hue("Hue",Color)=(.1,.45,.5,1) _Mode("Mode",Float)=0 }
SubShader { Tags { "Queue"="Background" } Pass {
    ZWrite Off Cull Off
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #include "UnityCG.cginc"
    float4 _Hue;
    float _Mode, _Rise;
    struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
    V vert(appdata_base v){ V o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy; return o; }
    float ring(float d,float width){ return 1-smoothstep(width,width+.0015,abs(d)); }
    fixed4 frag(V i):SV_Target {
        float2 p=(i.uv-.5)*float2(4,1);
        p.y-=.055+_Rise*.117;
        float r=length(p);
        float3 col=float3(.028,.047,.084)+_Hue.rgb*(.13+.69*exp(-r*r*6));
        float a=atan2(p.y,p.x);
        float lines=ring(r-.355,.0006)*.29+ring(r-.37,.0004)*.13;
        lines+=ring(r-.361,.004)*step(.965,frac(28.65*a))*.24;
        if(_Mode<.5) {
            float f=sin(p.x*9+_Time.y*.23)*.055;
            col+=_Hue.rgb*(.18*exp(-abs(p.y+.1+f)*10)+.11*exp(-abs(p.y-.04-f)*15));
        } else if (_Mode<1.5) {
            col+=float3(.44,.21,.08)*(1-smoothstep(.29,.294,r))*(.85+p.y);
            col-=.08*step(p.y,-.06)*step(.7,frac(p.y*46));
        } else {
            float2 q=p*49;
            float h=frac(sin(dot(floor(q),float2(43.42,75.13)))*2561.4);
            col+=step(.86,h)*ring(length(frac(q)-.5),.028)*h*.75;
            col+=_Hue.rgb*.24*exp(-abs(p.y-p.x*.36)*10);
        }
        col+=lines*(_Hue.rgb+.32);
        return fixed4(col*(1-.5*smoothstep(.28,.6,r)),1);
    }
    ENDCG
} } }
