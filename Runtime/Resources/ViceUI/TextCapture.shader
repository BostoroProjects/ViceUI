// Draws TextMesh Pro glyphs into a ViceUI layer texture (premultiplied alpha). The edge comes from the signed distance
// field and its screen-space slope, so it needs nothing from the camera (TextMesh Pro's own shaders size their edges
// from the screen, which a render texture drawn outside a camera does not have). Bold glyphs are thickened.
Shader "Hidden/ViceUI/TextCapture"
{
    Properties { _MainTex ("SDF atlas", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) _Bold ("Bold offset", Float) = 0.04 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float bold : TEXCOORD1; };
            sampler2D _MainTex; float _Bold; fixed4 _Color;
            v2f vert (appdata v) { v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv.xy; o.color = v.color * _Color; o.bold = v.uv.w < 0 ? 1 : 0; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float d = tex2D(_MainTex, i.uv).a + i.bold * _Bold;
                float w = max(fwidth(d) * 0.7, 1e-4);
                float a = smoothstep(0.5 - w, 0.5 + w, d) * i.color.a;
                return float4(i.color.rgb * a, a);
            }
            ENDCG
        }
    }
}
