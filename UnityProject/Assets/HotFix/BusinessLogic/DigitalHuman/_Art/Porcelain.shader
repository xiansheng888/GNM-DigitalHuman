Shader "GNM/Porcelain" {
Properties {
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
    void anchorNeck(inout appdata_full v) {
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
    void surf(Input i, inout SurfaceOutput o) {
        // Keep the open shoulder boundary inside the rigid collar during head turns.
        clip(i.worldPos.y-.154);
        float x=abs(i.uv_MainTex.x);
        float u=saturate((x-.011)/.044);
        float center=.318+.006*sin(u*3.14159)-.0015*u;
        float brow=(1-smoothstep(.001,.0022,abs(i.uv_MainTex.y-center)-.001*(1-u)))
            *smoothstep(.011,.015,x)*(1-smoothstep(.049,.056,x));
        half3 albedo=lerp(i.color.rgb,half3(.105,.092,.14),brow*.84);
        o.Albedo=albedo*.74;
        o.Specular=.36;
        o.Gloss=.16;
        o.Emission=albedo*(.19+(1-i.color.a)*.28) + half3(.045,.072,.10)*pow(1-saturate(normalize(i.viewDir).z),3);
        o.Alpha=1;
    }
    ENDCG
}
FallBack "Diffuse"
}
