Shader "Ovion/ToonOutline"
{
    // Same as Ovion/Toon plus an inverted-hull outline pass. Used for characters only,
    // because the outline doubles draw calls.
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Tint", Color) = (0.62, 0.58, 0.82, 1)
        _RimColor ("Rim Color (A = strength)", Color) = (1, 0.95, 0.85, 0.45)
        _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _OutlineColor ("Outline Color", Color) = (0.12, 0.08, 0.16, 1)
        _UseVertexColor ("Use Vertex Color", Float) = 0
        _Wind ("Wind Sway", Float) = 0
        _OutlineWidth ("Outline Width", Float) = 0.025
        _Gloss ("Stylised Highlight", Range(0, 1)) = 0
        _Detail ("World Surface Detail", Range(0, 1)) = 0
        _Pad ("Pad", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonVert
            #pragma fragment ToonFrag
            #pragma multi_compile _ _OVION_REALISTIC
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_instancing
            #include "OvionToonCore.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonOutlineVert
            #pragma fragment ToonOutlineFrag
            #pragma multi_compile_vertex _ _OVION_REALISTIC
            #pragma multi_compile_instancing
            #include "OvionToonCore.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonShadowVert
            #pragma fragment ToonShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "OvionToonCore.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonDepthVert
            #pragma fragment ToonDepthFrag
            #pragma multi_compile_instancing
            #include "OvionToonCore.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonDepthNormalsVert
            #pragma fragment ToonDepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "OvionToonCore.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
