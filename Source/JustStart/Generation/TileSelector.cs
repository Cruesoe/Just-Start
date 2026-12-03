using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace JustStart
{
    /// <summary>Picks the starting tile as vanilla's "Select random site" does (TileFinder.RandomStartingTile), filtered by the starting site settings.</summary>
    public static class TileSelector
    {
        public const int MaxGrowingDays = 60;

        public const int MaxHostileDistance = 30;

        public const float MinTemperature = -50f;

        public const float MaxTemperature = 50f;

        private const int DaysPerTwelfth = 5;

        // Plant.MinOptimalGrowthTemperature and MaxOptimalGrowthTemperature, as the world tab's growing period uses.
        private const float MinGrowingTemperature = 6f;
        private const float MaxGrowingTemperature = 42f;

        /// <param name="useWantedLandmarks">False ignores the wanted landmarks, for starting anyway when no site has one.</param>
        public static TileSearch FindTile(bool useWantedLandmarks)
        {
            var search = new TileSearch();
            JustStartSettings settings = JustStartMod.Settings;
            WorldGrid grid = Find.WorldGrid;
            PlanetLayer surface = grid.Surface;
            SimpleCurve? temperatureCurve = Faction.OfPlayer.def.minSettlementTemperatureChanceCurve;
            HashSet<BiomeDef> excludedBiomes = ExcludedBiomes(settings);
            HashSet<LandmarkDef> avoidedLandmarks = Landmarks(settings.avoidedLandmarks);
            HashSet<LandmarkDef> wantedLandmarks = useWantedLandmarks ? Landmarks(settings.wantedLandmarks) : new HashSet<LandmarkDef>();

            var tiles = new List<PlanetTile>();
            var weights = new List<float>();
            float total = 0f;
            for (int i = 0; i < grid.TilesCount; i++)
            {
                var tile = new PlanetTile(i, surface);
                Tile data = grid[tile];
                BiomeDef biome = data.PrimaryBiome;
                if (!CanStartIn(biome) || data.hilliness == Hilliness.Impassable)
                    continue;

                float weight = biome.settlementSelectionWeight;
                if (temperatureCurve != null)
                    weight *= temperatureCurve.Evaluate(GenTemperature.MinTemperatureAtTile(tile));
                if (weight <= 0f)
                    continue;

                SiteFilter? failed = excludedBiomes.Contains(biome) ? SiteFilter.Biome
                    : QuickFilterFailed(data, biome, settings, avoidedLandmarks, wantedLandmarks);
                if (failed != null)
                {
                    search.RuledOut[(int)failed.Value]++;
                    continue;
                }

                tiles.Add(tile);
                weights.Add(weight);
                total += weight;
            }

            List<PlanetTile> hostileSettlements = HostileSettlementTiles(surface, settings.minHostileDistance);

            // Weighted draws; vanilla's settlement check and the slower filters run only on the drawn tile.
            while (tiles.Count > 0)
            {
                int index = WeightedIndex(weights, total);
                PlanetTile tile = tiles[index];
                if (TileFinder.IsValidTileForNewSettlement(tile))
                {
                    SiteFilter? failed = SlowFilterFailed(tile, settings, hostileSettlements);
                    if (failed == null)
                    {
                        search.Tile = tile;
                        return search;
                    }
                    search.RuledOut[(int)failed.Value]++;
                }
                total -= weights[index];
                int last = tiles.Count - 1;
                tiles[index] = tiles[last];
                weights[index] = weights[last];
                tiles.RemoveAt(last);
                weights.RemoveAt(last);
            }

            return search;
        }

        /// <summary>Biomes world generation places and vanilla's "Select random site" allows.</summary>
        public static bool CanStartIn(BiomeDef biome) => biome.generatesNaturally && biome.canBuildBase && biome.implemented && biome.canAutoChoose;

        private static HashSet<BiomeDef> ExcludedBiomes(JustStartSettings settings)
        {
            var result = new HashSet<BiomeDef>();
            foreach (string name in settings.excludedBiomes)
            {
                if (DefDatabase<BiomeDef>.GetNamedSilentFail(name) is BiomeDef biome)
                    result.Add(biome);
            }
            return result;
        }

        /// <summary>Landmarks world generation can place.</summary>
        public static bool CanAppear(LandmarkDef landmark) => landmark.commonality > 0f && landmark.EverValid();

        private static HashSet<LandmarkDef> Landmarks(List<string> names)
        {
            var result = new HashSet<LandmarkDef>();
            if (!ModsConfig.OdysseyActive)
                return result;
            foreach (string name in names)
            {
                if (DefDatabase<LandmarkDef>.GetNamedSilentFail(name) is LandmarkDef landmark)
                    result.Add(landmark);
            }
            return result;
        }

        public static bool LimitsTemperature(FloatRange range) => range.min > MinTemperature || range.max < MaxTemperature;

        public static bool IsExtreme(BiomeDef biome) => !biome.settleWarning.NullOrEmpty();

        private static SiteFilter? QuickFilterFailed(Tile data, BiomeDef biome, JustStartSettings settings,
            HashSet<LandmarkDef> avoidedLandmarks, HashSet<LandmarkDef> wantedLandmarks)
        {
            if (settings.excludeExtremeBiomes && IsExtreme(biome))
                return SiteFilter.ExtremeBiome;
            if (!HillinessAllowed(data.hilliness, settings))
                return SiteFilter.Terrain;
            if (LimitsTemperature(settings.temperatureRange) && !settings.temperatureRange.Includes(data.temperature))
                return SiteFilter.Temperature;
            if (settings.requireRiver && (data as SurfaceTile)?.Rivers.NullOrEmpty() != false)
                return SiteFilter.River;
            if (settings.requireRoad && (data as SurfaceTile)?.Roads.NullOrEmpty() != false)
                return SiteFilter.Road;
            if (avoidedLandmarks.Count > 0 || wantedLandmarks.Count > 0)
            {
                LandmarkDef? landmark = data.Landmark?.def;
                if (landmark != null && avoidedLandmarks.Contains(landmark))
                    return SiteFilter.AvoidedLandmark;
                if (wantedLandmarks.Count > 0 && (landmark == null || !wantedLandmarks.Contains(landmark)))
                    return SiteFilter.WantedLandmark;
            }
            return null;
        }

        private static SiteFilter? SlowFilterFailed(PlanetTile tile, JustStartSettings settings, List<PlanetTile> hostileSettlements)
        {
            if (settings.requireCoast && Find.World.CoastDirectionAt(tile) == Rot4.Invalid)
                return SiteFilter.Coast;
            if (settings.minGrowingDays > 0 && GrowingDays(tile) < settings.minGrowingDays)
                return SiteFilter.GrowingPeriod;
            foreach (PlanetTile settlement in hostileSettlements)
            {
                if (Find.WorldGrid.ApproxDistanceInTiles(tile, settlement) < settings.minHostileDistance)
                    return SiteFilter.HostileSettlements;
            }
            return null;
        }

        private static bool HillinessAllowed(Hilliness hilliness, JustStartSettings settings)
        {
            switch (hilliness)
            {
                case Hilliness.Flat:
                    return settings.allowFlat;
                case Hilliness.SmallHills:
                    return settings.allowSmallHills;
                case Hilliness.LargeHills:
                    return settings.allowLargeHills;
                case Hilliness.Mountainous:
                    return settings.allowMountainous;
                default:
                    return true;
            }
        }

        /// <summary>Days a year warm enough for outdoor growing, counted as the world tab's growing period does.</summary>
        private static int GrowingDays(PlanetTile tile) =>
            GenTemperature.TwelfthsInAverageTemperatureRange(tile, MinGrowingTemperature, MaxGrowingTemperature).Count * DaysPerTwelfth;

        private static List<PlanetTile> HostileSettlementTiles(PlanetLayer surface, int minDistance)
        {
            var result = new List<PlanetTile>();
            if (minDistance <= 0)
                return result;
            foreach (Settlement settlement in Find.WorldObjects.Settlements)
            {
                if (settlement.Faction != null && settlement.Faction != Faction.OfPlayer && settlement.Faction.HostileTo(Faction.OfPlayer)
                    && settlement.Tile.Layer == surface)
                    result.Add(settlement.Tile);
            }
            return result;
        }

        private static int WeightedIndex(List<float> weights, float total)
        {
            float roll = Rand.Value * total;
            for (int i = 0; i < weights.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0f)
                    return i;
            }
            return weights.Count - 1;
        }
    }
}
