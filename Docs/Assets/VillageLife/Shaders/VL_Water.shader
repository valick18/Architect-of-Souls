// Stylized planetary ocean for URP: animated waves along the sphere normal, fresnel sky reflection,
// sun specular, depth-like colour blend and transparency (shallow seabed stays visible).
Shader "VillageLife/Water"
{
    Properties
    {
        _ShallowColor("Shallow Color", Color) = (0.22, 0.66, 0.80, 0.70)
        _DeepColor("Deep Color", Color) = (0.04, 0.20, 0.42, 0.93)
        _WaveHeight("Wave Height", Float) = 0.16
        _WaveScale("Wave Scale", Float) = 0.32
        _WaveSpeed("Wave Speed", Float) = 1.1
        _Gloss("Gloss", Float) = 220
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _WaveHeight;
                float _WaveScale;
                float _WaveSpeed;
                float _Gloss;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 basePos : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            float Wave(float3 p, float t)
            {
                return sin(p.x * _WaveScale + t) * 0.5
                     + sin(p.z * _WaveScale * 1.31 + t * 1.17) * 0.3
                     + sin((p.x + p.y + p.z) * _WaveScale * 0.71 - t * 0.83) * 0.4;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float t = _Time.y * _WaveSpeed;
                float3 n = normalize(v.normalOS);
                float3 p = v.positionOS.xyz + n * Wave(v.positionOS.xyz, t) * _WaveHeight;
                VertexPositionInputs pos = GetVertexPositionInputs(p);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(n);
                o.basePos = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float3 up = normalize(i.normalWS);
                float3 helper = abs(up.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 tx = normalize(cross(up, helper));
                float3 tz = cross(up, tx);
                const float e = 0.6;
                float h0 = Wave(i.basePos, t);
                float hx = Wave(i.basePos + tx * e, t);
                float hz = Wave(i.basePos + tz * e, t);
                float3 n = normalize(up - (tx * (hx - h0) + tz * (hz - h0)) * (_WaveHeight / e) * 2.5);

                Light light = GetMainLight();
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndl = saturate(dot(n, light.direction));
                float sunUp = saturate(dot(up, light.direction) * 3.0 + 0.25);
                float nv = saturate(dot(n, V));
                float fres = pow(1.0 - nv, 4.0);

                half3 baseCol = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(1.0 - nv * 1.2));
                half3 ambient = SampleSH(n);
                half3 col = baseCol * (light.color * ndl * 0.9 + ambient);
                float3 H = normalize(light.direction + V);
                half spec = pow(saturate(dot(n, H)), _Gloss) * 2.5 * step(0.0, dot(up, light.direction));
                half3 sky = lerp(half3(0.02, 0.03, 0.08), half3(0.60, 0.80, 0.98), sunUp);
                col += fres * sky * 0.7 + spec * light.color;
                col = MixFog(col, i.fogFactor);
                half alpha = saturate(lerp(_ShallowColor.a, _DeepColor.a, saturate(fres * 1.5 + (1.0 - nv) * 0.5)) + spec);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
