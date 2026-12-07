using System.Reflection;
using System.Runtime.InteropServices;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.D3DCompiler;
using Vortice.Mathematics;

namespace UVCMirror;

/// <summary>
/// Swap chain + shader pipeline. Draws the mirrored (and optionally tone mapped) source into
/// the output frame as the layout mode dictates, with any remainder left black.
/// </summary>
public sealed class Renderer : IDisposable
{
    /// <summary>
    /// Mirror of the shader's cbuffer. The order and sizes must match Shaders.cs field for
    /// field: a mismatch compiles happily and then renders with the wrong numbers. Laid out so
    /// that no field straddles a 16-byte boundary, and the whole struct is a multiple of 16.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ShaderParams
    {
        public float Exposure, SrcPeak, TargetPaperwhite, Saturation, Contrast, Gamma;  //  0..23
        public int OperatorId, TonemapEnabled, SrcIsLinear, OutputIsHdr;                // 24..39
        public float CropMinX, CropMinY, CropMaxX, CropMaxY;                            // 40..55
        public float SrcScale, Pad0;                                                    // 56..63
        public float HighlightDesat;                                                    // 64
        public int ToneMode;                                                            // 68
        public float DitherAmp;                                                         // 72
        public float Pad1;                                                              // 76
        public float PqPw, PqEw, PqMaxL, PqKs;                                          // 80..95
        public float InvGamma;                                                          // 96
        public int DoSat, DoContrast, DoGamma;                                          // 100..111
    }

    /// <summary>
    /// PQ (SMPTE ST.2084) encode, the same transfer function the shader uses. The BT.2390
    /// constants depend only on the source peak and the white point, so they are worked out here
    /// once per frame instead of per pixel - that alone was six of the eight pow() calls the
    /// pixel shader spent on every pixel.
    /// </summary>
    private static float PqEncode(float l)
    {
        const double m1 = 0.1593017578125, m2 = 78.84375;
        const double c1 = 0.8359375, c2 = 18.8515625, c3 = 18.6875;
        double lm = Math.Pow(Math.Max(l, 0.0), m1);
        return (float)Math.Pow((c1 + c2 * lm) / (1.0 + c3 * lm), m2);
    }

    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _ctx;
    private readonly IDXGISwapChain1 _swapChain;
    private ID3D11RenderTargetView _rtv = null!;
    private readonly ID3D11VertexShader _vs;
    private readonly ID3D11PixelShader _ps;
    private readonly ID3D11PixelShader _psFast;
    private readonly ID3D11PixelShader _psBlit;
    private readonly ID3D11PixelShader _psCursor;
    private readonly ID3D11SamplerState _sampler;      // bilinear, for scaled output
    private readonly int _bitDepth;
    private readonly ID3D11Buffer _cbuffer;
    private readonly ID3D11BlendState _blend;

    // -- Partial redraw ----------------------------------------------------------------------
    // With partial_redraw on, the swap chain keeps its buffers' contents (flip SEQUENTIAL
    // instead of flip DISCARD), so a pixel that did not change since a buffer was last drawn
    // is still correct in it and does not have to be shaded again. Each of the two buffers
    // carries its own list of what has gone stale in it since it was last drawn: everything
    // that changed in the frames presented from the OTHER buffer in between. Only those
    // areas are redrawn, through scissor rectangles, with the very same shader, viewport and
    // dither - so every pixel comes out bit-identical to a full redraw.
    //
    // Anything that is not a change in the picture itself - a setting, the layout, the source
    // size, HDR on/off, a failed or occluded present - marks every buffer fully stale, and a
    // full redraw is also forced every SafetyFullEvery presents, so nothing can stay wrong.
    private const int BufferCount = 2;
    private const int SafetyFullEvery = 120;
    private readonly bool _partial;
    private readonly ID3D11RasterizerState? _rsScissor;
    private readonly List<PixelRect>[] _stale = { new(), new() };
    private readonly bool[] _staleFull = { true, true };
    private int _backIndex;
    private int _presentsSinceFull;
    private readonly List<PixelRect> _srcChanged = new();
    private readonly List<PixelRect> _frameRects = new();
    private readonly List<PixelRect> _drawRects = new();
    private bool _frameFull = true;
    private PixelRect _lastCursorRect;
    private ShaderParams _lastParams;
    private float _lastVpX = float.NaN, _lastVpY, _lastVpW, _lastVpH;
    private int _lastSrcW, _lastSrcH;
    private bool _usePresent1 = true;
    private Vortice.RawRect[] _presentRects = Array.Empty<Vortice.RawRect>();

