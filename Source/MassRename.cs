using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using RimWorld;
using UnityEngine;
using Verse;

namespace MassRename
{
    /// <summary>
    /// Adds the mass-rename comp to every humanlike race at startup (vanilla and modded),
    /// so no XML patches or Harmony are needed. Comps are rebuilt from defs on load,
    /// so this is safe to add to or remove from existing saves.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class MassRenameStartup
    {
        static MassRenameStartup()
        {
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                if (def.race == null || !def.race.Humanlike)
                    continue;
                if (def.comps == null)
                    def.comps = new List<CompProperties>();
                if (!def.comps.Any(c => c is CompProperties_MassRename))
                    def.comps.Add(new CompProperties_MassRename());
            }
        }
    }

    public class CompProperties_MassRename : CompProperties
    {
        public CompProperties_MassRename()
        {
            compClass = typeof(CompMassRename);
        }
    }

    [StaticConstructorOnStartup]
    public class CompMassRename : ThingComp
    {
        private static readonly Texture2D Icon =
            ContentFinder<Texture2D>.Get("UI/Buttons/Rename", reportFailure: false);

        private const int GroupKey = 0x4D52_4E4D; // arbitrary, shared by every pawn's gizmo so they merge

        public static List<Pawn> RenamableSelectedPawns()
        {
            return Find.Selector.SelectedPawns
                .Where(p => p.IsColonistPlayerControlled && p.Name is NameTriple)
                .ToList();
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!(parent is Pawn pawn) || !pawn.IsColonistPlayerControlled || !(pawn.Name is NameTriple))
                yield break;

            // Only useful when several colonists are selected; single renames use the vanilla dialog.
            if (Find.Selector.NumSelected < 2 || RenamableSelectedPawns().Count < 2)
                yield break;

            yield return new Command_Action
            {
                defaultLabel = "MassRename_GizmoLabel".Translate(),
                defaultDesc = "MassRename_GizmoDesc".Translate(),
                icon = Icon,
                groupKey = GroupKey,
                // Merged gizmos fire once, not once per selected pawn.
                alsoClickIfOtherInGroupClicked = false,
                action = () => Find.WindowStack.Add(new Dialog_MassRename(RenamableSelectedPawns())),
            };
        }
    }

    public class Dialog_MassRename : Window
    {
        private const int MaxNickLength = 16; // same limit as vanilla Dialog_NamePawn
        private const string FieldName = "MassRename_NickField";
        private const int PreviewCount = 3;

        private static readonly Regex NumberedNick = new Regex(@"^(.*\D)(\d+)$");

        // Remembered for the rest of the session so the checkbox keeps the last choice.
        private static bool numberLastTime;

        private readonly List<Pawn> pawns;
        private string nick;
        private bool numbered;
        private bool focused;

        public Dialog_MassRename(List<Pawn> pawns)
        {
            this.pawns = pawns;
            numbered = numberLastTime;
            Prefill();
            forcePause = true;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = true;
            closeOnAccept = false; // handled in DoWindowContents so Enter applies
        }

        public override Vector2 InitialSize => new Vector2(420f, 260f);

        /// <summary>Digits needed for the highest number we'll hand out.</summary>
        private int SuffixLength => pawns.Count.ToString().Length;

        private int BaseMaxLength => numbered ? MaxNickLength - SuffixLength : MaxNickLength;

        /// <summary>
        /// If every pawn already has the same nickname, prefill it. If they all share a
        /// numbered nickname like "Bob1", "Bob2", prefill "Bob" and tick numbering.
        /// </summary>
        private void Prefill()
        {
            nick = "";
            var nicks = new List<string>();
            foreach (Pawn p in pawns)
            {
                if (!(p.Name is NameTriple n) || !n.NickSet)
                    return;
                nicks.Add(n.Nick);
            }

            if (nicks.Distinct().Count() == 1)
            {
                nick = nicks[0];
                numbered = false;
                return;
            }

            var bases = nicks.Select(n => NumberedNick.Match(n)).ToList();
            if (bases.All(m => m.Success) && bases.Select(m => m.Groups[1].Value).Distinct().Count() == 1)
            {
                nick = bases[0].Groups[1].Value;
                numbered = true;
            }
        }

        private string BaseNick()
        {
            string trimmed = nick?.Trim() ?? "";
            if (trimmed.Length > BaseMaxLength)
                trimmed = trimmed.Substring(0, BaseMaxLength).TrimEnd();
            return trimmed;
        }

        private string NickFor(int index)
        {
            string b = BaseNick();
            if (b.NullOrEmpty())
                return null;
            return numbered ? b + (index + 1) : b;
        }

        public override void DoWindowContents(Rect inRect)
        {
            bool enterPressed = Event.current.type == EventType.KeyDown &&
                                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if (enterPressed)
                Event.current.Use();

            float y = inRect.y;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 35f),
                "MassRename_DialogTitle".Translate(pawns.Count));
            y += 38f;

            Text.Font = GameFont.Small;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "MassRename_DialogHint".Translate());
            GUI.color = Color.white;
            y += 30f;

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(inRect.x, y, 100f, 30f), "MassRename_Nickname".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.SetNextControlName(FieldName);
            CharacterCardUtility.DoNameInputRect(new Rect(inRect.x + 105f, y, inRect.width - 105f, 30f), ref nick, BaseMaxLength);
            if (!focused)
            {
                GUI.FocusControl(FieldName);
                focused = true;
            }
            y += 38f;

            Widgets.CheckboxLabeled(new Rect(inRect.x, y, inRect.width, 24f),
                "MassRename_Number".Translate(), ref numbered, placeCheckboxNearText: true);
            y += 30f;

            // Preview of the first few results, e.g. "Bob1, Bob2, Bob3, …"
            string first = NickFor(0);
            if (first != null)
            {
                var shown = Enumerable.Range(0, Mathf.Min(pawns.Count, PreviewCount)).Select(NickFor);
                string preview = string.Join(", ", shown) + (pawns.Count > PreviewCount ? ", …" : "");
                GUI.color = Color.gray;
                Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "MassRename_Preview".Translate(preview));
                GUI.color = Color.white;
            }

            float buttonWidth = (inRect.width - 10f) / 2f;
            Rect buttons = new Rect(inRect.x, inRect.yMax - 35f, inRect.width, 35f);
            if (Widgets.ButtonText(new Rect(buttons.x, buttons.y, buttonWidth, buttons.height), "CancelButton".Translate()))
                Close();
            if (Widgets.ButtonText(new Rect(buttons.xMax - buttonWidth, buttons.y, buttonWidth, buttons.height), "MassRename_Apply".Translate())
                || enterPressed)
            {
                Apply();
                Close();
            }
        }

        private void Apply()
        {
            numberLastTime = numbered;

            for (int i = 0; i < pawns.Count; i++)
            {
                if (pawns[i].Name is NameTriple old)
                    pawns[i].Name = new NameTriple(old.First, NickFor(i), old.Last);
            }

            string b = BaseNick();
            string msg = b.NullOrEmpty()
                ? "MassRename_Cleared".Translate(pawns.Count)
                : numbered
                    ? "MassRename_RenamedNumbered".Translate(pawns.Count, NickFor(0), NickFor(pawns.Count - 1))
                    : "MassRename_Renamed".Translate(pawns.Count, b);
            Messages.Message(msg, new LookTargets(pawns), MessageTypeDefOf.PositiveEvent, historical: false);
        }
    }
}
