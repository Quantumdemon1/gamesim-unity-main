using System.Collections;
using System.Linq;
using Gamesim.Episode;
using Gamesim.Presentation;
using Gamesim.Simulation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Gamesim.Tests.PlayMode
{
    /// <summary>
    /// The memory wall reports the game in the world rather than in the HUD, which makes it the one
    /// piece of presentation a screenshot is a bad way to check: whether it is in frame depends on
    /// where the camera happens to be, and the camera is not what is being tested.
    /// </summary>
    public sealed partial class EpisodePlayModeTests
    {
        [UnityTest]
        public IEnumerator MemoryWall_CarriesEveryHouseguestAndDarkensTheEvicted()
        {
            var wall = SceneComponents<MemoryWall>().FirstOrDefault();
            Assert.That(wall, Is.Not.Null, "The episode scene should carry a memory wall.");

            var frames = Frames(wall);
            var state = director.Snapshot;
            Assert.That(frames.Length, Is.EqualTo(state.contestants.Count),
                "The wall should have exactly one frame per houseguest.");

            yield return null;

            // Each frame shows the portrait of the contestant it is bound to. Asserted against the
            // exact texture rather than merely "something is assigned", because every frame sharing
            // one face would satisfy the weaker check and be the more likely bug.
            //
            // Without UMA there is no portrait to show. The cast is UMA's alone (2026-09-27), and a
            // look nobody can build is no face, never somebody else's. So a clone without the package
            // asserts exactly that, and goes on to the eviction, which the frame's tint carries.
            bool facesAreBuilt = CharacterBodySource.Provider is IModularCharacterBodyProvider;
            double portraitDeadline = Time.realtimeSinceStartupAsDouble + 60;
            for (int i = 0; i < frames.Length; i++)
            {
                var actor = state.contestants[i];
                if (!facesAreBuilt)
                {
                    Assert.That(CharacterPortraits.Get(actor), Is.Null, actor.name + " has no portrait without UMA.");
                    Assert.That(PortraitTexture(frames[i]), Is.Null, "Frame " + i + " shows no face, not somebody else's.");
                    continue;
                }
                Texture expected = null;
                while (expected == null && Time.realtimeSinceStartupAsDouble < portraitDeadline)
                {
                    expected = CharacterPortraits.Get(actor);
                    yield return null;
                }
                Assert.That(expected, Is.Not.Null, "The shared appearance portrait must finish for " + actor.name + ".");
                // Let the wall's binding publish the completed image. The binding looks for a finished
                // portrait on its own clock (every tenth of a second), not every frame, and a batch
                // frame is far shorter than that: so the frame is given real time, not one frame.
                double shownBy = Time.realtimeSinceStartupAsDouble + 5;
                do yield return null;
                while (PortraitTexture(frames[i]) != expected && Time.realtimeSinceStartupAsDouble < shownBy);

                Assert.That(PortraitTexture(frames[i]), Is.SameAs(expected),
                    "Frame " + i + " should show " + actor.name + ".");
            }

            // How big the wall actually is on screen at the shipped framing. Reported, not graded:
            // the fixture is correct either way, and whether a player can read it is a camera
            // question — the rig clamps its focus away from the perimeter and pitches 55 degrees
            // down, which foreshortens every vertical surface in the set, not just this one.
            ReportWallLegibility(wall);

            // Drive to an eviction and check the wall follows the committed status.
            string evicted = null;
            for (int guard = 0; guard < 400 && evicted == null; guard++)
            {
                var before = director.Snapshot;
                if (before.phase == EpisodePhase.Finished) break;
                var result = director.Submit(NextCommand(before));
                yield return null;
                if (!result.accepted) continue;

                evicted = result.state.contestants
                    .FirstOrDefault(actor => actor.status != ContestantStatus.Active
                        && before.contestants.Any(was => was.id == actor.id && was.status == ContestantStatus.Active))
                    ?.id;
            }
            Assert.That(evicted, Is.Not.Null, "The episode should have evicted somebody within the guard.");

            yield return null;
            var after = director.Snapshot;

            var stillIn = after.contestants.First(actor => actor.status == ContestantStatus.Active);
            var outFrame = wall.FrameFor(evicted);
            var inFrame = wall.FrameFor(stillIn.id);
            Assert.That(outFrame, Is.Not.Null, "The evicted houseguest should still have a frame.");
            Assert.That(inFrame, Is.Not.Null, "A houseguest still playing should have a frame.");

            float darkened = Brightness(outFrame);
            float lit = Brightness(inFrame);
            Assert.That(darkened, Is.LessThan(lit),
                "The evicted houseguest's frame should be darker than a houseguest still in the game "
                + "(" + after.Find(evicted).name + " " + darkened.ToString("0.###")
                + " vs " + stillIn.name + " " + lit.ToString("0.###") + ").");

            Debug.Log(string.Format("[Gamesim] memory wall · {0} evicted, frame brightness {1:0.###} against {2:0.###} lit",
                after.Find(evicted).name, darkened, lit));
        }

        /// <summary>
        /// A season started from the menu goes into the house the menu already showed, whose wall was
        /// bound to the season behind it: the wall hangs the new season's cast, every one of them lit,
        /// and the one's after that, whether it shares anybody with the last or not.
        /// </summary>
        [UnityTest]
        public IEnumerator MemoryWall_ASeasonStartedInTheSameHouseHangsItsOwnCast()
        {
            var wall = SceneComponents<MemoryWall>().Single();
            yield return null;
            var last = director.Snapshot;
            AssertTheWallHangs(wall, last);
            foreach (var choice in new[]
            {
                new SeasonBuilder.Choice { Roster = CastTemplates.Roster.AllStars, HouseSize = 8 },
                new SeasonBuilder.Choice { HouseSize = 12 },
            })
            {
                director.StartSeason(choice);
                yield return Frames(2);
                var state = director.Snapshot;
                Assert.That(state.sessionId, Is.Not.EqualTo(last.sessionId));
                Assert.That(SceneComponents<MemoryWall>().Single(), Is.SameAs(wall), "The same house, and the same wall.");
                AssertTheWallHangs(wall, state);
                foreach (var gone in last.contestants.Where(actor => state.Find(actor.id) == null))
                    Assert.That(wall.FrameFor(gone.id), Is.Null, gone.name + " was the last season's.");
                last = state;
            }
        }

        /// <summary>A frame of their own for everybody in the cast, on the wall, and lit while they are in the game.</summary>
        private static void AssertTheWallHangs(MemoryWall wall, EpisodeState state)
        {
            var hung = state.contestants.Select(actor => (Actor: actor, Frame: wall.FrameFor(actor.id))).ToArray();
            foreach (var (actor, frame) in hung)
            {
                Assert.That(frame, Is.Not.Null, actor.name + " has a frame.");
                Assert.That(frame.gameObject.activeSelf, Is.True, actor.name + "'s frame is on the wall.");
                if (actor.status == ContestantStatus.Active) Assert.That(Brightness(frame), Is.GreaterThan(.9f), actor.name + "'s frame is lit.");
            }
            Assert.That(hung.Select(row => row.Frame).Distinct().Count(), Is.EqualTo(hung.Length), "One frame each.");
        }

        /// <summary>
        /// The winner is committed before the first vote is read, and neither finalist was voted out:
        /// both frames stay lit and alike, so the wall is not dark at the end and does not say who won.
        /// </summary>
        [UnityTest]
        public IEnumerator MemoryWall_TheTwoFinalistsStayLitOnceTheSeasonIsWon()
        {
            HoldTheHouseForTheFixture();
            yield return InstallFinaleFixture(true);
            var fixture = director.Snapshot;
            for (int guard = 0; guard < 60 && fixture.phase != EpisodePhase.Finished; guard++)
            {
                var result = director.Submit(NextCommand(fixture));
                Assert.That(result.accepted, Is.True, result.reason);
                yield return null;
                fixture = director.Snapshot;
            }
            Assert.That(fixture.phase, Is.EqualTo(EpisodePhase.Finished));
            var wall = SceneComponents<MemoryWall>().Single();
            float winner = Brightness(wall.FrameFor(fixture.winnerId)), second = Brightness(wall.FrameFor(fixture.runnerUpId));
            var jurors = fixture.contestants.Where(actor => actor.status == ContestantStatus.Jury).ToArray();
            Assert.That(jurors, Is.Not.Empty);
            Assert.That(winner, Is.GreaterThan(.9f), "The winner was never voted out.");
            Assert.That(second, Is.EqualTo(winner).Within(.001f), "Nor was the runner-up, and the wall does not say which is which.");
            foreach (var juror in jurors) Assert.That(Brightness(wall.FrameFor(juror.id)), Is.LessThan(winner - .2f), juror.name + " was.");
            yield return SkipReveals();
        }

        /// <summary>Logs the wall's projected size at the camera the player actually has.</summary>
        private void ReportWallLegibility(MemoryWall wall)
        {
            var camera = cameraRig.ViewCamera;
            var renderers = wall.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
            if (renderers.Length == 0 || camera.pixelHeight <= 0) return;

            var extent = renderers[0].bounds;
            foreach (var renderer in renderers) extent.Encapsulate(renderer.bounds);

            var low = camera.WorldToScreenPoint(new Vector3(extent.center.x, extent.min.y, extent.center.z));
            var high = camera.WorldToScreenPoint(new Vector3(extent.center.x, extent.max.y, extent.center.z));
            bool inFront = low.z > 0f && high.z > 0f;
            float pixels = Mathf.Abs(high.y - low.y);

            Debug.Log(string.Format(
                "[Gamesim] memory wall legibility · {0:F1} px tall, {1:P1} of frame height, {2:F1} m from camera, "
                + "on screen: {3}",
                pixels, camera.pixelHeight > 0 ? pixels / camera.pixelHeight : 0f,
                Vector3.Distance(camera.transform.position, extent.center),
                inFront && low.x > 0f && low.x < camera.pixelWidth ? "yes" : "no"));
        }

        /// <summary>
        /// The section rail has to actually go somewhere. Chrome that is present and inert is the
        /// failure this guards: it renders identically either way, so a screenshot cannot tell.
        /// </summary>
        [UnityTest]
        public IEnumerator IconRail_JumpsToEverySectionOfTheNotebook()
        {
            yield return AssertRailFolderInput();
            var sections = new[]
            {
                EpisodeDirector.NotebookSection.People,
                EpisodeDirector.NotebookSection.Network,
                EpisodeDirector.NotebookSection.Rooms,
                EpisodeDirector.NotebookSection.Votes,
                EpisodeDirector.NotebookSection.Story,
            };

            foreach (var section in sections)
            {
                director.ClosePanels();
                yield return null;

                var rail = director.GetComponentsInChildren<RectTransform>(true)
                    .FirstOrDefault(rect => rect.name == IconRail.RootName && rect.gameObject.activeInHierarchy);
                Assert.That(rail, Is.Not.Null, "The HUD should carry the section rail.");

                var buttons = rail.GetComponentsInChildren<UnityEngine.UI.Button>(true);
                Assert.That(buttons.Select(row => row.name), Is.SupersetOf(new[] { "Overview", NotebookStrip.NotebookRow,
                    "House", "Strategy", "The story so far" }), "The rail keeps its groups and direct actions.");
                Assert.That(NotebookStrip.RailRows.Count, Is.EqualTo(7));

                director.ShowNotebookSection(section);
                yield return null; yield return null;
                Canvas.ForceUpdateCanvases();

                Assert.That(director.IsPanelOpen, Is.True, "Jumping to " + section + " should open the notebook.");
                var found = director.GetComponentsInChildren<RectTransform>(true)
                    .FirstOrDefault(rect => rect.name == section);
                Assert.That(found, Is.Not.Null, "The notebook should contain " + section + ".");

                // And the rail says which one you are on. A rail of six identical buttons is the
                // "they all open the same thing" complaint in miniature: the pages became separate
                // and nothing on screen said which page you had landed on.
                Assert.That(director.ActiveSection, Is.EqualTo(section),
                    "The director should report " + section + " as the open one.");
                // Re-find the rail: opening a section rebuilds the whole HUD, so the one captured
                // before the jump is a destroyed object by now.
                var lifted = director.GetComponentsInChildren<RectTransform>(true)
                    .FirstOrDefault(rect => rect.name == IconRail.RootName && rect.gameObject.activeInHierarchy);
                Assert.That(lifted, Is.Not.Null, "The rail survives opening a section.");
                var lit = lifted.GetComponentsInChildren<RectTransform>(true)
                    .Where(rect => rect.name == IconRail.ActiveMarkName)
                    .Select(rect => rect.parent.name)
                    .ToArray();
                Assert.That(lit, Has.Length.EqualTo(1),
                    "Exactly one rail item is marked open; " + lit.Length + " are.");
            }

            director.ClosePanels();
            yield return null;
        }

        /// <summary>
        /// The ambient house-activity caption — the overlay that reports two houseguests talking
        /// near you — renders, and clears the chrome above it.
        ///
        /// <para>Until now it was asserted only in the negative: three tests check it stays empty
        /// when the player is not entitled to see a conversation, which guards the knowledge
        /// boundary and says nothing about whether it works when it should. It also sits at a fixed
        /// offset below the top edge, which the house pill now occupies — exactly the kind of
        /// collision that is invisible until two features written months apart meet.</para>
        /// </summary>
        [UnityTest]
        public IEnumerator AmbientCaption_ShowsAConversationAndClearsTheChrome()
        {
            var caption = SceneComponents<Gamesim.Episode.HouseConversationCaption>().FirstOrDefault();
            Assert.That(caption, Is.Not.Null, "The episode should stage the conversation caption.");
            Assert.That(director.ObservedNpcConversation, Is.Empty, "Nothing should be observed yet.");

            caption.Show("Maya Hassan", "Riley Johnson", "strategy", 1f);
            yield return null;
            Canvas.ForceUpdateCanvases();

            Assert.That(director.ObservedNpcConversation,
                Is.EqualTo("Maya Hassan and Riley Johnson are discussing the game."),
                "The caption should describe the pair with the allowlisted topic.");

            var panel = caption.GetComponentsInChildren<RectTransform>(true)
                .FirstOrDefault(rect => rect.name == "Witnessed generic topic");
            Assert.That(panel, Is.Not.Null, "The caption should have built its panel.");

            var pill = director.GetComponentsInChildren<RectTransform>(true)
                .FirstOrDefault(rect => rect.name == "House pill" && rect.gameObject.activeInHierarchy);
            Assert.That(pill, Is.Not.Null, "The HUD should carry the house pill.");

            var captionRect = ScreenRect(panel);
            var pillRect = ScreenRect(pill);
            Assert.That(captionRect.Overlaps(pillRect), Is.False,
                "The ambient caption " + captionRect + " overlaps the house pill " + pillRect + ".");

            yield return Shoot("walkthrough-13-ambient-caption");

            caption.Hide();
            yield return null;
            Assert.That(director.ObservedNpcConversation, Is.Empty, "Hiding should clear the caption.");
        }

        /// <summary>
        /// Given somewhere to point, the caption becomes a bubble over the pair rather than a banner
        /// at the top of the screen (VISUAL-TARGET.md V2, mockups 01, 06 and 09).
        ///
        /// <para>Two things are worth pinning and neither is the wording. It must grow a tail, which
        /// is what makes it point at somebody rather than float. And it must still keep out of the
        /// house pill: a caption that follows a pair across the room will walk under the week
        /// counter unless it is clamped, and a line of prose over the week counter is worse than a
        /// line of prose in the wrong place.</para>
        /// </summary>
        [UnityTest]
        public IEnumerator AmbientCaption_AnchoredOverAPairBecomesABubbleAndStaysOffTheChrome()
        {
            var caption = SceneComponents<Gamesim.Episode.HouseConversationCaption>().FirstOrDefault();
            Assert.That(caption, Is.Not.Null, "The episode should stage the conversation caption.");
            var camera = Camera.main;
            Assert.That(camera, Is.Not.Null, "The house camera is what the bubble is projected through.");

            var pill = director.GetComponentsInChildren<RectTransform>(true)
                .FirstOrDefault(rect => rect.name == "House pill" && rect.gameObject.activeInHierarchy);
            Assert.That(pill, Is.Not.Null, "The HUD should carry the house pill.");
            var pillRect = ScreenRect(pill);

            // Walk the anchor up the FRAME, not up the world: the house camera looks steeply down,
            // so world-up quickly puts a point behind it, and a point behind the camera is one the
            // bubble hides rather than clamps. Along the camera's own up axis the anchor stays six
            // metres in front at every step, and the last of them is well above the top of the
            // screen - which is exactly where an unclamped bubble would land on the chrome.
            // Measured in the same frame it is shown, with no yield between. The NPC runtime hides
            // this caption on any frame where no conversation is actually being witnessed, and the
            // test is staging one by hand - so yielding hands the director a frame in which to take
            // it away again, which it duly does on the second pass.
            foreach (var lift in new[] { 0f, 2f, 6f, 14f })
            {
                caption.Show("Maya Hassan", "Riley Johnson", "strategy", 1f,
                    camera.transform.position + camera.transform.forward * 6f + camera.transform.up * lift);
                Canvas.ForceUpdateCanvases();

                var panel = caption.GetComponentsInChildren<RectTransform>(true)
                    .FirstOrDefault(rect => rect.name == Gamesim.Episode.HouseConversationCaption.PanelName);
                Assert.That(panel, Is.Not.Null, "The caption should have built its panel.");
                var tail = caption.GetComponentsInChildren<RectTransform>(true)
                    .FirstOrDefault(rect => rect.name == Gamesim.Episode.HouseConversationCaption.TailName);
                Assert.That(tail, Is.Not.Null, "An anchored caption should have built its tail.");
                Assert.That(tail.gameObject.activeInHierarchy, Is.True,
                    "The tail is what makes the bubble point at somebody; a banner has none. Lift "
                    + lift + ": tail self " + tail.gameObject.activeSelf
                    + ", panel in hierarchy " + panel.gameObject.activeInHierarchy
                    + ", canvas self " + panel.parent.gameObject.activeSelf + ".");

                Assert.That(ScreenRect(panel).Overlaps(pillRect), Is.False,
                    "Anchored " + lift + " m up, the bubble " + ScreenRect(panel)
                    + " overlaps the house pill " + pillRect + ".");
            }

            caption.Hide();
            yield return null;
            Assert.That(director.ObservedNpcConversation, Is.Empty, "Hiding should clear the caption.");
        }

        [UnityTest]
        public IEnumerator AmbientCaption_LongNamesWrapWithoutShrinkingLargerTextOrCoveringChrome([Values(1.2f, 1.4f)] float scale)
        {
            director.ClosePanels();yield return null;
            var caption=SceneComponents<Gamesim.Episode.HouseConversationCaption>().First();
            var camera=Camera.main;
            caption.Show("Alexandria Alexandra Montgomery", "Christopher Nathaniel Rutherford", "alliance_talk",scale,
                camera.transform.position+camera.transform.forward*6);
            Canvas.ForceUpdateCanvases();
            var panel=caption.GetComponentsInChildren<RectTransform>().Single(rect=>rect.name==Gamesim.Episode.HouseConversationCaption.PanelName);
            var label=panel.GetComponentInChildren<TMP_Text>();label.ForceMeshUpdate();
            Assert.That(label.fontSize,Is.EqualTo(Mathf.RoundToInt(19*scale)));Assert.That(label.enableAutoSizing,Is.False);
            Assert.That(label.isTextOverflowing,Is.False,"The bubble grows around the requested text size.");
            foreach(var name in new[]{"Objective","Status","House pill",EpisodeDirector.LiveFeedCardName})
            {
                var chrome=director.GetComponentsInChildren<RectTransform>().FirstOrDefault(rect=>rect.name==name);
                if(chrome!=null)Assert.That(ScreenRect(panel).Overlaps(ScreenRect(chrome)),Is.False,name);
            }
            caption.Hide();
        }

        [UnityTest]
        public IEnumerator AmbientCaption_OverviewRoomListRemainsClearAtBothTextSizesAndHudDensities()
        {
            var originalSize=director.TextSize;bool originalCompact=director.CompactHud;
            var caption=SceneComponents<HouseConversationCaption>().First();
            try
            {
                foreach(bool compact in new[]{false,true})
                foreach(var textSize in TextSizes.All)
                {
                    director.SetTextSize(textSize);director.SetCompactHud(compact);
                    float scale=TextSizes.Scale(textSize);
                    Assert.That(director.ShowOverview(),Is.True);
                    yield return null;Canvas.ForceUpdateCanvases();
                    var column=ActiveRect(EpisodeHud.OverviewColumnName);
                    Assert.That(column,Is.Not.Null,"The room list is useful in either HUD density.");
                    // Place an observed pair behind the room list. The visible caption must clamp
                    // left of the whole list, not only left of the narrower exploration-help card.
                    caption.Show("Maya Hassan","Riley Johnson","strategy",scale,
                        Camera.main.ViewportToWorldPoint(new Vector3(.98f,.65f,6f)));
                    Canvas.ForceUpdateCanvases();
                    var panel=caption.GetComponentsInChildren<RectTransform>().Single(rect=>rect.name==HouseConversationCaption.PanelName);
                    var label=panel.GetComponentInChildren<TMP_Text>();label.ForceMeshUpdate();
                    Assert.That(ScreenRect(panel).Overlaps(ScreenRect(column)),Is.False,
                        "Overview captions must not cover occupants at compact="+compact+", text="+TextSizes.Name(textSize));
                    Assert.That(ScreenRect(panel).xMax,Is.LessThan(ScreenRect(column).xMin));
                    Assert.That(label.fontSize,Is.EqualTo(Mathf.RoundToInt(19*scale)));
                    Assert.That(label.enableAutoSizing,Is.False);
                    Assert.That(label.isTextOverflowing,Is.False);
                    caption.Hide();director.EndOverview();yield return null;
                }
            }
            finally
            {
                caption.Hide();director.EndOverview();
                director.SetTextSize(originalSize);director.SetCompactHud(originalCompact);
            }
        }

        // The frames a season shows: the authored wall carries sixteen and switches the rest off.
        private static Transform[] Frames(MemoryWall wall) =>
            wall.transform.Cast<Transform>()
                .Where(child => child.gameObject.activeSelf)
                .Where(child => child.name.StartsWith(MemoryWall.FramePrefix, System.StringComparison.Ordinal))
                .OrderBy(child => child.name, System.StringComparer.Ordinal)
                .ToArray();

        private static Texture PortraitTexture(Transform frame)
        {
            var renderer = frame.Find(MemoryWall.PortraitChild)?.GetComponent<Renderer>();
            var material = renderer != null ? renderer.material : null;
            if (material == null) return null;
            if (material.HasProperty("_BaseMap")) return material.GetTexture("_BaseMap");
            return material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
        }

        /// <summary>The frame's tint value, which is what dimming an evicted houseguest changes.</summary>
        private static float Brightness(Transform frame)
        {
            var renderer = frame.Find(MemoryWall.PortraitChild)?.GetComponent<Renderer>();
            var material = renderer != null ? renderer.material : null;
            if (material == null) return 0f;
            var colour = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor")
                : material.HasProperty("_Color") ? material.GetColor("_Color")
                : Color.black;
            return colour.grayscale;
        }
    }
}
