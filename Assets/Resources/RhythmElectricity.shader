Shader "GuitarHero/Rhythm Electricity"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Frame ("Sprite UV Rect", Vector) = (0,0,1,1)
        [HideInInspector] _Effect ("Effect Parameters", Vector) = (1,0.04,1,1)
        [HideInInspector] _FlowTime ("Flow Time", Float) = 0
        [HideInInspector] _DepthTest ("Depth Test", Float) = 4
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest [_DepthTest]

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ RHYTHM_EDGE RHYTHM_AURA
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _Frame;
                float4 _Effect;
                float _FlowTime;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            float Hash(float value)
            {
                value = frac(value * 0.1031);
                value *= value + 33.33;
                return frac(value * (value + value));
            }

            // Linear interpolation gives each bolt sharp bends.
            float Crackle(float position)
            {
                float cell = floor(position);
                return lerp(Hash(cell), Hash(cell + 1.0), frac(position));
            }

            float Filament(float distanceToLine, float width)
            {
                float pixel = fwidth(distanceToLine);
                return 1.0 - smoothstep(width, width + max(0.003, pixel), abs(distanceToLine));
            }

            half4 Light(half3 red, float glow, float core, float opacity)
            {
                half3 warm = half3(1.0, 0.80, 0.76);
                half3 light = red * glow + lerp(red, warm, 0.85) * core;
                return half4(light * opacity, saturate((glow * 0.42 + core * 0.66) * opacity));
            }

            #if defined(RHYTHM_EDGE)
            half4 Edge(float2 uv)
            {
                // 거리와 방전 길이를 화면 높이 기준으로 맞춰 네 변의 두께를 통일.
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 edge = min(uv, 1.0 - uv) * float2(aspect, 1.0);
                float depth = min(edge.x, edge.y) / _Effect.x;
                if (depth >= 1.0) return 0;

                float along = edge.x < edge.y
                    ? uv.y + step(0.5, uv.x) * 1.91
                    : uv.x * aspect + 4.13 + step(0.5, uv.y) * 2.17;
                float strength = _Effect.y;
                float flow = _FlowTime;
                float roughness = Crackle(along * 69.0 - flow * 6.5);
                float strand = 0.21 + Crackle(along * 24.0 + flow * 3.4) * 0.33 + roughness * 0.14;
                float fork = strand + (Crackle(along * 38.0 + flow * 3.4 + 9.0) - 0.34) * 0.38;
                float contact = Crackle(along * 16.0 - flow * 3.2 + 21.0);
                float active = smoothstep(0.16, 0.62, contact);
                float branch = smoothstep(0.34, 0.81, 1.0 - contact) * lerp(0.35, 1.0, strength);
                float core = Filament(depth - strand, lerp(0.009, 0.018, strength)) * active;
                core += Filament(depth - fork, 0.008) * branch * 0.65;
                float glow = Filament(depth - strand, 0.075) * active * 0.32;
                glow += (1.0 - smoothstep(0.0, 0.75, depth)) * (0.08 + roughness * 0.16);
                float fade = 1.0 - smoothstep(0.75, 1.0, depth);
                return Light(half3(0.92, 0.035, 0.055), glow, core, _Effect.z * fade);
            }
            #elif defined(RHYTHM_AURA)
            float BodyAlpha(float2 uv)
            {
                float2 textureUV = lerp(_Frame.xy, _Frame.zw, uv);
                float2 inset = min(_MainTex_TexelSize.xy * 0.5, (_Frame.zw - _Frame.xy) * 0.5);
                float2 safeUV = clamp(textureUV, _Frame.xy + inset, _Frame.zw - inset);
                float2 inFrame = step(0.0, uv) * step(uv, 1.0);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_LinearClamp, safeUV).a * inFrame.x * inFrame.y;
            }

            float Spread(float2 uv, float radius)
            {
                float2 offset = float2(radius / _Effect.x, radius);
                float diagonal = max(BodyAlpha(uv + offset * 0.71), BodyAlpha(uv - offset * 0.71));
                diagonal = max(diagonal, max(BodyAlpha(uv + offset * float2(-0.71, 0.71)),
                    BodyAlpha(uv + offset * float2(0.71, -0.71))));
                float crossX = max(BodyAlpha(uv + float2(offset.x, 0)), BodyAlpha(uv - float2(offset.x, 0)));
                float crossY = max(BodyAlpha(uv + float2(0, offset.y)), BodyAlpha(uv - float2(0, offset.y)));
                return max(diagonal, max(crossX, crossY));
            }

            half4 Aura(float2 uv)
            {
                float outside = 1.0 - smoothstep(0.04, 0.52, BodyAlpha(uv));
                if (outside <= 0.0) return 0;

                float radius = _Effect.y;
                float height = uv.y - _FlowTime * 0.29;
                float rise = height * 27.0 + uv.x * 6.0;
                float bend = Crackle(rise) - 0.5;
                float2 warp = float2(bend / _Effect.x, Crackle(rise * 0.8 + 17.0) - 0.5) * radius;
                float glow = Spread(uv + warp * 0.45 - float2(0, radius * 0.33), radius * 1.22);
                float outer = Spread(uv + warp, radius * 0.67);
                float inner = Spread(uv + warp, radius * 0.51);
                float nearEdge = Spread(uv, radius * 0.24);
                float flicker = smoothstep(0.13, 0.69, Crackle(height * 17.0 + uv.x * 13.0 + 41.0));
                float core = saturate(outer - inner) * flicker;
                core += nearEdge * (1.0 - flicker) * 0.25;
                return Light(half3(0.94, 0.025, 0.045), glow * 0.10 + inner * 0.11, core,
                    outside * _Effect.z);
            }
            #else
            half4 Trail(float2 uv, half4 tint)
            {
                float travel = uv.x * 21.0 - _Time.y * 29.0;
                float center = 0.57 + (Crackle(travel) - 0.5) * 0.37;
                float distanceToLine = uv.y - center;
                float branch = center + (Crackle(travel * 0.65 + 5.0) - 0.44) * 0.55;
                float surge = 0.40 + 0.60 * Crackle(travel * 0.28 + 47.0);
                float core = Filament(distanceToLine, 0.026) * surge;
                core += Filament(uv.y - branch, 0.014) * smoothstep(0.61, 1.0, surge) * 0.68;
                float glow = Filament(distanceToLine, 0.13) * 0.37;
                glow += (1.0 - smoothstep(0.0, 0.46, abs(uv.y - 0.53))) * 0.29;
                return Light(tint.rgb, glow, core, tint.a);
            }
            #endif

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(RHYTHM_EDGE)
                    return Edge(input.uv);
                #elif defined(RHYTHM_AURA)
                    return Aura(input.uv);
                #else
                    return Trail(input.uv, input.color);
                #endif
            }
            ENDHLSL
        }
    }
}
