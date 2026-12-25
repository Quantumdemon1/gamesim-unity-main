# What is left to do, 25 December 2026

One list of the remaining work. It was made from:

- the Codex handoff of 21 October (`HANDOFF-2026-10-21-codex.md`);
- the owner's decisions since then (`OWNER-DECISIONS-2026-10-22.md`);
- every plan in `Assets/Plans`, and what pull requests #1 to #137 left open;
- the owner's two later documents: the houseguest design of 30 November and the phone fixes of
  5 December (neither is in the repository).

Each item was checked against the code on `main` (`8cc5fe5a`, 18 December). A second reader then tried
to prove each finding wrong. File and line numbers are for that commit.

**What this list cannot see.** The PC holds newer work that is not on GitHub. Its session record and
screenshots show a phone build (alpha 0.1.3), newer play copies, and phone fixes already begun. Something
listed here may already be done there. That is why step 0 comes first.

**Who can do it:** *PC* means Unity, Blender or a build on the owner's PC. *Cloud* means the code can be
written and mostly tested without Unity. *Owner* and *testers* mean a person has to.

## The order

| Step | What | Who | Why here |
|---|---|---|---|
| 0 | Put everything in one place: push the PC's work, test and merge this pull request | PC, owner | Everything else builds on it |
| 1 | Finish the phone fixes | PC | Asked for on 5 December and already started |
| 2 | Prove the game: one full test run, one Windows build from that code, played from first screen to winner | PC | The last full run with a walked build was 2 November |
| 3 | Make a copy that can be handed out, then three first-time testers | Cloud, then testers | 0 of 3 so far, and nobody has timed a season |
| 4 | Switch on what is built but off | Cloud, then PC | Finished work that players cannot reach |
| 5 | New rules: gossip, housemates with their own stories, and who knows which vote | Cloud, then PC | Large; better after testers have played |
| 6 | Screens and endgame staging | Cloud, then PC | Approved already |
| 7 | Props, art and competitions | PC | Needs Blender |
| 8 | All-Stars: campaigns and faces | Both | Starts with one campaign |
| 9 | Balance and housekeeping | Cloud | Runs beside the rest |

## Calls made for the owner

The owner asked for the open questions to be decided without them. These are the calls, and any of them can
be overruled. The pull request that adds this file builds the first table and mends 14 small faults the
check turned up (its description lists them). It starts nothing else on this list.

**Built in the pull request that adds this file**

| Question | Call |
|---|---|
| Final case and jury house on one page | The final case keeps its three-part layout, with a shorter résumé and its key moments in pages. The jury house becomes two views, the jurors and the lounge |
| The "CO…" sign behind the competition board | It is the diary room's "Confessional" wall sign. Keep the sign and the board's glass; it and that room's "Private" sign go dark only while a competition board is up |
| "Simulate competition · weighted rules" | "Simulate this competition" |

**Decided, still to be built**

