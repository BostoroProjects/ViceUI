// Shows a ViceUI layer texture that holds premultiplied colours (Hidden/ViceUI/Capture): the vertex colour tints it and
// its alpha fades it; an optional soft mask (_MaskTex placed by _MaskRect) cuts it. Supports RectMask2D clipping and stencil masks like UI/Default.
Shader "Hidden/ViceUI/Premultiplied"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _MaskTex ("Soft mask", 2D) = "white" {}
        _MaskRect ("Mask placement (offset, scale)", Vector) = (0,0,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color; float4 _ClipRect; sampler2D _MaskTex; float4 _MaskRect;
            // CSS filter functions in order (brightness, contrast, saturate, grayscale, sepia, hue-rotate, invert, opacity):
            // up to 8 colour matrices, rows r, g, b, a and the offsets, each result clamped as Chrome does.
            float4 _Matrix[40]; float _Matrices;
            v2f vert (appdata v) { v2f o; o.world = v.vertex; o.vertex = UnityObjectToClipPos(v.vertex); o.uv = TRANSFORM_TEX(v.uv, _MainTex); o.color = v.color * _Color; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv);
                if (_Matrices > 0 && c.a > 0)
                {
                    float4 s = float4(c.rgb / c.a, c.a);
                    for (int k = 0; k < 8; k++)
                    {
                        if (k >= _Matrices) break;
                        s = saturate(float4(dot(_Matrix[k*5].xyzw, s), dot(_Matrix[k*5+1], s), dot(_Matrix[k*5+2], s), dot(_Matrix[k*5+3], s)) + _Matrix[k*5+4]);
                    }
                    c = float4(s.rgb * s.a, s.a);
                }
                // A soft mask (CSS mask-image) over the box: nothing outside it.
                float2 m = i.uv * _MaskRect.zw + _MaskRect.xy;
                c *= (m.x >= 0 && m.x <= 1 && m.y >= 0 && m.y <= 1) ? tex2D(_MaskTex, m).a : 0;
                c.rgb *= i.color.rgb;
                c *= i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                c *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
