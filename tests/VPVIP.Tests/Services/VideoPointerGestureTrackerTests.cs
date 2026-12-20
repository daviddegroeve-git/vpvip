using System.Windows;
using VPVIP.Services;

namespace VPVIP.Tests.Services;

public class VideoPointerGestureTrackerTests
{
    [Fact]
    public void CompleteClick_ReturnsTrue_WhenMovedWithinThreshold()
    {
        var tracker = new VideoPointerGestureTracker(4, 4);
        tracker.BeginPress(new Point(100, 100));

        Assert.False(tracker.ShouldStartDrag(new Point(102, 103)));
        Assert.True(tracker.CompleteClick());
        Assert.False(tracker.CompleteClick());
    }

    [Fact]
    public void ShouldStartDrag_ReturnsTrueOnce_AndSuppressesClick_WhenMovedPastThreshold()
    {
        var tracker = new VideoPointerGestureTracker(4, 4);
        tracker.BeginPress(new Point(100, 100));

        Assert.True(tracker.ShouldStartDrag(new Point(110, 100)));
        Assert.False(tracker.ShouldStartDrag(new Point(120, 100)));
        Assert.False(tracker.CompleteClick());
    }

    [Fact]
    public void Cancel_ResetsActivePress_SoSubsequentReleaseDoesNotClick()
    {
        var tracker = new VideoPointerGestureTracker(4, 4);
        tracker.BeginPress(new Point(50, 50));
        tracker.Cancel();

        Assert.False(tracker.ShouldStartDrag(new Point(80, 80)));
        Assert.False(tracker.CompleteClick());
    }

    [Fact]
    public void CompleteClickBeforeRelease_Succeeds_WhenReleaseTriggersSynchronousCancel()
    {
        var tracker = new VideoPointerGestureTracker(4, 4);
        tracker.BeginPress(new Point(100, 100));

        bool clicked = VideoPointerGestureTracker.CompleteClickAndRelease(
            tracker,
            releaseCapture: () => tracker.Cancel());

        Assert.True(clicked);
    }
}
