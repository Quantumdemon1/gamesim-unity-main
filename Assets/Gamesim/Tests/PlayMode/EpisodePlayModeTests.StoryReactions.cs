using System.Collections;
using System.Linq;
using Gamesim.Episode;
using Gamesim.House;
using Gamesim.Persistence;
using Gamesim.Presentation;
using Gamesim.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace Gamesim.Tests.PlayMode
{
    /// <summary>
    /// The story's reactions in the house (the art brief's R4): a fallout acted out by the parts
    /// its beat names, a removal's nearest onlookers, the winner shocked at the jury's result and
    /// then winning, and the final eviction's juror and finalist. Asked of the bodies' recorded
    /// beats, which the primitive rig keeps exactly as a UMA body does.
    /// </summary>
    public sealed partial class EpisodePlayModeTests
    {
        private CharacterPresentation StoryBody(string id) =>
            SceneComponents<HouseNpc>().Single(npc => npc.Id == id).GetComponent<CharacterPresentation>();

        /// <summary>
        /// A season in the campaign (the block set) where the house has turned on one of its own: a legal history
        /// with the story system switched on, three houseguests holding grudges past forty against a
        /// fourth, and the arc started by the engine's own seam - its opener is the meeting that
        /// writes the blow-up's fallout. Week two at the earliest: in the first week only the
        /// first-night arc casts (EpisodeEngine.BeforeTheFirstAsk). Nothing waits on the week's house
        /// event: in the campaign one is always ready, and the probe of this search found no season
        /// otherwise. With <paramref name="suspend"/> off the house's world stays
        /// live (a storm-off walks in it), and the snapshot is not compared, because the world may
        /// commit a tick of its own as the season loads.
        /// </summary>
        private IEnumerator InstallTheHouseTurnsFixture(bool suspend = true)
        {
            EpisodeState fixture = null;
            for (uint seed = 1; seed <= 60 && fixture == null; seed++)
            {
                var engine = new EpisodeEngine(ContentCatalog.Create(seed));
                for (int guard = 0; guard < 120; guard++)
                {
                    var current = engine.Snapshot;
                    if (current.phase == EpisodePhase.Campaign && current.week >= 2 && current.Active.Count() >= 5 && current.pendingDiary == null
                        && current.Find(current.playerId).status == ContestantStatus.Active)
                    {
                        EpisodeEngine.EnableStory(current, current.week);
                        var npcs = current.Active.Where(actor => !actor.isPlayer).OrderBy(actor => actor.id, System.StringComparer.Ordinal).ToList();
                        var target = npcs.FirstOrDefault(actor => actor.id != current.hohId);
                        if (target == null) break;
                        foreach (var holder in npcs.Where(actor => actor.id != target.id).Take(3))
                            Grudges.Add(current, holder.id, target.id, 50, GrudgeCauses.Story);
                        if (EpisodeEngine.StartStory(current, "the-house-turns", StoryAnchors.BlockSet)
                            && EpisodeEngine.OpenStoryBeats(current).Any(beat => beat.contentId == "the-house-turns:turns")) fixture = current;
                        break;
                    }
                    if (current.phase == EpisodePhase.Finished) break;
                    Assert.That(engine.Apply(NextCommand(current)).accepted, Is.True);
                }
            }
            Assert.That(fixture, Is.Not.Null, "No bounded legal fixture where the house turns on somebody found.");
            if (suspend) director.SuspendNpcAutonomyForDiagnostics();
            new EpisodeSaveStore(director.SavePath).Save(fixture);
            yield return ReloadEpisode();
            if (suspend)
            {
                director.SuspendNpcAutonomyForDiagnostics();
                AssertEquivalent(fixture, director.Snapshot);
            }
            yield return null; yield return null;
        }

        /// <summary>
        /// The house turns on somebody, and the player sees it: the three who turned are furious, and
        /// the one they turned on storms off - by the parts the beat's own text names, nothing else.
        /// </summary>
        [UnityTest]
        public IEnumerator StoryReactions_TheHouseTurningIsActedOutByItsParts()
        {
            yield return InstallTheHouseTurnsFixture();
            var beat = EpisodeEngine.OpenStoryBeats(director.Snapshot).Single(item => item.contentId == "the-house-turns:turns");
            string Part(string role) => beat.cast.Single(part => part.role == role).contestantId;
            Assert.That(director.OpenSceneCard(beat.id), Is.True, "The meeting opens where the player stands.");
            yield return null;
            var option = beat.choices.First(c => !c.locked && !c.pickPerson && !c.conduct && !c.costsAction);
            ButtonWithCaption(EpisodeHud.EventChoiceCaption(option.label)).onClick.Invoke();
            yield return Frames(2);
            Assert.That(EpisodeEngine.OpenStoryBeats(director.Snapshot).Any(item => item.id == beat.id), Is.False, "The answer committed.");
            Assert.That(SceneComponents<CeremonyTakeover>().Any(card => card.IsPlaying && card.PlayingKind == StoryLog.Blowup), Is.True,
                "The blow-up gets its card.");
            foreach (var role in new[] { "AGGRESSOR1", "AGGRESSOR2", "AGGRESSOR3" })
                Assert.That(StoryBody(Part(role)).LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Furious), role + " is furious.");
            Assert.That(StoryBody(Part("TARGET")).LastReaction, Is.EqualTo(CharacterPresentation.Reaction.StormOff),
                "The one the house turned on storms off.");
            foreach (var card in SceneComponents<CeremonyTakeover>()) card.Cancel();
            yield return Frames(2);
        }

        /// <summary>
        /// Production removes somebody: they leave in tears, and the houseguest standing a metre away
        /// is shocked - while one across the house, out of sight of it, is not.
        /// </summary>
        [UnityTest]
        public IEnumerator StoryReactions_ARemovalsNearestOnlookersAreShocked()
        {
            yield return InstallRemovalAtFourFixture();
            var state = director.Snapshot;
            string removed = state.story.pendingRemovalId;
            var others = state.Active.Where(actor => !actor.isPlayer && actor.id != removed).Select(actor => actor.id).ToList();
            Assert.That(others.Count, Is.GreaterThanOrEqualTo(2), "Two houseguests besides the one leaving.");
            var removedBody = SceneComponents<HouseNpc>().Single(npc => npc.Id == removed);
            var near = SceneComponents<HouseNpc>().Single(npc => npc.Id == others[0]);
            var far = SceneComponents<HouseNpc>().Single(npc => npc.Id == others[1]);
            Assert.That(PutBodyAt(near, PointBeside(removedBody.transform.position, 1f)), Is.True, "One stands beside the one leaving,");
            Assert.That(PutBodyAt(far, PointAway(removedBody.transform.position, 6f)), Is.True, "and one well across the house.");
            yield return null;
            Assert.That(Flat(far.transform.position, removedBody.transform.position), Is.GreaterThan(StoryReactions.OnlookerRadius));
            yield return OpenFinalePanel();
            ButtonWithCaption("Begin the next competition").onClick.Invoke();
            yield return Frames(2);
            Assert.That(director.Snapshot.Find(removed).status, Is.EqualTo(ContestantStatus.Expelled));
            Assert.That(removedBody.GetComponent<CharacterPresentation>().LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Tearful),
                "The one removed leaves in tears.");
            Assert.That(near.GetComponent<CharacterPresentation>().LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Shocked),
                "The houseguest beside them is shocked.");
            Assert.That(far.GetComponent<CharacterPresentation>().LastReaction, Is.Not.EqualTo(CharacterPresentation.Reaction.Shocked),
                "The one across the house only turns to look.");
            foreach (var card in SceneComponents<CeremonyTakeover>()) card.Cancel();
            yield return Frames(2);
        }

        /// <summary>
        /// The season's winner waits for the jury card's result (MOCKUP-PASS-PLAN M36, decision D6):
        /// nothing as the votes begin to be read, the shock of it as the result shows, and the win
        /// after it.
        /// </summary>
        [UnityTest]
        public IEnumerator StoryReactions_TheWinnerIsShockedAtTheResultAndThenWins()
        {
            HoldTheHouseForTheFixture();
            yield return InstallFinaleFixture(false);
            director.SetCeremonyPace(CeremonyPace.Quick);
            try
            {
                yield return OpenFinalePanel();
                ButtonWithCaption(EpisodeHud.JurySkipCaption).onClick.Invoke();
                yield return Frames(2);
                ButtonWithCaption(EpisodeHud.SpeechContinueCaption).onClick.Invoke();
                yield return Frames(2);
                var before = director.Snapshot;
                ButtonWithCaption("Vote for " + before.Active.First().name + " to win").onClick.Invoke();
                yield return Frames(2);
                ButtonWithCaption("Continue episode").onClick.Invoke();
                yield return Frames(2);
                var state = director.Snapshot;
                Assert.That(state.phase, Is.EqualTo(EpisodePhase.Finished));
                var reveal = SceneComponents<JuryReveal>().Single();
                Assert.That(reveal.IsPlaying && !reveal.ShowingResult, Is.True, "The jury is being read.");
                var winner = StoryBody(state.winnerId);
                Assert.That(winner.LastReaction, Is.Not.EqualTo(CharacterPresentation.Reaction.Won), "The winner does not celebrate as the reading starts.");
                Assert.That(winner.LastReaction, Is.Not.EqualTo(CharacterPresentation.Reaction.Shocked));

                float deadline = Time.realtimeSinceStartup + 90f;
                while (!reveal.ShowingResult && reveal.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(reveal.ShowingResult, Is.True, "The card reached its result.");
                yield return Frames(2);
                Assert.That(winner.LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Shocked), "The winner is shocked at the result.");
                Assert.That(director.QueuedStoryReactions, Is.EqualTo(1), "and the win is waiting on the clock.");
                // Nobody is playing any more, and the room still turns: the runner-up and every juror in the house.
                var room = SceneComponents<HouseNpc>().Where(npc => npc.gameObject.activeInHierarchy && npc.Id != state.winnerId).ToArray();
                Assert.That(room.Select(npc => npc.Id), Does.Contain(state.runnerUpId));
                foreach (var npc in room)
                    Assert.That(npc.GetComponent<CharacterPresentation>().LookTarget, Is.SameAs(winner.transform), npc.name + " looks at the winner.");
                deadline = Time.realtimeSinceStartup + EpisodeDirector.WinnerShockSeconds + 0.5f;
                while (winner.LastReaction != CharacterPresentation.Reaction.Won && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(winner.LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Won), "Then wins, within three seconds of the result.");
            }
            finally { director.SetCeremonyPace(CeremonyPace.Suspenseful); }
            yield return SkipReveals();
        }

        /// <summary>
        /// The final Head of Household's choice: the new juror weeps, and the finalist chosen to sit
        /// beside the Head of Household is shocked.
        /// </summary>
        [UnityTest]
        public IEnumerator StoryReactions_TheFinalEvictionsJurorWeepsAndTheChosenFinalistIsShocked()
        {
            HoldTheHouseForTheFixture();
            yield return InstallDiaryFixture(state => state.phase == EpisodePhase.FinalEviction && state.hohId == state.playerId,
                "the player as final Head of Household");
            yield return OpenFinalePanel();
            var state = director.Snapshot;
            var cut = state.Active.First(actor => !actor.isPlayer);
            var kept = state.Active.Single(actor => !actor.isPlayer && actor.id != cut.id);
            ButtonWithCaption(FinalChoiceWords.CaptionToEvict(state, cut.id)).onClick.Invoke();
            yield return Frames(2);
            yield return CommitThePick();
            Assert.That(director.Snapshot.Find(cut.id).status, Is.EqualTo(ContestantStatus.Jury));
            Assert.That(StoryBody(cut.id).LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Tearful), "The new juror weeps.");
            Assert.That(StoryBody(kept.id).LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Shocked), "The chosen finalist is shocked.");
            foreach (var card in SceneComponents<CeremonyTakeover>()) card.Cancel();
            foreach (var sting in SceneComponents<CeremonySting>()) sting.Cancel();
            yield return Frames(3);
        }

        /// <summary>
        /// A feud the player can end: two houseguests with a grudge past forty, and whichever of the
        /// row's two arcs casts them (the kitchen blow-up for a volatile pair, the silent treatment
        /// otherwise) started by the engine's own seam. Kept only where the player's peace holds -
        /// the option is a check, and the season's own dice decide it - tried on a copy first.
        ///
        /// <para>In the campaign; or, with <paramref name="diaryPending"/>, in the free time after an
        /// eviction with the player's reflection on it left waiting in the Diary Room, which holds the
        /// house's clock until it is answered (NpcSocialState.IsEligible). <paramref name="arrange"/>
        /// changes the season found before it is saved, and must leave it valid.</para>
        /// </summary>
        private string peaceEventId, peaceOptionId, peaceFirstId, peaceSecondId;

        private IEnumerator InstallPeaceFixture(bool suspend = true, bool diaryPending = false, System.Action<EpisodeState> arrange = null)
        {
            EpisodeState fixture = null;
            for (uint seed = 1; seed <= 80 && fixture == null; seed++)
            {
                var engine = new EpisodeEngine(ContentCatalog.Create(seed));
                for (int guard = 0; guard < 120 && fixture == null; guard++)
                {
                    var current = engine.Snapshot;
                    if (diaryPending && current.phase == EpisodePhase.Eviction && current.evictionResolved && current.pendingDiary != null
                        && current.week >= 2)
                    {
                        // Into the free time with the reflection left for later, as a player may leave it:
                        // the walk's own next step would skip it.
                        var advanced = engine.Apply(new EpisodeCommand
                        {
                            id = "peace-diary-" + current.revision, actorId = current.playerId, kind = EpisodeCommandKind.Advance,
                            expectedPhase = current.phase, expectedRevision = current.revision,
                        });
                        Assert.That(advanced.accepted, Is.True, advanced.reason);
                        current = engine.Snapshot;
                    }
                    bool wanted = diaryPending
                        ? current.phase == EpisodePhase.Social && current.pendingDiary != null
                        // Nothing waits on the week's house event: in the campaign one is always ready.
                        : current.phase == EpisodePhase.Campaign && current.pendingDiary == null;
                    if (wanted && current.week >= 2 && current.Active.Count() >= 4
                        && current.Find(current.playerId).status == ContestantStatus.Active)
                    {
                        foreach (var arc in new[] { "kitchen-blowup", "cold-shoulder" })
                        {
                            var trial = new EpisodeEngine(current).Snapshot;
                            EpisodeEngine.EnableStory(trial, trial.week);
                            var npcs = trial.Active.Where(actor => !actor.isPlayer).OrderBy(actor => actor.id, System.StringComparer.Ordinal).ToList();
                            Grudges.Add(trial, npcs[0].id, npcs[1].id, 50, GrudgeCauses.Story);
                            Grudges.Add(trial, npcs[1].id, npcs[0].id, 50, GrudgeCauses.Story);
                            if (!EpisodeEngine.StartStory(trial, arc, StoryAnchors.BlockSet)) continue;
                            var beat = EpisodeEngine.OpenStoryBeats(trial).FirstOrDefault(item => item.contentId == arc + (arc == "kitchen-blowup" ? ":words" : ":silent"));
                            var option = beat?.choices.FirstOrDefault(c => c.optionId == (arc == "kitchen-blowup" ? "calm" : "truce") && !c.locked);
                            if (option == null) continue;
                            var tried = new EpisodeEngine(trial).Apply(new EpisodeCommand
                            {
                                id = "peace-trial", actorId = trial.playerId, kind = EpisodeCommandKind.ProgressStoryline, expectedPhase = trial.phase,
                                expectedRevision = trial.revision, targetId = beat.id, secondTargetId = option.optionId,
                            });
                            var line = tried.accepted ? tried.state.storylines.FirstOrDefault(x => x.id == beat.cycleId) : null;
                            if (line == null || line.endingId != StoryReactions.Peace) continue;
                            fixture = trial;
                            peaceEventId = beat.id; peaceOptionId = option.optionId;
                            peaceFirstId = beat.cast.First(part => part.role == "HOTHEAD").contestantId;
                            peaceSecondId = beat.cast.First(part => part.role == "TARGET").contestantId;
                            break;
                        }
                        // The campaign's first chance per season, as it always was; a waiting reflection's
                        // free time is rarer, and the season walks on to its next.
                        if (fixture != null || !diaryPending) break;
                    }
                    if (current.phase == EpisodePhase.Finished) break;
                    Assert.That(engine.Apply(NextCommand(current)).accepted, Is.True);
                }
            }
            Assert.That(fixture, Is.Not.Null, "No bounded legal fixture where the player's peace holds found.");
            if (arrange != null)
            {
                arrange(fixture);
                Assert.That(EpisodeValidation.TryValidate(fixture, out string invalid), Is.True, invalid);
            }
            // With suspend off the house's world stays live (a scene stages and gathers in it), and
            // the snapshot is not compared: the world may commit a tick of its own as the season loads.
            if (suspend) director.SuspendNpcAutonomyForDiagnostics();
            new EpisodeSaveStore(director.SavePath).Save(fixture);
            yield return ReloadEpisode();
            if (suspend)
            {
                director.SuspendNpcAutonomyForDiagnostics();
                AssertEquivalent(fixture, director.Snapshot);
            }
            yield return null; yield return null;
        }

        /// <summary>
        /// Fixture-arranged physical precondition only. The actual source-selected cast and ending
        /// remain unchanged; this isolated, suspended-clock case does not prove scene gathering.
        /// Existing provided bodies are kept, never replaced and never sent React by the fixture.
        /// </summary>
        private IEnumerator ArrangePeacePairForTheHeldFixture()
        {
            yield return SettleCast();
            var before = director.Snapshot;
            var firstNpc = HouseguestBody(peaceFirstId);
            var secondNpc = HouseguestBody(peaceSecondId);
            var first = Presentation(firstNpc);
            var second = Presentation(secondNpc);
            Assert.That(first, Is.Not.Null); Assert.That(second, Is.Not.Null);
            Assert.That(first.CharacterId, Is.EqualTo(peaceFirstId));
            Assert.That(second.CharacterId, Is.EqualTo(peaceSecondId));
            if (CharacterBodySource.Provider != null)
            {
                Assert.That(first.IsPrimitiveBody || second.IsPrimitiveBody, Is.False,
                    "The installed provider's actual bodies must be used, not a primitive fallback.");
                bool supports = first.Supports(CharacterPresentation.Reaction.Embrace)
                    && second.Supports(CharacterPresentation.Reaction.Embrace);
                Assert.That(supports, Is.True, supports ? null : HugEndpoint(peaceFirstId, peaceSecondId));
            }
            Assert.That(HouseRoomQuery.TryCreate(director.gameObject.scene, out var rooms, out var reason), Is.True, reason);
            var firstCapsule = firstNpc.GetComponent<CapsuleCollider>();
            var secondCapsule = secondNpc.GetComponent<CapsuleCollider>();
            Assert.That(firstCapsule, Is.Not.Null); Assert.That(secondCapsule, Is.Not.Null);
            var filter = new NavMeshQueryFilter { agentTypeID = player.Agent.agentTypeID, areaMask = player.Agent.areaMask };
            var furniture = new Collider[64];
            bool ClearFurniture(Vector3 feet, CapsuleCollider capsule)
            {
                int count = rooms.Scene.GetPhysicsScene().OverlapCapsule(feet + Vector3.up * capsule.radius,
                    feet + Vector3.up * (capsule.height - capsule.radius), capsule.radius, furniture,
                    1 << HouseLayers.Furniture, QueryTriggerInteraction.Ignore);
                // An exactly-full buffer is unknown, not evidence of clear floor.
                return count == 0;
            }
            var markers = SceneComponents<HouseRoomMarker>().Where(marker => marker.RoomName == "Yard" || marker.RoomName == "Living")
                .OrderBy(marker => marker.RoomName == "Yard" ? 0 : 1).ThenBy(marker => marker.name, System.StringComparer.Ordinal).Take(2).ToArray();
            Assert.That(markers.Length, Is.GreaterThan(0), "A measured source room is required for the physical fixture.");
            bool placed = false;
            // At most 2 source markers x 4 radii x 8 directions = 64 read-only floor candidates.
            foreach (var marker in markers)
            {
                for (int radius = 0; radius < 4 && !placed; radius++)
                    for (int direction = 0; direction < 8 && !placed; direction++)
                    {
                        float angle = direction * 45f * Mathf.Deg2Rad;
                        var across = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                        var centre = marker.transform.position + across * radius;
                        centre.y = first.transform.position.y; // The current measured actor floor; sampling below must still prove it.
                        var wantedFirst = centre - across * (EpisodeDirector.EmbraceApart * .5f);
                        var wantedSecond = centre + across * (EpisodeDirector.EmbraceApart * .5f);
                        if (!rooms.TrySampleFloor(wantedFirst, firstCapsule.radius, filter, .25f, out var firstAt, out var firstRoom)
                            || !rooms.TrySampleFloor(wantedSecond, secondCapsule.radius, filter, .25f, out var secondAt, out var secondRoom)
                            || firstRoom != secondRoom
                            || Flat(firstAt, secondAt) < EmbracePair.NearestApart || Flat(firstAt, secondAt) > EmbracePair.FarthestApart
                            || !rooms.HasCapsuleClearance(firstAt, firstCapsule.radius, firstCapsule.height, first.transform, second.transform)
                            || !rooms.HasCapsuleClearance(secondAt, secondCapsule.radius, secondCapsule.height, second.transform, first.transform)
                            || !ClearFurniture(firstAt, firstCapsule) || !ClearFurniture(secondAt, secondCapsule)) continue;
                        // The world is intentionally disposed/clock held. This existing test-only
                        // placement seam changes physical roots, not saved cast/roles/knowledge.
                        Assert.That(PutBodyAt(firstNpc, firstAt), Is.True, "Fixture placement of the actual first body.");
                        Assert.That(PutBodyAt(secondNpc, secondAt), Is.True, "Fixture placement of the actual second body.");
                        Physics.SyncTransforms();
                        placed = true;
                    }
                if (placed) break;
            }
            Assert.That(placed, Is.True, "No clear measured physical pair within the 64-candidate fixture bound.");
            UvEquivalent(before, director.Snapshot);
            yield return WaitForHugEndpoint(() => !first.IsBodyAssembling && !second.IsBodyAssembling
                && !first.IsChangingOutfit && !second.IsChangingOutfit && first.IsStill && second.IsStill,
                1f, "The physically arranged existing bodies settle", peaceFirstId, peaceSecondId);
            Assert.That(first.IsSeated || second.IsSeated, Is.False);
            Assert.That(first.Activity, Is.EqualTo(CharacterPresentation.BodyActivity.None));
            Assert.That(second.Activity, Is.EqualTo(CharacterPresentation.BodyActivity.None));
            UvEquivalent(before, director.Snapshot);
        }

        /// <summary>
        /// The player brings a feud to an end, and once the scene's card closes the two who made up
        /// embrace - the parts the beat names, at the ending the player saw. Their physical floor
        /// positions are explicitly fixture-arranged, not proof of a scene's navigation gather.
        /// With the clock held, the reaction changes neither revision nor the complete saved graph.
        /// </summary>
        [UnityTest]
        public IEnumerator StoryReactions_TwoWhoMakePeaceEmbraceOnceTheCardCloses()
        {
            yield return InstallPeaceFixture();
            yield return ArrangePeacePairForTheHeldFixture();
            var beat = EpisodeEngine.OpenStoryBeats(director.Snapshot).Single(item => item.id == peaceEventId);
            var option = beat.choices.Single(c => c.optionId == peaceOptionId);
            Assert.That(director.OpenSceneCard(beat.id), Is.True);
            yield return null;
            ButtonWithCaption(EpisodeHud.EventChoiceCaption(option.label)).onClick.Invoke();
            yield return Frames(2);
            var line = director.Snapshot.storylines.Single(x => x.id == beat.cycleId);
            Assert.That(line.endingId, Is.EqualTo(StoryReactions.Peace), "The player made peace between them.");
            Assert.That(StoryBody(peaceFirstId).LastReaction, Is.Not.EqualTo(CharacterPresentation.Reaction.Embrace),
                "Nothing while the card still says what came of it.");
            Assert.That(StoryBody(peaceSecondId).LastReaction, Is.Not.EqualTo(CharacterPresentation.Reaction.Embrace),
                "Neither body begins while the actual source ending's card is open.");
            var committed = director.Snapshot;
            int revision = committed.revision;
            var first = StoryBody(peaceFirstId);
            var second = StoryBody(peaceSecondId);
            var firstRoot = first.transform.position;
            var secondRoot = second.transform.position;
            bool primitive = first.IsPrimitiveBody || second.IsPrimitiveBody;
            ButtonWithCaption(WayOut.CloseCaption).onClick.Invoke();
            yield return WaitForHugEndpoint(() => first.LastReaction == CharacterPresentation.Reaction.Embrace
                && second.LastReaction == CharacterPresentation.Reaction.Embrace
                && (primitive || director.CurrentEmbrace != null && director.CurrentEmbrace.Fired
                    && first.IsReacting && second.IsReacting),
                EpisodeDirector.EmbraceGatherSeconds, "The actual ending requests the two beats after its card closes",
                peaceFirstId, peaceSecondId);
            Assert.That(first.LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Embrace), "The one who started it embraces,");
            Assert.That(second.LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Embrace), "and so does the other.");
            if (!primitive)
            {
                Assert.That(director.CurrentEmbrace, Is.Not.Null);
                bool fired = director.CurrentEmbrace.Fired;
                Assert.That(fired, Is.True, fired ? null : HugEndpoint(peaceFirstId, peaceSecondId));
                Assert.That(director.CurrentEmbrace.First, Is.SameAs(first));
                Assert.That(director.CurrentEmbrace.Second, Is.SameAs(second));
            }
            Assert.That(Vector3.Distance(first.transform.position, firstRoot), Is.LessThan(.001f), "The reaction never moves the first actor root.");
            Assert.That(Vector3.Distance(second.transform.position, secondRoot), Is.LessThan(.001f), "Nor the second.");
            Assert.That(director.Snapshot.revision, Is.EqualTo(revision), "The embrace commits nothing.");
            UvEquivalent(committed, director.Snapshot);
            Assert.That(director.PendingEmbraceFirst, Is.Null, "and nothing is left waiting.");
        }

        /// <summary>
        /// A peace made while the house's world is paused still ends once its card closes: here the
        /// player's reflection on the eviction waits in the Diary Room, which holds the house's clock
        /// until it is answered. A paused house walks nobody together, so nobody is: the primitive rig
        /// is told the beat, bodies that have the take embrace where they stand or not at all. The
        /// peace once waited on the house before anything else, and so waited out the whole of free
        /// time (S2D-R1).
        /// </summary>
        [UnityTest]
        public IEnumerator StoryReactions_APeaceMadeWhileTheHouseIsPausedEndsRatherThanWaits()
        {
            Application.runInBackground = true;
            Time.captureDeltaTime = 1f / 30f;
            try
            {
                yield return InstallPeaceFixture(suspend: false, diaryPending: true);
                Assert.That(director.Snapshot.pendingDiary, Is.Not.Null, "A reflection waits in the Diary Room.");
                director.BuildNpcWorldForDiagnostics();
                for (int frame = 0; frame < 600 && !director.NpcAutonomyReady; frame++) yield return null;
                Assert.That(director.NpcAutonomyReady, Is.True, "The house's world is up: " + director.NpcAutonomyDiagnostic);
                var house = StormCoordinator();
                yield return WaitFor(() => house.IsPaused, 5f, "The waiting reflection holds the house.");

                var beat = EpisodeEngine.OpenStoryBeats(director.Snapshot).Single(item => item.id == peaceEventId);
                var option = beat.choices.Single(c => c.optionId == peaceOptionId);
                Assert.That(director.OpenSceneCard(beat.id), Is.True);
                yield return null;
                ButtonWithCaption(EpisodeHud.EventChoiceCaption(option.label)).onClick.Invoke();
                yield return Frames(2);
                var line = director.Snapshot.storylines.Single(x => x.id == beat.cycleId);
                Assert.That(line.endingId, Is.EqualTo(StoryReactions.Peace), "The player made peace between them.");
                Assert.That(director.PendingEmbraceFirst, Is.EqualTo(peaceFirstId), "The two wait for the card to close.");
                var first = StoryBody(peaceFirstId);
                var second = StoryBody(peaceSecondId);
                bool primitive = first.IsPrimitiveBody || second.IsPrimitiveBody;

                ButtonWithCaption(WayOut.CloseCaption).onClick.Invoke();
                yield return null;
                Assert.That(director.IsSceneCardOpen || director.IsPanelOpen, Is.False, "The card is down and no panel is up.");
                bool pausedThroughout = true;
                yield return WaitForHugEndpoint(() =>
                    {
                        pausedThroughout &= house.IsPaused;
                        return director.PendingEmbraceFirst == null;
                    }, EpisodeDirector.EmbraceGatherSeconds + 2f, "The peace ends though the house stays paused", peaceFirstId, peaceSecondId);
                Assert.That(pausedThroughout && house.IsPaused, Is.True, "The house stayed paused throughout,");
                Assert.That(director.Snapshot.pendingDiary, Is.Not.Null, "the reflection still waiting.");
                if (primitive)
                {
                    Assert.That(first.LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Embrace), "The primitive rig is told the beat:");
                    Assert.That(second.LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Embrace), "both of them.");
                }
                Assert.That(house.SceneHeldForEmbrace, Is.False, "No scene is left holding them.");
            }
            finally { Time.captureDeltaTime = 0f; }
        }

