// Full-screen dim with a rounded, feathered hole and a gold rim around it.
// Used by TutorialCoach to spotlight one UI element while darkening everything else.
//
// The hole is given in the Image's own UV space (0..1 across the full-screen quad),
// which avoids per-platform SV_POSITION y-flip differences. _Size is the quad size in
// pixels so the corner radius, feather and rim stay round regardless of aspect.
Shader "LAMPARA/UI/TutorialSpotlight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Dim Color", Color) = (0, 0, 0, 0.72)
        _Hole ("Hole (xMin, yMin, xMax, yMax) in UV", Vector) = (0.4, 0.4, 0.6, 0.6)
        _Size ("Quad size in pixels", Vector) = (1920, 1080, 0, 0)
        _Radius ("Corner radius (px)", Float) = 22
        _Feather ("Edge feather (px)", Float) = 10
        _HoleOn ("Hole enabled", Float) = 1
        _RimColor ("Rim Color", Color) = (0.83, 0.66, 0.30, 1)
        _RimWidth ("Rim width (px)", Float) = 3

        // Standard UI stencil block so the shader behaves inside masks if ever nested.
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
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

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        // Premultiplied, like Unity 6's UI/Default. With straight SrcAlpha blending the
        // alpha channel gets squared when URP composites overlay UI, and a black dim
        // barely darkens the scene.
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv    : TEXCOORD0;
            };

            fixed4 _Color;
            float4 _Hole;
            float4 _Size;
            float _Radius;
            float _Feather;
            float _HoleOn;
            fixed4 _RimColor;
            float _RimWidth;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 size = max(_Size.xy, float2(1, 1));
                float2 p = i.uv * size;
                float2 hMin = _Hole.xy * size;
                float2 hMax = _Hole.zw * size;
                float2 c = (hMin + hMax) * 0.5;
                float2 halfExt = max((hMax - hMin) * 0.5, float2(0.5, 0.5));
                float r = min(_Radius, min(halfExt.x, halfExt.y));

                // Signed distance to a rounded box: negative inside the hole.
                float2 q = abs(p - c) - (halfExt - r);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;

                float dimAmount = saturate(d / max(_Feather, 0.001));
                float rim = saturate(1.0 - abs(d - _RimWidth) / max(_RimWidth, 0.001));

                if (_HoleOn < 0.5)
                {
                    dimAmount = 1.0;
                    rim = 0.0;
                }

                fixed4 col = fixed4(_Color.rgb, _Color.a * dimAmount);
                col.rgb = lerp(col.rgb, _RimColor.rgb, rim * _RimColor.a);
                col.a = max(col.a, rim * _RimColor.a);
                col.a *= i.color.a;
                col.rgb *= col.a;   // premultiply to match the blend mode
                return col;
            }
            ENDCG
        }
    }
}
