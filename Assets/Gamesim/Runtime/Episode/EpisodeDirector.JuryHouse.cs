using System.Linq;
using Gamesim.Presentation;
using Gamesim.Simulation;

namespace Gamesim.Episode
{
    /// <summary>
    /// The jury house (ENDGAME-PLAN F4): the jurors as the player can know them, read by
    /// <see cref="JuryHouseRead"/>. A view over the station's own panel, as the comparison is: a
    /// free tile opens it in the window at three, and a row after the questioning's and the
    /// speech's own controls opens it at the Final 2, so neither the opening focus nor any
    /// pinned caption moves. It commits nothing. Over the station's panel its one way out is the way
    /// back to that panel at the top left (<see cref="JuryHouseBackCaption"/>); over the house, from
    /// the strip, it is the panel's own Close - the "Leave the jury house" row that did both went.
    ///
    /// <para>The mockup pass (MOCKUP-PASS-PLAN M12, mockup 56) makes it a dashboard: the stage's
    /// whole width with the station band naming the screen, compact cards for the jurors, the
    /// jury as a 2D tableau of callouts in their own recorded words (decisions 40 C and 41 A),
    /// and beside it the season's highlights and what the jury values.</para>
    ///
    /// <para>On one page it all scrolled, at twice the frame's height for a jury of eight
    /// (UI-UX-PASS-PLAN E1), so it is two views under the one head, turned by a row of pills and each
    /// a page: the jurors, a card each, which it opens on; and the jury lounge, the tableau with its
    /// two cards. A jury of eight or more shows a row of cards at a time, with a pager. Of what the
    /// one page said only the highlights give way: a full lounge shows four or five of six, and how
    /// many more there are. Neither view nor pager is saved.</para>
    ///
    /// <para>A third door is the objectives card's jury strip (the owner's decision 42, MOCKUP-PASS
    /// M14). The strip is chrome, drawn in free roam with no station panel under it, so the view it
    /// opens has a panel flag of its own, as the notebook has: it is a panel by
    /// <see cref="IsPanelOpen"/>'s reckoning, the house pauses under it, and leaving it goes back
    /// to the house. Its caption is its own, never a second 'The jury house'.</para>
    ///
    /// <para>The final case, its lock and the theme's weight at the vote are the plan's F4b, built on
    /// schema 21 (EpisodeDirector.FinalCase.cs); its door sits beside this one.</para>
    /// </summary>
    public sealed partial class EpisodeDirector
    {
        public const string JuryHouseCaption = "The jury house";
        /// <summary>The way back to the questioning, from the jury house opened over it at the Final 2.</summary>
        public static readonly string BackToQuestioningCaption = WayOut.BackTo("the questioning");
        /// <summary>The way back to the speeches, from the jury house opened over them at the Final 2.</summary>
        public static readonly string BackToSpeechesCaption = WayOut.BackTo("the speeches");

        /// <summary>
        /// Where the jury house opened over the station's panel goes back to, by that panel: the
        /// window at three, the questioning or the speeches at the Final 2.
        /// </summary>
        public static string JuryHouseBackCaption(EpisodeState state) =>
            state != null && state.phase == EpisodePhase.JuryQuestioning ? BackToQuestioningCaption
            : state != null && state.phase == EpisodePhase.FinalSpeeches ? BackToSpeechesCaption
            : BackToPreparationCaption;
        /// <summary>The jury strip's door. Words of its own: the tile and the Final 2's row carry <see cref="JuryHouseCaption"/>.</summary>
        public const string JuryStripCaption = "Jury house";

        /// <summary>The screen's name: the station band's title while it is open. The head under the band says the jury's size, not the name again.</summary>
        private const string JuryHouseTitle = "THE JURY HOUSE";

        /// <summary>The most highlights the lounge's card shows before "and n more"; fewer where the page has not the room.</summary>
        private const int JuryHighlightsShown = 6;

        /// <summary>Whether the jury house is open over the station's panel. View state.</summary>
        private bool juryHouseOpen;

        /// <summary>Whether the jury house is open over the house itself, from the jury strip: a panel of its own. View state.</summary>
        private bool juryHouseOverHouse;

        /// <summary>Whether the lounge is the view showing. The jury house opens on the jurors' cards. View state.</summary>
        private bool juryLounge;

        /// <summary>Which row of the jurors' cards is showing, for a jury that takes more than one. View state.</summary>
        private int jurorRow;

        /// <summary>The view the jury house opens on: the jurors, from the first.</summary>
        private void ForgetTheJuryView() { juryLounge = false; jurorRow = 0; }

        /// <summary>Turns the jury house to its lounge, or back to the jurors where they were left. Commits nothing.</summary>
        private void ShowTheJuryLounge(bool lounge)
        {
            juryLounge = lounge;
            Render();
        }

        /// <summary>Turns the jurors' cards to a row. Commits nothing.</summary>
        private void TurnTheJurors(int row)
        {
            jurorRow = row;
            Render();
        }

