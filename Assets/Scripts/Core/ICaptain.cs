namespace Lighthouse.Core
{
    /// <summary>
    /// Everything a captain may know when deciding. A struct, so we can add fields later
    /// (sensor readings and "am I lit?" in M4, panic in M5) without breaking existing captains.
    /// Positions are on the sea plane (x, z); heading uses the bearing convention (0 = north, clockwise).
    /// </summary>
    public readonly struct CaptainContext
    {
        public readonly float Time;          // physics clock, seconds
        public readonly float DeltaTime;     // time since the previous decision (the think interval)
        public readonly float X;
        public readonly float Z;
        public readonly float HeadingDeg;
        public readonly float ForwardSpeed;  // units/s along the bow, through the water (= over ground when there's no current)

        public CaptainContext(float time, float deltaTime, float x, float z, float headingDeg, float forwardSpeed)
        {
            Time = time;
            DeltaTime = deltaTime;
            X = x;
            Z = z;
            HeadingDeg = headingDeg;
            ForwardSpeed = forwardSpeed;
        }
    }

    /// <summary>
    /// "Something that steers a ship." The test captain (M2) and the AI captain (M5) implement this.
    /// The ship calls Decide about 10 times per second and holds the command in between.
    /// </summary>
    public interface ICaptain
    {
        ShipCommand Decide(in CaptainContext context);
    }
}
