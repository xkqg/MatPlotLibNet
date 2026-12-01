// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using MatPlotLibNet.Geo.Data;
using MatPlotLibNet.Geo.GeoJson;

namespace MatPlotLibNet.Geo.Tests;

/// <summary>The features of a built-in set are read once and held (the verbs draw them as held; each caller is handed copies of its
/// own, over the one geometry of each feature, by which a map is still named by its built-in set), whoever asks and however many ask
/// at once: two callers that found the cache empty together
/// each read their own features and the later read replaced the earlier, so a map holding the earlier wrote its features out in full
/// instead of the id of the set (measured as a test that
/// failed in about one run of five of the Geo suite, which asks for the countries from many tests at once). Each of the three sets is
/// read once however the callers race.</summary>
[Collection("NaturalEarthCache")]
public class NaturalEarth110mThreadSafetyTests
{
    /// <summary>Empties the caches, so the next callers find them as the first caller of a process does.</summary>
    private static void EmptyTheCaches()
    {
        var type = typeof(NaturalEarth110m);
        var loaded = type.GetMethod("Loaded", BindingFlags.NonPublic | BindingFlags.Static);
        foreach (var (field, resource) in new[] { ("_coastlines", "coastlines.geojson"), ("_countries", "countries.geojson"), ("_boundaryLines", "boundary_lines_land.geojson") })
            type.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, loaded?.Invoke(null, [resource]));
    }

    private static List<GeoFeature>[] AskAtOnce(Func<List<GeoFeature>> ask)
    {
        EmptyTheCaches();
        const int Callers = 12;
        var results = new List<GeoFeature>[Callers];
        using var barrier = new Barrier(Callers);
        var threads = Enumerable.Range(0, Callers).Select(i => new Thread(() =>
        {
            barrier.SignalAndWait();
            results[i] = ask();
        })).ToList();
        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());
        return results;
    }

    /// <summary>The geometries of <paramref name="features"/>, the part of a feature the set reads once and every caller shares.</summary>
    private static IEnumerable<GeoGeometry> GeometriesOf(List<GeoFeature> features) => features.Select(feature => feature.Geometry);

    /// <summary>Every caller was handed copies of the features of <paramref name="kept"/>, the one set the cache read: the same
    /// geometries, each feature and each list the caller's own (a failure names the count, not the lists).</summary>
    private static void OneSet(List<GeoFeature>[] results, List<GeoFeature> kept)
    {
        Assert.True(results.All(list => GeometriesOf(list).SequenceEqual(GeometriesOf(kept), ReferenceEqualityComparer.Instance)),
            $"{results.Count(list => !GeometriesOf(list).SequenceEqual(GeometriesOf(kept), ReferenceEqualityComparer.Instance))} of {results.Length} callers read a set of their own");
        Assert.Equal(results.Length, results.Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.Equal(results.Length, results.Select(list => list[0]).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.Equal(results.Length, results.Select(list => list[0].Properties).Distinct(ReferenceEqualityComparer.Instance).Count());
    }

    public static TheoryData<string, Func<List<GeoFeature>>> Sets => new()
    {
        { "countries", NaturalEarth110m.Countries },
        { "coastlines", NaturalEarth110m.Coastlines },
        { "boundary lines", NaturalEarth110m.BoundaryLines },
    };

    [Theory]
    [MemberData(nameof(Sets))]
    public void TwelveCallersAskingForASetTogether_ReadOneSet(string set, Func<List<GeoFeature>> ask)
    {
        OneSet(AskAtOnce(ask), ask());
        _ = set;
    }

    /// <summary>A caller that edits the features it was handed (a property changed, added, the properties cleared) edits features of
    /// its own: the next caller is handed the set as it was read. Measured before the change: the edit reached every later caller and
    /// every map of the process, because each list held the one set of features.</summary>
    [Theory]
    [MemberData(nameof(Sets))]
    public void AFeatureACallerEdits_LeavesTheNextCallerTheSetAsItWasRead(string set, Func<List<GeoFeature>> ask)
    {
        var handed = ask();
        var asRead = handed.Select(feature => new Dictionary<string, string>(feature.Properties)).ToList();
        string key = handed[0].Properties.Keys.First();
        try
        {
            handed[0].Properties[key] = "edited";
            handed[1].Properties["added"] = "edited";
            handed[2].Properties.Clear();

            var next = ask();
            Assert.Equal(asRead, next.Select(feature => feature.Properties));
        }
        finally
        {
            // Before the change the edit reached the set itself; put it back so a red run leaves the other tests the set as read.
            for (int i = 0; i < 3; i++)
            {
                handed[i].Properties.Clear();
                foreach (var (name, value) in asRead[i]) handed[i].Properties[name] = value;
            }
        }

        _ = set;
    }

    [Fact]
    public void ASetThatWasNeverAskedFor_IsNoBuiltInSetAMapHolds()
    {
        EmptyTheCaches();

        Assert.Null(NaturalEarth110m.SourceOf([]));
        Assert.Equal("ne_110m_admin_0_countries", NaturalEarth110m.SourceOf(NaturalEarth110m.Countries()));
        Assert.Equal("ne_110m_coastline", NaturalEarth110m.SourceOf(NaturalEarth110m.Coastlines()));
        Assert.Equal("ne_110m_admin_0_boundary_lines_land", NaturalEarth110m.SourceOf(NaturalEarth110m.BoundaryLines()));
    }
}

/// <summary>The tests that empty the caches of the built-in sets run alone, so no other test holds a list the cache then forgets.</summary>
[CollectionDefinition("NaturalEarthCache", DisableParallelization = true)]
public sealed class NaturalEarthCacheCollection;
