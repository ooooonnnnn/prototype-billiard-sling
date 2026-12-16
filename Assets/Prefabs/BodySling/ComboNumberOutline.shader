// Text drawn only where the stencil bit isn't set yet, setting it on the way: the overlapping copies of
// an Outline effect then give one even layer, and the number itself (drawn first by the mask material,
// same shader with Color Mask 0) stays free. Hard edge at half glyph coverage, so no seams.
Shader "BilliardSling/Combo Number Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Font Texture", 2D) = "white" {}
        _ColorMask ("Color Mask (0 = only mark the stencil)", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil { Ref 128 ReadMask 128 WriteMask 128 Comp NotEqual Pass Replace }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                clip(tex2D(_MainTex, i.uv).a - 0.5);
                return i.color;
            }
            ENDCG
        }
    }
}
