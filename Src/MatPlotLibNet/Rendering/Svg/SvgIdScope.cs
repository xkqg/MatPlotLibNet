// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace MatPlotLibNet.Rendering.Svg;

/// <summary>The one owner of the ids an SVG of a figure writes: its clip paths, hatch patterns, gradients and the title and description
/// its root is labelled by. An id names one element of the page the SVG ends up on, and a page holds many charts, so an id is made as
/// matplotlib's SVG backend makes it: its kind, then a hash of the picture's salt and of what it defines. The salt is the one
/// <see cref="Models.Figure.SvgIdSaltFor"/> decides: <c>rcParams["svg.hashsalt"]</c> when it fixes one, else the chart id the picture
/// is of, else the figure's own. So two figures on one page never share an id, while a figure drawn again, or built anew for the
/// next publish of its chart, writes the ids it wrote before and a live viewer is sent only the parts that changed. Every part of
/// the document (the background, each subplot, the overlay) has a prefix of its own, so two parts never define the same id either.</summary>
/// <param name="Salt">The figure's salt; <see langword="null"/> for a context drawn outside a figure.</param>
/// <param name="Part">The prefix of the part the ids stand in, such as <c>s0-</c>; empty for the figure's own ids.</param>
internal readonly record struct SvgIdScope(string? Salt, string Part)
{
    /// <summary>How many hexadecimal digits of the hash an id carries: matplotlib's ten.</summary>
    private const int HashDigits = 10;

    /// <summary>The scope of the subplot at <paramref name="index"/> of a figure salted with <paramref name="salt"/>.</summary>
    internal static SvgIdScope ForSubplot(string? salt, int index) => new(salt, string.Invariant($"s{index}-"));

    /// <summary>The scope of what a figure salted with <paramref name="salt"/> draws under its subplots.</summary>
    internal static SvgIdScope ForBackground(string? salt) => new(salt, "bg-");

    /// <summary>The scope of what a figure salted with <paramref name="salt"/> draws above its subplots.</summary>
    internal static SvgIdScope ForOverlay(string? salt) => new(salt, "ov-");

    /// <summary>The scope of the ids of the figure itself (its title and description).</summary>
    internal static SvgIdScope ForFigure(string? salt) => new(salt, string.Empty);

    /// <summary>The id of the <paramref name="number"/>th element of <paramref name="kind"/> in this part, which defines
    /// <paramref name="content"/>: <c>{part}{kind}-{hash}</c>.</summary>
    /// <param name="kind">What the element is, such as <c>clip</c>.</param>
    /// <param name="number">How many elements of the kind the part defined before it.</param>
    /// <param name="content">What the element defines, as it is written.</param>
    internal string Id(string kind, int number, string content)
    {
        string key = string.Invariant($"{Salt}\n{Part}{kind}\n{number}\n{content}");
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(Encoding.UTF8.GetBytes(key), hash);
        return string.Concat(Part, kind, "-", Convert.ToHexString(hash[..(HashDigits / 2)]).ToLowerInvariant());
    }

    /// <summary>Writes the definition of the <paramref name="number"/>th <paramref name="kind"/> of this part into
    /// <paramref name="markup"/>, under the id <see cref="Id"/> makes of it, and returns that id.</summary>
    /// <param name="markup">The markup the definition is written into.</param>
    /// <param name="kind">What the element is, such as <c>clip</c>.</param>
    /// <param name="number">How many elements of the kind the part defined before it.</param>
    /// <param name="element">The element's tag, such as <c>clipPath</c>.</param>
    /// <param name="rest">What follows the id in the element: its other attributes, the end of its opening tag and its content.</param>
    /// <returns>The id, without the <c>#</c>.</returns>
    internal string Define(StringBuilder markup, string kind, int number, string element, string rest)
    {
        string id = Id(kind, number, rest);
        markup.Append("<defs><").Append(element).Append(" id=\"").Append(id).Append('"').Append(rest)
              .Append("</").Append(element).AppendLineLf("></defs>");
        return id;
    }
}