#if GAMESIM_UMA
        // UMA only: the gather walks bodies that have the take. The primitive rig plays nothing and is
        // never gathered; its case stays StoryReactions_TwoWhoMakePeaceEmbraceOnceTheCardCloses.
        /// <summary>
        /// The peace's whole path on bodies that have the take (the owner-protected 3.8 s embrace):
        /// the house's world live, the scene staging the two who will make up farther apart than an
        /// embrace can begin from, the player making the peace and closing the card - and the scene
        /// walks them to about <see cref="EpisodeDirector.EmbraceApart"/>, they embrace (both beats
        /// fired in one frame, both bodies playing the take), and once they let go the scene's hold
        /// on them is gone.
        /// </summary>
        [UnityTest]
        public IEnumerator StoryReactions_TwoWhoMakePeaceAreGatheredByTheirSceneAndEmbrace()
        {
            Application.runInBackground = true;
            Time.captureDeltaTime = 1f / 30f;
            try
            {
                yield return InstallPeaceFixture(suspend: false);
                director.BuildNpcWorldForDiagnostics();
                for (int frame = 0; frame < 600 && !director.NpcAutonomyReady; frame++) yield return null;
                Assert.That(director.NpcAutonomyReady, Is.True, "The house's world is up.");
                var house = StormCoordinator();

                // The scene gathers its people in its room, as the house stages an open scene: this one
                // open as the season loaded, and staged once the house could take it.
                yield return WaitForSceneStage(peaceEventId, 30f, "The scene stages the two who will make up");
                yield return WaitForHugEndpoint(() => house.SceneStageKey == peaceEventId && house.SceneActorsArrived(peaceFirstId, peaceSecondId),
                    10f, "The scene's two reach their places", peaceFirstId, peaceSecondId);
                yield return SettleCast();
                var first = StoryBody(peaceFirstId);
                var second = StoryBody(peaceSecondId);
                Assert.That(first.IsPrimitiveBody || second.IsPrimitiveBody, Is.False, "UMA bodies, not the primitive rig.");
                bool supports = first.Supports(CharacterPresentation.Reaction.Embrace) && second.Supports(CharacterPresentation.Reaction.Embrace);
                Assert.That(supports, Is.True, supports ? null : HugEndpoint(peaceFirstId, peaceSecondId));
                // Farther apart than an embrace can begin from - by the scene's own step where the ring
                // stood them nearer - so only the gather can bring them in.
                if (Flat(first.transform.position, second.transform.position) <= EmbracePair.FarthestApart + .2f)
                {
                    var centre = (first.transform.position + second.transform.position) * .5f;
                    bool spread = false;
                    foreach (float apartWanted in new[] { 2f, 1.8f, 1.6f })
                        if (house.TryBringTogether(peaceEventId, peaceFirstId, peaceSecondId, centre, apartWanted)) { spread = true; break; }
                    Assert.That(spread, Is.True, "The scene stands them apart.\n" + HugEndpoint(peaceFirstId, peaceSecondId));
                    yield return WaitForHugEndpoint(() => house.SceneActorsArrived(peaceFirstId, peaceSecondId) && first.IsStill && second.IsStill,
                        10f, "They stand apart", peaceFirstId, peaceSecondId);
                }
                float before = Flat(first.transform.position, second.transform.position);
                Assert.That(before, Is.GreaterThan(EmbracePair.FarthestApart), "Farther apart than an embrace can begin from: " + before.ToString("F2") + " m.");

                var beat = EpisodeEngine.OpenStoryBeats(director.Snapshot).Single(item => item.id == peaceEventId);
                var option = beat.choices.Single(c => c.optionId == peaceOptionId);
                Assert.That(director.OpenSceneCard(beat.id), Is.True);
                yield return null;
                ButtonWithCaption(EpisodeHud.EventChoiceCaption(option.label)).onClick.Invoke();
                yield return Frames(2);
                var line = director.Snapshot.storylines.Single(x => x.id == beat.cycleId);
                Assert.That(line.endingId, Is.EqualTo(StoryReactions.Peace), "The player made peace between them.");
                Assert.That(house.SceneHeldForEmbrace, Is.True, "Their scene holds them for what comes of it,");
                Assert.That(director.PendingEmbraceFirst, Is.EqualTo(peaceFirstId), "and the two wait for the card to close.");
                Assert.That(first.LastReaction, Is.Not.EqualTo(CharacterPresentation.Reaction.Embrace), "Nothing while the card is up.");
                Assert.That(second.LastReaction, Is.Not.EqualTo(CharacterPresentation.Reaction.Embrace));

                ButtonWithCaption(WayOut.CloseCaption).onClick.Invoke();
                float nearest = float.MaxValue, begun = -1f;
                yield return WaitForHugEndpoint(() =>
                    {
                        float now = Flat(first.transform.position, second.transform.position);
                        nearest = Mathf.Min(nearest, now);
                        // Where the gather stood them: the roots on the frame the embrace begins, before
                        // any of it plays (it turns and closes the visual bodies, never the roots).
                        if (begun < 0f && director.CurrentEmbrace != null) begun = now;
                        return director.CurrentEmbrace != null && director.CurrentEmbrace.Fired && first.IsReacting && second.IsReacting;
                    }, EpisodeDirector.EmbraceGatherSeconds + 4f, "The scene gathers them and they embrace", peaceFirstId, peaceSecondId);
                float apart = Flat(first.transform.position, second.transform.position);
                string gathered = "Gathered from " + before.ToString("F3") + " m to " + begun.ToString("F3") + " m as the embrace began, "
                    + apart.ToString("F3") + " m as it fired (nearest on the way " + nearest.ToString("F3") + " m; EmbraceApart "
                    + EpisodeDirector.EmbraceApart.ToString("F2") + " m).";
                TestContext.WriteLine("[S2d] " + gathered);
                Assert.That(apart, Is.InRange(EmbracePair.NearestApart, EmbracePair.FarthestApart), gathered);
                // The gather's own aim, not only the embrace's window (0.6-1.2 m), which Fired already
                // says: from farther apart than the window, only the gather stands them about here.
                Assert.That(Mathf.Abs(begun - EpisodeDirector.EmbraceApart), Is.LessThanOrEqualTo(.15f), "About EmbraceApart. " + gathered);
                Assert.That(director.CurrentEmbrace.First, Is.SameAs(first), "The one who started it embraces");
                Assert.That(director.CurrentEmbrace.Second, Is.SameAs(second), "the other.");
                Assert.That(first.LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Embrace));
                Assert.That(second.LastReaction, Is.EqualTo(CharacterPresentation.Reaction.Embrace));

                var pair = director.CurrentEmbrace;
                yield return WaitForHugEndpoint(() => pair == null || pair.Released, 15f, "They let go", peaceFirstId, peaceSecondId);
                Assert.That(pair == null || pair.ReleaseReason == "done", Is.True, "The take played out: " + (pair != null ? pair.ReleaseReason : "done") + ".");
                yield return WaitForHugEndpoint(() => !house.SceneHeldForEmbrace && house.SceneStageKey != peaceEventId,
                    5f, "The scene's hold clears once they let go", peaceFirstId, peaceSecondId);
                Assert.That(house.SceneHoldsActor(peaceFirstId) || house.SceneHoldsActor(peaceSecondId), Is.False, "The house has them back,");
                Assert.That(director.PendingEmbraceFirst, Is.Null, "and nothing is left waiting.");
            }
            finally { Time.captureDeltaTime = 0f; }
        }
#endif

        /// <summary>A walkable point about <paramref name="distance"/> from a body, on the floor.</summary>
        private static Vector3 PointBeside(Vector3 from, float distance)
        {
            for (int step = 0; step < 16; step++)
            {
                float angle = step * 22.5f * Mathf.Deg2Rad;
                var wanted = from + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (NavMesh.SamplePosition(wanted, out var hit, .3f, NavMesh.AllAreas) && Flat(hit.position, from) <= distance + .3f) return hit.position;
            }
            Assert.Fail("No floor beside the body.");
            return from;
        }

        /// <summary>A walkable point at least <paramref name="distance"/> from a body.</summary>
        private static Vector3 PointAway(Vector3 from, float distance)
        {
            for (float reach = distance; reach < distance + 8f; reach += 1f)
                for (int step = 0; step < 16; step++)
                {
                    float angle = step * 22.5f * Mathf.Deg2Rad;
                    var wanted = from + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * reach;
                    if (NavMesh.SamplePosition(wanted, out var hit, .5f, NavMesh.AllAreas) && Flat(hit.position, from) >= distance) return hit.position;
                }
            Assert.Fail("No floor far enough from the body.");
            return from;
        }
    }
}
