// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;
using MatPlotLibNet.Skia;
using SkiaSharp.Views.Desktop;

namespace MatPlotLibNet.WinForms;

/// <summary>What a Windows Forms chart control is, apart from where its figure comes from: an <see cref="SKControl"/> that paints the
/// figure natively through SkiaSharp and, with <see cref="IsInteractive"/> set, lets the reader pan, zoom, turn a 3-D chart and
/// brush-select through its <see cref="InteractionHost"/>. <see cref="MplChartControl"/> shows a <see cref="Figure"/> and
/// <see cref="MplStreamingChartControl"/> a streaming figure; only the library derives from it.</summary>
public abstract class MplChartSurface : SKControl, IServerInteractive
{
    private readonly InteractionHost _host;
    private readonly SkiaChartPainter _painter = new();
    private readonly ToolTip _tooltip = new();
    private readonly List<IControlFollower> _followers = [];

    /// <summary>Only the library makes a surface. It can take the keyboard focus (so the keys of the interaction work), is painted
    /// again when its host asks it to, lets go of what it holds when its window handle goes and follows its sources again when it
    /// comes back.</summary>
    private protected MplChartSurface()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        _host = new InteractionHost(() => IsInteractive, Repaint);
        _host.HandlerFaulted += failure => ChartEventHandlerFaulted?.Invoke(failure);
        _host.DataPointClicked += point => DataPointClicked?.Invoke(point);
        HandleDestroyed += (_, _) => Release();
        HandleCreated += (_, _) => Return();
    }

    /// <summary>Gets or sets whether the reader can work the chart: pan, zoom, turn a 3-D chart and brush-select. Off by default.</summary>
    [DefaultValue(false)]
    public bool IsInteractive { get; set; }

    /// <inheritdoc cref="InteractionHost.Handler"/>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public IChartEventHandler? ChartEventHandler
    {
        get => _host.Handler;
        set => _host.Handler = value;
    }

    /// <inheritdoc cref="InteractionHost.ControllerFactory"/>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public InteractionControllerFactory ControllerFactory
    {
        get => _host.ControllerFactory;
        set => _host.ControllerFactory = value;
    }

    /// <inheritdoc cref="InteractionHost.HandlerFaulted"/>
    public event Action<Exception>? ChartEventHandlerFaulted;

    /// <inheritdoc cref="InteractionHost.DataPointClicked"/>
    public event Action<PinnedAnnotation>? DataPointClicked;

    /// <summary>The host the gestures go through; <c>WithServerInteraction</c> sends them to a server through it.</summary>
    internal InteractionHost Host => _host;

    /// <inheritdoc />
    InteractionHost IServerInteractive.Host => _host;

    /// <summary>The figure the surface shows now, or <see langword="null"/> for none: the one thing each leaf says of itself.</summary>
    internal abstract Figure? Shown { get; }

    /// <summary>How the surface is painted again after a gesture changed the figure: its invalidate. A streaming control sets the
    /// limits from the data first.</summary>
    private protected virtual void Repaint() => Invalidate();

    /// <summary>Runs <paramref name="work"/> on the control's own thread: a frame or a streamed point arrives on another one, and a
    /// control may only be touched on the thread that made it. Work that arrives while the control has no window is dropped: nothing
    /// is on screen to update, and the followers follow their source again when the window comes back.</summary>
    private protected void Post(Action work)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try
        {
            BeginInvoke(work);
        }
        catch (InvalidOperationException)
        {
            // The window went away between the check and the call.
        }
    }

    /// <summary>Hands the surface a follower of the control, to let go of its source while the control has no window and to follow it
    /// again when it has one.</summary>
    private protected void Follows(IControlFollower follower) => _followers.Add(follower);

    /// <summary>What the surface lets go of when its handle goes: what its painter recorded of the figure, so shown again it paints
    /// from scratch, and the sources its followers follow, which outlive the control (kept, to be followed again).</summary>
    internal void Release()
    {
        _painter.Dispose();
        foreach (var follower in _followers) follower.Leave();
    }

    /// <summary>The control has a window again: its followers follow the sources they kept, once.</summary>
    internal void Return()
    {
        foreach (var follower in _followers) follower.Return();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Release();
            _tooltip.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    /// <remarks>The paint only draws: it writes nothing into the figure. It draws only the subplots that changed since the last paint
    /// (the others are replayed as they were recorded), with the rubber band of a brush-select drag in progress over them, and hands
    /// the layout of that draw to the host.</remarks>
    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        base.OnPaintSurface(e);
        if (Shown is not { } figure) return;

        _host.Painted(figure, _painter.Paint(e.Surface.Canvas, figure, _host.ActiveBrushSelect));
    }

    /// <inheritdoc />
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!_host.Listening) return;
        _host.HandlePointerPressed(ToPressedArgs(e));
        Focus();
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_host.Listening) return;
        _host.HandlePointerMoved(ToMovedArgs(e));
        _tooltip.SetToolTip(this, _host.ActiveTooltip?.Text);
    }

    /// <inheritdoc />
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_host.Listening) return;
        _host.HandlePointerReleased(ToReleasedArgs(e));
    }

    /// <inheritdoc />
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_host.Listening) return;
        _host.HandleScroll(ScrollInputArgs.OfWheel(e.X, e.Y, e.Delta, Modifiers()));
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!_host.Listening) return;
        _host.HandleKeyDown(new KeyInputArgs(e.KeyCode.ToString(), Modifiers()));
    }

    /// <summary>A control hands the arrow keys to its parent for navigation unless it says they are its own input; the interaction
    /// pans with them.</summary>
    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    /// <summary>Converts a mouse-down event.</summary>
    private static PointerInputArgs ToPressedArgs(MouseEventArgs e) => new(e.X, e.Y, ButtonOf(e.Button), Modifiers(), e.Clicks);

    /// <summary>Converts a mouse-move event; the buttons held are the ones the system says are down.</summary>
    private static PointerInputArgs ToMovedArgs(MouseEventArgs e) =>
        new(e.X, e.Y, PointerButton.MovedWith(
            (MouseButtons & MouseButtons.Left) != 0,
            (MouseButtons & MouseButtons.Right) != 0,
            (MouseButtons & MouseButtons.Middle) != 0), Modifiers());

    /// <summary>Converts a mouse-up event.</summary>
    private static PointerInputArgs ToReleasedArgs(MouseEventArgs e) => new(e.X, e.Y, ButtonOf(e.Button), Modifiers());

    private static PointerButton ButtonOf(MouseButtons button) => button switch
    {
        MouseButtons.Right => PointerButton.Right,
        MouseButtons.Middle => PointerButton.Middle,
        _ => PointerButton.Left,
    };

    private static MatPlotLibNet.Interaction.ModifierKeys Modifiers()
    {
        var held = Control.ModifierKeys;
        return MatPlotLibNet.Interaction.ModifierKeys.Held((held & Keys.Shift) != 0, (held & Keys.Control) != 0, (held & Keys.Alt) != 0);
    }
}
