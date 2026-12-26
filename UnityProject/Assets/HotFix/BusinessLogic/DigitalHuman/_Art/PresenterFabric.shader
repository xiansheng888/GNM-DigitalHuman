Shader "GNM/Presenter Fabric" {
Properties {
    _MainTex("Weave",2D)="white"{}
    _SpecColor("Lustre",Color)=(.62,.55,.48,1)
    _Hair("Hair",Float)=0
}
SubShader {
    Tags { "RenderType"="Opaque" }
    Cull Off
    CGPROGRAM
    #pragma surface surf BlinnPhong noambient nolightmap
    #pragma target 3.0
    float _Hair;
    struct Input {float2 uv_MainTex; float4 color:COLOR; float facing:VFACE; float3 viewDir;};
    void surf(Input i,inout SurfaceOutput o){
        float2 uv=i.uv_MainTex;
        float3 c=i.color.rgb;
        float trim=step(.90,i.color.a);
        float strand=sin(uv.x*43+1.6*sin(uv.y*11+uv.x))*sin(uv.x*81+uv.y*6);
        float weave=sin(uv.x*430)*cos(uv.y*820)*saturate(1-fwidth(uv.y)*380);
        float variation=lerp(weave*.024,strand*.105,_Hair);
        float rib=step(.39,i.color.a)*(1-trim)*(1-_Hair)*.047*sin(uv.x*78)*saturate(1-fwidth(uv.x)*27);
        c*=1+variation+rib;
        #ifndef UNITY_COLORSPACE_GAMMA
            c=GammaToLinearSpace(c);
        #endif
        float band=pow(saturate(1-abs(uv.y-.43)*2),3);
        o.Albedo=c*.76;
        o.Gloss=lerp(.039,.34,trim)+_Hair*(.035+.103*band);
        o.Specular=lerp(.19,.38,trim)+_Hair*.09;
        o.Normal=normalize(float3(strand*.075*_Hair,0,i.facing>=0?1:-1));
        o.Emission=c*(.16+.13*trim);
        o.Alpha=1;
    }
    ENDCG
}
Fallback "Diffuse"
}
