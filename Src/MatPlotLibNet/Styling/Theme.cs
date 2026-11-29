// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using MatPlotLibNet.Styling.ColorMaps;

namespace MatPlotLibNet.Styling;

/// <summary>
/// Defines the visual appearance of a plot, including colors, font, and grid settings.
/// </summary>
/// <remarks>A theme is data: the figure JSON writes it property by property (its name included), so a figure drawn
/// under a built-in theme or under one made with <see cref="ThemeBuilder"/> reads back from JSON drawing the same
/// picture. A figure on the default theme (<see cref="MatplotlibV2"/>) writes no theme at all.</remarks>
public sealed class Theme
{
    /// <summary>The theme's name, such as <c>dark</c>; the figure JSON writes it with the theme.</summary>
    public string Name { get; }

    /// <summary>The colour behind the whole figure.</summary>
    public Color Background { get; init; }

    /// <summary>The colour of text and of foreground marks such as axis lines and outlines.</summary>
    public Color ForegroundText { get; init; }

    /// <summary>The fill of the plot area behind the data.</summary>
    public Color AxesBackground { get; init; }

    private readonly Color[] _cycleColors = [];

    /// <summary>The colours handed to successive series that name none of their own, starting over after the last. Ignored when <see cref="PropCycler"/> is set.</summary>
    /// <remarks>A theme keeps a copy of the colours it is given and hands out a copy, so an edit of either array changes no theme: a
    /// shipped theme is shared by every figure of the process.</remarks>
    public Color[] CycleColors
    {
        get => [.. _cycleColors];
        init => _cycleColors = [.. value];
    }

    /// <summary>The cycle as the theme holds it, for the library's own reads, which hand it to no caller.</summary>
    internal Color[] HeldCycleColors => _cycleColors;

    /// <summary>The font of text that does not name its own.</summary>
    public Font DefaultFont { get; init; }

    /// <summary>The grid every axes draws unless it asks for a change (visibility, colour, line style and so on).</summary>
    public GridStyle DefaultGrid { get; init; }

    /// <summary>An optional cycle of colours, line styles, markers and line widths that successive series step through together (matplotlib's <c>prop_cycle</c>). When set it takes precedence over <see cref="CycleColors"/>.</summary>
    public PropCycler? PropCycler { get; init; }

    /// <summary>
    /// Optional default subplot spacing for this theme.  When non-<see langword="null"/> and the
    /// figure's own <see cref="Models.SubPlotSpacing"/> has not been explicitly overridden, the
    /// renderer uses this spacing instead of the library default.  Supports fractional margins via
    /// <see cref="Models.SubPlotSpacing.FromFractions"/>.
    /// </summary>
    public Models.SubPlotSpacing? DefaultSpacing { get; init; }

    /// <summary>The colour a patch is edged in where its series names none: matplotlib's <c>patch.edgecolor</c>, black under both
    /// matplotlib themes. Under the classic theme, which forces an edge on every patch, every bar, bin, wedge and fill is edged in it;
    /// under the default theme only a patch whose author asks for an edge (a surface's outline) is. Under the library's own themes,
    /// which name none (<see langword="null"/>), a histogram's bins are edged in it when it is set. One value with the theme's look of
    /// a patch: setting it sets the colour the look draws with.</summary>
    public Color? PatchEdgeColor
    {
        get => Looks.Patch.EdgeColor;
        init => Looks = Looks with { Patch = Looks.Patch with { EdgeColor = value } };
    }

    /// <summary>
    /// Override body fill color for violin plots.  When set, <c>ViolinSeriesRenderer</c>
    /// uses this color instead of the normal series cycle color, matching matplotlib themes that
    /// assign a fixed body color (e.g. classic uses <c>'y'</c> = <c>#BFBF00</c>).
    /// <see langword="null"/> falls back to the normal cycle color.
    /// </summary>
    public Color? ViolinBodyColor { get; init; }

    /// <summary>
    /// Override color for violin plot stats lines (extrema bars, whiskers, cbars/cmins/cmaxes).
    /// <see langword="null"/> falls back to the series cycle color.
    /// </summary>
    public Color? ViolinStatsColor { get; init; }

