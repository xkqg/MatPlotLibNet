// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;

namespace MatPlotLibNet.Tests;

/// <summary>What a test of a Windows desktop control does before it reaches the control: it runs on a single-threaded apartment, because
/// a WPF element or a Windows Forms control cannot be constructed anywhere else. The one copy, linked into the WPF and the Windows
/// Forms suites.</summary>
internal static class StaThreadExtensions
{
    /// <param name="body">The test's body.</param>
    extension(Action body)
    {
        /// <summary>Runs the body on a new STA thread and throws what it threw. A dispatcher or a message loop it creates there never
        /// pumps unless the body runs it.</summary>
        public void OnStaThread()
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
