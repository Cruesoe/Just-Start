namespace JustStart
{
    /// <summary>The starting site settings, in the order a tile is checked against them.</summary>
    public enum SiteFilter
    {
        ExtremeBiome,
        Biome,
        Terrain,
        Temperature,
        River,
        Road,
        AvoidedLandmark,
        WantedLandmark,
        Coast,
        GrowingPeriod,
        HostileSettlements,
    }
}