    /// <summary>
    /// Default X-axis margin (data padding as a fraction of the data range). Matches
    /// matplotlib's <c>axes.xmargin</c> rcParam — classic style uses <c>0.0</c>, v2+ uses <c>0.05</c>.
    /// Consumed by <c>CartesianAxisPlacement.ComputeDataRanges</c> when <see cref="Models.Axis.Margin"/>
    /// is <see langword="null"/>.
    /// </summary>
    public double AxisXMargin { get; init; } = 0.05;

    /// <summary>
    /// Default Y-axis margin (data padding as a fraction of the data range). Matches matplotlib's
    /// <c>axes.ymargin</c> rcParam. Classic style uses <c>0.0</c>, v2+ uses <c>0.05</c>.
    /// </summary>
    public double AxisYMargin { get; init; } = 0.05;

    /// <summary>
    /// Where a legend stands when nobody named a place for it, i.e. one left at <see cref="Models.LegendPosition.Best"/>
    /// (matplotlib's <c>legend.loc</c> rcParam). The classic style puts it in the upper right,
    /// <c>legend.loc: upper right</c>; every other theme leaves it at <see cref="Models.LegendPosition.Best"/>, where the legend
    /// looks for the least covered place. An inside position, or <see cref="Models.LegendPosition.Best"/>.
    /// </summary>
    public Models.LegendPosition DefaultLegendPosition { get; init; } = Models.LegendPosition.Best;

    /// <summary>Default background color for 3D axes panes (floor, left wall, right wall).
    /// When <c>null</c>, each pane wears matplotlib's shade of its axis over white: <c>#F8F8F8</c> for the X wall,
    /// <c>#F2F2F2</c> for the Y wall and <c>#F5F5F5</c> for the floor. Override in custom themes for
    /// dark-mode 3D charts.</summary>
    public Color? Pane3DColor { get; init; }

    private ListedColorMap? _cycleMap;

    /// <summary>The theme's cycle as a colour map: the colours it hands out in turn to successive series (the cycler's when it has one,
    /// else <see cref="CycleColors"/>), each an equal share of 0 to 1. What a series that colours its groups, clusters or assets by a
    /// map falls back to when it was given none, so they wear the theme's colours as matplotlib's <c>C0</c>, <c>C1</c>... do. Made on
    /// the first ask and kept, so a draw allocates none.</summary>
    internal ListedColorMap CycleMap =>
        _cycleMap ??= new ListedColorMap("cycle", PropCycler is { NamesColors: true } cycler ? [.. cycler.ColorCycle] : HeldCycleColors);

    /// <summary>Everything this theme says about how things are drawn beyond its colours, font, grid and margins: its ticks, its
    /// patches, its colour bars, its dots and so on, one look for each concern. Every library theme wears
    /// <see cref="ThemeLooks.Library"/>; the matplotlib themes wear matplotlib's.</summary>
    internal ThemeLooks Looks { get; init; } = ThemeLooks.Library;

    /// <summary>The size a series text is drawn at under this theme, in pixels: the one its author named, else the theme's font size
    /// where its looks draw such text at it (<see cref="TextLook.SeriesTextAtFontSize"/>), else the size the series draws it at when
    /// nothing is said.</summary>
    /// <param name="given">The size the author named, <see langword="null"/> when none.</param>
    /// <param name="resting">The size the series draws its text at under a theme that names none.</param>
    /// <returns>The size, in the units of <see cref="Font.Size"/>.</returns>
    internal double SeriesTextSizeOver(double? given, double resting) => given ?? (Looks.Text.SeriesTextAtFontSize ? DefaultFont.Size : resting);

    /// <summary>The edge a patch is drawn with under this theme: the one rule every kind of patch shares. Where the theme draws patches
    /// as matplotlib does (<see cref="PatchLook.EdgeOver"/>: the colour given, else the forced one, else none, at the opacity given to
    /// the patch; the width given, else <c>patch.linewidth</c>) that is the edge; under the library's own themes it is the kind's own
    /// (<see cref="IEdgedPatch.LibraryEdge"/>), with this theme's <see cref="PatchEdgeColor"/> at hand.</summary>
    /// <param name="patch">What is drawn: what its author gave and its own library edge.</param>
    /// <param name="fill">The colour it is filled with, <see langword="null"/> when it has several and its edge follows none.</param>
    /// <returns>The edge; none is <see cref="PatchEdge.None"/>.</returns>
    internal PatchEdge PatchEdgeOf(IEdgedPatch patch, Color? fill = null) =>
        ResolvedPatchEdge.Resolve(patch, Looks.Patch.EdgeOver(patch.GivenEdge), PatchEdgeColor, fill);

