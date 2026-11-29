// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Tests.Packaging;

namespace MatPlotLibNet.Wiki.Tests;

/// <summary>A page of the wiki that shows how to put a pushed chart on a page mounts it with the one module, as the repository's
/// pages do (<see cref="MountRecipe"/>; the core suite reads the repository's).</summary>
public class MountRecipePagesTests
{
    [Fact]
    public void EveryPageThatReceivesAPushedSvg_MountsItWithTheOneModule()
    {
        var wiki = Wiki.BesideTheRepository;
        var pages = wiki.Pages().Select(page => (page.Name, Text: wiki.Text(page.Name))).Where(page => MountRecipe.ReceivesAPushedSvg(page.Text)).ToArray();

        Assert.NotEmpty(pages);
        var faults = pages.SelectMany(page => MountRecipe.Faults(page.Name, page.Text)).ToList();
        Assert.True(faults.Count == 0, string.Join('\n', faults));
    }
}
