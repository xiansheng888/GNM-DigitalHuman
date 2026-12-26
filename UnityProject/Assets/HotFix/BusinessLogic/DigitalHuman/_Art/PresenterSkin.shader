Shader "GNM/Presenter Skin" {
Properties {
    _Identity("Identity",Float)=0
    _SpecColor("Specular", Color)=(.7,.85,1,1)
    _MainTex("Rest UV",2D)="white"{}
}
SubShader {
    Tags {"RenderType"="Opaque"}
    CGPROGRAM
    #pragma surface surf BlinnPhong noambient nolightmap vertex:anchorNeck
    #pragma target 3.0
    struct Input { float4 color : COLOR; float3 viewDir; float3 worldPos; float2 uv_MainTex; };
    float4x4 _HeadAtRest;
    float _NeckAnchor;
    float _Identity;
    float region(float3 c,float3 code){
        return 1-step(.5,length(c*255-code));
    }
    void anchorNeck(inout appdata_full v) {
        // Use the baked vertex palette before interpolation to distinguish the parts of the face.
        float3 c=v.color.rgb;
        float skin=region(c,float3(216,224,235))+region(c,float3(181,119,87))+region(c,float3(101,116,152));
        float lip=region(c,float3(149,109,119))+region(c,float3(125,56,62))+region(c,float3(69,60,92));
        float iris=1-step(.5,v.color.a)+region(c,float3(5,19,38));
        iris=saturate(iris);
        float3 baseTone=_Identity<.5?float3(1,.779,.674):_Identity<1.5?float3(.745,.472,.339):float3(.94,.692,.542);
        float3 lipstick=_Identity<.5?float3(.82,.323,.335):_Identity<1.5?float3(.568,.273,.25):float3(.72,.361,.317);
        c=lerp(c,baseTone,skin);
        c=lerp(c,lipstick,lip);
        c=lerp(c,float3(.91,.877,.837),region(c,float3(196,206,214)));
        c=lerp(c,c*.46+float3(.09,.047,.022),iris);
        v.color=float4(c,skin*.5+iris);
        // Keep the lower neck at its bind pose. Front-of-chin vertices still follow the jaw.
        if (_NeckAnchor < .5) return;
        float3 p=v.vertex.xyz;
        float chin=smoothstep(.070,.104,-p.z)*smoothstep(.152,.176,p.y);
        float follow=max(smoothstep(.158,.225,p.y),chin);
        // GNM identities extend to different shoulder widths. Taper only the outer shoulder.
        float limit=.068+.016*(1-smoothstep(.15,.19,p.y));
        float excess=max(abs(p.x)-.053,0);
        p.x=sign(p.x)*(min(abs(p.x),.053)+excess/(1+excess/(limit-.053)));
        float3 anchored=mul(unity_WorldToObject,mul(_HeadAtRest,float4(p,1))).xyz;
        v.vertex.xyz=lerp(anchored,v.vertex.xyz,follow);
    }
    float spot(float2 p,float2 center,float2 radii){
        float2 d=(p-center)/radii;
        return 1-smoothstep(0,1,dot(d,d));
    }
    void surf(Input i, inout SurfaceOutput o) {
        clip(i.worldPos.y-.154);
        float2 uv=i.uv_MainTex*1000;
        float2 p=float2(abs(uv.x),uv.y);
        float3 c=i.color.rgb;
        float skin=saturate(1-abs(i.color.a*2-1));
        float iris=saturate(i.color.a*2-1);
        float cheek=spot(p,float2(44,274),float2(29,21));
        float nose=spot(p,float2(0,263),float2(14,12));
        float socket=spot(p,float2(31,304),float2(25,12));
        float lash=spot(p,float2(31,308),float2(17,4));
        float u=saturate((p.x-11)/45);
        float center=317+6.1*sin(u*3.14159)-1.6*u;
        float grain=sin(uv.x*3.8-uv.y*.94);
        float width=(_Identity<.5?2.3:3.2)*(1-u*.76)+.55*sin(u*3.14159);
        float brow=(1-smoothstep(width-.6,width+1.2,abs(p.y-center)+grain*.15))
            *smoothstep(11,17,p.x)*(1-smoothstep(50,56,p.x));
        float pore=frac(sin(dot(floor(uv*1.5),float2(12.873,78.233)))*4375.3)-.5;
        c*=1+skin*(.021*pore-(cheek+.58*nose)*float3(.018,.108,.088)
          -socket*float3(.128,.21,.182)-lash*.32);
        c*=1-skin*(.21*smoothstep(330,364,p.y)+.28*(1-smoothstep(.168,.229,i.worldPos.y)));
        c=lerp(c,float3(.153,.088,.075),skin*brow*(.88+.044*grain));
        float2 eye=(p-float2(30.85,303.07));
        float radius=length(eye);
        float fleck=sin(atan2(eye.y,eye.x)*38)*.035;
        float glow=saturate(-eye.y*.23)*smoothstep(2,3,radius)*(1-smoothstep(4,5.1,radius));
        c=lerp(c,c*(.83+fleck)+float3(.14,.124,.08)*glow,iris);
        float glint=spot(uv,float2(sign(uv.x)*30.8-1.75,304.65),float2(1.26,1.27));
        #ifndef UNITY_COLORSPACE_GAMMA
            c=GammaToLinearSpace(c);
        #endif
        o.Albedo=c*.71;
        o.Specular=.23+.26*iris;
        o.Gloss=.048+.041*nose+.075*iris;
        o.Emission=c*(.267+.18*iris)+iris*glint*.60;
        o.Alpha=1;
    }
    ENDCG
}
FallBack "Diffuse"
}