    /// <summary>The style of a shape of a series whose artist is <paramref name="artist"/>, joined at its corners as this theme joins what
    /// the artist is (<see cref="StrokeLook.JoinedAs"/>): a collection's (a scatter marker, a hexagon, a barb, a 3-D face) by the theme's
    /// join, a patch's mitre kept. A patch-like series asks it through <see cref="ResolvedPatchEdge.StyleOf(Color, PatchEdge, HatchFill)"/>.</summary>
    /// <param name="artist">What the series is to matplotlib (<see cref="Models.Series.ChartSeries.Artist"/>).</param>
    /// <param name="shape">The style of the shape.</param>
    /// <returns>The style, its stroke joined as the artist's is under this theme.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ShapeStyle JoinedAs(in Models.Series.MatplotlibArtist artist, ShapeStyle shape) => Looks.Strokes.JoinedAs(in artist, shape);

    /// <summary>The join a fresh shape of a series whose artist is <paramref name="artist"/> takes under this theme
    /// (<see cref="StrokeLook.ShapeJoinOf"/>), for a renderer that lays it on every face it makes in one loop.</summary>
    /// <param name="artist">What the series is to matplotlib.</param>
    /// <returns>The join.</returns>
    internal JoinStyle ShapeJoinOf(in Models.Series.MatplotlibArtist artist) => Looks.Strokes.ShapeJoinOf(in artist);

    /// <summary>What this theme decides about the edge of <paramref name="patch"/>, worked out once: for a series that draws many
    /// shapes, each then asks <see cref="ResolvedPatchEdge.Of"/>, which is <see cref="PatchEdgeOf"/> with the asking and the theme's rule
    /// already done.</summary>
    /// <param name="patch">What is drawn: what its author gave and its own library edge.</param>
    /// <returns>The resolved edge rule of the series.</returns>
    internal ResolvedPatchEdge PatchEdgesOf(IEdgedPatch patch) => new(patch, Looks.Patch.EdgeOver(patch.GivenEdge), PatchEdgeColor, Looks, patch.Artist);

    /// <summary>The grey that reference graphics drawn over the plot wear (reference lines, trendlines, price levels,
    /// Fibonacci retracements, a waterfall's connectors, a stem's baseline (under the matplotlib themes it is red, as matplotlib's is), the lines of a contour without a colour map, a
    /// dumbbell's connector, a map's outlines), when the theme names one. <see langword="null"/> (the default) lets the
    /// theme derive it from its plot: #808080 where that stands at 3 : 1 or more against the plot, as WCAG asks of a
    /// graphic, and otherwise the nearest grey that does. A colour set on the graphic itself always wins.</summary>
    public Color? NeutralColor { get; init; }

    /// <summary>The neutral grey reference graphics wear under this theme: <see cref="NeutralColor"/> when one is named,
    /// otherwise the grey derived from the plot (the axes background laid over the figure background when it is translucent).
    /// Derived at the moment of drawing from the theme's final colours, so it follows a background changed after the theme was
    /// derived from another.
    /// <para>This is not <see cref="AlarmPalette.Resting"/>: that is the fill of a status that is fine, this is the ink of a
    /// graphic drawn over the plot, measured against the plot. They answer two questions.</para></summary>
    internal Color Neutral => NeutralColor ?? AxesBackground.CompositedOver(Background).NeutralGrey();

    /// <summary>Initializes a new <see cref="Theme"/> with all visual properties.</summary>
    internal Theme(string name, Color background, Color foregroundText, Color axesBackground,
        Color[] cycleColors, Font defaultFont, GridStyle defaultGrid, PropCycler? propCycler = null,
        Models.SubPlotSpacing? defaultSpacing = null)
    {
        Name = name;
        Background = background;
        ForegroundText = foregroundText;
        AxesBackground = axesBackground;
        CycleColors = cycleColors;
        DefaultFont = defaultFont;
        DefaultGrid = defaultGrid;
        PropCycler = propCycler;
        DefaultSpacing = defaultSpacing;
    }

