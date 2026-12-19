// A faint outline for the thing Jack is looking at (see InteractOutline.cs). Inverted hull: the mesh is drawn again slightly
// inflated along its normals with front faces culled, so only a thin rim shows around the silhouette. Universal Render Pipeline.
Shader "TheWayOut/InteractOutline"
{
    Properties
    {
        _Color ("Colour", Color) = (0.95, 0.9, 0.78, 0.4)
        _Width ("Width (object space)", Float) = 0.01
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Outline"
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 p = input.positionOS.xyz + normalize(input.normalOS) * _Width;
                output.positionCS = TransformObjectToHClip(p);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
