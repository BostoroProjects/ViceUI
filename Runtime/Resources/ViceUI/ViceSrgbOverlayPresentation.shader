Shader "Hidden/ViceUI/SrgbOverlay/Presentation" {
 Properties {
  [PerRendererData] _MainTex("Runtime draw layer", 2D)="black"{}
  _DecodeEncodedLayer("Decode resolved display sRGB layer", Float)=0
  _PendingNativeDepth("Waiting for native draw depth", Float)=0
 }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False"}
  Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend One OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct vin {float4 p:POSITION;float2 uv:TEXCOORD0;};
   struct vout {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   sampler2D _MainTex;
   float _DecodeEncodedLayer,_PendingNativeDepth;
   vout vert(vin v){vout o;o.p=UnityObjectToClipPos(v.p);o.uv=v.uv;return o;}
   float4 frag(vout i):SV_Target{
    if(_PendingNativeDepth>0.5)return 0;
    float4 c=tex2D(_MainTex,i.uv);
    if(_DecodeEncodedLayer<=0.5||c.a<=0)return c;
    float3 srgb=saturate(c.rgb/max(c.a,0.00001));
    float3 lin=lerp(srgb/12.92,pow((srgb+0.055)/1.055,2.4),step(0.04045,srgb));
    return float4(lin*c.a,c.a);
   }
   ENDCG
  }
 }
}