// Outline + glow for the selected cube.
// Pass 0: object mask. Pass 1: paints the outline/glow around the mask.
Shader "Hidden/SelectionOutline"
{
    HLSLINCLUDE

    #pragma target 4.5
    #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch switch2

    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"

    static const float GlowFalloff = 1.0;

    TEXTURE2D_X(_SelectionMask);
    TEXTURE2D_X(_SelectionBlur);            // 0.5 at the edge, fading to 0
    float4 _SelectionColor;                 // linear
    float _SelectionWidth;                  // px
    float _SelectionGlow;

    float4 MaskVert(float3 positionOS : POSITION) : SV_POSITION
    {
        return TransformWorldToHClip(TransformObjectToWorld(positionOS));
    }

    float MaskFrag() : SV_Target
    {
        return 1.0;
    }

    float4 PaintFrag(Varyings varyings) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(varyings);

        int2 pixel = int2(varyings.positionCS.xy);
        float2 uv = varyings.positionCS.xy * _ScreenSize.zw * _RTHandleScale.xy;
        float blur = SAMPLE_TEXTURE2D_X_LOD(_SelectionBlur, s_trilinear_clamp_sampler, uv, 0).r;

        // Early out for pixels far from the object
        if (blur < 0.002 || LOAD_TEXTURE2D_X(_SelectionMask, pixel).r > 0.5)
            discard;

        // Distance to nearest mask pixel -> even width, rounded corners
        int searchRadius = (int)ceil(_SelectionWidth + 0.5);
        float nearest = searchRadius;
        for (int y = -searchRadius; y <= searchRadius; y++)
        for (int x = -searchRadius; x <= searchRadius; x++)
        {
            if (LOAD_TEXTURE2D_X(_SelectionMask, pixel + int2(x, y)).r > 0.5)
                nearest = min(nearest, length(float2(x, y)));
        }

        float outline = saturate(_SelectionWidth + 0.5 - nearest);  // +0.5 for a soft edge
        float glow = _SelectionGlow * pow(saturate(blur * 2.0), GlowFalloff);
        return float4(_SelectionColor.rgb, lerp(glow, 1.0, outline));
    }

    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" }

        Pass
        {
            Name "Mask"

            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
                #pragma vertex MaskVert
                #pragma fragment MaskFrag
            ENDHLSL
        }

        Pass
        {
            Name "Paint"

            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off

            HLSLPROGRAM
                #pragma vertex Vert
                #pragma fragment PaintFrag
            ENDHLSL
        }
    }
    Fallback Off
}