        /// <summary>Whether the jury house is open, from any of its doors. A read for tests.</summary>
        public bool InJuryHouse => juryHouseOpen || juryHouseOverHouse;

        /// <summary>Whether the jury house is open over the house, from the strip, where the panel's Close is its way out. A read for tests.</summary>
        public bool JuryHouseOverTheHouse => juryHouseOverHouse;

        /// <summary>
        /// Where the jury strip opens the jury house: wherever the other doors do, and through the
        /// Final 3's three parts and its final decision as well, since the strip is in the frame
        /// for all of them. Only for a finalist player with a jury to read, and never once the
        /// Jury phase has the vote under way.
        /// </summary>
        public static bool JuryStripDoorAvailable(EpisodeState state) =>
            JuryHouseAvailable(state)
            || (EpisodeHud.IsFinalThree(state) && state.Active.Any(actor => actor.id == state.playerId) && FinalistRead.Jurors(state).Count > 0);

        /// <summary>
        /// Whether the strip is a door right now: the house is the view, with nothing open over it.
        ///
        /// <para>Not asked whether the director is ready. Start's one render comes the line before
        /// IsReady is set, so a load into the Final 3 drew its strip with no door and kept it so until
        /// something else rendered - a body finishing its assembly did, which hid it wherever UMA
        /// builds the cast. The press still waits on IsReady (OpenJuryHouseFromStrip).</para>
        /// </summary>
        public bool JuryStripIsADoor(EpisodeState state) => !blockedRecovery && !IsPanelOpen && JuryStripDoorAvailable(state);

        /// <summary>Opens the jury house over the house, from the jury strip. Public for tests.</summary>
        public void OpenJuryHouseFromStrip()
        {
            if (!IsReady || blockedRecovery || !JuryStripDoorAvailable(projected)) return;
            PauseNpcSocialForPanel(); ClosePanels();
            ForgetTheJuryView();
            juryHouseOverHouse = true;
            if (player != null) player.SetInputEnabled(false);
            if (cameraRig != null) cameraRig.ControlsEnabled = false;
            Render();
        }

        /// <summary>
        /// Draws the jury house opened from the strip, when it is, and says whether it did: on the
        /// strategy stage the station's screens take (UI-UX-PASS-PLAN E0), over the house, with
        /// nothing pinned under it.
        /// </summary>
        private bool JuryHouseOverHouseIfOpen(EpisodeState state)
        {
            if (!juryHouseOverHouse) return false;
            hud.StrategyStage(null);
            JuryHouseScreen(state);
            return true;
        }

        /// <summary>Where the jury house can open: the window at three, or the Final 2's questioning and speeches, for a player who is a finalist.</summary>
        public static bool JuryHouseAvailable(EpisodeState state) =>
            state != null && state.Active.Any(actor => actor.id == state.playerId) && FinalistRead.Jurors(state).Count > 0
            && (Preparing(state) || state.phase == EpisodePhase.JuryQuestioning || state.phase == EpisodePhase.FinalSpeeches);

        /// <summary>Opens the jury house. Public for tests.</summary>
        public void OpenJuryHouse()
        {
            if (!JuryHouseAvailable(projected)) return;
            moveScreenId = null; comparingFinalists = false; finalCaseOpen = false;
            ForgetTheJuryView();
            juryHouseOpen = true;
            Render();
        }

        /// <summary>Back to the panel the jury house was opened over - or, opened from the strip, back to the house.</summary>
        public void CloseJuryHouse()
        {
            if (juryHouseOverHouse) { ClosePanels(); return; }
            juryHouseOpen = false;
            Render();
        }

        /// <summary>The free tile at three, beside the comparison.</summary>
        private static EpisodeHud.MoveTile JuryHouseTile(System.Action open) => new EpisodeHud.MoveTile
        {
            Caption = JuryHouseCaption,
            Description = "Where each juror stands with you, as far as you know it, and what they saw.",
            Corner = "Free", CornerTint = UiTheme.Allied, Glyph = "people", Foot = "Costs no action", Choose = open,
        };

        /// <summary>Draws the jury house when it is open and may be, and says whether it did; closes it when it may not be.</summary>
        private bool JuryHouseIfOpen(EpisodeState state)
        {
            if (!juryHouseOpen) return false;
            if (!JuryHouseAvailable(state)) { juryHouseOpen = false; return false; }
            JuryHouseScreen(state);
            return true;
        }

        /// <summary>The Final 2's door: a row after the panel's own controls, for a finalist player.</summary>
        private void JuryHouseDoor(EpisodeState state)
        {
            if (JuryHouseAvailable(state)) hud.Action(JuryHouseCaption, OpenJuryHouse);
        }