    /// <summary>Pixels shaded and pixels presented since the last <see cref="TakeRedrawStats"/>.</summary>
    private long _shadedPx, _presentedPx;

    public bool PartialRedraw => _partial;

    public int Width { get; private set; }
    public int Height { get; private set; }

    /// <param name="width">Resolution to RENDER at - the swap chain's size.</param>
    /// <param name="exactSize">
    /// True when that is also the window's size, so there is nothing to scale. A swap chain
    /// that asks for no scaling is one the display controller can scan out directly; when the
    /// render size deliberately differs from the display's mode it has to stretch instead,
    /// which the display hardware still does for free on the way out.
    /// </param>
    public Renderer(IDXGIFactory2 factory, ID3D11Device device, ID3D11DeviceContext ctx,
                    IntPtr hwnd, int width, int height, int bitDepth, bool exactSize = true,
                    bool partialRedraw = false)
    {
        _device = device;
        _partial = partialRedraw;
        _ctx = ctx;
        Width = width;
        Height = height;
        _bitDepth = bitDepth;

        var format = bitDepth >= 10 ? Format.R10G10B10A2_UNorm : Format.B8G8R8A8_UNorm;
        var scDesc = new SwapChainDescription1
        {
            Width = (uint)width,
            Height = (uint)height,
            Format = format,
            Stereo = false,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = exactSize ? Scaling.None : Scaling.Stretch,
            // SEQUENTIAL keeps each buffer's contents across presents, which is what lets
            // partial_redraw leave unchanged pixels alone. DISCARD is the old behaviour.
            SwapEffect = partialRedraw ? SwapEffect.FlipSequential : SwapEffect.FlipDiscard,
            AlphaMode = AlphaMode.Ignore,
            // No tearing flag: it only ever mattered for present_mode "off", which is gone.
            // Both remaining modes present with a sync interval of 1.
            Flags = SwapChainFlags.None,
        };

        _swapChain = factory.CreateSwapChainForHwnd(_device, hwnd, scDesc);
        factory.MakeWindowAssociation(hwnd, WindowAssociationFlags.IgnoreAltEnter);

        SetFrameLatency(1);
        CreateRtv();

        // Compile the shaders
        Compiler.Compile(Shaders.Hlsl, "VSMain", "tonemap.hlsl", "vs_5_0", out var vsBlob, out var vsErr);
        if (vsBlob is null) throw new Exception("VS-Compile: " + (vsErr?.AsString() ?? "unbekannt"));
        Compiler.Compile(Shaders.Hlsl, "PSMain", "tonemap.hlsl", "ps_5_0", out var psBlob, out var psErr);
        if (psBlob is null) throw new Exception("PS-Compile: " + (psErr?.AsString() ?? "unbekannt"));
        Compiler.Compile(Shaders.Hlsl, "PSFast", "tonemap.hlsl", "ps_5_0", out var pfBlob, out var pfErr);
        if (pfBlob is null) throw new Exception("PSFast-Compile: " + (pfErr?.AsString() ?? "unknown"));
        Compiler.Compile(Shaders.Hlsl, "PSBlit", "tonemap.hlsl", "ps_5_0", out var pbBlob, out var pbErr);
        if (pbBlob is null) throw new Exception("PSBlit-Compile: " + (pbErr?.AsString() ?? "unknown"));
        Compiler.Compile(Shaders.Hlsl, "PSCursor", "tonemap.hlsl", "ps_5_0", out var pcBlob, out var pcErr);
        if (pcBlob is null) throw new Exception("PSCursor-Compile: " + (pcErr?.AsString() ?? "unbekannt"));
        _vs = _device.CreateVertexShader(vsBlob.AsBytes());
        _ps = _device.CreatePixelShader(psBlob.AsBytes());
        _psFast = _device.CreatePixelShader(pfBlob.AsBytes());
        _psBlit = _device.CreatePixelShader(pbBlob.AsBytes());
        _psCursor = _device.CreatePixelShader(pcBlob.AsBytes());
        vsBlob.Dispose(); psBlob.Dispose(); pcBlob.Dispose();

        // Alpha blend for the cursor (straight alpha over the finished picture).
        _blend = _device.CreateBlendState(new BlendDescription(Blend.SourceAlpha, Blend.InverseSourceAlpha));

        _sampler = _device.CreateSamplerState(new SamplerDescription
        {
            Filter = Filter.MinMagMipLinear,
            AddressU = TextureAddressMode.Clamp,
            AddressV = TextureAddressMode.Clamp,
            AddressW = TextureAddressMode.Clamp,
            ComparisonFunc = ComparisonFunction.Never,
            MinLOD = 0,
            MaxLOD = float.MaxValue,
        });

        _cbuffer = _device.CreateBuffer(new BufferDescription(
            (uint)Marshal.SizeOf<ShaderParams>(), BindFlags.ConstantBuffer, ResourceUsage.Default));

        if (_partial)
        {
            // The default rasterizer state, plus the scissor test. No culling, so the
            // full-screen triangle is drawn whichever way it winds.
            var rd = RasterizerDescription.CullNone;
            rd.ScissorEnable = true;
            _rsScissor = _device.CreateRasterizerState(rd);
        }
    }

