using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace JustStart
{
    /// <summary>Runs the same world generation as Generate, then the Page_SelectStartingSite patches run JustStartFlow instead of showing that page.</summary>
    public static class JustStartButton
    {
        private static readonly MethodInfo CanDoNextMethod = AccessTools.Method(typeof(Page_CreateWorldParams), "CanDoNext");

        private static string? label;
        private static string? tooltip;
        private static string? waitTooltip;

        public static void Draw(Page_CreateWorldParams page, Rect rect, bool active = true)
        {
            label ??= "JustStart_ButtonJustStart".Translate();
            tooltip ??= "JustStart_ButtonJustStartTooltip".Translate();

            Color oldColor = GUI.color;
            if (!active)
                GUI.color = Color.gray;
            bool clicked = Widgets.ButtonText(rect, label, active: active);
            GUI.color = oldColor;

            if (clicked)
            {
                // Right-click opens the mod settings instead.
                if (Event.current.button == 1)
                    Find.WindowStack.Add(new Dialog_ModSettings(JustStartMod.Instance));
                else
                    Run(page);
            }

            if (active)
                TooltipHandler.TipRegion(rect, tooltip);
            else
                TooltipHandler.TipRegion(rect, waitTooltip ??= "JustStart_ButtonJustStartWaitForPreview".Translate());
        }

        private static void Run(Page_CreateWorldParams page)
        {
            StartingXenotype.PrepareRun();
            StartingPawnFilters.PrepareRun();
            JustStartGameStartHook.InvokingFromButton = true;
            JustStartGameStartHook.PendingAutoStart = true;
            try
            {
                CanDoNextMethod.Invoke(page, null);
            }
            finally
            {
                JustStartGameStartHook.InvokingFromButton = false;
            }
            // CanDoNext returns false either way; only a queued world generation keeps the flag armed.
            if (!LongEventHandler.AnyEventNowOrWaiting)
                JustStartGameStartHook.PendingAutoStart = false;
        }
    }
}
