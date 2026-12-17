using OpenSPMouse.Core;

namespace OpenSPMouse.OnshapeMotion;

public interface IMouseGestureSink
{
    void BeginDrag(DragKind kind, MouseDragButton button);
    void Move(int dx, int dy);
    void Wheel(int delta);
    void ReleaseAll();
}

public enum MotionGateState
{
    NoFrame,
    TargetUnverified,
    PointerBlocked,
    StaleFrame,
    WaitingForRest,
    AtRest,
    Pan,
    Rotate,
    ZoomOnly
}

/// <summary>
/// Converts normalized cap frames to documented browser mouse gestures.
/// This cannot express simultaneous pan and rotation or the cap's roll axis.
/// The caller must independently verify the exact foreground Onshape tab.
/// </summary>
public sealed class MotionGestureEngine(IMouseGestureSink sink, MotionOptions options)
{
    public static readonly TimeSpan MaxFrameAge = TimeSpan.FromMilliseconds(120);
    private MotionFrame _frame = MotionFrame.Zero;
    private TimeSpan _frameAt = TimeSpan.MinValue;
    private TimeSpan _tickAt = TimeSpan.MinValue;
    private DragKind _drag;
    private bool _dragPressed;
    private bool _mustSeeRest;
    private double _fractionalX, _fractionalY, _fractionalWheel;

    public DragKind Drag => _drag;
    public bool RequiresRest => _mustSeeRest;
    public MotionGateState GateState { get; private set; } = MotionGateState.NoFrame;

    public void UpdateMotion(MotionFrame frame, TimeSpan now)
    {
        _frame = Valid(frame) ? frame : MotionFrame.Zero;
        _frameAt = now;
    }

    public void Tick(TimeSpan now, bool exactOnshapeTab, bool pointerAvailable)
    {
        if (!exactOnshapeTab || !pointerAvailable || _frameAt == TimeSpan.MinValue ||
            now < _frameAt || now - _frameAt > MaxFrameAge)
        {
            GateState = !exactOnshapeTab ? MotionGateState.TargetUnverified :
                !pointerAvailable ? MotionGateState.PointerBlocked :
                _frameAt == TimeSpan.MinValue ? MotionGateState.NoFrame :
                MotionGateState.StaleFrame;
            if (!AtRest(_frame)) _mustSeeRest = true;
            Stop();
            _tickAt = now;
            return;
        }

        // After focus or pointer ownership is lost, releasing the cap must
        // precede another synthetic drag. This lets the ordinary mouse win.
        if (_mustSeeRest)
        {
            if (AtRest(_frame)) _mustSeeRest = false;
            GateState = _mustSeeRest ? MotionGateState.WaitingForRest :
                MotionGateState.AtRest;
            Stop();
            _tickAt = now;
            return;
        }

        var dt = _tickAt == TimeSpan.MinValue || now <= _tickAt ? 0 :
            Math.Min((now - _tickAt).TotalSeconds, 0.05);
        _tickAt = now;
        var tx = Scale(_frame.Tx);
        var ty = Scale(_frame.Ty);
        var tz = Scale(_frame.Tz);
        var rx = Scale(_frame.Rx);
        var rz = Scale(_frame.Rz);
        var panEnergy = Math.Sqrt(tx * tx + tz * tz);
        var rotateEnergy = Math.Sqrt(rx * rx + rz * rz);
        var next = PickDrag(panEnergy, rotateEnergy);
        GateState = next == DragKind.Pan ? MotionGateState.Pan :
            next == DragKind.Rotate ? MotionGateState.Rotate :
            ty != 0 ? MotionGateState.ZoomOnly : MotionGateState.AtRest;
        if (next != _drag)
        {
            if (_dragPressed) sink.ReleaseAll();
            _dragPressed = false;
            _drag = next;
            _fractionalX = _fractionalY = 0;
        }

        if (next != DragKind.None && dt > 0)
        {
            var x = next == DragKind.Rotate
                ? rz * options.RotateHorizontalSign * options.RotatePixelsPerSecond * dt
                : tx * options.PanHorizontalSign * options.PanPixelsPerSecond * dt;
            var y = next == DragKind.Rotate
                ? rx * options.RotateVerticalSign * options.RotatePixelsPerSecond * dt
                : tz * options.PanVerticalSign * options.PanPixelsPerSecond * dt;
            _fractionalX += x;
            _fractionalY += y;
            var dx = (int)Math.Truncate(_fractionalX);
            var dy = (int)Math.Truncate(_fractionalY);
            _fractionalX -= dx;
            _fractionalY -= dy;
            if (dx != 0 || dy != 0)
            {
                if (!_dragPressed)
                {
                    sink.BeginDrag(next, next == DragKind.Rotate
                        ? options.RotateButton : options.PanButton);
                    _dragPressed = true;
                }
                sink.Move(dx, dy);
            }
        }

        // Wheel zoom can accompany either drag, unlike the two drag modes.
        _fractionalWheel += ty * options.ZoomSign * options.WheelDetentsPerSecond *
            dt * 120;
        var wheel = (int)Math.Truncate(_fractionalWheel);
        _fractionalWheel -= wheel;
        if (wheel != 0) sink.Wheel(wheel);
    }

    public void Stop()
    {
        if (_dragPressed) sink.ReleaseAll();
        _drag = DragKind.None;
        _dragPressed = false;
        _fractionalX = _fractionalY = _fractionalWheel = 0;
    }

    public void SuspendUntilRest()
    {
        _mustSeeRest = true;
        Stop();
    }

    private DragKind PickDrag(double pan, double rotate)
    {
        if (pan == 0 && rotate == 0) return DragKind.None;
        // A modest margin avoids rapid button changes on mixed physical motion.
        if (_drag == DragKind.Pan && pan >= rotate * 0.8) return DragKind.Pan;
        if (_drag == DragKind.Rotate && rotate >= pan * 0.8) return DragKind.Rotate;
        return rotate >= pan ? DragKind.Rotate : DragKind.Pan;
    }

    private double Scale(double value)
    {
        var magnitude = Math.Abs(value);
        if (magnitude <= options.DeadZone) return 0;
        return Math.CopySign(Math.Min((magnitude - options.DeadZone) /
            (1 - options.DeadZone), 1), value);
    }

    private bool AtRest(MotionFrame frame) =>
        Math.Abs(frame.Tx) <= options.DeadZone &&
        Math.Abs(frame.Ty) <= options.DeadZone &&
        Math.Abs(frame.Tz) <= options.DeadZone &&
        Math.Abs(frame.Rx) <= options.DeadZone &&
        Math.Abs(frame.Ry) <= options.DeadZone &&
        Math.Abs(frame.Rz) <= options.DeadZone;

    private static bool Valid(MotionFrame frame) =>
        double.IsFinite(frame.Tx) && double.IsFinite(frame.Ty) &&
        double.IsFinite(frame.Tz) && double.IsFinite(frame.Rx) &&
        double.IsFinite(frame.Ry) && double.IsFinite(frame.Rz) &&
        Math.Abs(frame.Tx) <= 1 && Math.Abs(frame.Ty) <= 1 &&
        Math.Abs(frame.Tz) <= 1 && Math.Abs(frame.Rx) <= 1 &&
        Math.Abs(frame.Ry) <= 1 && Math.Abs(frame.Rz) <= 1;
}
