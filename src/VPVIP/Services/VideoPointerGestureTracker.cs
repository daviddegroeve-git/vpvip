using System.Windows;

namespace VPVIP.Services;

/// <summary>
/// Distinguishes a stationary click from a drag gesture across a drag threshold.
/// </summary>
public sealed class VideoPointerGestureTracker
{
    private readonly double _minDragX;
    private readonly double _minDragY;
    private Point _pressPoint;
    private bool _isPressed;
    private bool _hasDragged;

    public VideoPointerGestureTracker(double minDragX, double minDragY)
    {
        _minDragX = minDragX;
        _minDragY = minDragY;
    }

    public void BeginPress(Point position)
    {
        _pressPoint = position;
        _isPressed = true;
        _hasDragged = false;
    }

    public bool ShouldStartDrag(Point currentPosition)
    {
        if (!_isPressed || _hasDragged)
            return false;

        if (Math.Abs(currentPosition.X - _pressPoint.X) >= _minDragX ||
            Math.Abs(currentPosition.Y - _pressPoint.Y) >= _minDragY)
        {
            _hasDragged = true;
            return true;
        }

        return false;
    }

    public bool CompleteClick()
    {
        bool shouldClick = _isPressed && !_hasDragged;
        Cancel();
        return shouldClick;
    }

    public void Cancel()
    {
        _isPressed = false;
        _hasDragged = false;
    }

    public static bool CompleteClickAndRelease(VideoPointerGestureTracker tracker, Action releaseCapture)
    {
        bool shouldClick = tracker.CompleteClick();
        releaseCapture();
        return shouldClick;
    }
}
