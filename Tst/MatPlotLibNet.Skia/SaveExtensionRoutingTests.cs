// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using MatPlotLibNet.Models;

namespace MatPlotLibNet.Skia.Tests;

/// <summary>Where <c>Figure.Save</c> sends each extension once <c>MatPlotLibNet.Skia</c> is loaded: .png and .pdf to the
/// Skia exporters in place of the refusals core seeds, .gif nowhere, because an animation is saved from its builder and
/// Skia registers no figure transform for it.</summary>
public class SaveExtensionRoutingTests
{
    private static Figure Chart() =>
        Plt.Create().WithSize(400, 300).Plot([0.0, 1.0, 2.0], [1.0, 3.0, 2.0]).Build();

    private static string TempPath(string fileName) =>
        Path.Combine(Path.GetTempPath(), $"s10_{Guid.NewGuid():N}_{fileName}");

    [Fact]
    public void APngSave_WithSkiaLoaded_WritesAPng()
    {
        string path = TempPath("a.png");
        try
        {
            Chart().Save(path);

            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(path)[..4]);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void APdfSave_WithSkiaLoaded_WritesAPdf()
    {
        string path = TempPath("a.pdf");
        try
        {
            Chart().Save(path);

            Assert.Equal("%PDF", Encoding.ASCII.GetString(File.ReadAllBytes(path)[..4]));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    /// <summary>M18 end to end: a program that references <c>MatPlotLibNet.Skia</c> and never touches a member of it saves a PNG.
    /// This suite loads Skia when it starts, so the program is made here as a load context of its own that holds a fresh copy of the
    /// core and of Skia from this folder: the test calls only the core's <c>Save</c>, by reflection, and the core loads Skia by its
    /// name into that context, whose module initializer registers the exporters there. The statics of this suite's own core are
    /// not touched, so no other test sees what that copy of Skia installs.</summary>
    [Fact]
    public void APngSave_InAProgramThatNeverTouchesSkia_LoadsSkiaByItself_AndWritesAPng()
    {
        var program = new ProgramThatNeverTouchesSkia();
        var core = program.LoadFromAssemblyName(new AssemblyName("MatPlotLibNet"));
        var figure = core.GetType("MatPlotLibNet.Models.Figure", throwOnError: true)!;
        var save = core.GetType("MatPlotLibNet.FigureExtensions", throwOnError: true)!
            .GetMethod("Save", [figure, typeof(string), core.GetType("MatPlotLibNet.SaveOptions", throwOnError: true)!])!;
        string path = TempPath("fresh.png");
        try
        {
            Assert.DoesNotContain(program.Assemblies, assembly => assembly.GetName().Name == "MatPlotLibNet.Skia");

            save.Invoke(null, [Activator.CreateInstance(figure), path, null]);

            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(path)[..4]);
            Assert.Contains(program.Assemblies, assembly => assembly.GetName().Name == "MatPlotLibNet.Skia");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    /// <summary>A program of its own inside this process: the core and Skia are its own copies, read from this folder; everything
    /// else (SkiaSharp, HarfBuzz, the runtime) is the one the process already has.</summary>
    private sealed class ProgramThatNeverTouchesSkia() : AssemblyLoadContext("a program that never touches Skia")
    {
        protected override Assembly? Load(AssemblyName name) =>
            name.Name is "MatPlotLibNet" or "MatPlotLibNet.Skia"
                ? LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, name.Name + ".dll"))
                : null;
    }

    [Fact]
    public void AGifSave_WithSkiaLoaded_IsStillRefused_NamingTheAnimationPath()
    {
        string path = TempPath("a.gif");
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => Chart().Save(path));

            Assert.Contains("SaveGif", ex.Message);
            Assert.False(File.Exists(path));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
}
