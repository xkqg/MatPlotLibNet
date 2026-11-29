// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>How a page puts a pushed chart in place, one rule for every page the repository and its wiki show: a page that receives a
/// pushed SVG (it registers a handler for <c>UpdateChartSvg</c>, in its JavaScript or in the C# string that writes it) imports the
/// one module that mounts it, <c>mount-svg.js</c>, which the npm client ships and the hub serves, and mounts with its
/// <c>mountSvg</c>. A script that arrives through <c>innerHTML</c> never runs, and four copies of a mount function pasted into
/// pages had drifted apart, one of them dropping the wait for a gesture in progress.</summary>
internal static class MountRecipe
{
    /// <summary>A handler of a pushed SVG: <c>.on('UpdateChartSvg', ...)</c>, the name written out or as a C# page writes it.</summary>
    internal static readonly Regex HandlerOfAPushedSvg = new(@"\.on\(\s*['""](?:UpdateChartSvg|\{\{HubMethodNames\.UpdateChartSvg\}\})['""]");

    private static readonly Regex ImportOfTheModule = new(@"import\s*\{\s*mountSvg\s*\}\s*from\s*['""][^'""]*mount-svg\.js['""]");

    private static readonly Regex AMount = new(@"(?<!import\s*\{\s*)\bmountSvg\s*\(");

    private static readonly Regex AMountFunctionOfItsOwn = new(@"function\s+\w*[Mm]ount\w*\s*\(");

    private static readonly Regex AnInnerHtmlWrite = new(@"\.innerHTML\s*=[^=]");

    /// <summary>Whether <paramref name="text"/> is a page that receives a pushed SVG.</summary>
    internal static bool ReceivesAPushedSvg(string text) => HandlerOfAPushedSvg.IsMatch(text);

    /// <summary>What a page that receives a pushed SVG does wrong, one sentence each; none when it mounts as the rule says.</summary>
    /// <param name="path">The page, for the sentences.</param>
    /// <param name="text">The page's text.</param>
    internal static IEnumerable<string> Faults(string path, string text)
    {
        if (!ImportOfTheModule.IsMatch(text)) yield return $"{path}: does not import mountSvg from mount-svg.js";
        if (!AMount.IsMatch(text)) yield return $"{path}: never calls mountSvg";
        if (AMountFunctionOfItsOwn.IsMatch(text)) yield return $"{path}: defines a mount function of its own";
        if (AnInnerHtmlWrite.IsMatch(text)) yield return $"{path}: assigns innerHTML, which runs no script";
    }
}
