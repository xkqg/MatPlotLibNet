// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using MatPlotLibNet.Geo.GeoJson;

namespace MatPlotLibNet.Geo.Data;

/// <summary>Loads Natural Earth 110m resolution geographic data from embedded GeoJSON resources.
/// Data includes coastlines, the countries and the boundaries between them on land at the coarsest (global overview) resolution.</summary>
public static class NaturalEarth110m
{
    /// <summary>The id a map's JSON gives the country set: the Natural Earth file it is read from.</summary>
    internal const string CountriesSource = "ne_110m_admin_0_countries";

    /// <summary>The id a map's JSON gives the coastline set.</summary>
    internal const string CoastlinesSource = "ne_110m_coastline";

    /// <summary>The id a map's JSON gives the set of boundary lines between countries on land.</summary>
    internal const string BoundaryLinesSource = "ne_110m_admin_0_boundary_lines_land";

    private static Lazy<List<GeoFeature>> _coastlines = Loaded("coastlines.geojson");
    private static Lazy<List<GeoFeature>> _countries = Loaded("countries.geojson");
    private static Lazy<List<GeoFeature>> _boundaryLines = Loaded("boundary_lines_land.geojson");

    /// <summary>A set read from its embedded resource the first time it is asked for, by one caller however many ask at once. The
    /// package draws and names it as it holds it; a caller is handed copies (<see cref="GeoFeatureListExtensions"/>).</summary>
    private static Lazy<List<GeoFeature>> Loaded(string resource) =>
        new(() => LoadResource(resource), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>The id of the built-in set <paramref name="features"/> is, when it holds what that set holds, every feature in order:
    /// the set itself or an unedited copy of it; otherwise <see langword="null"/> (a filtered, an edited or a made set is not a built-in
    /// one, and is written as its features so nothing of it is lost). A set that was never loaded is no list a map holds, so none is
    /// loaded to ask.</summary>
    /// <param name="features">A feature list a map holds.</param>
    /// <returns>The id of the built-in set, or <see langword="null"/> when the list is not one.</returns>
    internal static string? SourceOf(IReadOnlyList<GeoFeature> features) =>
        IsTheListOf(_countries, features) ? CountriesSource
        : IsTheListOf(_coastlines, features) ? CoastlinesSource
        : IsTheListOf(_boundaryLines, features) ? BoundaryLinesSource
        : null;

    private static bool IsTheListOf(Lazy<List<GeoFeature>> set, IReadOnlyList<GeoFeature> features) =>
        set.IsValueCreated && features.HoldWhat(set.Value);

    /// <summary>The built-in set of the given id, as the package holds it, for a map read back from JSON to draw; <see langword="null"/>
    /// for an id this package does not know.</summary>
    /// <param name="source">The id of a built-in set.</param>
    /// <returns>The set, or <see langword="null"/> for an id this package does not know.</returns>
    internal static IReadOnlyList<GeoFeature>? OfSource(string source) => source switch
    {
        CountriesSource => HeldCountries,
        CoastlinesSource => HeldCoastlines,
        BoundaryLinesSource => HeldBoundaryLines,
        _ => null,
    };

    /// <summary>The countries as the package holds them, for its own verbs to read and draw; handed to no caller.</summary>
    internal static IReadOnlyList<GeoFeature> HeldCountries => _countries.Value;

    /// <summary>The coastlines as the package holds them, for its own verbs to draw; handed to no caller.</summary>
    internal static IReadOnlyList<GeoFeature> HeldCoastlines => _coastlines.Value;

    /// <summary>The boundary lines as the package holds them, for its own verbs to draw; handed to no caller.</summary>
    internal static IReadOnlyList<GeoFeature> HeldBoundaryLines => _boundaryLines.Value;

    /// <summary>Loads coastline features (line geometries).</summary>
    /// <returns>The coastlines, read once and handed out as a copy: a list and features of the caller's own, which the caller may
    /// filter in place and edit; the next caller and every map see the set as it was read.</returns>
    public static List<GeoFeature> Coastlines() => HeldCoastlines.HandedOut();

    /// <summary>Loads the boundaries between countries on land (line geometries): Natural Earth's <c>admin_0_boundary_lines_land</c>,
    /// what cartopy draws as its <c>BORDERS</c> feature. A coast is no boundary; the coastlines draw it.</summary>
    /// <returns>The boundary lines, read once and handed out as a copy: a list and features of the caller's own, which the caller
    /// may filter in place and edit; the next caller and every map see the set as it was read.</returns>
    public static List<GeoFeature> BoundaryLines() => HeldBoundaryLines.HandedOut();

    /// <summary>Loads country boundary features (polygon geometries).</summary>
    /// <returns>The countries, read once and handed out as a copy: a list and features of the caller's own, which the caller may
    /// filter in place and edit; the next caller and every map see the set as it was read.</returns>
    public static List<GeoFeature> Countries() => HeldCountries.HandedOut();

    private static List<GeoFeature> LoadResource(string name)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(name, StringComparison.OrdinalIgnoreCase))!;
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var reader = new StreamReader(stream);
        return GeoJsonReader.Parse(reader.ReadToEnd());
    }
}