    /// <summary>Copy constructor: clones every setting of <paramref name="other"/> under a new name: its colours, font, grid,
    /// cycle, spacing and margins, and its looks as one value. A test reads the settings off the type, so a setting added to the
    /// theme that the copy forgets is named the moment it is.</summary>
    /// <param name="name">The name of the clone.</param>
    /// <param name="other">The theme to copy every setting from.</param>
    internal Theme(string name, Theme other)
    {
        Name = name;
        Background = other.Background;
        ForegroundText = other.ForegroundText;
        AxesBackground = other.AxesBackground;
        CycleColors = other.CycleColors;
        DefaultFont = other.DefaultFont;
        DefaultGrid = other.DefaultGrid;
        PropCycler = other.PropCycler;
        DefaultSpacing = other.DefaultSpacing;
        ViolinBodyColor = other.ViolinBodyColor;
        ViolinStatsColor = other.ViolinStatsColor;
        AxisXMargin = other.AxisXMargin;
        AxisYMargin = other.AxisYMargin;
        DefaultLegendPosition = other.DefaultLegendPosition;
        Pane3DColor = other.Pane3DColor;
        NeutralColor = other.NeutralColor;
        Alarm = other.Alarm;
        Looks = other.Looks;
    }

    /// <summary>The theme's alarm palette: the colours reserved for a state that needs attention, and the
    /// neutral shade every resting state wears.
    /// <para>Reserved is the operative word. On a monitored wall, colour is a scarce signal — the moment the
    /// normal state is coloured too, the abnormal one has nothing left to stand out against. So a theme names
    /// its alarm colours once and nothing else may spend them.</para></summary>
    public AlarmPalette Alarm { get; init; } = AlarmPalette.Default;

    /// <summary>Creates a <see cref="StyleSheet"/> that mirrors this theme's visual settings as rcParam keys.</summary>
    public StyleSheet ToStyleSheet() => StyleSheet.FromTheme(this);

    /// <summary>The library's plain light theme: white figure and axes, black text, matplotlib's <c>tab10</c> colour cycle and a light-grey grid.</summary>
    public static Theme Default { get; } = new(
        name: "default",
        background: Colors.White,
        foregroundText: Colors.Black,
        axesBackground: Colors.White,
        cycleColors: QualitativeColorMaps.Tab10Cycle(),
        defaultFont: new Font(),
        defaultGrid: GridStyle.Plain with { Visible = true });

    /// <summary>A dark theme: a near-black figure (<c>#1C1C1C</c>), dark grey axes (<c>#2D2D2D</c>), light grey text, the <c>tab10</c> colour cycle and a dark grey grid.</summary>
    public static Theme Dark { get; } = new(
        name: "dark",
        background: Color.FromHex("#1C1C1C"),
        foregroundText: Color.FromHex("#E0E0E0"),
        axesBackground: Color.FromHex("#2D2D2D"),
        cycleColors: QualitativeColorMaps.Tab10Cycle(),
        defaultFont: new Font { Color = Color.FromHex("#E0E0E0") },
        defaultGrid: new GridStyle { Color = Color.FromHex("#404040"), Visible = true });

    /// <summary>A seaborn-like look: white figure, light blue-grey axes, seaborn's ten-colour cycle, white grid lines and dark grey text 11 pixels high.</summary>
    public static Theme Seaborn { get; } = new(
        name: "seaborn",
        background: Colors.White,
        foregroundText: Color.FromHex("#262626"),
        axesBackground: Color.FromHex("#EAEAF2"),
        cycleColors:
        [
            Color.FromHex("#4C72B0"),
            Color.FromHex("#DD8452"),
            Color.FromHex("#55A868"),
            Color.FromHex("#C44E52"),
            Color.FromHex("#8172B3"),
            Color.FromHex("#937860"),
            Color.FromHex("#DA8BC3"),
            Color.FromHex("#8C8C8C"),
            Color.FromHex("#CCB974"),
            Color.FromHex("#64B5CD"),
        ],
        defaultFont: new Font { Family = "sans-serif", Size = 11 },
        defaultGrid: new GridStyle { Visible = true, Color = Colors.White });

