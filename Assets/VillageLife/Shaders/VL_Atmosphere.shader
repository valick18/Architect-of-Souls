// Additive fresnel halo around the planet. Brighter on the day side, warm tint along the terminator
// (sunrise/sunset ring). Invisible from inside (Cull Back), so it never fogs the ground view.
Shader "VillageLife/Atmosphere"
{
    Properties
    {
        _Color("Color", Color) = (0.35, 0.62, 1.0, 1)
        _SunsetColor("Sunset Color", Color) = (1.0, 0.48, 0.22, 1)
        _Power("Rim Power", Float) = 2.6
        _Intensity("Intensity", Float) = 1.3
        _Night("Night Glow", Float) = 0.28
        _NightColor("Night Color", Color) = (0.22, 0.35, 0.75, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _SunsetColor;
                float _Power;
                float _Intensity;
                float _Night;
                half4 _NightColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(n, V));
                // Realistic Rayleigh orbital halo: peaks along the horizon limb and feathers smoothly to 0 at outer mesh edge
                float innerRim = pow(1.0 - ndv, _Power);
                float outerFeather = smoothstep(0.0, 0.36, ndv);
                float rim = innerRim * outerFeather * 1.35;

                Light light = GetMainLight();
                float sd = dot(n, light.direction);
                float day = saturate(sd + 0.28);
                float terminator = pow(saturate(1.0 - abs(sd) * 3.2), 2.2);
                // Delicate warm-gold sunset glow (no harsh neon magenta) + subtle night sky-blue limb
                half3 c = (_Color.rgb * day + _SunsetColor.rgb * terminator * 0.22 + _NightColor.rgb * _Night * (1.0 - day) * 0.72) * rim * (_Intensity * 0.78);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
