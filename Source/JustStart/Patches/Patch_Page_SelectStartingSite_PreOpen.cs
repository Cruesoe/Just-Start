using HarmonyLib;
using RimWorld;
using Verse;

namespace JustStart
{
    /// <summary>World generation closes the world settings page after adding this one, so PreOpen is skipped (hiding the world map) and the flow runs on the first GUI frame.</summary>
    [HarmonyPatch(typeof(Page_SelectStartingSite), "PreOpen")]
    public static class Patch_Page_SelectStartingSite_PreOpen
    {
        public static bool Prefix(Page_SelectStartingSite __instance)
        {
            JustStartGameStartHook.ForcedMap = JustStartGameStartHook.HasForcedMap(Find.Scenario);
            if (!JustStartGameStartHook.PendingAutoStart)
                return !JustStartGameStartHook.ForcedMap;

            JustStartGameStartHook.PendingAutoStart = false;
            JustStartGameStartHook.AutoStartPage = __instance;
            JustStartGameStartHook.FlowRan = false;
            return false;
        }
    }
}
