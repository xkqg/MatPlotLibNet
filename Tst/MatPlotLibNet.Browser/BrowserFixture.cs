// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using Microsoft.Playwright;

[assembly: AssemblyFixture(typeof(MatPlotLibNet.Browser.Tests.BrowserFixture))]

namespace MatPlotLibNet.Browser.Tests;

/// <summary>One headless browser for the suite. On Windows it is the Edge every machine has (Playwright's <c>msedge</c> channel), on
/// Linux the Chromium that <c>playwright install chromium</c> puts beside the suite, which is what the ubuntu runner does; the
/// environment variable <c>MPL_BROWSER_CHANNEL</c> names another channel. Each test opens a page of its own and closes it.</summary>
public sealed class BrowserFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;

    /// <summary>The browser every test opens its pages in.</summary>
    public IBrowser Browser { get; private set; } = null!;

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        string? channel = Environment.GetEnvironmentVariable("MPL_BROWSER_CHANNEL") is { Length: > 0 } named
            ? named
            : OperatingSystem.IsWindows() ? "msedge" : null;
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true, Channel = channel });
    }

    /// <summary>A new page, which reports every script error to <paramref name="errors"/>.</summary>
    /// <param name="errors">Where the page's uncaught errors and console errors are collected.</param>
    public async Task<IPage> NewPageAsync(List<string> errors)
    {
        var page = await Browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = 1600, Height = 900 } });
        page.PageError += (_, message) => errors.Add(message);
        // A resource the page asked for and did not get is named by its address (the console line only says that one failed).
        page.Response += (_, response) => { if (response.Status >= 400) errors.Add($"{response.Status} {response.Url}"); };
        page.RequestFailed += (_, request) => errors.Add($"failed {request.Url}: {request.Failure}");
        page.Console += (_, message) => { if (message.Type == "error" && !message.Text.StartsWith("Failed to load resource", StringComparison.Ordinal)) errors.Add(message.Text); };
        return page;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Browser is not null) await Browser.DisposeAsync();
        _playwright?.Dispose();
    }
}
