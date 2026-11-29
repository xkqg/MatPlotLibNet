// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Styling.ColorMaps;

/// <summary>Thread-safe registry for looking up colormaps by name. All built-in colormaps
/// and their reversed variants are registered automatically.</summary>
public static class ColorMapRegistry
{
    private static readonly NamedTable<string, IColorMap> Maps = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The maps the library ships and the reverses the registry holds of them, by reference: the maps every
    /// reader knows by name. Filled by the static constructor only, and only read after it.</summary>
    private static readonly HashSet<IColorMap> Shipped = new(ReferenceEqualityComparer.Instance);

    static ColorMapRegistry()
    {
        // The classes that declare maps, in the order their maps are listed; each class says which maps it holds.
        ColorMapShelf[] shelves =
        [
            ColorMaps.Shelf, SequentialColorMaps.Shelf, DivergingColorMaps.Shelf, CyclicColorMaps.Shelf,
            AdditionalColorMaps.Shelf, PerceptualColorMaps2.Shelf, QualitativeColorMaps.Shelf,
        ];

        foreach (var shelf in shelves)
            foreach (var map in shelf.Maps)
                Ship(map);
    }

    /// <summary>Registers a colormap and its reversed variant (<c>{name}_r</c>).</summary>
    /// <param name="map">The map to register.</param>
    /// <returns>The reversed variant, as registered.</returns>
    /// <exception cref="ArgumentException">Either name is the name of a map the library ships.</exception>
    internal static IColorMap RegisterWithItsReverse(IColorMap map)
    {
        var reversed = new ReversedColorMap(map);
        ThrowIfShipped(map.Name);
        ThrowIfShipped(reversed.Name);
        return Set(map, reversed);
    }

    /// <summary>Writes a colormap and its reversed variant under their names.</summary>
    /// <returns>The reversed variant.</returns>
    private static IColorMap Set(IColorMap map, IColorMap reversed)
    {
        Maps.Set(map.Name, map);
        Maps.Set(reversed.Name, reversed);
        return reversed;
    }

    /// <summary>Registers a map the library ships, and its reverse, as maps every reader knows by name.</summary>
    private static void Ship(IColorMap map)
    {
        Shipped.Add(map);
        Shipped.Add(Set(map, new ReversedColorMap(map)));
    }

    /// <summary>Refuses <paramref name="name"/> when it names a map the library ships (in any spelling), as matplotlib refuses to
    /// overwrite a builtin: every figure and every JSON reader knows that map by the name. A shipped map is never replaced, so
    /// the test stays true without a lock.</summary>
    private static void ThrowIfShipped(string name)
    {
        if (Maps.Get(name) is { } held && Shipped.Contains(held))
            throw new ArgumentException($"'{name}' is the name of a colormap the library ships; register a map of your own under another name.", nameof(name));
    }

    /// <summary>Whether <paramref name="map"/> is one of the maps the library ships, or the reverse the registry holds of
    /// one: a map every reader knows by its name, so the figure JSON writes that name and nothing else.</summary>
    /// <param name="map">The map asked about, compared by reference.</param>
    internal static bool IsShipped(IColorMap map) => Shipped.Contains(map);

    /// <summary>Registers a custom colormap by name; a map registered before under the name is replaced.</summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is the name of a map the library ships, or of its reverse.</exception>
    public static void Register(string name, IColorMap map)
    {
        ThrowIfShipped(name);
        Maps.Set(name, map);
    }

    /// <summary>Gets a colormap by name (case-insensitive), or null if not found.</summary>
    public static IColorMap? Get(string name) => Maps.Get(name);

    /// <summary>Gets all registered colormap names.</summary>
    public static IEnumerable<string> Names => Maps.Keys;
}
