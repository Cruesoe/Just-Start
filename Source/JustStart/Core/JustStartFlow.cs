using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace JustStart
{
    public static class JustStartFlow
    {
        private const int MaxLandmarksNamed = 5;

        public static bool Running { get; private set; }

        public static void Run(Action onFailure) => Guarded(() => RunInner(onFailure));

        private static void Guarded(Action action)
        {
            Running = true;
            try
            {
                action();
            }
            finally
            {
                Running = false;
            }
        }

        private static void RunInner(Action onFailure)
        {
            // Forced-map scenarios already chose their tile and map generator during world generation.
            if (!JustStartGameStartHook.HasForcedMap(Find.Scenario))
            {
                TileSearch search = TileSelector.FindTile(useWantedLandmarks: true);
                if (!search.Found)
                {
                    if (WantsLandmarks())
                    {
                        TileSearch fallback = TileSelector.FindTile(useWantedLandmarks: false);
                        if (fallback.Found)
                        {
                            AskToStartWithoutLandmarks(fallback.Tile, onFailure);
                            return;
                        }
                        search = fallback;
                    }
                    Fail(NoValidTileMessage(search), onFailure);
                    return;
                }
                Find.GameInitData.startingTile = search.Tile;
            }
            StartOnChosenTile(onFailure);
        }

        private static void StartOnChosenTile(Action onFailure)
        {
            if (!Find.GameInitData.startingTile.Valid)
            {
                Fail("JustStart_ErrorNoValidTile".Translate(), onFailure);
                return;
            }

            if (ModsConfig.IdeologyActive)
            {
                IdeologyGenerator.ApplyMode(JustStartMod.Settings.defaultIdeologyMode);
                // Sets startingPawnCount and generates the scenario's starting pawns; without Ideology, world generation already did this.
                Find.Scenario.PostIdeoChosen();
            }

            if (Find.GameInitData.startingPawnCount < 1)
            {
                Fail("JustStart_ErrorNoStartingPawns".Translate(), onFailure);
                return;
            }

            StartingXenotype.RegisterAppliedCustomXenotypes();
            PageUtility.InitGameStart();
        }

        private static bool WantsLandmarks() =>
            ModsConfig.OdysseyActive && JustStartMod.Settings.wantedLandmarks.Any(n => DefDatabase<LandmarkDef>.GetNamedSilentFail(n) != null);

        private static void AskToStartWithoutLandmarks(PlanetTile tile, Action onFailure)
        {
            string message = "JustStart_WantedLandmarkNotFound".Translate(WantedLandmarkList()).Resolve();
            Find.WindowStack.Add(new Dialog_MessageBox(message,
                "JustStart_StartAnyway".Translate(), () => Guarded(() =>
                {
                    Find.GameInitData.startingTile = tile;
                    StartOnChosenTile(onFailure);
                }),
                "JustStart_GoBack".Translate(), onFailure, cancelAction: onFailure));
        }

        private static string WantedLandmarkList()
        {
            List<string> labels = JustStartMod.Settings.wantedLandmarks
                .Select(n => DefDatabase<LandmarkDef>.GetNamedSilentFail(n))
                .Where(l => l != null)
                .Select(l => l!.LabelCap.Resolve())
                .OrderBy(l => l)
                .ToList();
            if (labels.Count <= MaxLandmarksNamed)
                return labels.ToCommaList(useAnd: false);
            return "JustStart_AndMore".Translate(labels.Take(MaxLandmarksNamed).ToCommaList(), labels.Count - MaxLandmarksNamed).Resolve();
        }

        private static string NoValidTileMessage(TileSearch search)
        {
            var lines = new List<string>();
            foreach (SiteFilter filter in Enum.GetValues(typeof(SiteFilter)))
            {
                int count = search.RuledOut[(int)filter];
                if (count > 0)
                    lines.Add("JustStart_ErrorRuledOutLine".Translate(FilterLabel(filter), count).Resolve());
            }
            string reason = lines.Count > 0
                ? "JustStart_ErrorRuledOutBy".Translate().Resolve() + "\n" + lines.ToLineList("  - ")
                : "JustStart_ErrorNoSettleableTile".Translate().Resolve();
            return "JustStart_ErrorNoValidTile".Translate() + "\n\n" + reason;
        }

        private static string FilterLabel(SiteFilter filter) => (filter switch
        {
            SiteFilter.ExtremeBiome => "JustStart_SettingsExcludeExtremeLabel",
            SiteFilter.Biome => "JustStart_SettingsBiomesLabel",
            SiteFilter.Terrain => "JustStart_SettingsTerrainLabel",
            SiteFilter.Temperature => "JustStart_SettingsTemperatureLabel",
            SiteFilter.River => "JustStart_SettingsFeatureRiver",
            SiteFilter.Road => "JustStart_SettingsFeatureRoad",
            SiteFilter.AvoidedLandmark => "JustStart_FilterAvoidedLandmarks",
            SiteFilter.WantedLandmark => "JustStart_FilterWantedLandmarks",
            SiteFilter.Coast => "JustStart_SettingsFeatureCoast",
            SiteFilter.GrowingPeriod => "JustStart_SettingsGrowingLabel",
            _ => "JustStart_SettingsHostileLabel",
        }).Translate().Resolve();

        private static void Fail(string message, Action onFailure)
        {
            onFailure();
            Find.WindowStack.Add(new Dialog_MessageBox(message + "\n\n" + "JustStart_ErrorAdjustWorld".Translate()));
        }
    }
}
