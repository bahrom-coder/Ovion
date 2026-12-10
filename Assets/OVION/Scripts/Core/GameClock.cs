using UnityEngine;

namespace Ovion
{
    /// <summary>Time source abstraction so cooldown logic can be unit tested deterministically.</summary>
    public interface IClock
    {
        double Now { get; }
    }

    public sealed class UnityClock : IClock
    {
        public static readonly UnityClock Instance = new UnityClock();
        public double Now => Time.timeAsDouble;
    }

    public sealed class ManualClock : IClock
    {
        public double Now { get; set; }
        public void Advance(double seconds) => Now += seconds;
    }
}
