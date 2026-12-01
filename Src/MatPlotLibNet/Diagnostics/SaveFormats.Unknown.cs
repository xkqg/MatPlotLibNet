// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Diagnostics;

/// <summary>The part of the table only the save reads: the format of an extension no row holds, which the save refuses as unknown
/// unless a transform is registered for it. The analyzer judges rows only, so it does not compile this part.</summary>
internal static partial class SaveFormats
{
    /// <summary>The format of <paramref name="extension"/> (any case): its row of the table, or, for an extension the table does
    /// not hold, a format no package writes, refused as unknown.</summary>
    /// <param name="extension">The extension, with its dot.</param>
    internal static SaveFormat Of(string extension) => Row(extension) ?? new SaveFormat(extension, null, ChartReasons.SaveFormatUnknown);
}
