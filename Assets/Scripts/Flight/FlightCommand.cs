namespace JetWars.Flight
{
    /// <summary>
    /// What the pilot wants during one physics step. The flight model only sees this, so a player,
    /// a test or later an AI can fly the same jet.
    /// </summary>
    public struct FlightCommand
    {
        /// <summary>Nose up (+1) / nose down (-1).</summary>
        public float Pitch;
        /// <summary>Bank right (+1) / left (-1).</summary>
        public float Roll;
        /// <summary>Yaw right (+1) / left (-1).</summary>
        public float Yaw;
        /// <summary>0..1</summary>
        public float Throttle;
        public bool Afterburner;
        public bool Airbrake;
        public bool Aim;
        /// <summary>Full roll: -1 left, +1 right, 0 none.</summary>
        public float RollManeuver;
    }
}
