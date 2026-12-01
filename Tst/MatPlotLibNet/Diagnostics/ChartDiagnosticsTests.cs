// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Text.RegularExpressions;
using MatPlotLibNet.Diagnostics;
using MatPlotLibNet.Tests.Packaging;

namespace MatPlotLibNet.Tests.Diagnostics;

/// <summary>Verifies the process-wide diagnostic event bus used to surface otherwise-silent
/// degraded-mode paths (a swallowed regression-fit failure, a dropped unknown series
/// discriminator on deserialize, ...) without changing the library's default lenient/graceful
/// behavior. A diagnostic the library says is made from a reason of its catalogue (<see cref="ChartReasons"/>), which gives it an id
/// of its own; the same reason refused as an exception carries that id in its help link.</summary>
[Collection("ChartDiagnosticsGlobalState")]
public class ChartDiagnosticsTests
{
    [Fact]
    public void Emit_WithSubscriber_InvokesHandlerWithDiagnostic()
    {
        ChartDiagnostic? received = null;
        void Handler(ChartDiagnostic d) => received = d;
        ChartDiagnostics.Emitted += Handler;
        try
        {
            ChartDiagnostics.Emit(new ChartDiagnostic("Test", "message", null));

            Assert.NotNull(received);
            Assert.Equal("Test", received!.Value.Source);
            Assert.Equal("message", received.Value.Message);
            Assert.Null(received.Value.Exception);
        }
        finally
        {
            ChartDiagnostics.Emitted -= Handler;
        }
    }

    [Fact]
    public void Emit_WithNoSubscribers_DoesNotThrow()
    {
        var ex = Record.Exception(() => ChartDiagnostics.Emit(new ChartDiagnostic("Test", "no subscribers", null)));
        Assert.Null(ex);
    }

    [Fact]
    public void Emit_PropagatesExceptionReference()
    {
        var thrown = new InvalidOperationException("boom");
        ChartDiagnostic? received = null;
        void Handler(ChartDiagnostic d) => received = d;
        ChartDiagnostics.Emitted += Handler;
        try
        {
            ChartDiagnostics.Emit(new ChartDiagnostic("Test", "boom happened", thrown));

            Assert.NotNull(received);
            Assert.Same(thrown, received!.Value.Exception);
        }
        finally
        {
            ChartDiagnostics.Emitted -= Handler;
        }
    }

    [Fact]
    public void Unsubscribe_StopsReceivingDiagnostics()
    {
        int callCount = 0;
        void Handler(ChartDiagnostic d) => callCount++;
        ChartDiagnostics.Emitted += Handler;
        ChartDiagnostics.Emitted -= Handler;

        ChartDiagnostics.Emit(new ChartDiagnostic("Test", "should not be observed", null));

        Assert.Equal(0, callCount);
    }

    [Fact]
    public void Emit_AThrowingSubscriber_StopsNeitherTheOtherSubscribersNorTheCaller()
    {
        // A diagnostic sink is an observer. One that throws must not turn a render into an exception, and must
        // not silence the sinks registered after it.
        ChartDiagnostic? received = null;
        void Throwing(ChartDiagnostic d) => throw new InvalidOperationException("a sink with a bug");
        void Recording(ChartDiagnostic d) => received = d;
        ChartDiagnostics.Emitted += Throwing;
        ChartDiagnostics.Emitted += Recording;
        try
        {
            var ex = Record.Exception(() => ChartDiagnostics.Emit(new ChartDiagnostic("Test", "survives a bad sink", null)));

            Assert.Null(ex);
            Assert.NotNull(received);
            Assert.Equal("survives a bad sink", received!.Value.Message);
        }
        finally
        {
            ChartDiagnostics.Emitted -= Throwing;
            ChartDiagnostics.Emitted -= Recording;
        }
    }

    // ── the reasons of the catalogue ────────────────────────────────────────────────────────────────────

    /// <summary>The text is filled in by the one owner of invariant text (<c>FormatInvariant</c>), whose own tests hold it in every culture.</summary>
    [Fact]
    public void ADiagnosticOfAReason_CarriesTheReasonsId_ItsSource_AndItsTextFilledIn()
    {
        var reason = ChartReasons.LinkCannotPlaceRange;

        var diagnostic = reason.Diagnostic("top X", -0.5, 1.5);

        Assert.Equal(reason.Id, diagnostic.Id);
        Assert.Equal("CartesianAxesRenderer", diagnostic.Source);
        Assert.StartsWith("A linked top X axis draws no ticks: its transform cannot show the primary range -0.5..1.5 (", diagnostic.Message, StringComparison.Ordinal);
        Assert.Null(diagnostic.Exception);
    }

