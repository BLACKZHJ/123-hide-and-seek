Shader "HideAndSeek/Street Echo Sweep"
{
    Properties
    {
        [HideInInspector] _EchoOrigin("Origin", Vector) = (0,0,0,0)
        [HideInInspector] _EchoRadius("Radius", Float) = 0
        [HideInInspector] _EchoRange("Range", Float) = 36
        [HideInInspector] _EchoOpacity("Opacity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+450" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EchoOrigin;
                float _EchoRadius;
                float _EchoRange;
                float _EchoOpacity;
            CBUFFER_END

            float4 Vert(float3 position : POSITION) : SV_POSITION
            {
                return float4(position.xy, UNITY_NEAR_CLIP_VALUE, 1);
            }

            half4 Frag(float4 screen : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(screen.xy);
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    clip(depth - .00001);
                #else
                    clip(.99999 - depth);
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 surface = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                clip(distance(surface, _WorldSpaceCameraPos) - .72);
                float distanceFromPulse = distance(surface, _EchoOrigin.xyz);
                float wake = _EchoRadius - distanceFromPulse;
                clip(wake + .85);

                float crest = 1 - smoothstep(.16, .60, abs(wake));
                float crestHalo = 1 - smoothstep(.25, 1.75, abs(wake));
                float secondary = 1 - smoothstep(.06, .28, abs(wake - 1.9));
                float afterglow = (1 - smoothstep(1, 6, max(wake, 0))) * smoothstep(-.72, .35, wake);
                float strength = max(crest, secondary * .67);
                float3 color = lerp(float3(.025,.27,.33), float3(.31,1.38,1.2), strength);
                float opacity = max(.25 * afterglow, max(.37 * crestHalo, strength * .91));
                opacity *= 1 - smoothstep(_EchoRange - 1, _EchoRange + 1, distanceFromPulse);
                return half4(color, opacity * _EchoOpacity);
            }
            ENDHLSL
        }
    }
}