    /// <summary>A ggplot-like look: grey axes (<c>#E5E5E5</c>) with white grid lines and ggplot's colour cycle, which opens with red, blue and violet.</summary>
    public static Theme Ggplot { get; } = new(
        name: "ggplot",
        background: Colors.White,
        foregroundText: Colors.Black,
        axesBackground: Color.FromHex("#E5E5E5"),
        cycleColors:
        [
            Color.FromHex("#E24A33"),
            Color.FromHex("#348ABD"),
            Color.FromHex("#988ED5"),
            Color.FromHex("#777777"),
            Color.FromHex("#FBC15E"),
            Color.FromHex("#8EBA42"),
            Color.FromHex("#FFB5B8"),
            Color.FromHex("#56B4E9"),
            Color.FromHex("#009E73"),
            Color.FromHex("#F0E442"),
        ],
        defaultFont: new Font(),
        defaultGrid: new GridStyle { Visible = true, Color = Colors.White });

    /// <summary>The look of matplotlib's <c>bmh</c> (Bayesian Methods for Hackers) style: light grey axes, white grid lines, dark grey text and a colour cycle that opens with blue and crimson.</summary>
    public static Theme Bmh { get; } = new(
        name: "bmh",
        background: Colors.White,
        foregroundText: Color.FromHex("#555555"),
        axesBackground: Color.FromHex("#EEEEEE"),
        cycleColors:
        [
            Color.FromHex("#348ABD"),
            Color.FromHex("#A60628"),
            Color.FromHex("#7A68A6"),
            Color.FromHex("#467821"),
            Color.FromHex("#D55E00"),
            Color.FromHex("#CC79A7"),
            Color.FromHex("#56B4E9"),
            Color.FromHex("#009E73"),
            Color.FromHex("#F0E442"),
            Color.FromHex("#0072B2"),
        ],
        defaultFont: new Font(),
        defaultGrid: new GridStyle { Visible = true, Color = Colors.White });

    /// <summary>A FiveThirtyEight-like look: light grey figure and axes (<c>#F0F0F0</c>), a pale grey grid, 14-point text and a colour cycle that opens with blue and orange-red.</summary>
    public static Theme FiveThirtyEight { get; } = new(
        name: "fivethirtyeight",
        background: Color.FromHex("#F0F0F0"),
        foregroundText: Color.FromHex("#262626"),
        axesBackground: Color.FromHex("#F0F0F0"),
        cycleColors:
        [
            Color.FromHex("#008FD5"),
            Color.FromHex("#FC4F30"),
            Color.FromHex("#E5AE38"),
            Color.FromHex("#6D904F"),
            Color.FromHex("#8B8B8B"),
            Color.FromHex("#810F7C"),
            Color.FromHex("#137E6D"),
            Color.FromHex("#B2912F"),
            Color.FromHex("#7A68A6"),
            Color.FromHex("#A60628"),
        ],
        defaultFont: new Font { Size = 14 },
        defaultGrid: new GridStyle { Visible = true, Color = Color.FromHex("#CBCBCB") });

    /// <summary>
    /// Okabe-Ito color-blind safe theme — safe for all three common forms of color vision deficiency: the default theme cycling
    /// the eight Okabe-Ito colours.
    /// </summary>
    public static Theme ColorBlindSafe { get; } = Default.Preset("colorblind-safe").WithCycleColors(QualitativeColorMaps.OkabeItoCycle()).Build();

    private static readonly Color[] HighContrastCycleColors =
    [
        Color.FromHex("#0000FF"), // pure blue
        Color.FromHex("#FF0000"), // pure red
        Color.FromHex("#00AA00"), // strong green
        Color.FromHex("#FF8800"), // strong orange
        Color.FromHex("#AA00FF"), // strong purple
        Color.FromHex("#00CCCC"), // strong cyan
        Color.FromHex("#CC0088"), // strong magenta
        Color.FromHex("#666600"), // dark olive
    ];

    /// <summary>
    /// High-contrast theme targeting WCAG AAA (7:1 contrast ratio). Pure white background, pure black text,
    /// bold font at 13pt, and a thick dark grid.
    /// </summary>
    public static Theme HighContrast { get; } = new(
        name: "high-contrast",
        background: Colors.White,
        foregroundText: Colors.Black,
        axesBackground: Colors.White,
        cycleColors: HighContrastCycleColors,
        defaultFont: new Font { Family = "DejaVu Sans, sans-serif", Size = 13, Weight = FontWeight.Bold },
        defaultGrid: new GridStyle { Visible = true, Color = Color.FromHex("#666666"), LineWidth = 1.5 });