| Question | Call |
|---|---|
| When campaign conversations reach everyone (4.2) | Finish the veto holder's half first, measure once, then switch both on and retire the preview button |
| The final-two ruling (4.1) | Goes on by itself, without waiting for housemates who explain their decisions. That uses up minds level 1, so the spoken reasons (5.4) get a level of their own |
| Free talk about the week (4.3) | Goes on before couples among the housemates, which move to a later level. A talk about the week's big moment comes before the small talk of a regular (one of the twelve built-in houseguests who are not All-Stars), as built |
| How far measurements decide | Numbers inside the limits the plans set are enough to propose switching something on. Outside them, it stays off and the owner is told. The owner kept a sign-off on two sets of numbers, campaign conversations (`DIALOGUE-PLAN.md:379`) and the veto holder's offer (`ROLE-MOMENTS-PLAN.md:810-813`): they go at the top of the pull request, and merging it is the sign-off |
| The next save format, 32 (5.3) | One step for both new facts: who knows which vote, and why an alliance ended |
| How testers are judged (3.4) | They play with the tour on, as a new player would, and that is written beside the result. "Name a promise or betrayal that mattered" is judged only over those who saw one |
| Test batches (2.1) | The owner's 7 November limit stands: no batch over 45 minutes. A complete set of short batches counts as a full run |
| Version and names (3.1) | The first tested build is 0.2.0. The company and game names stay until after the testers, because they name the folder the saves are in |
| "Sneak a peek" (4.6) | Keep it and give it a reason to be chosen, as the owner accepted on 9 November (`B9-BALANCE-PLAN.md:1335`): a peek that works also tells you what kind of competition comes next, which the game otherwise keeps to itself |
| A camera move after a slow frame (6.9) | Start its clock on the next frame |
| The jury number in the Diary Room (6.9) | Retire it, as the endgame plan recommends (decision 12): it averages your own view of the jurors, so it can contradict the jury house, which says how each of them sees you |
| The 30 November houseguest design (5.6) | After story levels 13 and 14, which build the ground it stands on. The parts that need no AI service come first |
| Small rule questions in the role-moments and deals plans | Accepted as built: when the pawn talk comes, how an honest no lands, both alliance buttons and the cost of a refusal, what the house hears of a broken word, no fading of old broken words |
| The web game's copy of the alliance fix (`HANDOFF-2026-10-18-claude.md:242`) | Not offered to that game's repository unless the owner asks for it |
| Look-and-feel questions with no recorded answer (focus ring, voice pitch, 90 seconds for the Ring Tower, the jog to the Head of Household room, and so on) | What is in the game now stands |

**Not planned.** These are ideas nothing waits for: eight more mini-games; more house activities; glass
doors and moving pool water; more dressing at the living-room door; an "Answer later" switch on the
campaign page; small animations on Season Complete; a live-feed picture of a final competition; a
message to a juror; other shows' histories and a switch for histories; "Watch a season"
(`MASTER-PLAN.md:273-277`); Steam, Mac, Linux and other languages; Unity tests on GitHub.

**Only the owner can do these:** say whether Codex has stopped; merge; find the testers; agree to
deleting old branches (9.4) and to updating the play copy, with the check on it (2.9); decide what happens
to the animation files (3.2).

## Step 0. Put everything in one place

- **0.1 Push the PC's work** (PC). The phone build's code, the play copies' fixes, the short-batch test
  runner (`D:/ClaudeLane/q4`) and `release-pipeline.sh`. Never the files the 22 October decisions keep off
  GitHub (`OWNER-DECISIONS-2026-10-22.md`, section 1). One of them is the PC's copy of
  `ProjectSettings.asset`: make the change of 1.1, and the phone app's id from 1.8, to the one on `main` by
  hand. Use the id the phone build already has, because the phone keeps its saves by it. The app's name waits
  for 3.1, because it names the folder the saves are in.
- **0.2 Run the Unity suites for this pull request** (PC): EditMode, PlayMode, and PlayMode with the
  character bodies. Look at the `endgame-final-case*`, `endgame-jury-house*` and `endgame-jury-lounge*`
  pictures, and once at a competition board with House view set to "Whole house".
- **0.3 Merge** (owner).

## Step 1. The phone fixes

The PC session has these. The order in the document is 1, 2, 3, 4, 6, 5.

- **1.1 Landscape only.** Two settings (`ProjectSettings.asset:61-62`).
- **1.2 The main menu that never appeared.** The cause is still unknown. It needs the phone's log from a
  first start with the app's data cleared, then a way to recover.
- **1.3 Touch words instead of keys.** One set is not in the document: "Hold on [hold Space]" and "Let
  go [release Space]" (`EpisodeHud.cs:333-334`). The opening's Space hint (`OpeningSequence.cs:708`) is
  only in its list of tests.
- **1.4 Buttons clear of the camera hole and the edges.**
- **1.5 Phone menus and the houseguest picker in the game's own look.**
- **1.6 Readable phone pages for the busy panels.** The document names five. These have none either: five
  of the settings pages, most of the character creator, the veto draw and meeting, the live vote, the
  campaign, alliance meetings and deals, the final choice, the final case, the jury's pages, the finale,
  the season report, the weekly recap and each competition.
