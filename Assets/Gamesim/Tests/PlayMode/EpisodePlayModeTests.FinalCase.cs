using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Gamesim.Episode;
using Gamesim.Persistence;
using Gamesim.Presentation;
using Gamesim.Simulation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Gamesim.Tests.PlayMode
{
    /// <summary>
    /// Schema 21's finale rules on screen (ENDGAME-PLAN F4b/F5b): a season the director starts plays
    /// them; the final case locks an argument from its own screen and fills the speech; a history
    /// question offers its responses as tiles, says nothing of which lands, and shows the engine's
    /// note after the commit, through a reload.
    /// </summary>
    public sealed partial class EpisodePlayModeTests
    {
        [UnityTest]
        public IEnumerator Endgame_ASeasonTheDirectorStartsPlaysTheFinaleRules()
        {
            director.StartSeason(null);
            yield return SettleCast();
            Assert.That(director.Snapshot.finaleRulesStartWeek, Is.EqualTo(1), "The quick start.");
            director.StartSeason(new SeasonBuilder.Choice());
            yield return SettleCast();
            Assert.That(director.Snapshot.finaleRulesStartWeek, Is.EqualTo(1), "The cast screen's season.");
            Assert.That(EpisodeEngine.FinaleOn(director.Snapshot), Is.True);
            director.SaveNow();
            director.LoadNow();
            yield return SettleCast();
            Assert.That(EpisodeEngine.FinaleOn(director.Snapshot), Is.True, "and it survives a save.");
        }

        /// <summary>
        /// The final case: its door after the questioning's controls and before the jury house's;
        /// the narratives, the résumé, the moments page by page, the lock waiting on a whole choice, at
        /// every text size, and one page of it on the 16:9 frame at the resting text (UI-UX-PASS-PLAN
        /// E1); the chosen narrative's own moments first; the lock the one commit, back to the panel;
        /// the argument read back; the speech editor filled with it when the speeches open.
        /// </summary>
        [UnityTest]
        public IEnumerator Endgame_TheFinalCaseLocksAnArgumentAndFillsTheSpeech()
        {
            HoldTheHouseForTheFixture();
            yield return InstallFinaleFixture(true, finaleRules: true);
            yield return PutAwayTheCards();
            var state = director.Snapshot;
            Assert.That(EpisodeEngine.FinaleOn(state), Is.True);
            var moments = FinalArgument.Moments(state);
            int required = FinalArgument.Required(state);
            Assert.That(required, Is.GreaterThan(0), "A season played to the final has moments to choose.");

            yield return OpenFinalePanel();
            var door = ButtonWithCaption(EpisodeDirector.FinalCaseCaption);
            var skip = ButtonWithCaption(EpisodeHud.JurySkipCaption);
            var house = ButtonWithCaption(EpisodeDirector.JuryHouseCaption);
            Assert.That(door.transform.GetSiblingIndex(), Is.GreaterThan(skip.transform.GetSiblingIndex()), "After the panel's own controls,");
            Assert.That(door.transform.GetSiblingIndex(), Is.LessThan(house.transform.GetSiblingIndex()), "and before the jury house's.");
            Assert.That(LastActive(EpisodeHud.JuryWaysOnName).GetComponentsInChildren<Button>().Select(button => button.name),
                Is.EqualTo(new[] { EpisodeHud.JurySkipCaption, EpisodeDirector.FinalCaseCaption, EpisodeDirector.JuryHouseCaption }),
                "One thin row of ways on after the live layout, in that order (MOCKUP-PASS M11).");

            foreach (var (textSize, larger) in TextScales.Steps)
            {
                yield return ApplyTextSize(textSize);
                yield return OpenFinalePanel();
                ButtonWithCaption(EpisodeDirector.FinalCaseCaption).onClick.Invoke();
                yield return Frames(2);
                Canvas.ForceUpdateCanvases();
                Assert.That(director.InFinalCase, Is.True);
                var panel = LastActive("Episode panel");
                string words = Words(panel);
                Assert.That(words, Does.Contain("PREPARE YOUR FINAL CASE").And.Contain("YOUR SEASON RÉSUMÉ"));
                foreach (var theme in FinalArgument.Themes)
                    Assert.That(ButtonWithCaption(FinalArgument.Label(theme)).transform.IsChildOf(LastActive(EpisodeHud.FinalCaseThemesName)), Is.True, theme);
                string where = "The final case" + (larger ? " " + TextScales.At(textSize) : "");
                yield return ReadTheMoments(state, moments, where);
                Assert.That(ButtonWithCaptionOrNull(EpisodeDirector.LockArgumentCaption).interactable, Is.False, "Nothing chosen, nothing to lock.");
                AssertDecisionCopyFits(LastActive(EpisodeHud.FinalCaseThemesName));
                AssertDecisionCopyFits(LastActive(EpisodeHud.FinalCaseResumeName));
                panel = LastActive("Episode panel");
                AssertTheFinalCaseScreen(panel, required, larger);
                AssertEveryLabelDraws(where, panel);
                AssertAStationScreen(where, larger);
                var back = AssertTheFinalCasesOneWayBack(EpisodeDirector.FinalCaseBackCaption(director.Snapshot, false), where);
                Assert.That(WayOut.CaptionOf(back), Is.EqualTo(EpisodeDirector.BackToQuestioningCaption), "Opened over the questioning, back to it.");
                if (Application.isBatchMode)
                    yield return CaptureFraming("endgame-final-case" + TextScales.Suffix(textSize), settle: false,
                        inspect: frame => AssertTheMomentPagesHold(where + " on the 16:9 frame", larger));
                Hud.DecisionPageBackControl.onClick.Invoke();
                yield return Frames(1);
                Assert.That(director.InFinalCase, Is.False);
                director.ClosePanels();
                yield return null;
            }
            yield return ApplyTextSize(false);

            // Choose, and lock.
            yield return OpenFinalePanel();
            ButtonWithCaption(EpisodeDirector.FinalCaseCaption).onClick.Invoke();
            yield return Frames(1);
            ButtonWithCaption(FinalArgument.Label(FinalArgument.Cerebral)).onClick.Invoke();
            yield return Frames(1);
            // The chosen narrative says so three ways, one of them words; the rest keep an empty ring.
            var chosen = FindButton(FinalArgument.Label(FinalArgument.Cerebral));
            Assert.That(chosen.GetComponentsInChildren<Image>().Any(image => image.name == "Chosen mark"), Is.True, "Its ring is filled,");
            Assert.That(Words((RectTransform)chosen.transform), Does.Contain(EpisodeHud.ChosenWord), "and it says it is chosen.");
            foreach (var theme in FinalArgument.Themes.Where(t => t != FinalArgument.Cerebral))
            {
                var other = FindButton(FinalArgument.Label(theme));
                Assert.That(other.GetComponentsInChildren<Image>().Count(image => image.name == "Choice ring"), Is.EqualTo(1), theme + " is a choice,");
                Assert.That(other.GetComponentsInChildren<Image>().Any(image => image.name == "Chosen mark"), Is.False, theme + " not the one chosen.");
            }
            // The claim reads on its narrative's own row, unquoted, and is not said again a column
            // away: the résumé quotes the player once there is a speech to quote (decision 44).
            string claim = FinalArgument.Claim(FinalArgument.Cerebral);
            Assert.That(Words((RectTransform)chosen.transform), Does.Contain(claim).And.Not.Contain("“"), "The chosen claim, on its own row.");
            Assert.That(Words(LastActive(EpisodeHud.FinalCaseResumeName)), Does.Not.Contain(claim), "And only there.");
            // What the lock makes final is said before it: the jury counts only the moments that back the story.
            Assert.That(Words(LastActive("Section head · 3 · SIGNATURE MOMENTS")), Does.Contain(
                moments.Any(moment => moment.theme == FinalArgument.Cerebral) ? "that back your story count." : "so none counts."), "What counts with the jury.");
            // The narrative's own moments lead, and every other one follows them. The choice runs from
            // the first page to the last moment of all, and a turned page keeps what is chosen.
            var ordered = FinalArgument.InOrderFor(moments, FinalArgument.Cerebral);
            yield return ReadTheMoments(state, ordered, "The final case with a narrative chosen");
            var picked = ordered.Take(required - 1).Append(ordered.Last()).ToList();
            foreach (var moment in picked)
            {
                Assert.That(ButtonWithCaptionOrNull(EpisodeDirector.LockArgumentCaption).interactable, Is.False, "Not until the choice is whole.");
                yield return TurnToTheMoment(moment);
                ButtonWithCaption(moment.text).onClick.Invoke();
                yield return Frames(1);
                Assert.That(FindButton(moment.text).GetComponentsInChildren<Image>().Any(image => image.name == "Chosen mark"), Is.True,
                    "The card's ring is filled, on the page it was pressed on.");
            }
            // The tray holds them in the order they were chosen, by title, never by their own words.
            var tray = LastActive(EpisodeHud.FinalCaseTrayName);
            for (int i = 0; i < picked.Count; i++)
            {
                string slot = Words((RectTransform)tray.Find(EpisodeHud.FinalCaseSlotPrefix + (i + 1)));
                Assert.That(slot, Does.Contain(FinalArgument.Title(picked[i].reference)), "Slot " + (i + 1) + " is the moment chosen " + (i + 1) + ".");
                Assert.That(slot, Does.Not.Contain(picked[i].text), "A slot is not a second copy of the card's caption.");
            }
            Assert.That(Words(tray), Does.Contain(required + " / " + required + " selected"));
            Assert.That(Words(LastActive("Section head · 3 · SIGNATURE MOMENTS")),
                Does.Contain(FinalArgument.ChoiceLine(ordered, picked.Select(moment => moment.reference).ToList(), FinalArgument.Cerebral)),
                "With the choice whole and the lock open, how many of them will count.");
            AssertDecisionCopyFits(tray);
            if (Application.isBatchMode)
                yield return CaptureFraming("endgame-final-case-chosen", settle: false,
                    inspect: frame => AssertTheMomentPagesHold("The final case, chosen, on the 16:9 frame", false));
            long revision = director.Snapshot.revision;
            Assert.That(director.Snapshot.finalArgument, Is.Null, "Choosing commits nothing.");
            var lockButton = ButtonWithCaption(EpisodeDirector.LockArgumentCaption);
            Assert.That(lockButton.interactable, Is.True);
            lockButton.onClick.Invoke();
            yield return Frames(2);
            state = director.Snapshot;
            Assert.That(state.revision, Is.EqualTo(revision + 1), "The lock is the one commit.");
            Assert.That(state.finalArgument.theme, Is.EqualTo(FinalArgument.Cerebral));
            Assert.That(state.finalArgument.momentRefs, Is.EqualTo(picked.Select(m => m.reference)));
            Assert.That(director.InFinalCase, Is.False, "Back to the panel.");
            Assert.That(ButtonWithCaption(EpisodeHud.JurySkipCaption), Is.Not.Null);

            // Read back.
            ButtonWithCaption(EpisodeDirector.FinalCaseCaption).onClick.Invoke();
            yield return Frames(1);
            Assert.That(Words(LastActive("Episode panel")), Does.Contain("YOUR ARGUMENT IS LOCKED").And.Contain(FinalArgument.Label(FinalArgument.Cerebral)));
            Assert.That(ButtonWithCaptionOrNull(EpisodeDirector.LockArgumentCaption), Is.Null, "Locked once.");
            Assert.That(Words(LastActive(EpisodeHud.FinalCaseResumeName)), Does.Contain(FinalArgument.Opening(FinalArgument.Cerebral)),
                "Once locked, the quote slot is the speech's opening.");
            Assert.That(LastActive(EpisodeHud.FinalCaseTrayName), Is.Null, "The tray goes with the lock.");
            string locked = Words(LastActive(EpisodeHud.FinalCaseMomentsName));
            foreach (var moment in picked) Assert.That(locked, Does.Contain(moment.text), "The locked moments read back.");
            Assert.That(LastActive(EpisodeHud.FinalCaseMomentsName).GetComponentsInChildren<Button>(), Is.Empty, "Read back, not chosen again.");
            Assert.That(LastActive(EpisodeHud.FinalCaseMomentPagerName), Is.Null, "All of them at once, with nothing to turn.");
            if (Application.isBatchMode)
                yield return CaptureFraming("endgame-final-case-locked", settle: false,
                    inspect: frame => AssertItHolds("The locked case on the 16:9 frame"));
            AssertTheFinalCasesOneWayBack(EpisodeDirector.FinalCaseBackCaption(director.Snapshot, false), "The locked case")
                .onClick.Invoke();
            yield return Frames(1);

            // The speeches open with it.
            ButtonWithCaption(EpisodeHud.JurySkipCaption).onClick.Invoke();
            yield return Frames(2);
            Assert.That(director.Snapshot.phase, Is.EqualTo(EpisodePhase.FinalSpeeches));
            var field = Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None).Single(input => input.isActiveAndEnabled && input.name == "Final speech draft");
            Assert.That(field.text, Is.EqualTo(FinalArgument.Speech(director.Snapshot)), "The locked argument fills the editor.");
            field.text = "";
            director.ClosePanels();
            yield return OpenFinalePanel();
            yield return Frames(1);
            field = Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None).Single(input => input.isActiveAndEnabled && input.name == "Final speech draft");
            Assert.That(field.text, Is.Empty, "A draft the player cleared stays clear.");
        }

        /// <summary>
        /// The moments of the final case, a page at a time (UI-UX-PASS-PLAN E1): every one of
        /// <paramref name="expected"/> once and in that order, each a control on the moments' own column
        /// with the face it is about; the ways to turn only where there is somewhere to go, with the
        /// count between them and the page. Leaves the screen on the first page, as it found it.
        /// </summary>
        private IEnumerator ReadTheMoments(EpisodeState state, IList<FinalArgument.Moment> expected, string where)
        {
            var read = new List<string>();
            int page = 1;
            for (; page <= expected.Count; page++)
            {
                var grid = LastActive(EpisodeHud.FinalCaseMomentsName);
                var shown = grid.GetComponentsInChildren<Button>().Select(button => button.name).ToArray();
                Assert.That(shown, Is.Not.Empty, where + ": page " + page + " of the moments has some.");
                read.AddRange(shown);
                foreach (var caption in shown)
                {
                    var moment = expected.Single(m => m.text == caption);
                    var card = ButtonWithCaption(caption);
                    Assert.That(card.transform.IsChildOf(grid), Is.True, moment.reference);
                    Assert.That(card.GetComponentsInChildren<CharacterPortraitBinding>(true),
                        Has.Length.EqualTo(FinalArgument.SubjectOf(state, moment.reference) != null ? 1 : 0), moment.reference + "'s face, from the portrait studio.");
                }
                AssertDecisionCopyFits(grid);
                Assert.That(ButtonWithCaptionOrNull(EpisodeHud.PreviousMomentsCaption) != null, Is.EqualTo(page > 1), where + ": a way back from a later page only.");
                if (ButtonWithCaptionOrNull(EpisodeHud.NextMomentsCaption) == null) break;
                ButtonWithCaption(EpisodeHud.NextMomentsCaption).onClick.Invoke();
                yield return Frames(2);
                AssertTheTurnShowsItsCards(EpisodeHud.NextMomentsCaption, EpisodeHud.PreviousMomentsCaption, where + ", page " + (page + 1) + " of the moments");
            }
            Assert.That(read, Is.EqualTo(expected.Select(moment => moment.text)), where + ": every moment once, in its order.");
            var count = LastActive(EpisodeHud.FinalCaseMomentCountName);
            if (page == 1) Assert.That(count, Is.Null, where + ": one page of moments has nothing to turn.");
            else Assert.That(count.GetComponent<TMP_Text>().text, Is.EqualTo(page + " of " + page), where + ": the last page says so.");
            for (; page > 1; page--)
            {
                ButtonWithCaption(EpisodeHud.PreviousMomentsCaption).onClick.Invoke();
                yield return Frames(2);
                AssertTheTurnShowsItsCards(EpisodeHud.PreviousMomentsCaption, EpisodeHud.NextMomentsCaption, where + ", back on page " + (page - 1) + " of the moments");
            }
        }

        /// <summary>
        /// What a turn of the moments leaves, before anything scrolls for the test: the keyboard on the
        /// pager, on the way <paramref name="pressed"/> while there is more that way and on the
        /// <paramref name="other"/> when there is not, and the cards turned to in view, at every text size.
        /// </summary>
        private void AssertTheTurnShowsItsCards(string pressed, string other, string where)
        {
            AssertTheKeyboardIsOn(ButtonWithCaptionOrNull(pressed) != null ? pressed : other, where);
            var window = ScreenRect((RectTransform)LastActive("Episode content").parent);
            var cards = ScreenRect(LastActive(EpisodeHud.FinalCaseMomentsName));
            Assert.That(cards.yMin, Is.GreaterThanOrEqualTo(window.yMin - 1f), where + ": the last of its cards is in view,");
            Assert.That(cards.yMax, Is.LessThanOrEqualTo(window.yMax + 1f), where + ": and the first.");
        }

        /// <summary>That the keyboard is on the control named <paramref name="caption"/>: a turned page keeps it on its pager.</summary>
        private static void AssertTheKeyboardIsOn(string caption, string where)
        {
            var selected = EventSystem.current.currentSelectedGameObject;
            Assert.That(selected != null ? selected.name : "nothing", Is.EqualTo(caption), where + ": the keyboard is on the pager.");
        }

        /// <summary>Turns the moments' pages on until the one with <paramref name="moment"/>'s card.</summary>
        private IEnumerator TurnToTheMoment(FinalArgument.Moment moment)
        {
            while (ButtonWithCaptionOrNull(moment.text) == null)
            {
                Assert.That(ButtonWithCaptionOrNull(EpisodeHud.NextMomentsCaption), Is.Not.Null, "No later page has " + moment.reference + ".");
                ButtonWithCaption(EpisodeHud.NextMomentsCaption).onClick.Invoke();
                yield return Frames(1);
            }
        }

        /// <summary>
        /// That the screen is one page (UI-UX-PASS-PLAN E1) whichever page of the moments it shows, from
        /// the first, turned in place: a render is synchronous, and a capture's canvas goes with the
        /// capture. Leaves it on the first. At the larger text the screen scrolls, and this logs how far.
        /// </summary>
        private void AssertTheMomentPagesHold(string where, bool larger)
        {
            if (larger) { LogTheFit(where); return; }
            for (Button back; (back = ButtonWithCaptionOrNull(EpisodeHud.PreviousMomentsCaption)) != null;) back.onClick.Invoke();
            int page = 1;
            AssertItHolds(where);
            for (Button next; (next = ButtonWithCaptionOrNull(EpisodeHud.NextMomentsCaption)) != null; page++)
            {
                next.onClick.Invoke();
                AssertItHolds(where + ", page " + (page + 1) + " of the moments");
            }
            for (; page > 1; page--) ButtonWithCaptionOrNull(EpisodeHud.PreviousMomentsCaption).onClick.Invoke();
        }

        /// <summary>That nothing on the screen waits under a scroll: its column is no taller than its viewport.</summary>
        private void AssertItHolds(string where)
        {
            LogTheFit(where);
            var content = LastActive("Episode content");
            Assert.That(content.rect.height, Is.LessThanOrEqualTo(((RectTransform)content.parent).rect.height + .5f), where + " is one page.");
        }

        /// <summary>
        /// MOCKUP-PASS M15's frame, before anything is chosen: the station's band names the screen
        /// and its hint is gone; the narratives, the résumé and the moments are the columns' own; the
        /// tray has a slot for each moment to choose; the lock's capitals are its style, not its
        /// words; and the cards and the tray fit.
        /// </summary>
        private void AssertTheFinalCaseScreen(RectTransform panel, int required, bool larger)
        {
            Assert.That(Words(LastActive("Phase band")), Does.Contain("PREPARE YOUR FINAL CASE"), "The band names the screen.");
            Assert.That(panel.Find(EpisodeHud.PanelHintName).gameObject.activeSelf, Is.False, "The station's hint goes, as a house event's does.");
            var columns = LastActive(EpisodeHud.FinalCaseColumnsName);
            Assert.That(columns, Is.Not.Null);
            foreach (var part in new[] { EpisodeHud.FinalCaseThemesName, EpisodeHud.FinalCaseResumeName, EpisodeHud.FinalCaseMomentsName })
                Assert.That(LastActive(part).IsChildOf(columns), Is.True, part + " is one of the columns'.");
            string resume = Words(LastActive(EpisodeHud.FinalCaseResumeName));
            Assert.That(resume, Does.Contain("COMPETITION WINS").And.Contain("NOMINATIONS SURVIVED").And.Contain("WEEKS IN THE HOUSE")
                .And.Contain("WEEKS IN POWER").And.Contain("MAJOR MOVES").And.Contain("KEY ALLIANCES").And.Contain("BETRAYALS").And.Contain(" against you"),
                "The four numbers and the three lists, however much of each the column holds.");
            // Beside the other columns the key weeks give way first (UI-UX-PASS-PLAN E1): until the lock
            // they are moments the cards next to them name, and the last is in the head. Under them the
            // résumé is whole.
            if (larger) Assert.That(resume, Does.Contain("KEY WEEKS"));
            var tray = LastActive(EpisodeHud.FinalCaseTrayName);
            Assert.That(tray, Is.Not.Null, "The tray waits for the moments.");
            for (int i = 1; i <= required; i++) Assert.That(tray.Find(EpisodeHud.FinalCaseSlotPrefix + i), Is.Not.Null, "Slot " + i);
            Assert.That(tray.GetComponentsInChildren<Button>(), Is.Empty, "Nothing on the tray is a control.");
            var lockLabel = FindButton(EpisodeDirector.LockArgumentCaption).GetComponentsInChildren<TMP_Text>()
                .Single(text => text.text == EpisodeDirector.LockArgumentCaption);
            Assert.That(lockLabel.fontStyle & FontStyles.UpperCase, Is.EqualTo(FontStyles.UpperCase), "Capitals by style; the caption is unchanged.");
            AssertDecisionCopyFits(tray);
        }

        /// <summary>
        /// A station screen - the final case, the jury house - is a screen of its own (UI-UX-PASS-PLAN
        /// E0): on the strategy stage, with nothing pinned under it - at three the window's way on and
        /// its unused-actions note used to stand over the columns and cut them - so its scroll runs to
        /// the stage's foot and its content has the frame's room. At the resting text it is one page
        /// on the canvas the suites run on (E1); at a <paramref name="larger"/> size it scrolls, and
        /// this logs how far. An editor's own window can be any shape, so there it is only logged.
        /// </summary>
        private void AssertAStationScreen(string where, bool larger)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(Hud.CurrentActivityLayout, Is.EqualTo(EpisodeHud.ActivityLayout.Strategy), where + " takes the strategy stage.");
            var panel = LastActive("Episode panel");
            Assert.That(ButtonWithCaptionOrNull(EpisodeDirector.BeginNextCompetitionCaption), Is.Null, where + ": no way on is pinned under a station screen.");
            Assert.That(panel.Find(EpisodeHud.PinnedNoteName), Is.Null, where + ": and no note under it.");
            var pinned = panel.Cast<Transform>().Select(child => child.GetComponent<Button>())
                .Where(button => button != null && button.IsActive() && button.name != Gamesim.Presentation.WayOut.CloseObjectName).Select(button => button.name).ToArray();
            Assert.That(pinned, Is.Empty, where + " pins nothing in its footer: " + string.Join(", ", pinned));
            var content = LastActive("Episode content");
            var viewport = (RectTransform)content.parent;
            Assert.That(ScreenRect(viewport).yMin - ScreenRect(panel).yMin, Is.LessThan(40f), where + "'s scroll runs to the stage's foot.");
            if (larger || !Application.isBatchMode) LogTheFit(where);
            else AssertItHolds(where);
        }

        /// <summary>How far the panel's column runs past its viewport, for the log: a scroll, or a screen that holds.</summary>
        private void LogTheFit(string where)
        {
            Canvas.ForceUpdateCanvases();
            var content = LastActive("Episode content");
            var viewport = (RectTransform)content.parent;
            float over = content.rect.height - viewport.rect.height;
            Debug.Log("[Gamesim] " + where + ": the column runs " + content.rect.height.ToString("0") + " in a viewport of "
                + viewport.rect.height.ToString("0") + (over > .5f ? ", " + over.ToString("0") + " past it." : ", and holds."));
        }

        /// <summary>The final case's last row before menu slice 2, a second way out beside the panel's Close.</summary>
        private const string RetiredFinalCaseCloseWords = "Close your final case";

        /// <summary>
        /// The final case's one way back (menu slice 2, change 1): the shared helper's "Back to &lt;the
        /// panel it was opened over&gt;" in the panel's band at the top left, Escape beside it - out of
        /// the form, so the screen's first control is still not the one that leaves it - and no
        /// "Close your final case" row beside the panel's Close.
        /// </summary>
        private Button AssertTheFinalCasesOneWayBack(string caption, string where)
        {
            var back = Hud.DecisionPageBackControl;
            AssertAPageWayBack(back, caption, where);
            Assert.That(back.transform.parent.name, Is.EqualTo(EpisodeHud.DecisionBandName), where + ": in the panel's band.");
            Assert.That(back.transform.IsChildOf(LastActive("Episode content")), Is.False, where + ": not a row of the form.");
            Assert.That(ButtonWithCaptionOrNull(RetiredFinalCaseCloseWords), Is.Null, where + ": no second way out of its own.");
            return back;
        }

        /// <summary>The window at three under the finale rules: a season played there from its start, installed and reloaded.</summary>
        private IEnumerator InstallTheWindowAtThreeUnderTheFinaleRules()
        {
            EpisodeState fixture = null;
            for (uint seed = 1; seed <= 120 && fixture == null; seed++)
            {
                var initial = ContentCatalog.Create(seed);
                EpisodeEngine.EnableFinale(initial);
                var engine = new EpisodeEngine(initial);
                for (int guard = 0; guard < 150; guard++)
                {
                    var current = engine.Snapshot;
                    if (current.phase == EpisodePhase.Social && current.Active.Count() == 3 && current.Active.Any(actor => actor.isPlayer)
                        && current.pendingDiary == null) { fixture = current; break; }
                    if (current.phase == EpisodePhase.Finished || !current.Active.Any(actor => actor.isPlayer)) break;
                    var result = engine.Apply(NextCommand(current));
                    Assert.That(result.accepted, Is.True, result.reason);
                }
            }
            Assert.That(fixture, Is.Not.Null, "No bounded legal season reached the window at three with the player in it.");
            new EpisodeSaveStore(director.SavePath).Save(fixture);
            yield return ReloadEpisode();
            AssertEquivalent(fixture, director.Snapshot);
        }

        /// <summary>
        /// MOCKUP-PASS M15's second part: at three a free tile beside the jury house's opens the
        /// final case to read early - the same columns and the same choices, at both text sizes -
        /// with the lock's place saying when it opens. Choosing commits nothing, and the choice goes
        /// with the screen.
        /// </summary>
        [UnityTest]
        public IEnumerator Endgame_TheFinalCaseReadsEarlyAtThreeWithoutALock()
        {
            HoldTheHouseForTheFixture();
            yield return InstallTheWindowAtThreeUnderTheFinaleRules();
            yield return PutAwayTheCards();
            foreach (var (textSize, larger) in TextScales.Steps)
            {
                yield return ApplyTextSize(textSize);
                yield return OpenFreeTime();
                var before = director.Snapshot;
                Assert.That(EpisodeDirector.FinalCaseEarlyAvailable(before), Is.True, "The window at three, under the finale rules.");
                Assert.That(EpisodeDirector.FinalCaseAvailable(before), Is.False, "Not yet the case that locks.");
                var moments = FinalArgument.Moments(before);
                var tile = ButtonWithCaption(EpisodeDirector.FinalCaseCaption);
                Assert.That(tile.transform.IsChildOf(LastActive(EpisodeHud.HouseMovesName)), Is.True, "A tile among the moves at three,");
                // A card says what it costs at its foot; at the larger text the moves are rows, which do not.
                if (!larger) Assert.That(Words((RectTransform)tile.transform), Does.Contain("Costs no action"), "and a free one,");
                if (EpisodeDirector.JuryHouseAvailable(before))
                    Assert.That(tile.transform.GetSiblingIndex(), Is.EqualTo(FindButton(EpisodeDirector.JuryHouseCaption).transform.GetSiblingIndex() + 1),
                        "beside the jury house's.");
                tile.onClick.Invoke();
                yield return Frames(2);
                Canvas.ForceUpdateCanvases();
                Assert.That(director.InFinalCase, Is.True);
                var panel = LastActive("Episode panel");
                Assert.That(Words(panel), Does.Contain("PREPARE YOUR FINAL CASE").And.Contain(EpisodeDirector.FinalCaseLockLaterLine));
                // A screen of its own, as at the Final 2: the final-four week's roles, still in state
                // until the window closes, do not head it.
                string status = EpisodeDirector.HouseStatus(before);
                Assert.That(status, Is.Not.Null, "The final-four week's roles are still in state at three,");
                Assert.That(Words(panel), Does.Not.Contain(status), "and the case does not open under them.");
                Assert.That(ButtonWithCaptionOrNull(EpisodeDirector.LockArgumentCaption), Is.Null, "No lock before the Final 2.");
                foreach (var theme in FinalArgument.Themes)
                    Assert.That(ButtonWithCaption(FinalArgument.Label(theme)).transform.IsChildOf(LastActive(EpisodeHud.FinalCaseThemesName)), Is.True, theme);
                string where = "The final case at three" + (larger ? " " + TextScales.At(textSize) : "");
                if (moments.Count > 0) yield return ReadTheMoments(before, moments, where);
                AssertDecisionCopyFits(LastActive(EpisodeHud.FinalCaseThemesName));
                AssertDecisionCopyFits(LastActive(EpisodeHud.FinalCaseResumeName));
                AssertEveryLabelDraws(where, LastActive("Episode panel"));
                // A station screen at three (UI-UX-PASS-PLAN E0): the window's way on and its
                // unused-actions note, which cut the columns at the bar, are not pinned under it.
                AssertAStationScreen(where, larger);
                AssertTheFinalCasesOneWayBack(EpisodeDirector.BackToPreparationCaption, where);
                if (Application.isBatchMode)
                    yield return CaptureFraming("endgame-final-case-three" + TextScales.Suffix(textSize), settle: false,
                        inspect: frame => AssertTheMomentPagesHold(where + " on the 16:9 frame", larger));

                // Choosing is view state: nothing commits, and closing lets it go.
                ButtonWithCaption(FinalArgument.Label(FinalArgument.Social)).onClick.Invoke();
                yield return Frames(1);
                if (moments.Count > 0)
                {
                    ButtonWithCaption(FinalArgument.InOrderFor(moments, FinalArgument.Social)[0].text).onClick.Invoke();
                    yield return Frames(1);
                }
                Assert.That(FindButton(FinalArgument.Label(FinalArgument.Social)).GetComponentsInChildren<Image>().Any(image => image.name == "Chosen mark"), Is.True);
                AssertEquivalent(before, director.Snapshot);
                // With a choice made, the way back says truthfully that leaving lets it go.
                AssertTheFinalCasesOneWayBack(EpisodeDirector.BackToPreparationCaption + EpisodeDirector.FinalCaseDiscardWords, where + " with a choice")
                    .onClick.Invoke();
                yield return Frames(2);
                Assert.That(director.InFinalCase, Is.False);
                Assert.That(Words(LastActive(EpisodeHud.ScreenHeadName)), Does.Contain(EpisodeDirector.EndgamePreparationTitle), "Back in the window.");
                Assert.That(Words(LastActive("Episode panel")), Does.Contain(status), "The window's own screen keeps its status line.");
                // Back where the window keeps it: pinned under the panel, except under a house event,
                // whose choices keep the panel and whose way on stays inline after them (Render).
                var wayOn = FindButton(EpisodeDirector.BeginNextCompetitionCaption).transform;
                var layout = director.GetComponentInChildren<EpisodeHud>().CurrentActivityLayout;
                Assert.That(wayOn.parent, Is.SameAs(LastActive(layout == EpisodeHud.ActivityLayout.HouseEvent ? "Episode content" : "Episode panel")),
                    "The window's way on is back once the case is closed; it stands under " + HierarchyPath(wayOn.parent) + " on the " + layout + " layout.");
                ButtonWithCaption(EpisodeDirector.FinalCaseCaption).onClick.Invoke();
                yield return Frames(2);
                Assert.That(LastActive(EpisodeHud.FinalCaseThemesName).GetComponentsInChildren<Image>().Any(image => image.name == "Chosen mark"), Is.False,
                    "The choice went with the screen.");
                AssertEquivalent(before, director.Snapshot);
                director.ClosePanels();
                yield return null;
            }
            yield return ApplyTextSize(false);
        }

        /// <summary>
        /// A history question: the responses it offers as tiles in the centre column, at both text
        /// sizes, with no A or B and nothing about which lands; the receipt it came from on the
        /// right; after the commit, the engine's note, still there after a reload.
        /// </summary>
        [UnityTest]
        public IEnumerator Endgame_AHistoryQuestionOffersItsResponsesAndShowsTheEnginesNote()
        {
            HoldTheHouseForTheFixture();
            yield return InstallFinaleFixture(true, finaleRules: true);
            yield return PutAwayTheCards();
            var state = director.Snapshot;
            var exchange = state.juryExchanges[state.juryQuestionIndex];
            Assert.That(exchange.category, Is.Not.Null, "A question from the season's history.");
            var offered = FinaleQuestions.Offered(exchange.category, exchange.receiptKind);

            foreach (var (textSize, larger) in TextScales.Steps)
            {
                yield return ApplyTextSize(textSize);
                yield return OpenFinalePanel();
                yield return Frames(2);
                Canvas.ForceUpdateCanvases();
                var answers = LastActive(EpisodeHud.JuryAnswerColumnName);
                var grid = LastActive(EpisodeHud.JuryResponsesName);
                Assert.That(grid.IsChildOf(answers), Is.True, "The responses, centre.");
                foreach (var response in offered)
                    Assert.That(ButtonWithCaption(FinaleQuestions.Caption(response)).transform.IsChildOf(grid), Is.True, response);
                Assert.That(grid.GetComponentsInChildren<Button>().Length, Is.EqualTo(offered.Length));
                Assert.That(director.GetComponentsInChildren<Button>().Any(b => b.GetComponentsInChildren<TMP_Text>().Any(t => t.text.StartsWith("A · "))), Is.False,
                    "No catalogue answers under the rules.");
                string words = Words(LastActive("Episode panel"));
                Assert.That(words, Does.Not.Contain("took your answer").And.Not.Contain("not moved"), "Nothing says how a response will land.");
                if (exchange.receiptKind != null)
                    Assert.That(LastActive(EpisodeHud.JuryReceiptLineName)?.GetComponent<TMP_Text>().text, Is.EqualTo(FinaleQuestions.ReceiptLine(state, exchange)));
                AssertDecisionCopyFits(grid);
                // The mockup pass (MOCKUP-PASS M11): the responses under their eyebrow, in compact
                // rows shorter than the rows they replace; the receipt's kicker over the saved
                // question, which is untouched; the week's count beside the receipt line, never in it.
                Assert.That(ColumnWords(answers), Does.Contain("YOUR RESPONSE"));
                Assert.That(grid.GetComponent<GridLayoutGroup>().cellSize.y, Is.LessThan(78f * Hud.FontScale), "Compact rows.");
                Assert.That(LastActive("Jury question").GetComponent<TMP_Text>().text, Is.EqualTo(exchange.question), "The saved question, word for word.");
                string kicker = FinaleQuestions.Kicker(state, exchange);
                var over = LastActive(EpisodeHud.JuryKickerName);
                if (kicker == null) Assert.That(over, Is.Null, "No receipt, no kicker.");
                else
                {
                    Assert.That(over.GetComponent<TMP_Text>().text, Is.EqualTo(kicker));
                    Assert.That(over.IsChildOf(LastActive(EpisodeHud.JuryQuestionPanelName)), Is.True, "Over the question, in its panel.");
                }
                string tally = FinaleQuestions.ReceiptTally(state, exchange);
                var count = LastActive(EpisodeHud.JuryReceiptTallyName);
                if (tally == null) Assert.That(count, Is.Null, "No count for a receipt that is not about a vote.");
                else
                {
                    Assert.That(count.GetComponent<TMP_Text>().text, Is.EqualTo(tally));
                    Assert.That(count.parent, Is.SameAs(LastActive(EpisodeHud.JuryReceiptLineName).parent), "Beside the receipt line.");
                }
                // The week's recap headline only where it adds: under a receipt about that week's
                // vote whose line does not say who went (review correction 19).
                bool recapAdds = FinaleQuestions.RecapAdds(state, exchange)
                    && WeeklyRecap.Build(state, FinaleQuestions.ReceiptWeek(state, exchange).Value).evicted != null;
                Assert.That(LastActive(EpisodeHud.JuryRecapName) != null, Is.EqualTo(recapAdds), "The recap headline only where it adds.");
                AssertDecisionCopyFits(LastActive(EpisodeHud.JuryAskerColumnName));
                AssertDecisionCopyFits(LastActive(EpisodeHud.JuryReceiptColumnName));
                if (!larger && Application.isBatchMode) yield return CaptureFraming("endgame-history-question", settle: false);
                director.ClosePanels();
                yield return null;
            }
            yield return ApplyTextSize(false);

            yield return OpenFinalePanel();
            ButtonWithCaption(FinaleQuestions.Caption(FinaleQuestions.Own)).onClick.Invoke();
            yield return Frames(2);
            var after = director.Snapshot;
            Assert.That(after.juryExchanges[after.juryQuestionIndex].answerChoice, Is.EqualTo(FinaleQuestions.Own));
            string note = after.events.Last(entry => entry.kind == "jury-answer").text;
            Assert.That(LastActive(EpisodeHud.JuryReactionName)?.GetComponent<TMP_Text>().text, Is.EqualTo(note), "The engine's own note.");
            yield return ReloadEpisode();
            yield return OpenFinalePanel();
            yield return Frames(1);
            Assert.That(LastActive(EpisodeHud.JuryReactionName)?.GetComponent<TMP_Text>().text, Is.EqualTo(note), "It survives a reload.");
        }
    }
}
