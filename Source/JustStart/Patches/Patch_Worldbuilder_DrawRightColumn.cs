using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
#if RIMWORLD_1_7
using System.Threading;
#endif

namespace JustStart
{
    /// <summary>With Worldbuilder's planet editor, shortens its right column by one row and puts the Just Start button under its Generate button.</summary>
    [HarmonyPatch]
    public static class Patch_Worldbuilder_DrawRightColumn
    {
        private const string PageType = "Worldbuilder.Page_CreateWorldParams_DoWindowContents_Patch";
        private const string FactionControlType = "Worldbuilder.FactionControl_Page_CreateWorldParams_DoWindowContents_Patch";
        // Worldbuilder's button gap and heights: 28 when Faction Control adds its button, otherwise 30.
        private const float ButtonGap = 5f;

        /// <summary>Set for the current GUI event when Worldbuilder drew the page; the DoWindowContents postfix clears it.</summary>
        public static bool DrewButton;

        private static Func<bool>? factionControlAvailable;
#if RIMWORLD_1_7
        private static AccessTools.FieldRef<Thread>? previewThread;
#endif

        public static bool Prepare() =>
            ModsConfig.IsActive("ferny.Worldbuilder") && AccessTools.TypeByName(PageType) is Type pageType && AccessTools.Method(pageType, "DrawRightColumn") != null;

        public static MethodBase TargetMethod()
        {
            Type pageType = AccessTools.TypeByName(PageType);

            MethodInfo? availableGetter = AccessTools.TypeByName(FactionControlType) is Type factionControl
                ? AccessTools.PropertyGetter(factionControl, "Available")
                : null;
            if (availableGetter != null)
                factionControlAvailable = AccessTools.MethodDelegate<Func<bool>>(availableGetter);

#if RIMWORLD_1_7
            FieldInfo? threadField = AccessTools.Field(pageType, "thread");
            if (threadField != null && threadField.FieldType == typeof(Thread))
                previewThread = AccessTools.StaticFieldRefAccess<Thread>(threadField);
#endif

            return AccessTools.Method(pageType, "DrawRightColumn");
        }

        public static void Prefix(ref Rect rect, out float __state)
        {
            __state = factionControlAvailable != null && factionControlAvailable() ? 28f : 30f;
            rect.height -= __state + ButtonGap;
        }

        public static void Postfix(Page_CreateWorldParams __0, Rect rect, float __state)
        {
            bool active = true;
#if RIMWORLD_1_7
            // Worldbuilder aborts a running preview thread in CanDoNext, which throws on 1.7.
            active = previewThread?.Invoke() is not { IsAlive: true };
#endif
            JustStartButton.Draw(__0, new Rect(rect.x, rect.yMax + ButtonGap, rect.width, __state), active);
            DrewButton = true;
        }
    }
}
