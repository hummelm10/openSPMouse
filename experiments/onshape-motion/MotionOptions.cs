using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenSPMouse.OnshapeMotion;

public enum DragKind { None, Rotate, Pan }
public enum MouseDragButton { Right, Middle }

/// <summary>
/// Experimental mapping for Onshape's documented default Windows mouse controls.
/// It is deliberately separate from saved OpenSPMouse profiles until live testing.
/// </summary>
public sealed class MotionOptions
{
    public MouseDragButton RotateButton { get; set; } = MouseDragButton.Right;
    public MouseDragButton PanButton { get; set; } = MouseDragButton.Middle;
    public double DeadZone { get; set; } = 0.08;
    public double RotatePixelsPerSecond { get; set; } = 520;
    public double PanPixelsPerSecond { get; set; } = 480;
    public double WheelDetentsPerSecond { get; set; } = 5;
    public double RotateHorizontalSign { get; set; } = -1; // physical Rz
    public double RotateVerticalSign { get; set; } = 1; // physical Rx
    public double PanHorizontalSign { get; set; } = 1; // physical Tx
    public double PanVerticalSign { get; set; } = -1; // physical Tz
    public double ZoomSign { get; set; } = 1; // physical Ty

    public static MotionOptions Load(string? file)
    {
        var options = file is null ? new MotionOptions() :
            JsonSerializer.Deserialize<MotionOptions>(File.ReadAllText(file),
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    Converters = { new JsonStringEnumConverter() }
                }) ??
            throw new InvalidDataException("Motion configuration was empty.");
        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (!Enum.IsDefined(RotateButton) || !Enum.IsDefined(PanButton) ||
            RotateButton == PanButton)
            throw new InvalidDataException("Rotate and pan need different safe mouse buttons.");
        if (!double.IsFinite(DeadZone) || DeadZone < 0 || DeadZone >= 0.5)
            throw new InvalidDataException("DeadZone must be from 0 to less than 0.5.");
        CheckRate(RotatePixelsPerSecond, 20, 1000, nameof(RotatePixelsPerSecond));
        CheckRate(PanPixelsPerSecond, 20, 1000, nameof(PanPixelsPerSecond));
        CheckRate(WheelDetentsPerSecond, 0.2, 12, nameof(WheelDetentsPerSecond));
        foreach (var (value, name) in new[]
        {
            (RotateHorizontalSign, nameof(RotateHorizontalSign)),
            (RotateVerticalSign, nameof(RotateVerticalSign)),
            (PanHorizontalSign, nameof(PanHorizontalSign)),
            (PanVerticalSign, nameof(PanVerticalSign)),
            (ZoomSign, nameof(ZoomSign))
        })
            if (value is not (-1 or 1))
                throw new InvalidDataException(name + " must be -1 or 1.");
    }

    private static void CheckRate(double value, double min, double max, string name)
    {
        if (!double.IsFinite(value) || value < min || value > max)
            throw new InvalidDataException($"{name} must be between {min} and {max}.");
    }
}
