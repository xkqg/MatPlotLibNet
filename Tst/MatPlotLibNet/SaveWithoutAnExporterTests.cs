// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Models;
using MatPlotLibNet.Transforms;

namespace MatPlotLibNet.Tests;

/// <summary>What <c>Figure.Save(path)</c> does with an extension whose format core cannot write on its own, read from the one
/// table of formats (<see cref="SaveFormats"/>): core writes SVG and JSON; <c>.png</c> and <c>.pdf</c> are written by
/// <c>MatPlotLibNet.Skia</c>, which the save loads by its name the first time it needs it; <c>.gif</c> is an animation; any
/// other extension is no format the library writes. Before, every one of those saves wrote an SVG document under its name and
/// said nothing. <c>MatPlotLibNet.Skia</c> is not beside this suite (a fact below holds that), so a real <c>.png</c> save here
/// is the "not referenced" case and loading it can never install its glyph outlines into this process; the rows that load a
/// writer do it under a made-up extension with a loader of their own. The transform registry is process-global, so the class
/// joins the collection that keeps it away from the render tests.</summary>
[Collection("ChartServicesGlobalState")]
public class SaveWithoutAnExporterTests
{
    private static Figure Chart() =>
        Plt.Create().WithSize(500, 350).WithTitle("Revenue").Plot([0.0, 1.0, 2.0], [1.0, 3.0, 2.0]).Build();

    private static string TempPath(string fileName) =>
        Path.Combine(Path.GetTempPath(), $"s10_{Guid.NewGuid():N}_{fileName}");

