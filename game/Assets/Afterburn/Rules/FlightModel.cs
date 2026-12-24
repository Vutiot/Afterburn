namespace Afterburn.Rules
{
    /// <summary>
    /// The ways to fly. FlightModels tells which of them can be compared while playing. The first is the
    /// game's own; the others are experiments, and SixAxis and GripDrift keep the hover rule FR-1 while
    /// Rocket leaves it on purpose.
    /// </summary>
    public enum FlightModel
    {
        Hover,
        SixAxis,
        Rocket,
        GripDrift,
    }
}
