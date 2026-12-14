Shader "EndlessBattle/SpriteSolidWhite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] _NormalMap ("Normal Map", 2D) = "bump" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _WhiteFlashAmount ("White Flash Amount", Range(0, 1)) = 0
        _LightDir ("Light Direction", Vector) = (0.35, 0.75, 0.55, 0)
        _AmbientColor ("Ambient Color", Color) = (0.78, 0.78, 0.84, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.18
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.9
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            sampler2D _NormalMap;
            fixed4 _Color;
            fixed4 _RendererColor;
            float4 _Flip;
            float _WhiteFlashAmount;
            float4 _LightDir;
            fixed4 _AmbientColor;
            float _RimStrength;
            float _NormalStrength;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color * _RendererColor;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, IN.texcoord) * IN.color;

                // Safe tangent-space normal sampling: flat bump (0,0,1) stays clean and bright
                // even when a sprite does not have an attached _NormalMap.
                fixed4 packedN = tex2D(_NormalMap, IN.texcoord);
                float3 n = UnpackNormal(packedN);
                n.xy *= _NormalStrength;
                // Account for sprite flip so lighting stays consistent across left/right facing units.
                n.x *= (_Flip.x < 0.0 ? -1.0 : 1.0);
                n.y *= (_Flip.y < 0.0 ? -1.0 : 1.0);
                n = normalize(n);

                float3 l = normalize(_LightDir.xyz + float3(0.0, 0.0, 1e-4));
                float ndl = saturate(dot(n, l));

                // Safe ambient floor so sprites never render pitch black without 2D Light objects.
                float3 ambient = max(_AmbientColor.rgb, float3(0.65, 0.65, 0.70));
                float3 lightTerm = ambient + float3(0.42, 0.40, 0.36) * ndl;

                // Subtle Fresnel-style rim highlight using view-facing normal Z.
                float rim = pow(1.0 - saturate(n.z), 2.5) * _RimStrength;
                float3 shaded = c.rgb * lightTerm + c.rgb * rim;

                // Clamp against extreme blowouts while keeping crisp pixel contrast.
                c.rgb = min(shaded, c.rgb * 1.35 + float3(0.08, 0.08, 0.08));

                // Preserve hit/death white flash behavior identically.
                c.rgb = lerp(c.rgb, fixed3(1, 1, 1), saturate(_WhiteFlashAmount));

                // Premultiplied alpha output.
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
