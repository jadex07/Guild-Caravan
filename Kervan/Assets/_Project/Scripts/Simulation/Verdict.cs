namespace Game.Simulation
{
    /// <summary>
    /// The win / lose rules. Won: the Leader Knight brings every good of the guild's Great Order to the inn at once.
    /// Lost: the Leader Knight falls, every wagon is lost, or the Blood Moon deadline of a carried quest runs out.
    /// </summary>
    /// <remarks>Big-O: LoseReason — O(1); Won — O(o·n) for o goods ordered and n on board.</remarks>
    public static class Verdict
    {
        /// <summary>Cargo wagons a run starts with; fleeing an ambush leaves one behind, the market sells more.</summary>
        public const int StartCargo = 3;
        public const int MaxCargo = 6;
        /// <summary>Weight one wagon carries.</summary>
        public const int WagonLoad = 4;

        /// <summary>Why the run is lost, or null while it goes on. A <paramref name="deadline"/> of 0 means none.</summary>
        public static string LoseReason(bool leaderAlive, int cargo, float travelled, int deadline)
        {
            if (!leaderAlive)
                return "Lider Şövalye düştü.";
            if (cargo <= 0)
                return "Tüm yük vagonları yolda kayboldu.";
            if (deadline > 0 && travelled > deadline)
                return "Kanlı Ay doğdu, elçi zamanında yetişemedi.";
            return null;
        }

        /// <summary>True when everything on the <paramref name="order"/> is on board together, with a wagon to carry it.</summary>
        public static bool Won(GuildMarketBoard bag, string[] order, int cargo)
        {
            if (cargo <= 0 || order.Length == 0)
                return false;
            foreach (string good in order)
                if (!bag.Has(good))
                    return false;
            return true;
        }
    }
}
