// Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using MatPlotLibNet.Animation;
using MatPlotLibNet.Interaction;
using MatPlotLibNet.Models;

namespace MatPlotLibNet.Tests.Interaction;

/// <summary>The WPF, Avalonia and MAUI controls each wrote the same animation source property: let go of the source before, keep the
/// one now, listen to it, and move each frame to the control's thread to show it. The follower is that once; a control hands it the
/// two things that are its own, how it reaches its thread and what showing a figure is.</summary>
public class AnimationSourceFollowerTests
{
    [Fact]
    public void ASourceFollowed_IsHeldAndListenedTo()
    {
        var source = new FakeAnimationSource();
        var follower = new AnimationSourceFollower(new PostedWork().Post, _ => { });

        follower.Follow(source);

        Assert.Same(source, follower.Source);
        Assert.Equal(1, source.SubscriberCount);
    }

    /// <summary>A control that leaves the screen stops listening to its source and keeps it; back, it listens again, once: a control
    /// torn down kept listening to a source still playing, which kept it alive and kept setting its figure.</summary>
    [Fact]
    public void Leaving_StopsListening_AndComingBack_ListensAgain_Once()
    {
        var source = new FakeAnimationSource();
        var follower = new AnimationSourceFollower(new PostedWork().Post, _ => { });
        follower.Follow(source);

        follower.Leave();
        follower.Leave();
        Assert.Equal(0, source.SubscriberCount);
        Assert.Same(source, follower.Source);

        follower.Return();
        follower.Return();
        Assert.Equal(1, source.SubscriberCount);
    }

    /// <summary>A native control holds its followers in one <see cref="ControlFollowers"/>: when the control leaves the screen they all
    /// let go of their sources, and when it is back they all follow them again (the one list the five toolkit heads wrote each).</summary>
    [Fact]
    public void TheFollowersOfAControl_AllLeaveTogether_AndAllReturnTogether()
    {
        var first = new FakeAnimationSource();
        var second = new FakeAnimationSource();
        var followers = new ControlFollowers();
        foreach (var source in new[] { first, second })
        {
            var follower = new AnimationSourceFollower(new PostedWork().Post, _ => { });
            follower.Follow(source);
            followers.Add(follower);
        }

        followers.Leave();
        Assert.Equal([0, 0], [first.SubscriberCount, second.SubscriberCount]);

        followers.Return();
        Assert.Equal([1, 1], [first.SubscriberCount, second.SubscriberCount]);
    }

    [Fact]
    public void ANewSource_LetsGoOfTheOldOne()
    {
        var first = new FakeAnimationSource();
        var second = new FakeAnimationSource();
        var follower = new AnimationSourceFollower(new PostedWork().Post, _ => { });
        follower.Follow(first);

        follower.Follow(second);

        Assert.Equal(0, first.SubscriberCount);
        Assert.Equal(1, second.SubscriberCount);
        Assert.Same(second, follower.Source);
    }

    [Fact]
    public void NoSource_LetsGoOfTheOneFollowed_AndHoldsNone()
    {
        var source = new FakeAnimationSource();
        var follower = new AnimationSourceFollower(new PostedWork().Post, _ => { });
        follower.Follow(source);

        follower.Follow(null);

        Assert.Equal(0, source.SubscriberCount);
        Assert.Null(follower.Source);
    }

    [Fact]
    public void FollowingNothing_BeforeAnySource_IsHarmless()
    {
        var follower = new AnimationSourceFollower(new PostedWork().Post, _ => { });

        Assert.Null(Record.Exception(() => follower.Follow(null)));
        Assert.Null(follower.Source);
    }

    [Fact]
    public void AFrame_IsShownOnTheControlsThread_NotOnTheThreadItArrivedOn()
    {
        var source = new FakeAnimationSource();
        var thread = new PostedWork();
        var shown = new List<Figure>();
        var follower = new AnimationSourceFollower(thread.Post, shown.Add);
        follower.Follow(source);
        var frame = new Figure();

        source.Raise(frame);
        Assert.Empty(shown);   // posted, not yet run
        thread.RunAll();

        Assert.Same(frame, Assert.Single(shown));
    }

    [Fact]
    public void ASourceLetGoOf_ShowsNoMoreFrames()
    {
        var source = new FakeAnimationSource();
        var thread = new PostedWork();
        var shown = new List<Figure>();
        var follower = new AnimationSourceFollower(thread.Post, shown.Add);
        follower.Follow(source);
        follower.Follow(null);

        source.Raise(new Figure());
        thread.RunAll();

        Assert.Empty(shown);
    }
}