        /// <summary>
        /// "May be swayed by", in one line: the theme a juror values and the answers that land with
        /// them, whatever they ask ("Loyal to the end · answers that stand by your people").
        /// </summary>
        private static System.Collections.Generic.List<string> SwayedBy(ContestantState juror)
        {
            if (juror == null) return null;
            string theme = FinalArgument.ThemeOf(juror);
            return new System.Collections.Generic.List<string>
            {
                FinalArgument.Label(theme) + " · answers that "
                    + string.Join(" or ", FinaleQuestions.Values(theme).Select(r => FinaleQuestions.Caption(r).ToLowerInvariant())),
            };
        }

        private static readonly string[] CountWords =
        {
            "No", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten",
            "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen",
        };

        /// <summary>The jury's size as the head says it: "SEVEN JURORS · ONE DECISION".</summary>
        private static string JurySizeHeadline(int count) =>
            (count >= 0 && count < CountWords.Length ? CountWords[count] : count.ToString()).ToUpperInvariant()
            + (count == 1 ? " JUROR" : " JURORS") + " · ONE DECISION";

        private void JuryHouseScreen(EpisodeState state)
        {
            var house = JuryHouseRead.Read(state);
            bool rules = EpisodeEngine.FinaleOn(state);
            // The band names the screen; the head does not say it again over the headline
            // (UI-UX-PASS-PLAN E0: the eyebrow was the band's title twice, six lines apart).
            hud.StageAsPlace(JuryHouseTitle, "people");
            hud.JuryHouseHead(null, JurySizeHeadline(house.jurors.Count),
                "Relationships still matter. Where each juror stands with you, as far as you know it.",
                FinalCaseAvailable(state) ? "You can't sway the jury from here. Your final case can." : null);
            var jurors = house.jurors.Select(read => (read, actor: state.Find(read.id))).Where(juror => juror.actor != null).ToList();
            hud.JuryViews(juryLounge, ShowTheJuryLounge, jurors.Count, jurorRow, TurnTheJurors);
            if (juryLounge)
            {
                hud.BeginJuryLounge(jurors.Count);
                hud.JuryTableau(jurors.Select(juror => new EpisodeHud.JurorCallout
                {
                    Actor = juror.actor, Name = JuryHouseRead.ShortName(state, juror.read.id), Band = juror.read.band, Line = juror.read.line,
                }).ToList());
                hud.SideColumn();
                // Laid before the highlights, which stand over it in the room it leaves them.
                JuryMattersCard(state, house, rules);
                // The season between the player and each juror, newest first, and tonight's questions on
                // top at the Final 2. Never what the jurors say to each other: nothing records it.
                hud.JuryHighlights("JURY DISCUSSION HIGHLIGHTS", "What the record holds between you and each juror, newest first.",
                    house.highlights.Select(line => (line, line.StartsWith("Tonight", System.StringComparison.Ordinal) ? UiTheme.Glow : UiTheme.Paper)).ToList(),
                    JuryHighlightsShown, "Nothing on the record between you and the jury yet.");
                hud.EndJuryLounge();
            }
            else
            {
                hud.BandLegend(JuryHouseRead.Bands);
                hud.Footnote("From your last read of each juror and what the house saw you do since. Never a count of votes.");
                hud.JurorCards(jurors.Select(juror => new EpisodeHud.JurorCard
                {
                    Actor = juror.actor, Read = juror.read, Name = JuryHouseRead.ShortName(state, juror.read.id),
                    Swayed = rules ? SwayedBy(juror.actor) : null,
                }).ToList(), jurorRow);
            }
            // One way out (menu slice 2): over the station's panel, the way back to it at the top
            // left; over the house, the panel's own Close. "Leave the jury house", a last row that
            // was a second way out beside the Close, is folded into them.
            if (!juryHouseOverHouse) hud.DecisionPageBack(JuryHouseBackCaption(state), CloseJuryHouse);
        }

        /// <summary>What this jury values: the lounge's second card.</summary>
        private void JuryMattersCard(EpisodeState state, JuryHouseRead.House house, bool rules)
        {
            hud.BeginSideCard(EpisodeHud.JuryMattersName, "WHAT MATTERS TO THIS JURY");
            if (rules)
            {
                // Under the finale rules, what the jury values: the theme each juror's lead trait
                // reads as, one row a theme, the most-held first. A value nobody holds is not drawn.
                var voting = FinalistRead.Jurors(state).Where(j => j.status != ContestantStatus.Expelled).ToList();
                var themes = voting.GroupBy(FinalArgument.ThemeOf).Where(group => group.Key != null)
                    .OrderByDescending(group => group.Count()).ThenBy(group => System.Array.IndexOf(FinalArgument.Themes, group.Key));
                foreach (var theme in themes)
                    hud.MattersRow(ThemeGlyph(theme.Key), FinalArgument.Value(theme.Key), theme.Count() + " of " + house.jurors.Count);
            }
            foreach (var line in house.matters) hud.CardLine(line, rules ? 13 : 14, rules ? UiTheme.Muted : UiTheme.Paper);
            hud.CardLine("The trait each juror leads with is the one their questions come from.", 12, UiTheme.Muted);
            hud.EndSideCard();
        }
    }
}
