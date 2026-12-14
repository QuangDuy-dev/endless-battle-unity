Shader "EndlessBattle/SpriteElementalPalette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _PaletteAmount ("Palette Swap Amount", Range(0, 1)) = 0
        _PaletteDark ("Palette Dark Edge", Color) = (0.15, 0.15, 0.25, 1)
        _PaletteMid ("Palette Primary Mid", Color) = (0.4, 0.8, 1.0, 1)
        _PaletteCore ("Palette Bright Core", Color) = (0.95, 1.0, 1.0, 1)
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
            fixed4 _Color;
            fixed4 _RendererColor;
            float _PaletteAmount;
            fixed4 _PaletteDark;
            fixed4 _PaletteMid;
            fixed4 _PaletteCore;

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
                fixed4 tex = tex2D(_MainTex, IN.texcoord);
                fixed4 tinted = tex * IN.color;

                // 3-stop PixelFX luminance ramp: Dark Edge -> Primary Mid -> Hot Bright Core
                float lum = dot(tex.rgb, float3(0.299, 0.587, 0.114));
                fixed3 ramp = lum < 0.55
                    ? lerp(_PaletteDark.rgb, _PaletteMid.rgb, saturate(lum / 0.55))
                    : lerp(_PaletteMid.rgb, _PaletteCore.rgb, saturate((lum - 0.55) / 0.45));

                fixed3 finalRgb = lerp(tinted.rgb, ramp, saturate(_PaletteAmount));
                fixed alpha = tinted.a;
                return fixed4(finalRgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
