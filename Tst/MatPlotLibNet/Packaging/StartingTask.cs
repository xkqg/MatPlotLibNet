// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Tests.Packaging;

/// <summary>What a first line is written in, which says who holds it true.</summary>
internal enum FirstLineLanguage
{
    /// <summary>A C# call: the documents' written-calls tests compile it against the packages.</summary>
    CSharp,

    /// <summary>Anything else (XAML, Razor, TSX, a notebook line, a shell command): the package's own README must write it.</summary>
    Other,
}

/// <summary>One thing a reader wants to make, with the package to get for it and the first line to write.</summary>
/// <param name="Goal">What the reader wants to make, in the reader's words.</param>
/// <param name="Package">The id of the package: a NuGet id, or an npm name that starts with <c>@</c>.</param>
/// <param name="Install">The cell that says how to get it, as the table shows it (a command in a code span, or a sentence).</param>
/// <param name="FirstLine">The first line to write.</param>
/// <param name="Language">What the first line is written in.</param>
/// <param name="Template">The short name of the <c>dotnet new</c> template that starts the app, or null while the task has none.</param>
/// <param name="Guide">The page that explains the task with an example, as a path in the repository, or null for the package's own README.</param>
internal readonly record struct StartingTask(string Goal, string Package, string Install, string FirstLine, FirstLineLanguage Language = FirstLineLanguage.CSharp, string? Template = null, string? Guide = null)
{
    /// <summary>The page that explains the task, as a path in the repository.</summary>
    internal string GuidePath => Guide ?? $"Src/{Folder}/README.md";

    /// <summary>Where a reader opens <see cref="GuidePath"/>: a cookbook page on the docs site, which draws its pictures, anything else on
    /// GitHub. The table stands in the README and on the wiki's home page, so the address is whole.</summary>
    internal string GuideUrl => GuidePath.StartsWith("docs/", StringComparison.Ordinal)
        ? $"https://xkqg.github.io/MatPlotLibNet/{GuidePath["docs/".Length..^".md".Length]}.html"
        : $"https://github.com/xkqg/MatPlotLibNet/blob/main/{GuidePath}";

    /// <summary>A task whose package is installed with <c>dotnet add package</c>.</summary>
    internal static StartingTask NuGet(string goal, string package, string firstLine, FirstLineLanguage language = FirstLineLanguage.CSharp, string? template = null, string? guide = null) =>
        new(goal, package, $"`dotnet add package {package}`", firstLine, language, template, guide);

    /// <summary>A task whose package is installed with <c>npm install</c>; its first line is never C#.</summary>
    internal static StartingTask Npm(string goal, string package, string firstLine) =>
        new(goal, package, $"`npm install {package}`", firstLine, FirstLineLanguage.Other);

    /// <summary>The folder of the package under <c>Src/</c>, which holds the README that names the first line.</summary>
    internal string Folder => Package.StartsWith('@') ? "matplotlibnet-" + Package[(Package.IndexOf('/') + 1)..] : Package;
}
