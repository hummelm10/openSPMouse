namespace OpenSPMouse.Core;

/// <summary>Physical HID button transition. Key numbers are one-based.</summary>
public readonly record struct ButtonEvent(int Key, bool Down);
