// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

namespace MatPlotLibNet.Interaction;

/// <summary>The followers of what one native control is fed from outside itself (an animation source, a streaming figure): the one
/// place that says they all let go of their sources when the control leaves the screen and all follow them again when it is back. The
/// controls of the toolkits share no base type, so each holds one of these, and only says when its screen goes and comes.</summary>
internal sealed class ControlFollowers
{
    private readonly List<IControlFollower> _followers = [];

    /// <summary>Adds a follower of the control.</summary>
    /// <param name="follower">The follower the control's leaf made.</param>
    internal void Add(IControlFollower follower) => _followers.Add(follower);

    /// <summary>The control left the screen: every follower lets go of its source and keeps it.</summary>
    internal void Leave()
    {
        foreach (var follower in _followers) follower.Leave();
    }

    /// <summary>The control is back on the screen: every follower follows the source it kept, once.</summary>
    internal void Return()
    {
        foreach (var follower in _followers) follower.Return();
    }
}
