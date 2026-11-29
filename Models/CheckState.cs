namespace ModernBetaPositioningSystem.Models;

public readonly record struct CheckState(bool IsInside, bool IsApproaching, bool DidLeave);
