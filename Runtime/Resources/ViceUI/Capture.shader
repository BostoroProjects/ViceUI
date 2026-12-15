// Draws a uGUI graphic into a ViceUI layer texture with premultiplied alpha (colour × alpha, alpha), so a layer
// built from overlapping semi-transparent parts keeps their colours and opacity exactly (straight alpha blending into
// a transparent texture would square the alpha and darken the colour).
Shader "Hidden/ViceUI/Capture"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
            v2f vert (appdata v) { v2f o; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color * _Color; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                // No _TextureSampleAdd: that global belongs to alpha-only font textures and is left set after text is drawn.
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                return fixed4(c.rgb * c.a, c.a);
            }
            ENDCG
        }
    }
}
