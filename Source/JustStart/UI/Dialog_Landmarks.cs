using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace JustStart
{
    public class Dialog_Landmarks : Window
    {
        private enum Choice
        {
            Allowed,
            Avoid,
            Want,
        }

        private sealed class Row
        {
            public LandmarkDef? Landmark;
            public string Label = "";
            public string? Tooltip;
        }

        private const float RowHeight = 28f;
        private const float IconSize = 24f;
        private const float ChoiceWidth = 110f;

        private static readonly Color AvoidColor = new Color(1f, 0.45f, 0.4f);
        private static readonly Color WantColor = new Color(0.5f, 0.9f, 0.5f);

        private readonly JustStartSettings settings;
        private readonly List<Row> allRows;
        private readonly List<Row> shownRows = new List<Row>();
        private readonly QuickSearchWidget search = new QuickSearchWidget();
        private readonly string title;
        private readonly string description;
        private readonly string clearLabel;
        private readonly string[] choiceLabels;
        private Vector2 scroll;

        public Dialog_Landmarks(JustStartSettings settings)
        {
            this.settings = settings;
            title = "JustStart_SettingsLandmarksLabel".Translate();
            description = "JustStart_LandmarksDescription".Translate();
            clearLabel = "JustStart_ChecklistClear".Translate();
            choiceLabels = new[] { "JustStart_LandmarkAllowed".Translate().Resolve(), "JustStart_LandmarkAvoid".Translate().Resolve(), "JustStart_LandmarkWant".Translate().Resolve() };
            allRows = BuildRows();
            Refilter();
            doCloseButton = true;
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(520f, 700f);

        private static List<Row> BuildRows()
        {
            var rows = new List<Row>();
            var groups = DefDatabase<LandmarkDef>.AllDefs
                .Where(TileSelector.CanAppear)
                .GroupBy(l => l.category ?? "")
                .Select(g => (Label: CategoryLabel(g.Key), Landmarks: g.OrderBy(l => l.label).ToList()))
                .OrderBy(g => g.Label == OtherLabel ? 1 : 0)
                .ThenBy(g => g.Label);
            foreach (var group in groups)
            {
                rows.Add(new Row { Label = group.Label });
                foreach (LandmarkDef landmark in group.Landmarks)
                    rows.Add(new Row { Landmark = landmark, Label = landmark.LabelCap.Resolve(), Tooltip = landmark.description });
            }
            return rows;
        }

        private static string OtherLabel => "JustStart_LandmarkCategoryOther".Translate();

        private static string CategoryLabel(string category)
        {
            if (category.NullOrEmpty())
                return OtherLabel;
            return CategoryKeys.TryGetValue(category, out string? key) && key != null ? key.Translate().Resolve() : category.CapitalizeFirst();
        }

        private static readonly Dictionary<string, string> CategoryKeys = new Dictionary<string, string>
        {
            ["lake"] = "JustStart_LandmarkCategoryLake",
            ["coastal"] = "JustStart_LandmarkCategoryCoastal",
            ["mountain"] = "JustStart_LandmarkCategoryMountain",
            ["structure"] = "JustStart_LandmarkCategoryStructure",
        };

        // A category header shows while any of its landmarks match the search.
        private void Refilter()
        {
            shownRows.Clear();
            Row? header = null;
            foreach (Row row in allRows)
            {
                if (row.Landmark == null)
                {
                    header = row;
                    continue;
                }
                if (search.filter.Active && !search.filter.Matches(row.Label))
                    continue;
                if (header != null)
                {
                    shownRows.Add(header);
                    header = null;
                }
                shownRows.Add(row);
            }
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 35f), title);
            Text.Font = GameFont.Small;

            float descriptionHeight = Text.CalcHeight(description, inRect.width);
            Widgets.Label(new Rect(inRect.x, inRect.y + 38f, inRect.width, descriptionHeight), description);

            float controlsY = inRect.y + 42f + descriptionHeight;
            Rect clearRect = new Rect(inRect.xMax - 120f, controlsY, 120f, 30f);
            if (Widgets.ButtonText(clearRect, clearLabel, active: settings.avoidedLandmarks.Count + settings.wantedLandmarks.Count > 0))
            {
                settings.avoidedLandmarks.Clear();
                settings.wantedLandmarks.Clear();
            }
            search.OnGUI(new Rect(inRect.x, controlsY + (30f - QuickSearchWidget.WidgetHeight) / 2f, clearRect.x - inRect.x - 10f, QuickSearchWidget.WidgetHeight), Refilter);

            Rect outRect = new Rect(inRect.x, clearRect.yMax + 6f, inRect.width, inRect.height - (clearRect.yMax + 6f - inRect.y) - CloseButSize.y - 10f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, shownRows.Count * RowHeight);
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            for (int i = 0; i < shownRows.Count; i++)
            {
                Rect rowRect = new Rect(0f, i * RowHeight, viewRect.width, RowHeight);
                if (rowRect.yMax < scroll.y || rowRect.y > scroll.y + outRect.height)
                    continue;
                DrawRow(rowRect, shownRows[i], i);
            }
            Widgets.EndScrollView();
        }

        private void DrawRow(Rect rect, Row row, int index)
        {
            TextAnchor anchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleLeft;
            LandmarkDef? landmark = row.Landmark;
            if (landmark == null)
            {
                GUI.color = Color.gray;
                Widgets.Label(rect, row.Label);
                GUI.color = Color.white;
                Text.Anchor = anchor;
                return;
            }

            if (index % 2 == 1)
                Widgets.DrawLightHighlight(rect);
            Widgets.DrawHighlightIfMouseover(rect);
            Rect labelRect = new Rect(rect.x + IndentForIcon(rect, landmark), rect.y, rect.width - ChoiceWidth - IconSize - 12f, rect.height);
            Widgets.Label(labelRect, row.Label);

            Choice choice = ChoiceFor(landmark.defName);
            Rect choiceRect = new Rect(rect.xMax - ChoiceWidth, rect.y, ChoiceWidth, rect.height);
            GUI.color = choice == Choice.Avoid ? AvoidColor : choice == Choice.Want ? WantColor : Color.gray;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(choiceRect, choiceLabels[(int)choice]);
            GUI.color = Color.white;
            Text.Anchor = anchor;

            if (row.Tooltip != null)
                TooltipHandler.TipRegion(rect, row.Tooltip);
            if (Widgets.ButtonInvisible(rect))
                SetChoice(landmark.defName, (Choice)(((int)choice + 1) % 3));
        }

        private static float IndentForIcon(Rect rect, LandmarkDef landmark)
        {
            if (landmark.iconTexturePath.NullOrEmpty())
                return 4f;
            GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + (RowHeight - IconSize) / 2f, IconSize, IconSize), landmark.Texture);
            return IconSize + 10f;
        }

        private Choice ChoiceFor(string defName) =>
            settings.wantedLandmarks.Contains(defName) ? Choice.Want
            : settings.avoidedLandmarks.Contains(defName) ? Choice.Avoid
            : Choice.Allowed;

        private void SetChoice(string defName, Choice choice)
        {
            settings.avoidedLandmarks.Remove(defName);
            settings.wantedLandmarks.Remove(defName);
            if (choice == Choice.Avoid)
                settings.avoidedLandmarks.Add(defName);
            else if (choice == Choice.Want)
                settings.wantedLandmarks.Add(defName);
        }
    }
}
