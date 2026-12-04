Shader "RepairTown/TutorialSpotlight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Frame ("Canvas Size and Focus Position", Vector) = (1, 1, 0, 0)
        _Focus ("Focus Radii, Circle, Enabled", Vector) = (1, 1, 0, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "CanUseSpriteAtlas" = "False" }
        Fog { Mode Off }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Frame;
            float4 _Focus;

            struct Vertex
            {
                float4 position : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Interpolator
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Interpolator vert(Vertex input)
            {
                Interpolator output;
                output.position = UnityObjectToClipPos(input.position);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Interpolator input) : SV_Target
            {
                float2 delta = abs(input.uv * _Frame.xy - _Frame.zw);
                float2 radii = max(_Focus.xy, 1.0);
                float corner = min(min(radii.x, radii.y), 24.0);
                float2 edge = delta - radii + corner;
                float box = length(max(edge, 0.0)) + min(max(edge.x, edge.y), 0.0) - corner;
                float circle = (length(delta / radii) - 1.0) * min(radii.x, radii.y);
                float distance = lerp(box, circle, _Focus.z);
                float shade = lerp(1.0, smoothstep(-10.0, 22.0, distance), _Focus.w);
                float halo = _Focus.z * _Focus.w * (1.0 - smoothstep(0.0, 22.0, abs(distance))) * 0.29;
                half4 dim = half4(input.color.rgb, input.color.a * shade);
                half4 glow = half4(1.0, 0.75, 0.27, max(dim.a, halo));
                return lerp(dim, glow, halo);
            }
            ENDCG
        }
    }
}