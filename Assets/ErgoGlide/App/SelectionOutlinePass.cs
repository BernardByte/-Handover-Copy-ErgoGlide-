using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>
/// HDRP custom pass that draws an outline and a soft glow around one renderer.
/// </summary>
[System.Serializable]
public class SelectionOutlinePass : CustomPass
{
    #region Constants

    // In a Resources folder so Shader.Find works in builds too
    const string ShaderName = "Hidden/SelectionOutline";

    const int MaskPass = 0;
    const int PaintPass = 1;
    const int BlurSamples = 31;

    static readonly int MaskId = Shader.PropertyToID("_SelectionMask");
    static readonly int BlurId = Shader.PropertyToID("_SelectionBlur");
    static readonly int ColorId = Shader.PropertyToID("_SelectionColor");
    static readonly int WidthId = Shader.PropertyToID("_SelectionWidth");
    static readonly int GlowId = Shader.PropertyToID("_SelectionGlow");

    #endregion

    #region Fields

    public Renderer target;
    public Color color;
    public float width;         // px
    public float glowStrength;  // 0-1
    public float glowReach;     // px

    Material material;
    RTHandle mask;
    RTHandle blur;
    RTHandle blurTemp;

    #endregion

    #region Custom Pass

    protected override void Setup(ScriptableRenderContext renderContext, CommandBuffer cmd)
    {
        material = CoreUtils.CreateEngineMaterial(Shader.Find(ShaderName));
        mask = AllocateBuffer(1f, "Selection Mask");
        blur = AllocateBuffer(1f, "Selection Blur");
        blurTemp = AllocateBuffer(0.5f, "Selection Blur Temp");
    }

    protected override void Execute(CustomPassContext ctx)
    {
        CoreUtils.SetRenderTarget(ctx.cmd, mask, ClearFlag.Color, Color.black);
        ctx.cmd.DrawRenderer(target, material, 0, MaskPass);

        CustomPassUtils.GaussianBlur(ctx, mask, blur, blurTemp, BlurSamples, glowReach);

        ctx.propertyBlock.SetTexture(MaskId, mask);
        ctx.propertyBlock.SetTexture(BlurId, blur);
        ctx.propertyBlock.SetVector(ColorId, color.linear);
        ctx.propertyBlock.SetFloat(WidthId, width);
        ctx.propertyBlock.SetFloat(GlowId, glowStrength);

        SetRenderTargetAuto(ctx.cmd);  // back to the camera target
        CoreUtils.DrawFullScreen(ctx.cmd, material, ctx.propertyBlock, PaintPass);
    }

    protected override void Cleanup()
    {
        CoreUtils.Destroy(material);
        mask.Release();
        blur.Release();
        blurTemp.Release();
    }

    static RTHandle AllocateBuffer(float scale, string bufferName)
    {
        return RTHandles.Alloc(Vector2.one * scale, TextureXR.slices, dimension: TextureXR.dimension,
            colorFormat: GraphicsFormat.R16_UNorm, useDynamicScale: true, name: bufferName);
    }

    #endregion
}
