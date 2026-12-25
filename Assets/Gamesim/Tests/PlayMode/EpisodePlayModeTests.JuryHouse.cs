using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Gamesim.Episode;
using Gamesim.Presentation;
using Gamesim.Simulation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Gamesim.Tests.PlayMode
{
    public sealed partial class EpisodePlayModeTests
    {
        /// <summary>
        /// The jury house as drawn, both views of it (UI-UX-PASS-PLAN E1): the jurors it opens on, a card
        /// each with a photo slot and a band word, a row at a time for a large jury; and the lounge, the
        /// tableau with its two cards. Every line fits. The views are turned in place, since a render is
        /// synchronous and a capture's canvas goes with the capture, and left on the jurors' first row.
        /// </summary>
        private void AssertTheJuryHouse(EpisodeState state)
        {
            Assert.That(director.InJuryHouse, Is.True);
            // The band names the screen; the head is the jury's size, and does not say the name
            // again over it (UI-UX-PASS-PLAN E0).
            Assert.That(Words(LastActive("Phase band")), Does.Contain("THE JURY HOUSE"), "The band names the screen.");
            string head = Words(LastActive(EpisodeHud.ScreenHeadName));
            Assert.That(head, Does.Not.Contain("THE JURY HOUSE"), "The head does not repeat the band's title.");
            Assert.That(head, Does.Contain("JUROR").And.Contain("ONE DECISION"), "The head is the jury's size.");
            // One way out (menu slice 2): over the station's panel the way back to it, in the band at
            // the top left; over the house the panel's own Close, and no row of its own either way.
            var back = director.GetComponentInChildren<EpisodeHud>().DecisionPageBackControl;
            if (director.JuryHouseOverTheHouse) Assert.That(back, Is.Null, "Over the house the panel's Close is the way out.");
            else
            {
                Assert.That(back, Is.Not.Null, "Over the station's panel, the way back to it.");
                Assert.That(WayOut.CaptionOf(back), Is.EqualTo(EpisodeDirector.JuryHouseBackCaption(director.Snapshot)), "It names the panel it goes back to.");
            }
            var jurors = FinalistRead.Jurors(state);
            Assert.That(jurors, Is.Not.Empty);

            // It opens on the jurors; the lounge is the other pill's.
            Assert.That(ButtonWithCaptionOrNull(EpisodeHud.JurorsViewCaption), Is.Not.Null, "The way to the jurors,");
            Assert.That(ButtonWithCaptionOrNull(EpisodeHud.JuryLoungeCaption), Is.Not.Null, "and to the lounge.");
            foreach (var part in new[] { EpisodeHud.JuryTableauName, EpisodeHud.JuryHighlightsName, EpisodeHud.JuryMattersName })
                Assert.That(LastActive(part), Is.Null, part + " is the lounge's.");
            var bands = JuryHouseRead.Bands.Select(band => band.ToUpperInvariant()).ToArray();
            var read = new List<string>();
            int row = 1;
            for (; row <= jurors.Count; row++)
            {
                var showing = jurors.Where(juror => LastActive(EpisodeHud.JurorCardPrefix + juror.name) != null).ToList();
                Assert.That(showing, Is.Not.Empty, "Row " + row + " of the jurors has some.");
                foreach (var juror in showing)
                {
                    read.Add(juror.id);
                    var card = LastActive(EpisodeHud.JurorCardPrefix + juror.name);
                    Assert.That(card.GetComponentsInChildren<CharacterPortraitBinding>(true), Has.Length.EqualTo(1), "A photo slot bound to them.");
                    var band = card.GetComponentsInChildren<TMP_Text>().Single(text => text.name == EpisodeHud.JurorBandName);
                    Assert.That(bands, Does.Contain(band.text), juror.name + "'s band is one of the six words.");
                    Assert.That(band.text, Is.EqualTo(JuryHouseRead.ReadJuror(state, juror.id).band.ToUpperInvariant()), "The band the read gives.");
                    Assert.That(card.GetComponentsInChildren<Button>(), Is.Empty, "Observe only: nothing on a card acts.");
                    AssertDecisionCopyFits(card);
                }
                Assert.That(ButtonWithCaptionOrNull(EpisodeHud.PreviousJurorsCaption) != null, Is.EqualTo(row > 1), "A way back from a later row only.");
                var pager = LastActive(EpisodeHud.JurorPagerName);
                if (pager != null) AssertDecisionCopyFits(pager);
                if (ButtonWithCaptionOrNull(EpisodeHud.NextJurorsCaption) == null) break;
                TurnTheJuryHouse(EpisodeHud.NextJurorsCaption);
            }
            Assert.That(read, Is.EqualTo(jurors.Select(juror => juror.id)), "A card for every juror, once, in the read's order.");
            Assert.That(LastActive(EpisodeHud.JurorCountName) != null, Is.EqualTo(row > 1), "One row has nothing to turn.");
            for (; row > 1; row--) TurnTheJuryHouse(EpisodeHud.PreviousJurorsCaption);
            Assert.That(director.GetComponentsInChildren<Button>().Any(button => button.IsActive() && IsFinalChoiceControl(button.name)), Is.False,
                "Nothing in the jury house makes the final choice.");

            // MOCKUP-PASS M12: the tableau, a callout per juror in their recorded words or the
            // band's reason, the highlights beside it, and the observe-only chip - none a control.
            TurnTheJuryHouse(EpisodeHud.JuryLoungeCaption);
            Assert.That(jurors.All(juror => LastActive(EpisodeHud.JurorCardPrefix + juror.name) == null), Is.True, "The cards are the other view's.");
            Assert.That(LastActive(EpisodeHud.JuryMattersName), Is.Not.Null, "What matters to this jury.");
            var tableau = LastActive(EpisodeHud.JuryTableauName);
            Assert.That(tableau, Is.Not.Null, "The jury as a tableau.");
            Assert.That(tableau.GetComponentsInChildren<Button>(), Is.Empty, "Observe only: the tableau is not a control.");
            foreach (var juror in jurors)
            {
                var callout = LastActive(EpisodeHud.JurorCalloutPrefix + juror.name);
                Assert.That(callout, Is.Not.Null, juror.name + " has a callout.");
                Assert.That(callout.IsChildOf(tableau), Is.True);
                var said = JuryHouseRead.Line(state, juror.id);
                var line = callout.GetComponentsInChildren<TMP_Text>().Single(text => text.name == "Callout line").text;
                if (said.when != null) Assert.That(line, Does.StartWith(said.when + ": “"), juror.name + "'s own recorded words, dated.");
                else Assert.That(line, Is.EqualTo(said.words), juror.name + "'s reason, unquoted.");
                if (said.noteTail != null) Assert.That(line, Does.EndWith("” · " + said.noteTail), "The note under their name, without the name again.");
                // The screen's own wording, never the juror's: a recorded question or plea may say
                // "feel" ("Do you feel any remorse…"), and it is quoted, not the screen's claim.
                int open = line.IndexOf('“'), close = line.LastIndexOf('”');
                string wording = said.quoted && open >= 0 && close > open ? line.Remove(open, close - open + 1) : line;
                Assert.That(wording, Does.Not.Contain("feel"), "Never worded as how they feel about you.");
                AssertDecisionCopyFits(callout);
            }
            var highlights = LastActive(EpisodeHud.JuryHighlightsName);
            Assert.That(highlights, Is.Not.Null, "The season's highlights beside the tableau.");
            Assert.That(highlights.GetSiblingIndex(), Is.LessThan(LastActive(EpisodeHud.JuryMattersName).GetSiblingIndex()), "Over what the jury values.");
            var observe = LastActive(EpisodeHud.ObserveOnlyName);
            Assert.That(observe, Is.Not.Null, "Observe only.");
            Assert.That(observe.IsChildOf(LastActive(EpisodeHud.ScreenHeadName)), Is.True, "In the head.");
            Assert.That(observe.GetComponentInParent<Button>(), Is.Null, "A chip, not a control.");
            TurnTheJuryHouse(EpisodeHud.JurorsViewCaption);
            Assert.That(LastActive(EpisodeHud.JuryTableauName), Is.Null, "Back on the jurors.");
        }

        /// <summary>Presses one of the jury house's own turns - a view's pill or a row's - where it stands. Nothing commits.</summary>
        private void TurnTheJuryHouse(string caption)
        {
            long revision = director.Snapshot.revision;
            ButtonWithCaption(caption).onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            Assert.That(director.InJuryHouse, Is.True, caption + " keeps the jury house open,");
            Assert.That(director.Snapshot.revision, Is.EqualTo(revision), "and commits nothing.");
        }

        /// <summary>
        /// That the jury house is a page at the resting text (UI-UX-PASS-PLAN E1), whichever row of the
        /// jurors shows and in the lounge, turned in place and left on the jurors' first row. At the
        /// larger text it scrolls, and this logs how far.
        /// </summary>
        private void AssertTheJuryHouseHolds(string where, bool larger)
        {
            void Holds(string view)
            {
                if (larger) LogTheFit(where + view);
                else AssertItHolds(where + view);
            }
            Holds(", the jurors");
            int row = 1;
            for (; ButtonWithCaptionOrNull(EpisodeHud.NextJurorsCaption) != null; row++)
            {
                TurnTheJuryHouse(EpisodeHud.NextJurorsCaption);
                Holds(", row " + (row + 1) + " of the jurors");
            }
            for (; row > 1; row--) TurnTheJuryHouse(EpisodeHud.PreviousJurorsCaption);
            TurnTheJuryHouse(EpisodeHud.JuryLoungeCaption);
            Holds(", the lounge");
            TurnTheJuryHouse(EpisodeHud.JurorsViewCaption);
        }

        /// <summary>
        /// ENDGAME-PLAN F4's jury house, from its two doors: a free tile in the window at three and
        /// a row after the Final 2's own controls. Each juror is a card with the band the read
        /// gives, and a callout in the lounge, at every text size, each view one page on the 16:9
        /// frame at the resting text; nothing is committed; leaving goes back to the panel it opened
        /// over, and opening it again starts from the jurors.
        /// </summary>
        [UnityTest]
        public IEnumerator Endgame_TheJuryHouseOpensFromTheWindowAndFromTheFinalTwo()
        {
            HoldTheHouseForTheFixture();
            yield return InstallDiaryFixture(
                state => state.phase == EpisodePhase.Social && state.Active.Count() == 3
                    && state.Active.Any(actor => actor.isPlayer) && state.pendingDiary == null,
                "the player in the window at three");
            yield return PutAwayTheCards();
            foreach (var (textSize, larger) in TextScales.Steps)
            {
                yield return ApplyTextSize(textSize);
                yield return OpenFreeTime();
                var before = director.Snapshot;
                var tile = ButtonWithCaption(EpisodeDirector.JuryHouseCaption);
                Assert.That(tile.transform.IsChildOf(LastActive(EpisodeHud.HouseMovesName)), Is.True, "A tile among the moves at three.");
                tile.onClick.Invoke();
                yield return null; yield return null;
                Canvas.ForceUpdateCanvases();
                AssertTheJuryHouse(before);
                AssertEquivalent(before, director.Snapshot);
                // A station screen at three (UI-UX-PASS-PLAN E0): the window's way on and its
                // unused-actions note, which cut the juror cards mid-sentence, are not pinned under it.
                string where = "The jury house at three" + (larger ? " " + TextScales.At(textSize) : "");
                AssertAStationScreen(where, larger);
                if (Application.isBatchMode)
                {
                    AssertTheJuryHouseHolds(where, larger);
                    yield return CaptureFraming("endgame-jury-house-three" + TextScales.Suffix(textSize), settle: false,
                        inspect: frame => AssertTheJuryHouseHolds(where + " on the 16:9 frame", larger));
                    TurnTheJuryHouse(EpisodeHud.JuryLoungeCaption);
                    yield return CaptureFraming("endgame-jury-lounge-three" + TextScales.Suffix(textSize), settle: false);
                }
                ButtonWithCaption(EpisodeDirector.BackToPreparationCaption).onClick.Invoke();
                yield return null; yield return null;
                Assert.That(director.InJuryHouse, Is.False);
                Assert.That(Words(LastActive(EpisodeHud.ScreenHeadName)), Does.Contain(EpisodeDirector.EndgamePreparationTitle), "Back in the window.");
                // Back where the window keeps it: pinned under the panel, except under a house event,
                // whose choices keep the panel and whose way on stays inline after them (Render).
                var wayOn = FindButton(EpisodeDirector.BeginNextCompetitionCaption).transform;
                var layout = director.GetComponentInChildren<EpisodeHud>().CurrentActivityLayout;
                Assert.That(wayOn.parent, Is.SameAs(LastActive(layout == EpisodeHud.ActivityLayout.HouseEvent ? "Episode content" : "Episode panel")),
                    "The window's way on is back once the jury house is left; it stands under " + HierarchyPath(wayOn.parent) + " on the " + layout + " layout.");
                director.ClosePanels();
                yield return null;
            }
            yield return ApplyTextSize(false);

            // The Final 2: the door is a row after the questioning's own controls. The house is held
            // again: the reload replaced the director the first hold stopped.
            HoldTheHouseForTheFixture();
            yield return InstallFinaleFixture(true);
            yield return PutAwayTheCards();
            yield return OpenFinalePanel();
            Canvas.ForceUpdateCanvases();
            var state = director.Snapshot;
            Assume.That(state.phase, Is.EqualTo(EpisodePhase.JuryQuestioning));
            var door = ButtonWithCaption(EpisodeDirector.JuryHouseCaption);
            var controls = door.transform.parent.GetComponentsInChildren<Button>().Where(button => button.transform.parent == door.transform.parent).ToList();
            Assert.That(controls.Last(), Is.SameAs(door), "The door comes after the panel's own controls, so the opening focus stays where it was.");
            door.onClick.Invoke();
            yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
            AssertTheJuryHouse(state);
            AssertEquivalent(state, director.Snapshot);
            ButtonWithCaption(EpisodeDirector.BackToQuestioningCaption).onClick.Invoke();
            yield return null; yield return null;
            Assert.That(director.InJuryHouse, Is.False);
            Assert.That(director.GetComponentsInChildren<Button>().Any(button => button.IsActive()
                && (button.name == EpisodeHud.JuryContinueCaption || button.name.StartsWith("A · "))), Is.True, "Back at the questions.");
            if (Application.isBatchMode)
            {
                door = ButtonWithCaption(EpisodeDirector.JuryHouseCaption);
                door.onClick.Invoke();
                yield return null; yield return null;
                Assert.That(LastActive(EpisodeHud.JuryTableauName), Is.Null, "It opens on the jurors each time.");
                yield return CaptureFraming("endgame-jury-house", settle: false,
                    inspect: frame => AssertTheJuryHouseHolds("The jury house at the Final 2 on the 16:9 frame", false));
                director.CloseJuryHouse();
            }

            // The Final 2 under the finale rules (MOCKUP-PASS M12): what the jury values by theme,
            // and tonight's question on top of the highlights before it is answered.
            HoldTheHouseForTheFixture();
            yield return InstallFinaleFixture(true, finaleRules: true);
            yield return PutAwayTheCards();
            yield return OpenFinalePanel();
            var ruled = director.Snapshot;
            Assert.That(ruled.phase, Is.EqualTo(EpisodePhase.JuryQuestioning));
            Assert.That(EpisodeEngine.FinaleOn(ruled), Is.True);
            ButtonWithCaption(EpisodeDirector.JuryHouseCaption).onClick.Invoke();
            yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
            AssertTheJuryHouse(ruled);
            AssertEquivalent(ruled, director.Snapshot);
            TurnTheJuryHouse(EpisodeHud.JuryLoungeCaption);
            string matters = Words(LastActive(EpisodeHud.JuryMattersName));
            Assert.That(FinalArgument.Themes.Any(theme => matters.Contains(FinalArgument.Value(theme))), Is.True, "What the jury values, by theme.");
            var asked = ruled.juryExchanges[ruled.juryQuestionIndex];
            string highlights = Words(LastActive(EpisodeHud.JuryHighlightsName));
            Assert.That(highlights, Does.Contain("Tonight · " + JuryHouseRead.ShortName(ruled, asked.questionerId) + " " + JuryHouseRead.Asked(ruled, asked)),
                "Tonight's question on top of the season.");
            Assert.That(highlights, Does.Not.Contain("took your answer").And.Not.Contain("was not moved"), "Nothing says how an answer will land before it is given.");
            if (Application.isBatchMode)
                yield return CaptureFraming("endgame-jury-house-finale", settle: false,
                    inspect: frame => AssertItHolds("The jury lounge under the finale rules on the 16:9 frame"));
            director.CloseJuryHouse();
            yield return null;
        }

        /// <summary>
        /// UI-UX-PASS-PLAN E1 on a season as the director starts one, of the default eight and of the
        /// twelve a player can seat at most, played to a Final 2 the player is in, with a jury of six and
        /// of ten: the jury house's two views and every page of the final case's moments are one page
        /// each on the 16:9 frame at the resting text, before a narrative is chosen and after. A jury of
        /// ten turns its cards a row at a time.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Endgame_TheEndgamesTwoReadsHoldInAFreshSeason([Values(8, 12)] int house)
        {
            HoldTheHouseForTheFixture();
            var state = FreshFinalTwo(house);
            yield return UvpInstall(state);
            yield return PutAwayTheCards();
            yield return OpenFinalePanel();
            state = director.Snapshot;
            string season = " in a season of " + house;

            ButtonWithCaption(EpisodeDirector.JuryHouseCaption).onClick.Invoke();
            yield return Frames(2);
            AssertTheJuryHouse(state);
            Assert.That(ButtonWithCaptionOrNull(EpisodeHud.NextJurorsCaption) != null, Is.EqualTo(house == 12), "Six jurors stand on one row, and ten on two.");
            if (house == 12)
            {
                TurnTheJuryHouse(EpisodeHud.NextJurorsCaption);
                yield return Frames(2);
                AssertTheKeyboardIsOn(EpisodeHud.PreviousJurorsCaption, "The jurors' last row");
                TurnTheJuryHouse(EpisodeHud.PreviousJurorsCaption);
                yield return Frames(2);
                AssertTheKeyboardIsOn(EpisodeHud.NextJurorsCaption, "The jurors' first row again");
            }
            if (Application.isBatchMode)
            {
                yield return CaptureFraming("endgame-jury-house-season-" + house, settle: false,
                    inspect: frame => AssertTheJuryHouseHolds("The jury house" + season + " on the 16:9 frame", false));
                TurnTheJuryHouse(EpisodeHud.JuryLoungeCaption);
                yield return CaptureFraming("endgame-jury-lounge-season-" + house, settle: false);
            }
            ButtonWithCaption(EpisodeDirector.BackToQuestioningCaption).onClick.Invoke();
            yield return Frames(1);

            ButtonWithCaption(EpisodeDirector.FinalCaseCaption).onClick.Invoke();
            yield return Frames(2);
            yield return ReadTheMoments(state, FinalArgument.Moments(state), "The final case" + season);
            if (Application.isBatchMode)
                yield return CaptureFraming("endgame-final-case-season-" + house, settle: false,
                    inspect: frame => AssertTheMomentPagesHold("The final case" + season + " on the 16:9 frame", false));
            foreach (var theme in FinalArgument.Themes)
            {
                ButtonWithCaption(FinalArgument.Label(theme)).onClick.Invoke();
                yield return Frames(1);
                yield return ReadTheMoments(state, FinalArgument.InOrderFor(FinalArgument.Moments(state), theme), "The final case" + season + " for " + theme);
            }
            if (Application.isBatchMode)
                yield return CaptureFraming("endgame-final-case-chosen-season-" + house, settle: false,
                    inspect: frame => AssertTheMomentPagesHold("The final case" + season + ", chosen, on the 16:9 frame", false));
            AssertEquivalent(state, director.Snapshot);
            director.ClosePanels();
            yield return null;
        }

        /// <summary>A season of <paramref name="house"/> as the director starts one, walked to the first the player reaches the Final 2 in.</summary>
        private static EpisodeState FreshFinalTwo(int house)
        {
            foreach (uint seed in UvpSeeds(house == 12 ? 23u : 11u, 60))
            {
                var start = SeasonBuilder.Create(new SeasonBuilder.Choice { HouseSize = house }, seed);
                ShippedRules.ApplyFresh(start);
                var engine = new EpisodeEngine(start);
                for (int guard = 0; guard < 600; guard++)
                {
                    var now = engine.Snapshot;
                    if (now.Find(now.playerId).status != ContestantStatus.Active) break;
                    if (now.phase == EpisodePhase.JuryQuestioning)
                    {
                        Debug.Log("[Gamesim] The Final 2 of a season of " + house + " is seed " + seed + "'s.");
                        return now;
                    }
                    var result = engine.Apply(NextCommand(now));
                    Assert.That(result.accepted, Is.True, result.reason);
                }
            }
            Assert.Fail("No season of " + house + " in sixty seats the player at the Final 2.");
            return null;
        }
    }
}