- **1.7 Six tests, a simulator pass, and the 13-line checklist on the phone.**
- **1.8 On no list yet:** how fast it runs on the phone, a signing key, and the app's own name and id. The
  key's file and its password stay on the PC, with a backup, and never go to GitHub, because the repository
  is public. (Git ignores `*.keystore` and `*.jks` files from this pull request on.)

## Step 2. Prove the game as it stands

- **2.1 Settle the test batches** (cloud, PC). The build step accepts only one long run
  (`Tools/build-review-candidate.ps1:16-18`). It should accept a complete set of short ones.
- **2.2 One full run of all three Unity suites on merged `main`** (PC). The last one was 14 November
  (11,737 of 11,738), 71 pull requests ago. Read the full logs, as Codex asked.
- **2.3 A Windows build from exactly that code, played from the first screen to the winner** (PC). The
  automatic walk once, then by hand: a first start with no saves, loading, recovering a backup, reaching
  the final yourself, quitting and coming back. No walk through a built game is recorded since PR #39.
  In the same season, note that you saw housemates scheming, an alliance meeting, a leak, and a promise
  kept and broken: Codex's four systems working together.
- **2.4 Speed on the GTX 1060 at 1920x1080** (PC). `Tools/profile-candidate.ps1` runs 6, 12 and 16 people
  for 300 seconds each: 95% of frames within 16.7 ms and 99% within 33.3 ms. If it misses, the first cheap
  savings are listed in `ROOM-SCOPE-PLAN.md:851-866`.
- **2.5 Look at these in the same build** (PC). A neighbouring room's furniture showing in the one-room
  view or live feed; a hitch from the half-minute save late in a big season; ending the game from Task
  Manager; the first start and the window modes; words over the bright lamps; Largest text by eye in a
  4:3, a 16:9 and a 21:9 window; the opening's portrait shots, the practice result and the creator's
  review card.
- **2.6 Saved-game test files** (PC, because the recorder needs Unity). Missing: the preview
  conversations at levels 3 and 4, an All-Stars season and a season of twelve on today's rules, a romance,
  the new vote-answer record, and a veto used for someone else. Then run copies of the owner's own saves
  through the full replay check.
- **2.7 Largest text** (cloud, PC). The full cast strip and about two dozen special checks stop at the
  middle size (`EpisodePlayModeTests.CastChrome.cs:40`, `CastStanding.cs:146`). "Just talk" has no test at
  a larger size.
- **2.8 The automatic season walk** (cloud, PC). It never has a "Just talk", never has to listen in, and
  never holds a campaign conversation.
- **2.9 Update the play copy to the tested version** (PC, with the owner's yes, and only while Unity is
  closed there), by section 7 of `HANDOFF-2026-10-18-claude.md`. First copy the owner's whole save folder: an
  older copy of the game cannot open a season that a newer one has saved
  (`OLD-SAVE-ACCEPTANCE.md:2249-2250`). Run the character-mesh check there before and after its patch
  (`:2442-2445`).

## Step 3. A copy for testers, then three testers

- **3.1 What a handed-out copy still lacks** (cloud, PC). An icon; a version number on screen; one download;
  a guard against two copies running on the same saves; a way to send back a problem; the grey test house
  left out by the port's own build step (`U01ProjectSetup.cs:117-139`). It has to stay in
  `EditorBuildSettings.asset`, because 45 PlayMode tests load it from there (`MASTER-PLAN.md:139`).
- **3.2 Credits and licences** (owner, cloud). The game has no credits page and no file of notices, and the
  README's list leaves out Inter, Mixamo, Poly Haven and Newtonsoft (`VISUAL-TARGET.md:289-292` has the
  terms of the first three). UMA's notice has to travel with the game. Also, 28 of the
  34 FBX files in `Assets/Gamesim/Art/Authored/Animation/Humanoid` are Mixamo's own exports: each carries
  its mark. (The 11 `.anim` clips beside them were made here, from single frames of those poses.)
  `HOUSE-LIFE-PLAN.md:790`, which counted 15, says Mixamo does not allow passing raw files on, and Adobe's
  general terms (section 3.6) do not let its content files be handed out on their own. The repository is
  public. Making it private, or taking those files out of it and its history, settles that. The game
  plays 17 of them (sitting, talking, walking, dancing), so taking them out also means keeping them and
  their `.meta` files on the PC and adding them to every copy that is built or tested, as UMA is, or replacing
  them first. Rewriting the history breaks every other copy of the repository. Making the repository private
  changes nothing in the game, so it is the simpler of the two.
