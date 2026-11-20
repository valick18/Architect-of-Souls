// Unlit additive glow for divine beams, stars, rain streaks and magic effects.
// Output = colour * intensity, blended additively by alpha. Optional soft fresnel edge and vertex colour.
Shader "VillageLife/Glow"
{
    Properties
    {
        _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Intensity("Intensity", Float) = 1
        _Soft("Soft Edge (0/1)", Float) = 0
        _UseVertexColor("Use Vertex Color (0/1)", Float) = 0
        _UvMode("UV Fade (0 none, 1 round particle, 2 trail strip)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Intensity;
                float _Soft;
                float _UseVertexColor;
                float _UvMode;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : COLOR; float2 uv : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = lerp(half4(1, 1, 1, 1), v.color, _UseVertexColor);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = _BaseColor * i.color;
                if (_Soft > 0.5)
                {
                    float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                    float edge = abs(dot(normalize(i.normalWS), V));
                    c.a *= edge * edge;
                }
                if (_UvMode > 1.5)
                {
                    // trail strip: bright core along the middle, soft edges across the width
                    float across = abs(i.uv.y * 2.0 - 1.0);
                    c.a *= saturate(1.0 - across * across);
                }
                else if (_UvMode > 0.5)
                {
                    // round soft particle on a quad
                    float2 d = i.uv * 2.0 - 1.0;
                    float r = saturate(1.0 - dot(d, d));
                    c.a *= r * r;
                }
                return half4(c.rgb * _Intensity, saturate(c.a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
