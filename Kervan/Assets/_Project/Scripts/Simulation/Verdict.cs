namespace Game.Simulation
{
    /// <summary>
    /// The GDD's win / lose rules. Won: the Leader Knight brings a royal envoy home with at least one cargo wagon left.
    /// Lost: the Leader Knight falls, every wagon is lost to ambushes, or the Blood Moon deadline runs out.
    /// </summary>
    /// <remarks>Big-O: O(1).</remarks>
    public static class Verdict
    {
        /// <summary>Cargo wagons a quest sets out with; fleeing an ambush leaves one behind.</summary>
        public const int StartCargo = 3;

        /// <summary>Why the run is lost, or null while it goes on. A <paramref name="deadline"/> of 0 means none.</summary>
        public static string LoseReason(bool leaderAlive, int cargo, float travelled, int deadline)
        {
            if (!leaderAlive)
                return "Lider Şövalye düştü.";
            if (cargo <= 0)
                return "Tüm yük vagonları pusularda kayboldu.";
            if (deadline > 0 && travelled > deadline)
                return "Kanlı Ay doğdu, elçi zamanında yetişemedi.";
            return null;
        }

        /// <summary>True when delivering <paramref name="quest"/> wins the run.</summary>
        public static bool Won(Quest quest, int cargo) => quest != null && quest.Vip && cargo > 0;
    }
}