    /// <summary>
    /// Matplotlib classic (pre-2.0) look — white background, the iconic <c>bgrcmyk</c> 7-color
    /// cycle, and grid hidden by default. Faithful to the matplotlib style every scientific
    /// paper printed up to 2017.
    /// </summary>
    public static Theme MatplotlibClassic { get; } = Themes.MatplotlibThemeFactory.CreateClassic();

    /// <summary>
    /// The look matplotlib has had by default since version 2.0 — white background, black text and axis lines, the
    /// <c>tab10</c> 10-colour cycle, and grid hidden by default. The look every Jupyter notebook ships with today.
    /// </summary>
    public static Theme MatplotlibV2 { get; } = Themes.MatplotlibThemeFactory.CreateV2();

    // ── Presets: each is a base theme under its own name with only what differs from the base ──

    /// <summary>Solarized palette — cream background with blue/orange tones.</summary>
    public static Theme Solarize { get; } = Default.Preset("solarize").WithGround(ThemeGround.Hex("#FDF6E3", "#FDF6E3", "#657B83")).Build();
    /// <summary>Grayscale only — print-friendly, no color.</summary>
    public static Theme Grayscale { get; } = Default.Preset("grayscale")
        .WithForegroundText(Color.FromHex("#333333"))
        .WithCycleColors(
            Color.FromHex("#000000"), Color.FromHex("#444444"),
            Color.FromHex("#777777"), Color.FromHex("#AAAAAA"),
            Color.FromHex("#555555"), Color.FromHex("#888888"),
            Color.FromHex("#222222"), Color.FromHex("#666666"))
        .Build();
    /// <summary>Academic paper — minimal, clean, thin lines.</summary>
    public static Theme Paper { get; } = Default.Preset("paper")
        .WithForegroundText(Color.FromHex("#222222"))
        .WithFont(f => f with { Family = "serif", Size = 11 })
        .WithGrid(g => g with { Visible = false })
        .Build();
    /// <summary>Presentation/slides — large fonts, bold colors.</summary>
    public static Theme Presentation { get; } = Default.Preset("presentation")
        .WithForegroundText(Color.FromHex("#111111"))
        .WithFont(f => f with { Size = 16, Weight = FontWeight.Bold })
        .Build();
    /// <summary>Conference poster — extra-large fonts, high contrast.</summary>
    public static Theme Poster { get; } = Default.Preset("poster")
        .WithFont(f => f with { Size = 20, Weight = FontWeight.Bold })
        .WithGrid(g => g with { LineWidth = 1.5, Alpha = 0.4 })
        .Build();
    /// <summary>Cyberpunk — neon green on deep purple/black.</summary>
    public static Theme Cyberpunk { get; } = Dark.Preset("cyberpunk").WithGround(ThemeGround.Hex("#0D0221", "#0D0221", "#00FF41")).Build();
    /// <summary>Nord palette — arctic blues and greens on dark.</summary>
    public static Theme Nord { get; } = Dark.Preset("nord").WithGround(ThemeGround.Hex("#2E3440", "#3B4252", "#D8DEE9")).Build();
    /// <summary>Dracula palette — purple/pink/cyan on dark.</summary>
    public static Theme Dracula { get; } = Dark.Preset("dracula").WithGround(ThemeGround.Hex("#282A36", "#44475A", "#F8F8F2")).Build();
    /// <summary>Monokai palette — developer-favorite dark theme.</summary>
    public static Theme Monokai { get; } = Dark.Preset("monokai").WithGround(ThemeGround.Hex("#272822", "#3E3D32", "#F8F8F2")).Build();
    /// <summary>Catppuccin — warm pastels on dark.</summary>
    public static Theme Catppuccin { get; } = Dark.Preset("catppuccin").WithGround(ThemeGround.Hex("#1E1E2E", "#313244", "#CDD6F4")).Build();
    /// <summary>Gruvbox — retro warm tones on dark.</summary>
    public static Theme Gruvbox { get; } = Dark.Preset("gruvbox").WithGround(ThemeGround.Hex("#282828", "#3C3836", "#EBDBB2")).Build();
    /// <summary>Atom One Dark — subtle dark with muted colors.</summary>
    public static Theme OneDark { get; } = Dark.Preset("one-dark").WithGround(ThemeGround.Hex("#282C34", "#21252B", "#ABB2BF")).Build();
    /// <summary>GitHub — clean white with blue accents.</summary>
    public static Theme GitHub { get; } = Default.Preset("github")
        .WithForegroundText(Color.FromHex("#24292E"))
        .WithCycleColors(
            Color.FromHex("#0366D6"),  // GitHub blue
            Color.FromHex("#28A745"),  // GitHub green
            Color.FromHex("#6F42C1"),  // GitHub purple
            Color.FromHex("#D73A49"),  // GitHub red
            Color.FromHex("#E36209"),  // GitHub orange
            Color.FromHex("#005CC5"),  // GitHub deep blue
            Color.FromHex("#22863A"),  // GitHub deep green
            Color.FromHex("#B08800"))  // GitHub yellow
        .WithGrid(g => g with { Color = Color.FromHex("#E1E4E8"), Alpha = 1.0 })
        .Build();
    /// <summary>Edward Tufte minimal — maximum data-ink ratio, no grid.</summary>
    public static Theme Minimal { get; } = Default.Preset("minimal")
        .WithForegroundText(Color.FromHex("#333333"))
        .WithGrid(g => g with { Visible = false })
        .WithFont(f => f with { Size = 11 })
        .Build();
    /// <summary>Vintage — warm yellows/browns, retro feel.</summary>
    public static Theme Retro { get; } = Default.Preset("retro").WithGround(ThemeGround.Hex("#FFF8DC", "#FAEBD7", "#8B4513")).Build();
    /// <summary>Bright neon on black — cyberpunk variant.</summary>
    public static Theme Neon { get; } = Dark.Preset("neon").WithGround(new(Colors.Black, Color.FromHex("#0A0A0A"), Color.FromHex("#39FF14"))).Build();

