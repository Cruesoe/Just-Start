using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace JustStart
{
    /// <summary>Adds the Just Start button beside Generate, unless Worldbuilder's planet editor drew the page and placed it already.</summary>
    [HarmonyPatch(typeof(Page_CreateWorldParams), "DoWindowContents")]
    public static class Patch_Page_CreateWorldParams_DoWindowContents
    {
        private static readonly AccessTools.FieldRef<Vector2> BottomButSizeRef =
            AccessTools.StaticFieldRefAccess<Vector2>(AccessTools.Field(typeof(Page), "BottomButSize"));

        public static void Postfix(Page_CreateWorldParams __instance, Rect rect)
        {
            if (Patch_Worldbuilder_DrawRightColumn.DrewButton)
            {
                Patch_Worldbuilder_DrawRightColumn.DrewButton = false;
                return;
            }

            Vector2 bottomButSize = BottomButSizeRef();
            float generateButtonY = rect.y + rect.height - Page.BottomButHeight;
            JustStartButton.Draw(__instance, new Rect(rect.xMax - 2f * bottomButSize.x - 17f, generateButtonY, bottomButSize.x, bottomButSize.y));
        }
    }
}
