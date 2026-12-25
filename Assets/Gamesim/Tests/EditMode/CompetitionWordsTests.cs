using System;
using System.Linq;
using System.Text.RegularExpressions;
using Gamesim.Presentation;
using Gamesim.Simulation;
using NUnit.Framework;

namespace Gamesim.Tests.EditMode
{
    /// <summary>
    /// The competition's words to the player (UI-UX-PASS-PLAN C0, decision 12): the Score details
    /// page says how the player entered and what they brought, the briefing's cards say what each
    /// way in does for them, and none of it is a number of the engine's.
    /// </summary>
    public sealed class CompetitionWordsTests
    {
        [Test]
        public void TheDetailsSayHowThePlayerEnteredAndWhatTheyBroughtAndNeverANumber()
        {
            var state = Fixture(1708, EpisodePhase.HoH);
            string played = CompetitionWords.Explanation(Apply(state, EpisodeCommandKind.Compete, .371));
            Assert.That(played, Does.StartWith("You competed: your performance counted"));
            Assert.That(played, Does.Contain("Your preparation counted."));
            Assert.That(played, Does.Contain("The week's events gave you an edge."));
            Assert.That(played, Does.Contain("The story so far weighed on you."));
            Assert.That(played, Does.EndWith(CompetitionWords.Close));
            AssertNoNumber(played);

            string simulated = CompetitionWords.Explanation(Apply(state, EpisodeCommandKind.SimulateCompetition, 0));
            Assert.That(simulated, Does.StartWith("You let the day decide"));
            Assert.That(simulated, Does.Contain("Your preparation counted."));
            AssertNoNumber(simulated);

            string thrown = CompetitionWords.Explanation(Apply(state, EpisodeCommandKind.ThrowCompetition, 0));
            Assert.That(thrown, Does.StartWith("You threw it"));
            Assert.That(thrown, Does.Contain("the day can still hand you the win"));
            Assert.That(thrown, Does.Not.Contain("preparation"), "A throw gives every bonus up, and the words count none.");
            AssertNoNumber(thrown);
        }

        [Test]
        public void AnEarlierSeasonsPlayedCompetitionCountsOnlyTheStory()
        {
            // Through rules 2 a played competition reads the storyline and nothing banked; a
            // simulated one reads the preparation and the week's events and no storyline.
            var state = Fixture(1708, EpisodePhase.HoH);
            state.competitionRulesVersion = 2;
            string played = CompetitionWords.Explanation(Apply(state, EpisodeCommandKind.Compete, .5));
            Assert.That(played, Does.Not.Contain("preparation").And.Not.Contain("week's events"));
            Assert.That(played, Does.Contain("The story so far weighed on you."));
            string simulated = CompetitionWords.Explanation(Apply(state, EpisodeCommandKind.SimulateCompetition, 0));
            Assert.That(simulated, Does.Contain("Your preparation counted.").And.Contain("The week's events gave you an edge."));
            Assert.That(simulated, Does.Not.Contain("story so far"));
        }

        [Test]
        public void AVetoNomineeAndAHaveNotAreToldWhatTheyBrought()
        {
            var state = Fixture(1708, EpisodePhase.Veto);
            if (!state.nominees.Contains(state.playerId)) state.nominees[0] = state.playerId;
            // A season that plays Have-Nots, with the player one of this week's: the engine refuses a
            // Have-Not in a season without them.
            state.haveNotRulesStartWeek = 1;
            state.haveNots.Add(state.playerId);
            string words = CompetitionWords.Explanation(Apply(state, EpisodeCommandKind.Compete, .5));
            Assert.That(words, Does.Contain("On the block, you had something extra to fight for."));
            Assert.That(words, Does.Contain("A Have-Not competes tired, and you were one."));
            AssertNoNumber(words);

            var plain = Fixture(1708, EpisodePhase.HoH);
            Assert.That(CompetitionWords.Explanation(Apply(plain, EpisodeCommandKind.Compete, .5)),
                Does.Not.Contain("On the block").And.Not.Contain("Have-Not"), "Neither is said of a houseguest who is neither.");
        }

        [Test]
        public void AWatcherIsToldTheyWereNotInTheField()
        {
            var state = Fixture(1708, EpisodePhase.HoH);
            state.previousHohId = state.playerId;
            Assert.That(EpisodeEngine.CompetitionPlayers(state).Any(actor => actor.isPlayer), Is.False, "The outgoing Head of Household sits this one out.");
            var watched = Apply(state, EpisodeCommandKind.Advance, 0);
            Assert.That(watched.competitionResolved, Is.True);
            Assert.That(CompetitionWords.Explanation(watched), Is.EqualTo(CompetitionWords.Watched));
            Assert.That(CompetitionWords.Explanation(null), Is.EqualTo(CompetitionWords.DetailsFallback), "A card played without a season explains in the fallback's words.");
        }