- **3.3 The character-body rule** (cloud). The owner's rule is UMA bodies only. A body that is not ready
  after 30 seconds still becomes a figure of plain blocks (`CharacterPresentation.cs:231`, `:887-905`), and
  a build without UMA is not refused (`U01ProjectSetup.cs:117-139`).
- **3.4 The playtest guide, the acceptance list and the README** (cloud). All three describe an older game.
  The guide's odds and minutes date from 9 October and need one new run of the balance lab, the program
  that plays seasons by itself. Do not promise houses of 16: a player can pick 3 to 12.
- **3.5 Season length** (testers). The target is 45 minutes for 8 players. The only estimate, from
  October, is about 51.
- **3.6 Three first-time testers** (testers). 0 of 3. Then fix what they hit, and shorten the season if it
  runs over.

## Step 4. Switch on what is built but off

- **4.1 A final-two deal counts once, and ends only if your partner nominates you** (cloud, then PC). Built
  (`FinalTwoDeals.cs:41`), off (`MindRules.cs:45`). First, a promise and a deal about the same final two
  should be one record: today breaking it can cost twice (`EpisodeEngine.cs:1240-1242`). Then a balance
  check and a saved-game file.
- **4.2 Campaign conversations for everyone** (cloud, then PC). Built up to level 4, on only through the
  cast screen's preview button (`DialogueRules.cs:38`). Left: the veto holder's consultation; the Head of
  Household call-in's last checks (`DialogueRules.Rules5.cs`); screen tests at three text sizes; and a
  measurement. For that the lab has to learn to hold these talks (`BalanceLabConversationBudget.cs:200`).
- **4.3 Talks about the week, and each regular's own talks** (cloud, then PC). 42 and 360 are written and
  off (`TalkRules.cs:43`). Housemates walking over to start a talk is not written. The talk about an ally
  who was evicted waits for save format 32, which records why an alliance ended (5.3). Talk level 4 also
  brings two small things that are written: first names in the log, and the house's reaction to a couple
  made public in the kitchen. They stay at level 4 when couples among the housemates move to a later one.
  The design paper the code cites is not in the repository.
- **4.4 The veto holder's offer to save you, for a price** (cloud, then PC). After story levels 13 and 14,
  by the owner's ruling. Its card says the opposite of the offer (`EpisodeDirector.Conversation.cs:666-669`)
  and has to be rewritten first. Then the three role moments the owner put off until after it
  (`ROLE-MOMENTS-PLAN.md:724`).
- **4.5 Two season choices with no button** (cloud). Romance on or off, and lenient production. The save and
  the rules hold both (`StoryState.cs:36-40`), and the owner accepted them in September.
- **4.6 Small ones** (cloud). Twelve All-Star running jokes that nothing reads (`TalkStarCallbacks.cs:4-8`).
  "Sneak a peek" (`EpisodeDirector.DiaryRoom.cs:696-698`) is never the better choice today: it works 45% of
  the time, for what "Memorize" always gives. Its new reason needs a new rules level, so running seasons
  keep theirs.

## Step 5. New rules

- **5.1 Story level 13: gossip** (cloud, then PC). How each housemate seems to see you; housemates who are
  honest, vague or lying about more than their vote; one or two talkers who carry stories, true and
  twisted; a rule that stops them piling on one person. Then its report and the switch
  (`Assets/Plans/StoryArcs/32-the-house-talks-back.md:1671-1673`).
