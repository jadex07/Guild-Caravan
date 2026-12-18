namespace Game.Runtime
{
    public static class SceneNames
    {
        public const string Boot = "Boot";
        public const string Inn = "Inn";
        public const string WorldMap = "WorldMap";
        public const string City = "City";
        public const string Battle = "Battle";

        /// <summary>The map city that stands for the inn; arriving there offers the inn instead of a city.</summary>
        public const string HomeCity = "Han";
    }

    /// <summary>Decides which single navigation button the HUD shows. Pure logic so it can be unit tested.</summary>
    public static class SceneFlow
    {
        public static bool TryGetAction(string scene, string currentCity, bool caravanMoving, out string label, out string target)
        {
            label = null;
            target = null;
            switch (scene)
            {
                case SceneNames.Inn:
                    label = "Haritaya Çık";
                    target = SceneNames.WorldMap;
                    return true;
                case SceneNames.City:
                    label = "Haritaya Dön";
                    target = SceneNames.WorldMap;
                    return true;
                case SceneNames.WorldMap:
                    if (caravanMoving || string.IsNullOrEmpty(currentCity))
                        return false;
                    if (currentCity == SceneNames.HomeCity)
                    {
                        label = "Hana Gir";
                        target = SceneNames.Inn;
                    }
                    else
                    {
                        label = currentCity + " Şehrine Gir";
                        target = SceneNames.City;
                    }
                    return true;
                default:
                    return false;
            }
        }
    }
}
