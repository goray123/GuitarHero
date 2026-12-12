Shader "GuitarHero/Boss2FootCharge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        _Charge ("Charge", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex SpriteVert
            #pragma fragment Boss2Fragment
            #include "UnitySprites.cginc"

            float4 _MainTex_TexelSize;
            half _Charge;

            half3 ToDisplayRgb(half3 rgb)
            {
                #if defined(UNITY_COLORSPACE_GAMMA)
                    return rgb;
                #else
                    return LinearToGammaSpace(rgb);
                #endif
            }

            half DisplayLuma(half3 rgb)
            {
                return dot(rgb, half3(0.2126, 0.7152, 0.0722));
            }

            void AccumulatePlateLight(float2 uv, half center, inout half total, inout half weight)
            {
                half4 neighbor = tex2D(_MainTex, uv);
                half light = DisplayLuma(ToDisplayRgb(neighbor.rgb));
                half contribution = neighbor.a * (1.0 - smoothstep(0.07, 0.24, abs(light - center)));
                total += light * contribution;
                weight += contribution;
            }

            half4 Boss2Fragment(v2f input) : SV_Target
            {
                half4 sprite = tex2D(_MainTex, input.texcoord);
                half3 displayRgb = ToDisplayRgb(sprite.rgb);
                half center = DisplayLuma(displayRgb);
                half total = center;
                half weight = 1.0;
                float2 offset = 3.5 * _MainTex_TexelSize.xy;

                // Average small reflections within plates while keeping panel seams crisp.
                AccumulatePlateLight(input.texcoord + float2(offset.x, 0), center, total, weight);
                AccumulatePlateLight(input.texcoord - float2(offset.x, 0), center, total, weight);
                AccumulatePlateLight(input.texcoord + float2(0, offset.y), center, total, weight);
                AccumulatePlateLight(input.texcoord - float2(0, offset.y), center, total, weight);

                half light = total / weight;
                half tone = 0.048
                    + 0.110 * smoothstep(0.065, 0.145, light)
                    + 0.109 * smoothstep(0.195, 0.285, light)
                    + 0.090 * smoothstep(0.305, 0.410, light)
                    + 0.076 * smoothstep(0.445, 0.555, light)
                    + 0.074 * smoothstep(0.600, 0.745, light);
                half3 armor = tone * half3(1.02, 0.96, 1.10);

                // Keep the saturated red and cyan lights clear against the matte armor.
                half red = displayRgb.r - max(displayRgb.g, displayRgb.b);
                half cyan = min(displayRgb.g, displayRgb.b) - displayRgb.r;
                half emissive = smoothstep(0.04, 0.16, max(red, cyan));
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    armor = GammaToLinearSpace(armor);
                #endif
                sprite.rgb = lerp(armor, sprite.rgb, emissive);
                sprite *= input.color;
                half feet = 1.0 - smoothstep(0.22, 0.38, input.texcoord.y);
                sprite.rgb = lerp(sprite.rgb, half3(1, 0.07, 0.03), feet * _Charge * 0.8);
                sprite.rgb *= sprite.a;
                return sprite;
            }
            ENDCG
        }
    }
}
