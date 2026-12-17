Shader "Hidden/ViceUI/SrgbOverlay/UI" {
 Properties {
  [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
  _Color("Tint", Color)=(1,1,1,1)
  _StencilComp ("Stencil Comparison", Float)=8
  _Stencil ("Stencil ID", Float)=0
  _StencilOp ("Stencil Operation", Float)=0
  _StencilWriteMask ("Stencil Write Mask", Float)=255
  _StencilReadMask ("Stencil Read Mask", Float)=255
  _ColorMask ("Color Mask", Float)=15
  [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha Clip", Float)=0
 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
  Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
  Cull Off ZWrite Off ZTest [unity_GUIZTestMode] ColorMask [_ColorMask]
  Blend One OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   sampler2D _MainTex;
   float4 _Color,_ClipRect;
   float _UIMaskSoftnessX,_UIMaskSoftnessY;
   int _UIVertexColorAlwaysGammaSpace;
   struct input_t { float4 p:POSITION; float4 c:COLOR; float2 t:TEXCOORD0; };
   struct output_t { float4 p:SV_POSITION; float4 c:COLOR; float2 t:TEXCOORD0; float4 mask:TEXCOORD1; };
   output_t vert(input_t v){
    output_t o; o.p=UnityObjectToClipPos(v.p); o.t=v.t; float2 pixelSize=o.p.w / abs(mul((float2x2)UNITY_MATRIX_P,_ScreenParams.xy));
    float4 clampedRect=clamp(_ClipRect,-2e10,2e10);
    o.mask=float4(v.p.xy*2-clampedRect.xy-clampedRect.zw,0.25/(0.25*float2(_UIMaskSoftnessX,_UIMaskSoftnessY)+abs(pixelSize)));
    o.c=v.c;
    if(_UIVertexColorAlwaysGammaSpace && !IsGammaSpace())o.c.rgb=GammaToLinearSpace(o.c.rgb);
    o.c*=_Color;
    return o;
   }
   float4 frag(output_t i):SV_Target{
    float4 c=tex2D(_MainTex,i.t)*i.c;
    #ifdef UNITY_UI_CLIP_RECT
     float2 mask=saturate((_ClipRect.zw-_ClipRect.xy-abs(i.mask.xy))*i.mask.zw);
     c.a*=mask.x*mask.y;
    #endif
    #ifdef UNITY_UI_ALPHACLIP
     clip(c.a-0.001);
    #endif
    return float4(LinearToGammaSpace(c.rgb)*c.a,c.a);
   }
   ENDCG
  }
 }
}