    private static void Cleanup(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    /// <summary>The loader a row hands its made-up format: it counts the loads it is asked for and, as a package's module
    /// initializer does, runs <paramref name="loads"/> when it finds the package.</summary>
    private sealed class CountingLoader(bool found, Action? loads = null)
    {
        public int Loads { get; private set; }

        public bool Load(string package)
        {
            Loads++;
            if (found) loads?.Invoke();
            return found;
        }
    }

    /// <summary>A format of its own for one row: an extension no other test uses, written by a package that does not exist.</summary>
    private static SaveFormat MadeUp(string extension) => new(extension, "MatPlotLibNet.Tests.MadeUpWriter", ChartReasons.SaveNeedsSkia);

    /// <summary>Measured before the change: <c>Save("a.png")</c> wrote a file that starts with <c>&lt;svg</c>, so a viewer
    /// opened a PNG that was not one.</summary>
    [Theory]
    [InlineData("a.png")]
    [InlineData("a.PNG")]
    [InlineData("a.Png")]
    [InlineData("a.pdf")]
    [InlineData("a.Pdf")]
    public void APngOrPdfSave_WithoutSkiaReferenced_IsRefused_NamingThePackage(string fileName)
    {
        string path = TempPath(fileName);
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Chart().Save(path));

            Assert.Contains("MatPlotLibNet.Skia", ex.Message);
            Assert.Contains("does not reference", ex.Message);
            Assert.Equal("MPL0021", ex.HelpLink);
            Assert.False(File.Exists(path), "a refused save must not leave a file behind");
        }
        finally { Cleanup(path); }
    }

    /// <summary>The real loader finds no <c>MatPlotLibNet.Skia</c> here, so the refusals above are the ones a program that does not
    /// reference the package meets, and no row of this suite can load Skia and leave its glyph outlines on every later render.</summary>
    [Fact]
    public void Skia_IsNotBesideThisSuite_SoTheRealLoaderNeverInstallsItsOutlines()
    {
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, "MatPlotLibNet.Skia.dll")));
        Assert.Null(GlyphPathProviderDefault.Current);
    }

    [Theory]
    [InlineData("a.png")]
    [InlineData("a.jpg")]
    public void ARefusedSave_WithSaveOptions_IsRefusedTheSameWay(string fileName)
    {
        string path = TempPath(fileName);
        try
        {
            var without = Assert.Throws<InvalidOperationException>(() => Chart().Save(path));
            var with = Assert.Throws<InvalidOperationException>(() => Chart().Save(path, new SaveOptions { Dpi = 300 }));

            Assert.Equal(without.Message, with.Message);
            Assert.Equal(without.HelpLink, with.HelpLink);
            Assert.False(File.Exists(path));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void AGifSave_IsRefused_NamingTheAnimationPath()
    {
        string path = TempPath("a.gif");
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Chart().Save(path));

            Assert.Contains("SaveGif", ex.Message);
            Assert.Equal("MPL0022", ex.HelpLink);
            Assert.Contains("MatPlotLibNet.Skia", ex.Message);
            Assert.False(File.Exists(path));
        }
        finally { Cleanup(path); }
    }

    /// <summary>Q3: an extension no format claims used to be written as an SVG document under its name, which opens as a broken
    /// file. It is refused, and the refusal names every format that is written, read from the same table.</summary>
    [Theory]
    [InlineData("a.jpg")]
    [InlineData("a.JPEG")]
    [InlineData("a.webp")]
    [InlineData("a.bmp")]
    [InlineData("a.xyz")]
    public void AnExtensionNoFormatClaims_IsRefused_NamingTheFormatsThatAreWritten(string fileName)
    {
        string path = TempPath(fileName);
        File.WriteAllText(path, "the earlier file");
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Chart().Save(path));

            Assert.Equal("MPL0026", ex.HelpLink);
            Assert.Contains(Path.GetExtension(fileName).ToLowerInvariant(), ex.Message);
            Assert.All(SaveFormats.All.Where(format => format.Writer is not null), format => Assert.Contains(format.Extension, ex.Message));
            Assert.Contains("MatPlotLibNet.Skia", ex.Message);
            Assert.Equal("the earlier file", File.ReadAllText(path));
        }
        finally { Cleanup(path); }
    }

    /// <summary>The refusal comes before the file is opened, so a file that is already there survives a save that cannot
    /// succeed (the documented rule of <c>Save</c>: the file is written only when the export has succeeded).</summary>
    [Fact]
    public void ARefusedSave_KeepsTheFileThatWasThere()
    {
        string path = TempPath("keep.png");
        File.WriteAllText(path, "the earlier file");
        try
        {
            Assert.Throws<InvalidOperationException>(() => Chart().Save(path));

            Assert.Equal("the earlier file", File.ReadAllText(path));
        }
        finally { Cleanup(path); }
    }

    /// <summary>The refusal is only the registry's starting entry: a transform an application registers for .png (its own
    /// exporter, or Skia's) replaces it. The test puts the refusal back, so no later test sees its recorder.</summary>
    [Fact]
    public void ATransformRegisteredForPng_ReplacesTheRefusal()
    {
        string path = TempPath("a.png");
        var recorder = new RecordingFigureTransform("recorded");
        FigureExtensions.RegisterTransform(".png", recorder);
        try
        {
            Chart().Save(path);

            Assert.Equal(1, recorder.Calls);
            Assert.Equal("recorded", File.ReadAllText(path));
        }
        finally
        {
            FigureExtensions.RegisterTransform(".png", new RefusingTransform(SaveFormats.Of(".png")));
            Cleanup(path);
        }
    }

    // ── a referenced writer loads itself ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>M18: "installed but not loaded" was the first-run failure: a program that references the writer's package but never
    /// touches one of its members did not have it loaded, so its exporters were never registered. The save loads the package by
    /// its name, once, and writes with what the package registered; the options reach that writer too.</summary>
    [Fact]
    public void AFormatWhoseWriterIsReferenced_LoadsItOnce_AndIsWrittenByWhatItRegisters()
    {
        const string extension = ".s7aloads";
        var recorder = new RecordingFigureTransform("written by the loaded package");
        var loader = new CountingLoader(found: true, loads: () => FigureExtensions.RegisterTransform(extension, recorder));
        FigureExtensions.RegisterTransform(extension, new RefusingTransform(MadeUp(extension), loader.Load));
        string path = TempPath("a" + extension);
        try
        {
            Chart().Save(path);
            Chart().Save(path, new SaveOptions { Dpi = 300 });

            Assert.Equal(1, loader.Loads);
            Assert.Equal(2, recorder.Calls);
            Assert.Equal("written by the loaded package", File.ReadAllText(path));
        }
        finally { Cleanup(path); }
    }

    /// <summary>A writer that is not referenced is looked for once: every later save is refused at once, with the reason of its
    /// format.</summary>
    [Fact]
    public void AFormatWhoseWriterIsNotReferenced_IsRefused_AndLookedForOnce()
    {
        const string extension = ".s7amissing";
        var loader = new CountingLoader(found: false);
        FigureExtensions.RegisterTransform(extension, new RefusingTransform(MadeUp(extension), loader.Load));
        string path = TempPath("a" + extension);
        try
        {
            var first = Assert.Throws<InvalidOperationException>(() => Chart().Save(path));
            var second = Assert.Throws<InvalidOperationException>(() => Chart().Save(path, new SaveOptions { Dpi = 300 }));

            Assert.Equal(1, loader.Loads);
            Assert.Equal(ChartReasons.SaveNeedsSkia.Id, first.HelpLink);
            Assert.Equal(first.Message, second.Message);
            Assert.Contains(extension, first.Message);
            Assert.False(File.Exists(path));
        }
        finally { Cleanup(path); }
    }

    /// <summary>A package that loads but registers nothing for the format leaves its refusal in the registry: the save is refused,
    /// it does not call itself again.</summary>
    [Fact]
    public void AWriterThatLoadsButRegistersNothing_IsRefused()
    {
        const string extension = ".s7aregistersnothing";
        var loader = new CountingLoader(found: true);
        FigureExtensions.RegisterTransform(extension, new RefusingTransform(MadeUp(extension), loader.Load));
        string path = TempPath("a" + extension);
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Chart().Save(path));
            var unregistered = new RefusingTransform(MadeUp(".s7aunregistered"), loader.Load);
            var alone = Assert.Throws<InvalidOperationException>(() => unregistered.Transform(Chart(), Stream.Null));

            Assert.Equal(ChartReasons.SaveNeedsSkia.Id, ex.HelpLink);
            Assert.Equal(ChartReasons.SaveNeedsSkia.Id, alone.HelpLink);
            Assert.Equal(2, loader.Loads);
        }
        finally { Cleanup(path); }
    }

    /// <summary>The loader the library seeds: an assembly the program references is loaded by its name and its module initializer
    /// has run (Geo's registers its reader); a name nothing references is no exception, only "not there".</summary>
    [Fact]
    public void TheLoaderOfTheApp_LoadsAReferencedPackage_AndFindsNoneThatIsNotReferenced()
    {
        Assert.True(RefusingTransform.LoadReferenced("MatPlotLibNet.Geo"));
        Assert.False(RefusingTransform.LoadReferenced("MatPlotLibNet.Tests.NoSuchWriter"));
    }

    // ── the one table ─────────────────────────────────────────────────────────────────────────────────────────────────────

    public static TheoryData<string> Formats { get; } = new(SaveFormats.All.Select(format => format.Extension));

    /// <summary>Every row of the table is what <c>Save</c> does in this process, where Skia is not referenced: a format core writes
    /// is written, one another package writes is refused with its row's reason, and one no package writes from a figure is
    /// refused with its own. The analyzer's rule reads the same rows, and asks the same rule whether a row is written
    /// (<see cref="SaveFormat.IsWritten"/>): with no writer package there, exactly the formats the core writes; with every one there,
    /// every format that has a writer.</summary>
    [Theory]
    [MemberData(nameof(Formats))]
    public void EveryFormatOfTheTable_IsWrittenOrRefusedAsItsRowSays(string extension)
    {
        var format = SaveFormats.Of(extension);
        Assert.Equal(format.Refusal is null, format.IsWritten(_ => false));
        Assert.Equal(format.Writer is not null, format.IsWritten(_ => true));
        string path = TempPath("a" + extension);
        try
        {
            if (format.Refusal is { } reason)
            {
                var ex = Assert.Throws<InvalidOperationException>(() => Chart().Save(path));
                Assert.Equal(reason.Id, ex.HelpLink);
                Assert.NotEqual(SaveFormats.Core, format.Writer);
            }
            else
            {
                Chart().Save(path);
                Assert.True(File.Exists(path));
                Assert.Equal(SaveFormats.Core, format.Writer);
            }
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void AnExtensionNotInTheTable_IsAFormatNoPackageWrites()
    {
        var format = SaveFormats.Of(".JPG");

        Assert.Equal(".JPG", format.Extension);
        Assert.Null(format.Writer);
        Assert.Equal(ChartReasons.SaveFormatUnknown.Id, format.Refusal?.Id);
        Assert.Equal(".svg, .json, .png (with MatPlotLibNet.Skia), .pdf (with MatPlotLibNet.Skia)", SaveFormats.Written());
    }

    // ── what stays as it was ──────────────────────────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("a.svg")]
    [InlineData("a.SVG")]
    public void ASvgSave_StillWritesAnSvg(string fileName)
    {
        string path = TempPath(fileName);
        try
        {
            var figure = Chart();
            figure.Save(path);

            Assert.Equal(figure.ToSvg(), File.ReadAllText(path));
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void APathWithNoExtension_GetsSvgAdded()
    {
        string path = TempPath("noextension");
        try
        {
            var figure = Chart();
            figure.Save(path);

            Assert.Equal(figure.ToSvg(), File.ReadAllText(path + ".svg"));
        }
        finally { Cleanup(path); Cleanup(path + ".svg"); }
    }

    [Fact]
    public void AJsonSave_StillWritesTheFigureAsJson()
    {
        string path = TempPath("a.json");
        try
        {
            var figure = Chart();
            figure.Save(path);

            Assert.Equal(figure.ToJson(), File.ReadAllText(path));
        }
        finally { Cleanup(path); }
    }
}
