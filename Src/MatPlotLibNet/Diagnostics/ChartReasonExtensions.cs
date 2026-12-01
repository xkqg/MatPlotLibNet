// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Diagnostics;

/// <summary>What a reason of the catalogue (<see cref="ChartReasons"/>) becomes where it is said: a diagnostic that carries its id, or a
/// refusal whose help link holds it (an <see cref="InvalidOperationException"/>, or the exception a call already threw for the case).
/// The text is filled in with the invariant culture, so a number reads the same on every machine.</summary>
internal static class ChartReasonExtensions
{
    extension(ChartReason reason)
    {
        /// <summary>The diagnostic of this reason, filled in with <paramref name="args"/>: the reason's source and id, and no exception.
        /// A site that skips because something threw adds it with <c>with { Exception = ex }</c>.</summary>
        /// <param name="args">The values of the holes of the reason's text, in order.</param>
        /// <returns>The diagnostic, to hand to <see cref="ChartDiagnostics.Emit"/> or to keep until the draw says it.</returns>
        internal ChartDiagnostic Diagnostic(params object?[] args) => new(reason.Source, reason.Text(args), null) { Id = reason.Id };

        /// <summary>The diagnostic of a reason that several parts say (its source is empty), made by <paramref name="source"/>.</summary>
        /// <param name="source">The name of the part of the library that says it, as <c>ChartDiagnostic.Source</c> carries it.</param>
        /// <param name="args">The values of the holes of the reason's text, in order.</param>
        /// <returns>The diagnostic, to hand to <see cref="ChartDiagnostics.Emit"/>.</returns>
        internal ChartDiagnostic DiagnosticBy(string source, params object?[] args) => new(source, reason.Text(args), null) { Id = reason.Id };

        /// <summary>The refusal of this reason, filled in with <paramref name="args"/>: the call cannot be done as the program stands,
        /// and the exception's <see cref="Exception.HelpLink"/> holds the reason's id.</summary>
        /// <param name="args">The values of the holes of the reason's text, in order.</param>
        /// <returns>The exception, for the site to throw.</returns>
        internal InvalidOperationException Refusal(params object?[] args) => reason.RefusalAs(text => new InvalidOperationException(text), args);

        /// <summary>The refusal of this reason as the exception <paramref name="exception"/> makes of its text, filled in with
        /// <paramref name="args"/>: for a call that already threw an exception of that type for the case, so a caller that catches the
        /// type still does. Its <see cref="Exception.HelpLink"/> holds the reason's id, as every refusal's does.</summary>
        /// <typeparam name="TException">The type of the exception the call throws for the case.</typeparam>
        /// <param name="exception">Makes the exception of the reason's text (and, where there is one, of the exception it refuses).</param>
        /// <param name="args">The values of the holes of the reason's text, in order.</param>
        /// <returns>The exception, for the site to throw.</returns>
        internal TException RefusalAs<TException>(Func<string, TException> exception, params object?[] args) where TException : Exception
        {
            var refusal = exception(reason.Text(args));
            refusal.HelpLink = reason.Id;
            return refusal;
        }

        /// <summary>The reason's text with its holes filled in by <paramref name="args"/>, in the invariant culture.</summary>
        private string Text(object?[] args) => reason.Format.FormatInvariant(args);
    }
}
