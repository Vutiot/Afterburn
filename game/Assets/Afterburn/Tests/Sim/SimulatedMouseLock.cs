using Afterburn.Client;

namespace Afterburn.Sim.Tests
{
    /// <summary>A test run has no window that could capture the mouse.</summary>
    internal sealed class SimulatedMouseLock : MouseLock
    {
        public override bool On { get; set; }
    }
}
