// Separable Gaussian blur for ViceUI shadows and filters (CSS sigma in texels). Pass 0 blurs along _Direction;
// with _Mask = 1 the result keeps only the coverage (white with the blurred alpha), the shape of a shadow.
Shader "Hidden/ViceUI/Blur"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float2 _Direction;
            float _Sigma;
            float _Mask;
            fixed4 frag (v2f_img i) : SV_Target
            {
                float4 acc = 0;
                if (_Sigma < 0.05) acc = tex2D(_MainTex, i.uv);
                else
                {
                    int r = (int)min(96, ceil(_Sigma * 3));
                    float sum = 0;
                    for (int k = -96; k <= 96; k++)
                    {
                        if (abs(k) > r) continue;
                        float w = exp(-(k * k) / (2 * _Sigma * _Sigma));
                        acc += tex2D(_MainTex, i.uv + _Direction * _MainTex_TexelSize.xy * k) * w;
                        sum += w;
                    }
                    acc /= sum;
                }
                return _Mask > 0.5 ? float4(1, 1, 1, acc.a) : acc;
            }
            ENDCG
        }
    }
}