    /// <summary>Treat every buffer as fully stale: the next draws are full redraws.</summary>
    public void Invalidate()
    {
        for (int i = 0; i < BufferCount; i++) { _staleFull[i] = true; _stale[i].Clear(); }
        _presentsSinceFull = 0;
    }

    /// <summary>Fraction of presented pixels that were actually shaded, since the last call.
    /// 1.0 = everything redrawn every frame (partial_redraw off, or a busy source).</summary>
    public double TakeRedrawStats()
    {
        double f = _presentedPx > 0 ? (double)_shadedPx / _presentedPx : 1.0;
        _shadedPx = _presentedPx = 0;
        return f;
    }

    /// <summary>
    /// How many frames the driver may have in flight. DXGI's default is three, and every one of
    /// them is a frame of delay between grabbing the picture and it reaching the capture card.
    ///
    /// Two, now that both present modes use a sync interval of 1. With a queue of one,
    /// Present(1) cannot return until the previous frame has actually been scanned out, so the
    /// render thread spends most of every refresh period blocked INSIDE Present - and
    /// therefore not blocked in the capture wait, where the next source frame is arriving
    /// without it. That is a source frame missed on every unlucky phase. A second slot lets
    /// the present be queued and the thread go straight back to waiting on the source, at a
    /// cost of up to one refresh of latency, which vsync has already accepted.
    /// </summary>
    public void SetFrameLatency(int frames)
    {
        try
        {
            using var dxgiDevice = _device.QueryInterface<IDXGIDevice1>();
            // Literals rather than a cast variable: the property's exact integer type differs
            // between binding versions, and an untyped literal converts to any of them.
            if (frames <= 1) dxgiDevice.MaximumFrameLatency = 1;
            else if (frames == 2) dxgiDevice.MaximumFrameLatency = 2;
            else dxgiDevice.MaximumFrameLatency = 3;
        }
        catch { /* older driver or no IDXGIDevice1 - the default queue depth still works */ }
    }

    private void CreateRtv()
    {
        using var backBuffer = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        _rtv = _device.CreateRenderTargetView(backBuffer);
    }

