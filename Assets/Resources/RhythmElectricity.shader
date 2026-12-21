Shader "GuitarHero/Rhythm Electricity"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Frame ("Sprite UV Rect", Vector) = (0,0,1,1)
        [HideInInspector] _Effect ("Effect Parameters", Vector) = (1,0.04,1,1)
        [HideInInspector] _EdgeTint ("Equipped Pedal Color", Color) = (0,0,0,0)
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
            #pragma editor_sync_compilation
            #pragma multi_compile_local_fragment _ RHYTHM_EDGE RHYTHM_AURA RHYTHM_WAKE RHYTHM_IMPACT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _Frame;
                float4 _Effect;
                float4 _EdgeTint;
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

            static const float3 WarmCore = float3(1.0, 0.80, 0.76);

            half4 Light(half3 tint, float glow, float core, float opacity, half3 coreTint)
            {
                half3 light = tint * glow + lerp(tint, coreTint, 0.85) * core;
                return half4(light * opacity, saturate((glow * 0.42 + core * 0.66) * opacity));
            }

            half4 Light(half3 tint, float glow, float core, float opacity)
            {
                return Light(tint, glow, core, opacity, WarmCore);
            }

            #if defined(RHYTHM_EDGE)
            half4 Edge(float2 uv)
            {
                // 거리와 방전 길이를 화면 높이 기준으로 맞춰 네 변의 두께를 통일.
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 edge = min(uv, 1.0 - uv) * float2(aspect, 1.0);
                float depth = min(edge.x, edge.y) / _Effect.x;
                if (depth >= 2.04) return 0;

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

                // 각 구간이 별도의 타이밍으로 짧게 방전되면서 화면 안쪽으로 튐.
                float sector = along * 9.0;
                float cell = floor(sector);
                float clock = flow * lerp(2.1, 2.9, strength) + Hash(cell + 17.0) * 9.0;
                float seed = cell * 9.7 + floor(clock) * 5.3;
                float age = frac(clock);
                float burst = step(lerp(0.79, 0.62, strength), Hash(seed)) * (1.0 - smoothstep(0.02, 0.19, age));
                float origin = 0.32 + Hash(seed + 2.1) * 0.36;
                float horizontal = frac(sector) - origin;
                float flash = burst * (1.0 - smoothstep(0.025, 0.23, abs(horizontal)));
                float reach = lerp(1.22, 1.97, Hash(seed + 7.9)) * lerp(0.57, 1.0, smoothstep(0.0, 0.065, age));
                float path = saturate((depth - 0.28) / (reach - 0.28));
                float kink = (Crackle(path * 5.0 + seed) - Crackle(seed)) * 0.20;
                float drift = (Hash(seed + 1.4) - 0.5) * 0.35;
                float offset = horizontal - path * drift - kink;
                float bolt = smoothstep(0.18, 0.35, depth) * (1.0 - smoothstep(reach * 0.74, reach, depth));
                bolt *= 1.0 - smoothstep(0.08, 0.24, abs(horizontal));

                core = (core + Filament(depth - strand, 0.031) * flash * 0.9) * fade;
                core += Filament(offset, 0.009) * bolt * burst;
                glow = (glow + flash * 0.30) * fade;
                glow += Filament(offset, 0.047) * bolt * burst * 0.44;
                half3 tint = lerp(half3(0.92, 0.035, 0.055), _EdgeTint.rgb, _EdgeTint.a);
                half3 coreTint = lerp(WarmCore, lerp(tint, half3(1.0, 1.0, 1.0), 0.65), _EdgeTint.a);
                return Light(tint, glow, core, _Effect.z, coreTint);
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
            #elif defined(RHYTHM_IMPACT)
            half4 Impact(float2 uv)
            {
                float2 p = uv * 2.0 - 1.0;
                float radius = length(p);
                float age = _Effect.x;
                float seed = _Effect.y;
                float heavy = _Effect.z;
                float angle = atan2(p.y, p.x + 0.00001);
                float cell = floor((angle + PI) * (12.0 / TWO_PI));
                float random = Hash(cell * 7.0 + seed);
                float rayAngle = (cell + lerp(0.30, 0.70, random)) * (TWO_PI / 12.0) - PI;
                float2 direction = float2(cos(rayAngle), sin(rayAngle));
                float forward = dot(p, direction);
                float sideways = dot(p, float2(-direction.y, direction.x));
                float reach = lerp(0.35, 0.81, random) * lerp(0.80, 1.14, saturate(direction.x * 0.5 + 0.5));
                float tip = reach * lerp(0.66, 1.0, smoothstep(0.0, 0.44, age));
                float root = lerp(0.045 + random * 0.06, tip * 0.84, age);
                float jag = (Crackle(forward * 7.2 + random * 7.0) - 0.5) * min(0.12, forward * 0.35);
                float width = lerp(0.013, 0.005, age) * lerp(0.83, 1.12, heavy);
                float shape = smoothstep(root, root + 0.065, forward) * (1.0 - smoothstep(tip - 0.045, tip, forward));
                float fork = sideways - jag + max(0.0, forward - tip * 0.46) * (random - 0.5) * 0.48;
                float arc = Filament(sideways - jag, width) + Filament(fork, width * 0.48) * 0.36;
                float life = (1.0 - smoothstep(0.28, 1.0, age));
                float visible = step(lerp(0.25, 0.12, heavy), random) * shape * life;
                float core = arc * visible * 0.88;
                float glow = Filament(sideways - jag, width + 0.037) * visible * 0.37;
                float fleckTip = tip + 0.04 + age * 0.08;
                float fleck = 1.0 - smoothstep(0.55, 1.0,
                    length(float2((forward - fleckTip) / 0.041, (sideways - (random - 0.5) * 0.13) / 0.015)));
                core += fleck * life * smoothstep(0.06, 0.26, age) * step(0.38, random);

                float flash = (1.0 - smoothstep(0.0, 0.23, age)) * (1.0 - smoothstep(0.036, 0.20, radius));
                float contact = Filament(p.y + p.x * 0.17, 0.016) * (1.0 - smoothstep(0.04, 0.28, abs(p.x)));
                return Light(half3(1.0, 0.032, 0.059), glow + flash * 0.44,
                    core + flash * (0.72 + contact * 0.45), 1.0);
            }
            #else
            float TrailSparks(float2 uv)
            {
                float position = uv.x * 11.0;
                float cell = floor(position);
                float clock = _Time.y * 8.5 + Hash(cell + 12.0);
                float age = frac(clock);
                float seed = cell * 9.3 + floor(clock) * 7.9;
                float origin = 0.18 + Hash(seed + 3.2) * 0.64;
                float along = frac(position) - origin;
                float spark = step(0.60, Hash(seed)) * (1.0 - smoothstep(0.05, 0.44, age));
                float sparkY = 0.88 + along * (Hash(seed + 1.0) - 0.5) * 2.4;
                sparkY += (Crackle(along * 17.0 + seed) - Crackle(seed)) * 0.095;
                float taper = 1.0 - smoothstep(0.055, 0.21, abs(along));
                return Filament(uv.y - sparkY, 0.028) * spark * taper;
            }

            half4 Trail(float2 uv, half4 tint)
            {
                #if defined(RHYTHM_WAKE)
                    float center = abs(uv.y - 0.5);
                    tint.a *= 1.0 - smoothstep(0.035, 0.37, center);
                    uv.y += 0.35;
                #endif
                half4 ribbon = half4(tint.rgb * tint.a, tint.a);
                half4 sparks = Light(tint.rgb, 0.0, TrailSparks(uv), tint.a);
                return sparks + ribbon * (1.0 - sparks.a);
            }
            #endif

            half4 Frag(Varyings input) : SV_Target
            {
                #if defined(RHYTHM_EDGE)
                    return Edge(input.uv);
                #elif defined(RHYTHM_AURA)
                    return Aura(input.uv);
                #elif defined(RHYTHM_IMPACT)
                    return Impact(input.uv);
                #else
                    return Trail(input.uv, input.color);
                #endif
            }
            ENDHLSL
        }
    }
}
