using OpenSPMouse.Core.Display;

namespace OpenSPMouse.Core.Profiles;

/// <summary>Display-only settings; application motion and button profiles remain independent.</summary>
public sealed class LcdAppletPreferences
{
    public string PictureFolder { get; set; } = string.Empty;
    public int PictureIntervalSeconds { get; set; } = 15;
    public bool PictureShuffle { get; set; }
    public bool PictureFill { get; set; }
    public int IdleAfterSeconds { get; set; } = 300;
    public LcdAppletPage IdleApplet { get; set; } = LcdAppletPage.PictureViewer;
    public bool Use24HourClock { get; set; } = true;
    public bool ClockShowDate { get; set; } = true;
    public int ShiftIntervalSeconds { get; set; } = 60;

    public void Validate()
    {
        if (PictureFolder is null || PictureFolder.Length > 4096)
            throw new InvalidDataException("The picture folder path is invalid.");
        if (PictureIntervalSeconds is < 2 or > 3600)
            throw new InvalidDataException("Picture interval must be between 2 and 3600 seconds.");
        if (IdleAfterSeconds is < 0 or > 86400)
            throw new InvalidDataException("LCD idle delay must be between 0 and 86400 seconds.");
        if (IdleApplet is not (LcdAppletPage.PictureViewer or LcdAppletPage.Clock))
            throw new InvalidDataException("LCD idle applet must be Picture Viewer or Clock.");
        if (ShiftIntervalSeconds is < 10 or > 3600)
            throw new InvalidDataException("LCD shift interval must be between 10 and 3600 seconds.");
    }
}