    /// <summary>
    /// Draw one frame. Placement (viewport) and source crop come from
    /// <see cref="MirrorConfig.LayoutMode"/> - see <see cref="ComputeLayout"/>.
    /// The mouse cursor (delivered separately by DXGI) is composited in optionally.
    /// </summary>
    public void Render(ICaptureSource cap, MirrorConfig cfg)
    {
        int srcW = cap.Width, srcH = cap.Height;
        var (vp, cropMinX, cropMinY, cropMaxX, cropMaxY) = ComputeLayout(srcW, srcH, cfg);

        // An 8-bit buffer CANNOT carry HDR. When the source display is in HDR mode but the
        // duplication was opened at 8-bit, what arrives is already an SDR conversion done by
        // the compositor - sRGB encoded, nothing above white. Feeding that to the HDR maths
        // (scale by 80/paperwhite, then roll highlights against a peak the buffer does not
        // have) is wrong twice over and visibly wrecks the picture. The buffer's format
        // decides this, not the display's mode.
        bool hdrSource = cap.InputIsHdr && cap.BufferIsLinear;
        var (srcScale, srcPeak) = ResolveSourceLight(hdrSource, cfg);
        // One LSB of the output format: the amplitude dither has to have to hide the steps
        // without being visible itself.
        float ditherAmp = cfg.Dither ? (_bitDepth >= 10 ? 1f / 1023f : 1f / 255f) : 0f;

        // Which grading steps actually do anything. Gamma at 1.00 is three pow() calls for no
        // visible change, and it sits at 1.00 unless somebody deliberately moved it.
        float gamma = Math.Max(cfg.Gamma, 0.001f);
        bool doSat = Math.Abs(cfg.Saturation - 1f) > 0.001f;
        bool doContrast = Math.Abs(cfg.Contrast - 1f) > 0.001f;
        bool doGamma = Math.Abs(gamma - 1f) > 0.001f;

        // Is there anything for the full shader to do? Tone mapping only does something when
        // the source has headroom above the white point, which an SDR source does not; the
        // grading steps only when they are off neutral; the exposure only when it is not 0.
        // With all of them idle, PSFast produces a bit-identical result with none of that code
        // in it - which is the normal state of affairs for an SDR desktop or game.
        bool needsTonemap = cfg.TonemapEnabled && srcPeak > 1.0001f;
        bool neutral = !needsTonemap && !doSat && !doContrast && !doGamma
                    && Math.Abs(cfg.Exposure) < 0.001f;

        // Three pixel shaders, cheapest that fits:
        //   PSBlit - an 8-bit sRGB source with nothing to do to it. Decoding sRGB to linear
        //            only to encode it straight back is the identity, so the whole colour
        //            pipeline collapses to a texture read. This is the normal case for an SDR
        //            desktop, and it is as cheap as a mirror can possibly be.
        //   PSFast - a linear FP16 source with nothing to do but encode it.
        //   PSMain - anything that actually needs the colour pipeline.
        bool blit = neutral && !cap.BufferIsLinear && Math.Abs(srcScale - 1f) < 0.0001f;
        bool fast = neutral && !blit;

        // BT.2390 constants. Two pow() calls on the CPU, skipped when nothing will read them.
        float pqPw = Math.Max(cfg.TargetPaperwhite, 1f) / 10000f;
        float pqEw = 0f, pqMaxL = 1f;
        if (needsTonemap)
        {
            pqEw = PqEncode(srcPeak * pqPw);
            float pqEt = PqEncode(pqPw);
            pqMaxL = pqEw > 1e-6f ? pqEt / pqEw : 1f;
        }

        var p = new ShaderParams
        {
            Exposure = cfg.Exposure,
            SrcPeak = srcPeak,
            TargetPaperwhite = cfg.TargetPaperwhite,
            Saturation = cfg.Saturation,
            Contrast = cfg.Contrast,
            Gamma = cfg.Gamma,
            OperatorId = cfg.OperatorId,
            TonemapEnabled = cfg.TonemapEnabled ? 1 : 0,
            // FP16 buffers are linear scRGB; an 8-bit desktop copy is sRGB-encoded. The
            // source knows which it produced.
            SrcIsLinear = cap.BufferIsLinear ? 1 : 0,
            OutputIsHdr = 0, // SDR output (passthrough HDR is phase 2)
            CropMinX = cropMinX, CropMinY = cropMinY,
            CropMaxX = cropMaxX, CropMaxY = cropMaxY,
            SrcScale = srcScale,
            Pad0 = 0f,
            HighlightDesat = cfg.ResolveHighlightDesat(),
            ToneMode = cfg.ResolveToneMode() == "channel" ? 1 : 0,
            DitherAmp = ditherAmp,
            Pad1 = 0f,
            PqPw = pqPw, PqEw = pqEw, PqMaxL = pqMaxL, PqKs = 1.5f * pqMaxL - 0.5f,
            InvGamma = 1f / gamma,
            DoSat = doSat ? 1 : 0,
            DoContrast = doContrast ? 1 : 0,
            DoGamma = doGamma ? 1 : 0,
        };
        _ctx.UpdateSubresource(p, _cbuffer);

        // Clear only when the image does not cover the whole back buffer - the letterbox bars
        // of a "fit" layout. When the viewport covers the output edge to edge, the clear is a
        // full-screen write of pixels the draw is about to overwrite anyway.
        bool coversOutput = vp.X <= 0.5f && vp.Y <= 0.5f
                         && vp.X + vp.Width >= Width - 0.5f
                         && vp.Y + vp.Height >= Height - 0.5f;

        // Where the cursor lands this frame - map the source cursor position into the output
        // viewport. Worked out up front because partial redraw needs its rectangle too.
        bool drawCursor = false;
        Viewport cvp = default;
        if (cfg.ShowCursor && cap.CursorVisible && cap.CursorSrv != null && cap.CursorW > 0)
        {
            float crW = cropMaxX - cropMinX, crH = cropMaxY - cropMinY;
            float nx = ((float)cap.CursorX / srcW - cropMinX) / crW;
            float ny = ((float)cap.CursorY / srcH - cropMinY) / crH;
            float nw = ((float)cap.CursorW / srcW) / crW;
            float nh = ((float)cap.CursorH / srcH) / crH;
            if (nx < 1f && ny < 1f && nx + nw > 0f && ny + nh > 0f) // at least partly visible
            {
                cvp = new Viewport(vp.X + nx * vp.Width, vp.Y + ny * vp.Height,
                                   nw * vp.Width, nh * vp.Height, 0f, 1f);
                drawCursor = true;
            }
        }

        // Always drained, partial redraw or not, so the capture's list cannot grow unbounded.
        bool srcFull = cap.TakeChanged(_srcChanged);

        // shared pipeline states
        _ctx.OMSetRenderTargets(_rtv);
        _ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        _ctx.VSSetShader(_vs);
        _ctx.PSSetSampler(0, _sampler);
        _ctx.PSSetConstantBuffer(0, _cbuffer);
        var mainPs = blit ? _psBlit : fast ? _psFast : _ps;
        long outPx = (long)Width * Height;

        if (!_partial)
        {
            // Flip DISCARD: the back buffer is undefined after every present, so everything
            // is drawn every frame - the behaviour before partial_redraw existed.
            if (!coversOutput) _ctx.ClearRenderTargetView(_rtv, new Color4(0f, 0f, 0f, 1f));
            DrawMain(vp, mainPs, cap);
            if (drawCursor) DrawCursor(cvp, cap);
            _shadedPx += outPx;
            _presentedPx += outPx;
            return;
        }

        // -- What went stale this frame, in output pixels ---------------------------------
        // Anything other than a change in the picture itself redraws everything: the shader
        // constants (every colour setting, HDR state, dither, which shader), the layout and
        // crop, the source size - and, as a safety net, a full redraw every SafetyFullEvery
        // presents so that nothing could ever stay wrong for long.
        bool stateChanged = !SameParams(in p)
                         || vp.X != _lastVpX || vp.Y != _lastVpY || vp.Width != _lastVpW || vp.Height != _lastVpH
                         || srcW != _lastSrcW || srcH != _lastSrcH
                         || _presentsSinceFull >= SafetyFullEvery;
        _lastParams = p;
        _lastVpX = vp.X; _lastVpY = vp.Y; _lastVpW = vp.Width; _lastVpH = vp.Height;
        _lastSrcW = srcW; _lastSrcH = srcH;

        var outBounds = new PixelRect(0, 0, Width, Height);
        var curRect = drawCursor
            ? new PixelRect((int)Math.Floor(cvp.X) - 1, (int)Math.Floor(cvp.Y) - 1,
                            (int)Math.Ceiling(cvp.X + cvp.Width) + 1,
                            (int)Math.Ceiling(cvp.Y + cvp.Height) + 1).Intersect(outBounds)
            : default;

        _frameRects.Clear();
        _frameFull = stateChanged || srcFull;
        if (!_frameFull)
        {
            var clip = new PixelRect((int)Math.Floor(vp.X), (int)Math.Floor(vp.Y),
                                     (int)Math.Ceiling(vp.X + vp.Width),
                                     (int)Math.Ceiling(vp.Y + vp.Height)).Intersect(outBounds);
            float crW = cropMaxX - cropMinX, crH = cropMaxY - cropMinY;
            foreach (var r in _srcChanged)
            {
                // Two source texels of margin: bilinear filtering lets an output pixel read
                // texels next to the one it lands on. One output pixel of margin for rounding.
                var o = MapToOutput(r.Inflate(2), srcW, srcH, vp, cropMinX, cropMinY, crW, crH)
                        .Inflate(1).Intersect(clip);
                if (!o.IsEmpty) _frameRects.Add(o);
            }
            // The cursor where it was (to erase it) and where it is now.
            if (!_lastCursorRect.IsEmpty) _frameRects.Add(_lastCursorRect);
            if (!curRect.IsEmpty) _frameRects.Add(curRect);
            DirtyRects.Coalesce(_frameRects, 16);
        }
        _lastCursorRect = curRect;

        if (_frameFull)
        {
            for (int i = 0; i < BufferCount; i++) { _staleFull[i] = true; _stale[i].Clear(); }
            if (stateChanged) _presentsSinceFull = 0;
        }
        else
        {
            for (int i = 0; i < BufferCount; i++)
            {
                if (_staleFull[i]) continue;
                _stale[i].AddRange(_frameRects);
                if (_stale[i].Count > 64) DirtyRects.Coalesce(_stale[i], 16);
            }
        }

        // -- Bring the current back buffer up to date ---------------------------------------
        int b = _backIndex;
        bool drawFull = _staleFull[b];
        _drawRects.Clear();
        if (!drawFull)
        {
            _drawRects.AddRange(_stale[b]);
            DirtyRects.Coalesce(_drawRects, 16);
            // Past about 60% of the screen one full draw is cheaper than many partial ones.
            if (DirtyRects.TotalArea(_drawRects) * 10 > outPx * 6) drawFull = true;
        }

        if (drawFull)
        {
            // The bars outside the viewport only need writing when the buffer's contents are
            // unknown; otherwise they are still black from the last full draw of this buffer.
            if (_staleFull[b] && !coversOutput) _ctx.ClearRenderTargetView(_rtv, new Color4(0f, 0f, 0f, 1f));
            DrawMain(vp, mainPs, cap);
            if (drawCursor) DrawCursor(cvp, cap);
            _shadedPx += outPx;
        }
        else if (_drawRects.Count > 0)
        {
            _ctx.RSSetState(_rsScissor);
            foreach (var r in _drawRects)
            {
                _ctx.RSSetScissorRect(r.L, r.T, r.W, r.H);
                DrawMain(vp, mainPs, cap);
                // Image first, then the cursor over it, rectangle by rectangle - so where two
                // rectangles overlap, the second redraws clean image before blending the
                // cursor again, and it is never blended twice.
                if (drawCursor && !r.Intersect(curRect).IsEmpty) DrawCursor(cvp, cap);
            }
            _ctx.RSSetState(null);
            _shadedPx += DirtyRects.TotalArea(_drawRects);
        }
        _presentedPx += outPx;
        _stale[b].Clear();
        _staleFull[b] = false;
    }

