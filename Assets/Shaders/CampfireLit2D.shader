Shader "EndlessBattle/CampfireLit2D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _GlobalLightColor ("Global Moonlight Color", Color) = (0.22, 0.32, 0.54, 1)
        _GlobalLightIntensity ("Global Intensity", Float) = 0.52
        _CampfirePos ("Campfire (x=U, y=V, z=Radius, w=Intensity)", Vector) = (0.57, 0.30, 0.45, 2.5)
        _CampfireColor ("Campfire Color", Color) = (1.0, 0.54, 0.17, 1)
        _Aspect ("Aspect (W/H)", Float) = 0.5625
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _NormalMap;

            fixed4 _GlobalLightColor;
            float _GlobalLightIntensity;
            float4 _CampfirePos;
            fixed4 _CampfireColor;
            float _Aspect;

            uniform float4 _FireflyPos[4];
            uniform float4 _FireflyColor[4];

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            float3 EvaluatePointLight(float2 uv, float3 normalTS, float4 posRadiusInt, float3 lightColor)
            {
                float radius = max(0.001, posRadiusInt.z);
                float intensity = posRadiusInt.w;
                float2 delta = posRadiusInt.xy - uv;
                delta.x *= _Aspect;

                float dist = length(delta);
                float atten = saturate(1.0 - dist / radius);
                atten = atten * atten;

                float3 L = normalize(float3(delta.x, delta.y, 0.085));
                float ndotl = saturate(dot(normalTS, L) * 0.78 + 0.22);

                return lightColor * (intensity * atten * ndotl);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 albedo = tex2D(_MainTex, i.uv) * i.color;
                float3 n = UnpackNormal(tex2D(_NormalMap, i.uv));
                n.z = max(n.z, 0.15);
                n = normalize(n);

                // Base cool moonlight
                float3 totalLight = _GlobalLightColor.rgb * _GlobalLightIntensity;

                // Preserve luminous moon & stars in upper sky (v > 0.66)
                float skyMask = smoothstep(0.64, 0.74, i.uv.y);
                float luma = dot(albedo.rgb, float3(0.299, 0.587, 0.114));
                float moonStarBoost = skyMask * smoothstep(0.22, 0.55, luma) * 0.85;
                totalLight += moonStarBoost;

                // Campfire flickering point light
                totalLight += EvaluatePointLight(i.uv, n, _CampfirePos, _CampfireColor.rgb);

                // 4 orbiting firefly point lights
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    totalLight += EvaluatePointLight(i.uv, n, _FireflyPos[k], _FireflyColor[k].rgb);
                }

                fixed3 finalRgb = saturate(albedo.rgb * totalLight);
                return fixed4(finalRgb, albedo.a);
            }
            ENDCG
        }
    }
}