    // ── Operator backgrounds ──────────────────────────────────────────────────────────────────────
    // Four grounds an operator may choose between; one alarm contract they may not.
    //
    // The ground is a preference: someone who stares at a wall for eight hours gets to pick what they
    // find restful, and a dim room and a bright control desk are not the same room. What amber and
    // vermillion MEAN is not a preference. Each preset therefore shifts only the LUMINANCE of the alarm
    // hues — deeper on a light panel so they do not wash out, brighter on a near-black wall so they
    // carry through glare at ten metres — and never their hue, never their meaning.
    //
    // And none of them colours the resting state. Not even green. A wall of green tiles spends the very
    // contrast that the one thing going wrong needs to borrow.

    /// <summary>Operator background — cool dark neutral, for a dimmed room. The default control-room ground.</summary>
    public static Theme OpsNight { get; } = Dark.Preset("ops-night")
        .WithGround(ThemeGround.Hex("#191C1E", "#22262A", "#C8CFD4"))
        .WithGrid(g => g with { Color = Color.FromHex("#2A3035") })
        // The library's own amber and vermillion; only the resting and unknown shades are tuned to the ground.
        .WithAlarmPalette(AlarmPalette.Default with { Resting = Color.FromHex("#8C979E"), Unknown = Color.FromHex("#79838A") })
        .Build();

    /// <summary>Operator background — the classic ISA-101 daylight grey of a physical panel.</summary>
    public static Theme OpsPanel { get; } = Default.Preset("ops-panel")
        .WithGround(ThemeGround.Hex("#C6CACC", "#D2D6D8", "#22282B"))
        .WithGrid(g => g with { Color = Color.FromHex("#B7BDC0") })
        .WithAlarmPalette(new AlarmPalette(
            // Deepened against a light ground: the same hues at the same salience, not the same numbers.
            Resting: Color.FromHex("#5C6469"),
            Warning: Color.FromHex("#A96A00"),
            Critical: Color.FromHex("#93380A"),
            Unknown: Color.FromHex("#8E9599")))
        .Build();

    /// <summary>Operator background — warm dark, for whom a cool grey reads clinical.</summary>
    public static Theme OpsWarm { get; } = Dark.Preset("ops-warm")
        .WithGround(ThemeGround.Hex("#1E1B18", "#272320", "#D3CCC2"))
        .WithGrid(g => g with { Color = Color.FromHex("#332E28") })
        .WithAlarmPalette(new AlarmPalette(
            Resting: Color.FromHex("#9A9186"),
            Warning: Color.FromHex("#E9A21B"),
            Critical: Color.FromHex("#DB5F1E"),
            Unknown: Color.FromHex("#8B8277")))
        .Build();