    private void DrawMain(Viewport vp, ID3D11PixelShader ps, ICaptureSource cap)
    {
        _ctx.OMSetBlendState(null);
        _ctx.RSSetViewport(vp);
        _ctx.PSSetSampler(0, _sampler);
        _ctx.PSSetShader(ps);
        _ctx.PSSetShaderResource(0, cap.Srv!);   // the render loop only calls Render with a frame in hand
        _ctx.Draw(3, 0);
    }

    private void DrawCursor(Viewport cvp, ICaptureSource cap)
    {
        _ctx.OMSetBlendState(_blend);
        _ctx.RSSetViewport(cvp);
        _ctx.PSSetSampler(0, _sampler);
        _ctx.PSSetShader(_psCursor);
        _ctx.PSSetShaderResource(0, cap.CursorSrv!);
        _ctx.Draw(3, 0);
        _ctx.OMSetBlendState(null);
    }

    /// <summary>Bit-for-bit comparison: any change to any constant means a full redraw.</summary>
    private bool SameParams(in ShaderParams p)
    {
        var a = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in p, 1));
        var b = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in _lastParams, 1));
        return a.SequenceEqual(b);
    }

    /// <summary>Source pixels -> output pixels, the same linear mapping the shader samples with.</summary>
    private static PixelRect MapToOutput(PixelRect r, int srcW, int srcH, Viewport vp,
                                         float cMinX, float cMinY, float crW, float crH)
    {
        double x0 = vp.X + ((double)r.L / srcW - cMinX) / crW * vp.Width;
        double x1 = vp.X + ((double)r.R / srcW - cMinX) / crW * vp.Width;
        double y0 = vp.Y + ((double)r.T / srcH - cMinY) / crH * vp.Height;
        double y1 = vp.Y + ((double)r.B / srcH - cMinY) / crH * vp.Height;
        static int Clamp(double v) => (int)Math.Clamp(v, -1_000_000.0, 1_000_000.0);
        return new PixelRect(Clamp(Math.Floor(x0)), Clamp(Math.Floor(y0)),
                             Clamp(Math.Ceiling(x1)), Clamp(Math.Ceiling(y1)));
    }

    /// <summary>
    /// Viewport (placement in the output frame) and source crop (UV 0..1) from the layout mode:
    ///   fit         - the whole source, aspect preserved and centred (nothing cut off)
    ///   stretch     - the source fills the frame (aspect ignored)
    ///   top_strip   - source across the width, aligned to the top, remainder black (21:9 -> 16:9)
    ///   crop_region - like fit, but only the source rectangle crop_x/y/w/h
    /// content_offset_y shifts the result vertically.
    /// </summary>
    private (Viewport vp, float cMinX, float cMinY, float cMaxX, float cMaxY)
        ComputeLayout(int srcW, int srcH, MirrorConfig cfg)
    {
        float W = Width, H = Height;
        string mode = (cfg.LayoutMode ?? "top_strip").Trim().ToLowerInvariant();

        // Crop UVs - only crop_region uses them; otherwise the full source (0..1).
        float cMinX = 0f, cMinY = 0f, cMaxX = 1f, cMaxY = 1f;
        float effSrcW = srcW, effSrcH = srcH;
        if (mode == "crop_region")
        {
            cMinX = System.Math.Clamp(cfg.CropX, 0f, 1f);
            cMinY = System.Math.Clamp(cfg.CropY, 0f, 1f);
            cMaxX = System.Math.Clamp(cfg.CropX + cfg.CropW, 0f, 1f);
            cMaxY = System.Math.Clamp(cfg.CropY + cfg.CropH, 0f, 1f);
            if (cMaxX <= cMinX) cMaxX = System.Math.Min(1f, cMinX + 0.01f);
            if (cMaxY <= cMinY) cMaxY = System.Math.Min(1f, cMinY + 0.01f);
            effSrcW = srcW * (cMaxX - cMinX);
            effSrcH = srcH * (cMaxY - cMinY);
        }
        if (effSrcW < 1f) effSrcW = 1f;
        if (effSrcH < 1f) effSrcH = 1f;

        Viewport vp;
        switch (mode)
        {
            case "stretch":
                vp = new Viewport(0f, cfg.ContentOffsetY, W, H, 0f, 1f);
                break;
            case "top_strip":
            {
                float stripH = (float)System.Math.Round(W * (double)effSrcH / effSrcW);
                vp = new Viewport(0f, cfg.ContentOffsetY, W, stripH, 0f, 1f);
                break;
            }
            default: // "fit" and "crop_region": aspect preserving, centred
            {
                double srcAspect = (double)effSrcW / effSrcH;
                double outAspect = (double)W / H;
                float vpW, vpH;
                if (srcAspect > outAspect) { vpW = W; vpH = (float)(W / srcAspect); }
                else                       { vpH = H; vpW = (float)(H * srcAspect); }
                float ox = (W - vpW) / 2f;
                float oy = (H - vpH) / 2f + cfg.ContentOffsetY;
                vp = new Viewport(ox, oy, vpW, vpH, 0f, 1f);
                break;
            }
        }
        return (vp, cMinX, cMinY, cMaxX, cMaxY);
    }

    /// <summary>
    /// Derive the two quantities the shader works with from the state of the source, instead of
    /// wiring "HDR" into the shader as a special case:
    ///   Scale - factor from buffer value to working light, where 1.0 is the white point.
    ///           HDR/scRGB: 1.0 in the buffer is 80 nits -> normalise onto target_paperwhite.
    ///           SDR source: white in the buffer IS already the white point -> 1.0 = pass through 1:1.
    ///   Peak  - how far the source reaches above the white point (tone map headroom).
    ///           HDR: source_peak_nits / target_paperwhite (at least 1.0).
    ///           SDR: 1.0 = no headroom -> tone mapping falls away by itself instead of
    ///           compressing an already finished SDR picture a second time.
    /// </summary>
    private static (float Scale, float Peak) ResolveSourceLight(bool srcIsHdr, MirrorConfig cfg)
    {
        if (!srcIsHdr) return (1f, 1f);
        float paperwhite = System.Math.Max(cfg.TargetPaperwhite, 1f);
        return (80f / paperwhite, System.Math.Max(cfg.SourcePeakNits / paperwhite, 1f));
    }

    /// <summary>
    /// Ask the GPU scheduler to rank this device's work below (negative) or above (positive)
    /// everything else. -7..7, 0 = normal. The mirror shares a GPU with whatever it mirrors,
    /// and when the two contend it should be the mirror that gives way.
    ///
    /// Reached by reflection on purpose. The underlying call is IDXGIDevice's
    /// SetGPUThreadPriority, which different versions of the binding surface either as a
    /// property or as a method - and a guess that is wrong is a build error rather than a
    /// runtime one. This way an unavailable spelling just means the priority is left alone,
    /// and the log says which happened.
    /// </summary>
    public string SetGpuPriority(int priority)
    {
        int p = Math.Clamp(priority, -7, 7);
        if (p == 0) return "left at normal";
        try
        {
            using var dev = _device.QueryInterface<IDXGIDevice1>();
            var t = dev.GetType();

            // Search rather than guess a spelling: find anything that looks like the thread
            // priority member, whatever case or shape the binding gave it.
            foreach (var prop in t.GetProperties())
            {
                if (!prop.CanWrite || prop.PropertyType != typeof(int)) continue;
                if (prop.Name.IndexOf("ThreadPriority", StringComparison.OrdinalIgnoreCase) < 0) continue;
                prop.SetValue(dev, p);
                return $"set to {p} via {prop.Name}";
            }

            foreach (var m in t.GetMethods())
            {
                if (m.Name.IndexOf("ThreadPriority", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var ps = m.GetParameters();
                if (ps.Length != 1 || ps[0].ParameterType != typeof(int)) continue;
                m.Invoke(dev, new object[] { p });
                return $"set to {p} via {m.Name}()";
            }

            // Nothing matched. Name the type so the gap can be closed rather than guessed at.
            return $"not available on {t.Name} in this DXGI binding - left at normal. The "
                 + "mirror still yields through its CPU thread priority, and render_gpu is "
                 + "the bigger lever: putting the mirror on a different GPU from the game "
                 + "removes the contention rather than ranking it.";
        }
        catch (Exception ex)
        {
            return "could not be set (" + ex.Message + ") - left at normal";
        }
    }

    /// <summary>
    /// Always a sync interval of 1. Which of the two rates is in force is decided by the
    /// pacer dropping frames before they are copied, not here - the capture card this is
    /// built for reports a refresh rate it does not pace presents to, so the vblank cannot
    /// be relied on to do the capping by itself.
    /// </summary>
    public void Present(string presentMode)
    {
        if (!_partial)
        {
            _swapChain.Present(1u, PresentFlags.None);
            return;
        }

        int code;
        int n = _frameRects.Count;
        if (_usePresent1 && !_frameFull && n > 0)
        {
            // Tell Windows which parts changed, so when it composites the mirror (cross-GPU,
            // or no direct scan-out) it only has to update those. Purely a hint: if it is
            // refused, present normally and stop offering it.
            // Reused, and only replaced when a frame has a different count: allocating a fresh
            // array on every present is a steady trickle of garbage for the GC to chase.
            if (_presentRects.Length != n) _presentRects = new Vortice.RawRect[n];
            var rects = _presentRects;
            for (int i = 0; i < n; i++)
            {
                var r = _frameRects[i];
                rects[i] = new Vortice.RawRect(r.L, r.T, r.R, r.B);
            }
            var r1 = _swapChain.Present1(1u, PresentFlags.None, new PresentParameters { DirtyRectangles = rects });
            if (r1.Failure)
            {
                _usePresent1 = false;
                code = _swapChain.Present(1u, PresentFlags.None).Code;
                Invalidate();
            }
            else code = r1.Code;
        }
        else
        {
            code = _swapChain.Present(1u, PresentFlags.None).Code;
        }

        _backIndex = (_backIndex + 1) % BufferCount;
        _presentsSinceFull++;
        // Anything other than plain success (occluded, a mode change, an error) and the
        // buffers' contents are no longer to be trusted.
        if (code != 0) Invalidate();
    }

    public void Dispose()
    {
        // D3D11 destroys objects LAZILY: the immediate context still has the back buffer bound
        // as a render target, so releasing the swap chain alone does not free it - its buffers
        // (and, for a cross-GPU present, Windows' copies of them in dwm.exe) stay allocated
        // until the context lets go and the next flush runs. Unbind everything and flush first
        // so a stop or restart hands the memory back at once, instead of whenever the device
        // finally goes.
        try { _ctx.ClearState(); _ctx.Flush(); } catch { /* device already gone */ }
        _rsScissor?.Dispose();
        _rtv?.Dispose();
        _cbuffer?.Dispose();
        _blend?.Dispose();
        _sampler?.Dispose();
        _psCursor?.Dispose();
        _psFast?.Dispose();
        _psBlit?.Dispose();
        _ps?.Dispose();
        _vs?.Dispose();
        _swapChain?.Dispose();
    }
}