        [Test]
        public void TheWaysInSayWhatTheyDoForThePlayer()
        {
            foreach (int rules in new[] { 2, 3, 4 })
            {
                Assert.That(CompetitionWords.SimulateDescription(rules), Does.StartWith("Let the day decide"));
                Assert.That(CompetitionWords.ThrowDescription(rules), Does.StartWith("You compete to lose"));
                foreach (string words in new[] { CompetitionWords.SimulateDescription(rules), CompetitionWords.ThrowDescription(rules),
                    CompetitionWords.PerformanceRule("0–3", false), CompetitionWords.PerformanceRule("0–3", true), CompetitionWords.EarnedRule(3),
                    CompetitionWords.AttemptRule(false), CompetitionWords.AttemptRule(true), CompetitionWords.QuizLeaveRule,
                    CompetitionWords.RankedDescription, CompetitionWords.QuizRankedDescription, CompetitionWords.RankedPolicy,
                    CompetitionWords.QuizRankedPolicy, CompetitionWords.RankedFinish, CompetitionWords.LeavingDoes(false), CompetitionWords.LeavingDoes(true) })
                    AssertNoJargon(words);
            }
            Assert.That(CompetitionWords.ThrowDescription(4), Does.Contain("about nine times in ten"), "The pin the play-mode suite reads the throw by.");
            Assert.That(CompetitionWords.ThrowDescription(3), Does.Contain("you may still win"));
            Assert.That(CompetitionWords.EarnedRule(3), Does.Contain("your preparation (3 of 5)"), "The player's banked preparation, as the diary counts it.");
            Assert.That(CompetitionWords.EarnedRule(0), Does.Not.Contain("of 5"));
            Assert.That(CompetitionWords.EarnedRule(3), Does.StartWith("Play it, let the day decide or take the accessible alternative:"),
                "The three ways in that keep what was earned; a throw gives it up, and its own card says so.");
            Assert.That(CompetitionWords.EarnedRule(3), Does.Not.Contain("However you enter"));
        }

        /// <summary>
        /// The real attempt's words say what happens to the board when the player leaves it: it waits, except a quiz's
        /// after its first answer, whose words never promise that it does.
        /// </summary>
        [Test]
        public void TheRealAttemptSaysWhatLeavingItDoes()
        {
            foreach (string words in new[] { CompetitionWords.AttemptRule(false), CompetitionWords.RankedDescription, CompetitionWords.RankedPolicy })
                Assert.That(words, Does.Contain("same board waits for you"), words);
            Assert.That(CompetitionWords.LeavingDoes(false), Does.Contain("same board will be waiting"));
            var counted = new[] { CompetitionWords.QuizRankedDescription, CompetitionWords.QuizRankedPolicy, CompetitionWords.QuizLeaveRule, CompetitionWords.LeavingDoes(true) };
            foreach (string words in counted.Concat(new[] { CompetitionWords.AttemptRule(true) }))
                Assert.That(words, Does.Not.Contain("same board"), "An answered quiz is counted when it is left: " + words);
            foreach (string words in counted) Assert.That(words, Does.Contain("as it stands"), words);
            foreach (bool quiz in new[] { false, true })
                Assert.That(CompetitionWords.AttemptRule(quiz), Does.StartWith("Practice never changes your season.").And.Contain("Pausing stops the clock"));
            foreach (string words in new[] { CompetitionWords.RankedDescription, CompetitionWords.QuizRankedDescription })
                Assert.That(words, Does.StartWith("This one counts."), words);
        }

        /// <summary>
        /// B9 (B9-BALANCE-PLAN §4.7): the briefing's earned line counts preparation out of the season's own limit. A season
        /// before B9's tuning reads the sentence it always read, byte for byte; under tuning 1 the count is out of the study's
        /// limit, and the line says a weekly competition uses it up instead of that it carries over.
        /// </summary>
        [Test]
        public void TheEarnedLineCountsPreparationOutOfTheSeasonsOwnLimit()
        {
            var state = Fixture(1708, EpisodePhase.HoH);
            Assert.That(state.tuningRulesVersion, Is.Zero);
            foreach (int banked in new[] { 0, 1, 3, 5 })
            {
                state.playerStudyBonus = banked;
                Assert.That(CompetitionWords.EarnedRule(state), Is.EqualTo(CompetitionWords.EarnedRule(banked)), "Tuning 0 with " + banked + " banked.");
            }
            Assert.That(CompetitionWords.EarnedRule((EpisodeState)null), Is.EqualTo(CompetitionWords.EarnedRule(0)));

            state.tuningRulesVersion = TuningRules.Bands;
            state.playerStudyBonus = 1;
            string tuned = CompetitionWords.EarnedRule(state);
            Assert.That(tuned, Does.Contain("your preparation (1 of " + TuningRules.PreparationOutOf(state) + ")"));
            Assert.That(tuned, Does.Not.Contain("of 5").And.Not.Contain("carries over"));
            Assert.That(tuned, Does.Contain("A weekly Head of Household or veto you enter uses your preparation up"));
            Assert.That(tuned, Does.StartWith("Play it, let the day decide or take the accessible alternative:"));
            AssertNoJargon(tuned);
            // The final week of this house of six, where tuning 1's dropped small-house boost counted out of two ("1 of 2").
            foreach (var gone in state.contestants.Where(c => !c.isPlayer).Skip(2)) gone.status = ContestantStatus.Evicted;
            Assert.That(TuningRules.FinalWeek(state), Is.True, "Precondition: the final week of a house of six.");
            Assert.That(CompetitionWords.EarnedRule(state), Does.Contain("your preparation (1 of 1)"),
                "Tuning 1 counts out of one in every house, its final week too.");
            state.playerStudyBonus = 0;
            Assert.That(CompetitionWords.EarnedRule(state), Does.Not.Contain("preparation ("), "Nothing banked, no count.");
        }