    /// <summary>Operator background — near-black with brightened alarms, for a video wall read from across
    /// the room or a desk under daylight.</summary>
    public static Theme OpsContrast { get; } = Dark.Preset("ops-contrast")
        .WithGround(ThemeGround.Hex("#0B0D0E", "#14171A", "#E7EDF0"))
        .WithGrid(g => g with { Color = Color.FromHex("#1E252A") })
        .WithAlarmPalette(new AlarmPalette(
            // Brightened so they survive ten metres and a reflection, without becoming a different colour.
            Resting: Color.FromHex("#A9B4BA"),
            Warning: Color.FromHex("#FFB020"),
            Critical: Color.FromHex("#FF5A1F"),
            Unknown: Color.FromHex("#939EA5")))
        .Build();

    /// <summary>A preset of this theme: a builder seeded from it under <paramref name="name"/>, to which a preset adds only what
    /// differs from this theme.</summary>
    /// <param name="name">The preset's name.</param>
    /// <returns>The builder.</returns>
    internal ThemeBuilder Preset(string name) => CreateFrom(this).WithName(name);

    /// <summary>
    /// Creates a <see cref="ThemeBuilder"/> initialized from the specified base theme.
    /// </summary>
    /// <param name="baseTheme">The theme to use as a starting point.</param>
    /// <returns>A new builder pre-populated with the base theme's values.</returns>
    public static ThemeBuilder CreateFrom(Theme baseTheme) => new(baseTheme);
}

/// <summary>
/// Configures the appearance of grid lines on a plot.
/// </summary>
public sealed record GridStyle
{
    /// <summary>The grid matplotlib draws by default: <c>#B0B0B0</c>, solid, 0.8 wide. It is hidden, as every new grid is, and keeps the
    /// opacity every grid starts with; a theme that shows it says <c>GridStyle.Plain with { Visible = true }</c>. The one place the
    /// plain grid's colour is written, for the library's default themes, the matplotlib themes and the style sheet's defaults.</summary>
    public static GridStyle Plain { get; } = new() { Color = Color.FromHex("#B0B0B0"), LineWidth = 0.8 };

    /// <summary>The grid nothing was said about: what a new <see cref="GridStyle"/> holds. A figure writes the grid's properties that
    /// differ from it, and a radar chart whose theme names no ring locator draws its web with it.</summary>
    internal static GridStyle AtRest { get; } = new();

    /// <summary>Whether grid lines are drawn at all. A new <see cref="GridStyle"/> hides them; the built-in themes set this as they see fit.</summary>
    public bool Visible { get; init; }

    /// <summary>The colour of the grid lines. Light grey (<c>#CCCCCC</c>) by default.</summary>
    public Color Color { get; init; } = Colors.GridGray;

    /// <summary>The dash pattern of the grid lines. Solid by default.</summary>
    public LineStyle LineStyle { get; init; } = LineStyle.Solid;

    /// <summary>The width of the grid lines in pixels. 0.5 by default.</summary>
    public double LineWidth { get; init; } = 0.5;

    /// <summary>The opacity of the grid lines, from 0 (transparent) to 1 (opaque), 0.7 by default. It is kept by themes, style sheets
    /// (<c>grid.alpha</c>) and JSON, but the Cartesian renderer draws the grid in the alpha of <see cref="Color"/> itself and does not
    /// read this value.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is below 0, above 1 or not a number.</exception>
    public double Alpha { get; init => field = value.ThrowIfNotOpacity(nameof(Alpha)); } = 0.7;

    /// <summary>Which ticks the grid lines stand on: the major ticks, the minor ticks or both. Major by default.</summary>
    public GridWhich Which { get; init; } = GridWhich.Major;

    /// <summary>Which axes get grid lines: X, Y or both. Both by default.</summary>
    public GridAxis Axis { get; init; } = GridAxis.Both;

    /// <summary>The line a grid line of this style is drawn with: its colour, width and dash pattern. The one place a grid becomes a
    /// stroke.</summary>
    public StrokeStyle Stroke => StrokeStyle.Of(Color, LineWidth, LineStyle);
}