    [Fact]
    public void ADiagnosticMadeByHand_HasNoId_AndDeconstructsIntoItsThreeParts()
    {
        var (source, message, exception) = new ChartDiagnostic("Test", "message", null);
        var diagnostic = new ChartDiagnostic(source, message, exception);

        Assert.Null(diagnostic.Id);
        Assert.Equal("Test", source);
        Assert.Equal("message", message);
        Assert.Null(exception);
    }

    [Fact]
    public void ARefusalOfAReason_IsAnInvalidOperation_WithTheReasonsTextAndItsIdInTheHelpLink()
    {
        var reason = ChartReasons.LinkCannotPlaceRange;

        var refusal = reason.Refusal("Y", 0.25, 4.0);

        Assert.IsType<InvalidOperationException>(refusal);
        Assert.Equal(reason.Id, refusal.HelpLink);
        Assert.Equal(reason.Diagnostic("Y", 0.25, 4.0).Message, refusal.Message);
    }

    /// <summary>A refusal of a call that already threw an exception of its own for the case (a caller may catch that type) keeps the
    /// type: the exception is made from the reason's text, and its help link holds the id, as any refusal's does.</summary>
    [Fact]
    public void ARefusalOfAReason_AsTheExceptionACallerCatches_KeepsItsType_WithTheReasonsTextAndItsIdInTheHelpLink()
    {
        var reason = ChartReasons.LinkCannotPlaceRange;
        var cause = new TimeoutException("the cause");

        var refusal = reason.RefusalAs(text => new IOException(text, cause), "Y", 0.25, 4.0);

        Assert.IsType<IOException>(refusal);
        Assert.Same(cause, refusal.InnerException);
        Assert.Equal(reason.Id, refusal.HelpLink);
        Assert.Equal(reason.Diagnostic("Y", 0.25, 4.0).Message, refusal.Message);
    }

    [Fact]
    public async Task ADiagnosticOfAReason_IsFoundByItsReason_AndNotByAnotherDiagnosticOfTheSameSource()
    {
        var reason = ChartReasons.LinkCannotPlaceRange;
        using var capture = new DiagnosticsCapture();
        ChartDiagnostics.Emit(new ChartDiagnostic(reason.Source, "said by hand, with no id", null));
        var waiting = capture.WhenAnnounced(reason);

        ChartDiagnostics.Emit(reason.Diagnostic("Y", 1.0, 2.0));

        var found = await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(reason.Id, found.Id);
        Assert.Equal(found, await capture.WhenAnnounced(reason));
    }

    [Fact]
    public void EveryReasonOfTheCatalogue_HasAnIdOfItsOwn()
    {
        var ids = ChartReasonCatalogue.Entries.Select(entry => entry.Reason.Id).ToList();

        Assert.NotEmpty(ids);
        Assert.All(ids, id => Assert.Matches("^MPL[0-9]{4}$", id));
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void EveryReasonOfTheCatalogue_IsSaidBySomePartOfTheLibrary()
    {
        var code = RepositoryTree.SourceFiles().Concat(RepositoryTree.ComponentFiles())
            .Where(file => file.Path != "Src/MatPlotLibNet/Diagnostics/ChartReasons.cs")
            .Select(file => file.Code).ToList();

        // A refusal of a save is said through its row of the table of formats, which lives beside the catalogue (the analyzer reads
        // it too) and which every save reads, so a reason a row names is said.
        var refusalsOfSaves = SaveFormats.All.Append(SaveFormats.Of(".not-a-format"))
            .Select(format => format.Refusal?.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var unsaid = ChartReasonCatalogue.Entries
            .Where(entry => !refusalsOfSaves.Contains(entry.Reason.Id))
            .Select(entry => entry.Name)
            .Where(name => !code.Any(text => Regex.IsMatch(text, $@"\bChartReasons\.{name}\b"))).ToList();

        Assert.True(unsaid.Count == 0, "No part of the library says these reasons: " + string.Join(", ", unsaid));
    }
}
