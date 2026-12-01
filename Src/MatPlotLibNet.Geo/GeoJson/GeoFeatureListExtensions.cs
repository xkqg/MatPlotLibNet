// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Geo.GeoJson;

/// <summary>The one way the package hands out features it holds and keeps the originals: a built-in set of
/// <see cref="Data.NaturalEarth110m"/>, and the features of a map a verb made or read back. The package draws and writes what it
/// holds, uncopied; a caller is handed copies, and a list of copies is still recognised as the set it was copied from.</summary>
internal static class GeoFeatureListExtensions
{
    extension(IReadOnlyList<GeoFeature> features)
    {
        /// <summary>The features for a caller to keep: a list of its own over a copy of each feature (<see cref="GeoFeature.Copy"/>),
        /// so neither an edit of the list nor of a feature's properties reaches what the package holds.</summary>
        /// <returns>The copies, in order.</returns>
        internal List<GeoFeature> HandedOut()
        {
            var copies = new List<GeoFeature>(features.Count);
            foreach (var feature in features) copies.Add(feature.Copy());
            return copies;
        }

        /// <summary>Whether the features hold what <paramref name="held"/> holds, every one in order (<see cref="GeoFeature.HoldsWhat"/>):
        /// the list itself, or an unedited copy of it.</summary>
        /// <param name="held">The features a set holds.</param>
        /// <returns><see langword="true"/> for the list or an unedited copy of it.</returns>
        internal bool HoldWhat(IReadOnlyList<GeoFeature> held)
        {
            if (ReferenceEquals(features, held)) return true;
            if (features.Count != held.Count) return false;
            for (int i = 0; i < held.Count; i++)
            {
                if (!features[i].HoldsWhat(held[i])) return false;
            }

            return true;
        }
    }
}