        [Test]
        public void TheEnginesScaffoldingIsNeverAStoryLine()
        {
            // The phase markers and the competition's arithmetic are the record's, left out by every
            // reader that lists events for the player; everything that happened stays a line.
            foreach (string kind in new[] { "phase", "competition-standings", "competition-performance" })
                Assert.That(EpisodeEngine.IsScaffolding(kind), Is.True, kind);
            foreach (string kind in new[] { "conversation", "eviction", "competition", "competition-definition", EpisodeEngine.ThrowEventKind, "", null })
                Assert.That(EpisodeEngine.IsScaffolding(kind), Is.False, kind ?? "null");
        }

        [Test]
        public void TheCardsLinesAndTheFinalPartsRuleAreThePlayersWords()
        {
            foreach (string words in new[] { CompetitionWords.ResultFooter, CompetitionWords.StandingsHeading, CompetitionWords.DetailsHeading,
                CompetitionWords.DetailsFallback, CompetitionWords.PracticePolicy, CompetitionWords.Close, CompetitionWords.Watched, FinalBracket.ScoringLine })
            {
                AssertNoJargon(words);
                AssertNoNumber(words);
            }
            Assert.That(CompetitionWords.ResultFooter, Is.EqualTo("Decided on the day. Practice helps; a close race can go either way."));
            Assert.That(CompetitionWords.StandingsHeading, Is.EqualTo("HOW THEY PLACED"));
        }

        [Test]
        public void HasDecimalFindsACompositeScoreAndNotARankOrACount()
        {
            Assert.That(CompetitionWords.HasDecimal("6.42"), Is.True);
            Assert.That(CompetitionWords.HasDecimal("2.  Maya Hassan   6.42  ·  winner"), Is.True);
            Assert.That(CompetitionWords.HasDecimal("Your attempt  ·  held 12.4 s  ·  performance 64%"), Is.True,
                "The player's own measure may carry one; the sweeps exempt that label by its name.");
            Assert.That(CompetitionWords.HasDecimal("1"), Is.False);
            Assert.That(CompetitionWords.HasDecimal("Your attempt  ·  7 / 9 targets hit  ·  performance 78%"), Is.False);
            Assert.That(CompetitionWords.HasDecimal("WEEK 2  ·  HEAD OF HOUSEHOLD  ·  ENDURANCE"), Is.False);
            Assert.That(CompetitionWords.HasDecimal(null), Is.False);
        }

        private static void AssertNoNumber(string words) =>
            Assert.That(Regex.IsMatch(words, @"\d"), Is.False, "A number in the player's words: " + words);

        private static void AssertNoJargon(string words)
        {
            foreach (string jargon in new[] { "seeded", "Weighted", "weighted", "Ranked", "ranked", "commit", "LEGACY RULES", "statistics", "/5", "composite" })
                Assert.That(words, Does.Not.Contain(jargon), "'" + jargon + "' in the player's words: " + words);
        }

        /// <summary>A rules-4 season at its first competition with something of everything banked, as CompetitionRulesV4Tests builds one.</summary>
        private static EpisodeState Fixture(uint seed, EpisodePhase phase)
        {
            var state = ContentCatalog.Create(seed);
            state.competitionRulesVersion = 4; state.phase = phase;
            state.playerStudyBonus = 3; state.phaseEventCompBonus = 1;
            state.activeModifiers.Add(new StoryModifierState { id = "focus", name = "Distracted", weeksLeft = 2, competitionBonus = -1 });
            if (phase == EpisodePhase.Veto)
            {
                state.hohId = state.Active.First(actor => !actor.isPlayer).id;
                state.nominees = state.Active.Where(actor => actor.id != state.hohId).Take(2).Select(actor => actor.id).ToList();
                state.vetoPlayers = state.Active.Select(actor => actor.id).ToList();
            }
            return state;
        }

        private static EpisodeState Apply(EpisodeState state, EpisodeCommandKind kind, double performance)
        {
            var result = new EpisodeEngine(state).Apply(new EpisodeCommand
            {
                id = Guid.NewGuid().ToString("N"), actorId = state.playerId, expectedPhase = state.phase,
                expectedRevision = state.revision, kind = kind, performance = performance,
            });
            Assert.That(result.accepted, Is.True, result.reason);
            return result.state;
        }
    }
}