- **5.2 Story level 14: they come to you** (cloud, then PC). Getting to know one housemate in three
  chapters with 14 endings; six quiet favours; stories that start from what just happened. Then its report
  and the switch (`:1674-1679`). Housemates already walk up with a story (PR #129); left are the level 14
  stories that use it, short spoken reactions, and limits on how often.
- **5.3 Who knows which vote** (cloud, then PC). A record of who knows which ballot, housemates who react
  only to votes they know about, "Ask how they voted", "Tell them how you voted", and being caught in a lie
  (`UI-UX-PASS-PLAN.md:200-208`). The first step is save format 32, which adds two facts, who knows which
  ballot and why an alliance ended, so it is tested alone. Decide with it: an oath broken by a secret vote
  is announced to the whole house today (`WebLoyaltyOaths.cs:194`).
- **5.4 Housemates with minds of their own** (cloud, then PC). Spoken reasons for the veto and the
  replacement (on a level after the one 4.1 switches on), nomination plans, memory, planned betrayal,
  blindsides. Not started. It needs a written design first.
- **5.5 Small rule faults that need a new level** (cloud). A pact cut and re-formed in one week can be cut
  free again (`Allegiance.cs:317-332`). A weekly deal made in free time is stamped with the week that is
  ending (`PlayerDeals.cs:420-425`). A story line can name a room the house does not have
  (`HouseRooms.cs:25-35`). Housemates never promise the player anything outside stories.
- **5.6 The 30 November houseguest design** (cloud). First a page that maps it to the rules above. Parts that
  need no AI service: how loudly you speak, suspicion from what people see, a record of every lie, Honor
  and Infamy, and housemates who follow needs and a daily routine (a first version is written and never
  used: `WebNpcMotives.cs`, `WebNpcActivityRules.cs`). AI-written lines come last.
- **5.7 Later:** couples among the housemates.

## Step 6. Screens and endgame staging

The staging is approved: every unanswered question in the mock-up plan took its recommendation on
29 September (`MOCKUP-PASS-PLAN.md:913-916`).

- **6.1 The player's own goodbye and walk out of the door** (cloud, then PC). Decision 8A; no slice was ever
  written for it. First in this step, because every player who is evicted sees it.
- **6.2 The endgame on the living-room screen, the last eviction acted out, finale night with the jury
  walking in, and the jury's vote at a box** (cloud, then PC). M28 to M31, in that order. Include the
  finalists' opening line and their speeches from the red chairs.
- **6.3 The rest of the endgame reactions** (cloud, then PC). The jury and the runner-up do more than turn
  their heads; confetti; the FINALIST badge; a shot of the memory wall at three (M26).
- **6.4 The couch circle, the key box and the veto props** (PC). M32 to M34, and the house raising its keys
  together. They need Blender and a new walking map. With them: the replacement walking to the freed red
  chair, and what the nomination ceremony still lacks (M24): the Head of Household speaking, both nominees
  in one shot, a fist pump from everyone who is safe, the room's GAMESIM board and gold strips. The staging
  plan lists three more (`CEREMONY-CUTSCENES-PLAN.md:328-337`): the outgoing Head of Household handing over
  after a competition, the sets dressed as the season starts instead of at the first ceremony, and a small
  copy of the card in the corner while it plays on the room's screen.
- **6.5 Your pages as a juror** (cloud). Fuller cases for the two finalists (M9), then the ballot as a screen
  of its own (M10).
- **6.6 Season Complete** (cloud). The recap button and third-place card, the new panels (M16), then the
  one-screen layout (M17).
- **6.7 Trust shown the same way everywhere** (cloud). At least six screens show it, worded at least five
  ways: "Friendly +16" (`EpisodeDirector.ConversationNavigation.cs:182`), "Friendly · Trust 16" and "Your
  trust 16" (`EpisodeHud.NominationScreen.cs:447`, `:687`), "Your trust: +16" (`DecisionContext.cs:32`), and
  the word alone (`EpisodeHud.FreeTime.cs:374`). The campaign adds a bar
  (`EpisodeHud.CampaignBoard.cs:468-483`).
- **6.8 Reasons beside the odds** (cloud). A story choice says "about 7 in 10" and never why, though the sums
  exist (`StoryOdds.cs:38`).
- **6.9 Small screen work** (cloud, then PC). The eviction result is said three times on the living-room
  screen (`VoteReveal.cs:496-514`); the nomination page has no card for a housemate Head of Household
  (`EpisodeDirector.NominationScreen.cs:370-381`); the Close button touches the first row at Largest text
  (`EpisodeHud.Activities.cs:221`); one way into the character creator; the bright ring on the big blue
  buttons and tabs; three creator sliders that make six houseguests' looks jump; a camera move that ends early
  after a slow frame (`HouseCameraRig.cs:864-872`); the jury number in the Diary Room
  (`EpisodeDirector.DiaryRoom.cs:543`, `:643`); an answer when a click cannot reach anything; a notice when a
  save fails on quitting; a refused key change that names the key already in use; a save that cannot be
  read at all, whose backup the game then refuses to restore, because it copies the damaged file aside
  first (`EpisodeSaveStore.cs:113`).
- **6.10 Sounds still missing** (cloud, then PC). The creator's sliders and text boxes, the phone's decision
  page, murmurs in free talk and speeches, and two entries in the check that every sound has words.

## Step 7. Props, art and competitions

- **7.1 Eight plain stand-ins** (PC). Three storage boxes, two shoe boxes, a laundry basket, a suitcase and
  the gift box (`Assets/Gamesim/Editor/HouseRoomFinish.cs:629`, `:826`, `:833`, `:840`, `:841`). In the
  same Blender batch: a small table, two stools, two hanging lamps and two pictures from the first
  prototype.
- **7.2 One rebuild of the walking map** (PC). Eleven pieces of furniture can be walked through, and the
  floor under a put-away course stays closed. Do it once. Three dead invisible boxes can go with it, all in
  the diary room: two chairs and a table no longer drawn (`RoomFinishTests.cs:116` still looks for them).
  Seven others look just like them and must stay: they are what stops people at the podiums, the kitchen
  island and its top, the counters and the fridge.
- **7.3 Competition equipment** (PC, some cloud). The grip machine's bracket and small looks; 19 unused label
  materials; dice that turn before the first roll.
- **7.4 The yard** (cloud, then PC). A soft change when a course is set out or put away; speeding a show up,
  not only skipping it; a veto picture on the yard display; a picture for each competition; a winner's
  moment after a competition you played.
- **7.5 Movement** (PC). Real sitting down and standing up, pushing, reaching and lifting: a free library
  already in the project has them, and the game imports only six of its motions. The hug's hands miss the
  other person's back. Housemates end a walk with steps on the spot. Five motions are missing: a nervous
  sit, a seated lean-in, a hand on the heart, a puzzle take and a heavy walk (M36).
- **7.6 Tiny scene fixes** (PC). The diary chair is 4 cm too high (`EpisodeHouse.unity:2312`); the welcome
  door still wears the old eye mark (`OpeningDoorSet.cs:411`).

## Step 8. All-Stars

- **8.1 The twelve campaigns** (cloud, then PC). None is built. First the shared limits (two a season, one at
  a time, one opening a week, no asking again after a no), then Cody's "One Vote at a Time", then Danielle,
  Janelle and Xavier, then the other eight (`ALL-STAR-HISTORIES-PLAN.md:1269-1285`).
- **8.2 Faces for Janelle, Xavier and Jun** (PC). After the trial of Google's head tool
  (`GNM-FACE-TARGET-BRIEF-2026-12-18.md`).
- **8.3 Sources for nine biographies and four claims** (cloud), before any campaign quotes them
  (`CastTemplates.cs:195`, `WebIntroductions.cs:254`, `:255`, `:260`).
- **8.4 All-Stars who play their own way** (cloud). Keeping a bigger target as a shield, and Dr. Will losing on
  purpose. Neither is in the code.
- **8.5 Their own hair, clothes and glasses** (PC). Only the PC can show what exists. Back the pieces up.

## Step 9. Balance and housekeeping

- **9.1 Balance on today's rules** (cloud). Measured again on 25 December in seasons the computer plays by
  itself. Every figure in this table is inside its target:

  | What | 8 players | 12 players | Target |
  |---|---|---|---|
  | Weekly competitions won by a player who studies and plays halfway well | 62.3% | 60.8% | 60 to 70% |
  | Seasons won by that player | 32.9% | 24.4% | 25 to 35%; 18 to 28% |
  | Seasons where three housemates at once hold a strong grudge against the same person | 3.0% | 16.3% | 20% at most |
  | Weeks with a story card | 51.8% | 51.8% | 30 to 60% |
  | Story choices put to the player in a season | 5.0 | 8.7 | 4 to 6 at 8 players |
  | Game Sense points a player who reads people scores over one who picks at random | 13.5 | 11.3 | 10 or more |

  Three need saying. A season of 8 finishes 4.5 stories against a target of about 3, which has no limits set;
  it already did when story level 10 was measured (`STORY-RULES-10-PLAN.md:430-431`). The weekly figure at 12
  is close to the edge: its margin starts at 59.6%. The same figure was accepted when story level 11 was
  switched on (`ROLE-MOMENTS-PLAN.md:745`).
  And when the player argues for a different target than an alliance's plan, the
  alliance goes along 19 times in 53: 35.8% against a target of 35 to 50%, and with so few tries the true
  figure could be anywhere from 24 to 49%. Look at one thing again after the testers: a player who studies
  wins the final Head of Household 85.5% of the time at 8 and 90.7% at 12, which the owner accepted unless
  it plays too easily (`B9-BALANCE-PLAN.md:1333-1334`). Still to run: other house sizes, All-Star casts, a
  player who uses "Just talk", and every conversation choice compared over whole seasons, so that none is
  never worth picking (`ACTIONS-DEALS-ALLIANCES-PLAN.md:1388`).
- **9.2 A report on whether votes and broken deals make sense** (cloud). Codex asked for one; none exists. It
  would count votes against one's own ally, and hunting one person but voting out another.
- **9.3 A scheduled check on GitHub** (cloud). The recorded-season checks run only by name, and one failed
  unnoticed until PR #107. They need no Unity. Also, the check on every push took 8 to 8.5 of its 10
  minutes in its last five runs (`.github/workflows/ci.yml:95`): raise that limit before the next large
  batch of tests.
- **9.4 Old branches** (owner's yes). 122 on GitHub; 118 can be deleted: main already holds everything on
  them, checked branch by branch on 25 December. Three hold commits main does not, so decide on those first:
  `codex/allstar-characterization-20261012`, `ui/expanded-event-screens` and `ui/refinement-kit6-importer`.
- **9.5 Old documents** (cloud). Move the finished ones out of the main folder, and correct the plans that
  still describe built work as open. Seven test comments also still say the cast screen's preview button
  turns on dialogue level 2; it is level 4 (`DialogueRules2Season.cs:25-26` is one).
- **9.6 Tests that fail when the PC is slow** (PC), named in PRs #31 and #33.

## The Codex handoff, item by item

| Section | What it asked for | Now |
|---|---|---|
| 3 | The signed-zero fix and the 96 dialogue cases | Done, PR #28 |
| 4 | The "funded F" save gate before role changes | Replaced on 22 October, in a call the owner had delegated: saved-game files from formats 2 to 31, except 8, which load and replay |
| 5.1 | Consequential dialogue | Built, off for normal seasons: 4.2. Comparing every choice is still owed: 9.1 |
| 5.2 | One record for every promise and deal | Built and on for safety and vote promises. A final two is still two records: 4.1. Oaths and alliance calls keep their own (accepted as built) |
| 5.3 | Role rules, limits and expiry | Nominee and Head of Household built and off; the veto holder's part is not written: 4.2 |
| 5.4 | Story and promise rules on from day one | Done (`ShippedRules.cs`) |
| 5.5 | All-week strategy, alliance meetings, leaks, unified promises | Built and on. Seeing all four in one real season: 2.3. A report on whether decisions make sense: 9.2 |
| 5 | Balance targets | Met, with three to note in 9.1, and measured again on 25 December. The separate targets for Head of Household and Veto became one weekly figure, which the owner accepted on 9 November; apart, they were about 76% and 52% (`B9-BALANCE-PLAN.md:462-463`) |
| 5 | Twelve All-Star campaigns | None built: 8.1 |
| 6.1-6.4 | The props batch | Done, PR #35: 14 props in 16 places and 39 competition parts |
| 6.5 | Eight placeholders | Still there: 7.1 |
| 6.6 | Equipment in real competitions | Every competition has a playable screen and a yard show. People trying them: 3.6 |
| 7 | Test floors, hashes and the 2,700-second rule | `Tools/baseline.txt` replaced the floors and hashes. The 2,700-second limit stands, as 45-minute batches: 2.1, 2.2 |
| 7 | Accessibility | Built. Gaps: 2.7, 6.9 and 6.10; by eye: 2.5 |
| 7 | A Windows build, walked | 2.3 |
| 7 | GTX 1060 at 60 FPS | 2.4 |
| 7 | Three first-time testers | 3.6 |
| 7 | Move the tested version to the play copy | 2.9 |

The later Codex handoff of 24 November went in as PRs #126 to #128. One setting was held back, the phone's
portrait lock: 1.1.

## Out-of-date documents, for 9.5

Each line was read on `main`. The right-hand column is what is true now.

| Document | True now |
|---|---|
| `README.md:3-5`, `:57`, `:156-159` | Whole seasons, houses of 3 to 12, All-Stars; save format 31; no pinned build |
| `ACCEPTANCE_MATRIX.md:3-8`, `:180-182`, `:382` | It describes a September build; the speed target is the one in 2.4; the look-sheet command is retired |
| `PLAYTEST_PROTOCOL.md:11`, `:175` | Save format 31; the tour is offered, not played every time |
| `BALANCE_BASELINE.md:1-17`, `:1362` | New seasons play story 12, competition 6, commitments 2 and tuning 1 |
| `COMMIT_NOTES.md:3` | Everything in it was merged long ago |
| `MASTER-PLAN.md:170-186`, `:613`; `UNITY_PORT_ROADMAP.md:18` | UMA bodies only; the test floors are in `Tools/baseline.txt` |
| `MOCKUP-PASS-PLAN.md:1068-1073` | The yard sign was lifted clear in PR #21 |
| `UI-UX-PASS-PLAN.md:200`, `:219` | The next save format is 32, not 23, and new seasons already keep every ballot |
| `ENDGAME-PLAN.md:186`, `:518`, `:821`, `:845`, `:960` | The trait row, the jury strip's door and the winner's page are built |
| `CEREMONY-CUTSCENES-PLAN.md:325-337` | The staged veto meeting and the gathering chime are built |
| `PACK8-PASS-PLAN.md:606`, `:634`, `:639` | Lounger talk spots are built; the draw's speed follows the pace setting |
| `HOUSE-LIFE-PLAN.md:3`, `:322` | Most of it is built, sound and snoring included |
| `32-the-house-talks-back.md:3`, `:45`, `:1155`, `:1683` | Story level 12 is on in every new season |
| `OFFERS-COME-TO-YOU-PLAN.md:3`, `:5` | Slice 4 and the story part of slice 5 are built |
| `ROLE-MOMENTS-PLAN.md:62`, `:691`, `:813`; `DIALOGUE-PLAN.md:119-120`, `:536` | Conversation time and role grants are built at dialogue levels 4 and 5; story is at 12; the frozen reader for format 30 exists |
| `IMPLEMENTATION-LOG.md:22-32` | M0 to M6 are built and on |
| `MINIGAME-IDEAS.md:23`; `ASSET-PACKS.md` (its header); `ROOM-FINISH-PLAN.md:513-535` | Word Scramble, most of the packs, and most of the "not built" list are in |
| `ALL-STAR-HISTORIES-PLAN.md:1026-1027`, `:1244`; `Research/AllStars/README.md:16-18` | A thrown competition needs competition level 7 or later; reputation and pair risk are built |
| Comments: `MindRules.cs:14-15`, `UnifiedVoteRevealState.cs:8-11`, `EpisodeState.cs:311`, `UnifiedCommitments.cs:9`, `ShippedRulesTests.cs:67-69`, `BalanceLabGoldens.cs:44-46` | The final-two rule reads the minds level; new seasons fill the vote store; votes are kept with safety promises; an All-Star season starts at alumni level 6 |
