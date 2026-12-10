Shader "GuitarHero/Boss2FootCharge"
{
 Properties { [PerRendererData] _MainTex("Sprite",2D)="white"{} _Charge("Charge",Range(0,1))=0 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex; float _Charge;
   struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
   v2f vert(appdata_full v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;o.color=v.color;return o;}
   fixed4 frag(v2f i):SV_Target {fixed4 c=tex2D(_MainTex,i.uv)*i.color;float feet=1-smoothstep(.22,.38,i.uv.y);c.rgb=lerp(c.rgb,fixed3(1,.07,.03),feet*_Charge*.8);return c;}
   ENDCG
  }
 }
}
