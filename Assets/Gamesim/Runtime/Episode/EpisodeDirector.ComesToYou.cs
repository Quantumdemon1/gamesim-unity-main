using System;
using System.Collections.Generic;
using System.Linq;
using Gamesim.House;
using Gamesim.Presentation;
using Gamesim.Simulation;
using UnityEngine;

namespace Gamesim.Episode
{
    /// <summary>
    /// Houseguests bring their asks to the player (OFFERS-COME-TO-YOU-PLAN, the owner, 2026-10-30: "when someone comes
    /// to you with a deal, you have to look through the menu to find it, but it should just pop up as dialogue like an
    /// RPG as an offer or have them approach you").
    ///
    /// <para><b>Three ways in, one frame.</b> A houseguest with an ask for the player walks over, says their line over
    /// their head and the dialogue opens by itself (the walk-over); a conversation the player opens with somebody who
    /// has an ask they have not seen this phase opens on it (raised); and a card where the player stands when the
    /// houseguest cannot come - busy or out of reach for a while, missed twice, the player's own spot fitting no
    /// visitor, or <see cref="AskWalkOvers"/> off (the card). The queue is <see cref="ComesToYou"/>, in its public
    /// order, one at a time.</para>
    ///
    /// <para><b>"There's something else" (slice 4b).</b> Once the player answers an ask in the dialogue or on the card, and the
    /// same houseguest has another ask in the queue that could still come, the page stays up with "There's something else":
    /// it opens that ask in the same conversation or card (way Chained), or their pitch as Hear does. The player asked for
    /// it, so it counts no presentation and sets no asker gap. Never across houseguests, never before an answer.</para>
    ///
    /// <para><b>Story beats (walk-ups name the houseguest).</b> An Approach beat whose words have a houseguest come to the
    /// player (<see cref="ComesToYou.Source.Story"/>) walks up through the same queue, caps and gaps: they say
    /// <see cref="ComesToYou.StoryLine"/>, and hearing them out opens the beat's scene card where the player stands, the
    /// card the Pull's "Hear them out" opens; "Maybe later" turns it down as the Pull's "Not now" does, so it waits on the
    /// episode screen. While asks are on such a beat is no Pull (EpisodeDirector.Story.cs, CurrentPull); with them off, a
    /// beat without a speaker, or a speaker who has left, it is the Pull it always was.</para>
    ///
    /// <para><b>The walk-over holds.</b> The asker walks on a budget of their own route, and the player's time to answer
    /// starts once they are there (HouseMeetingCoordinator.TryReserveNpcInvitation's answerFromArrival). They turn to the
    /// player as they arrive and the player turns to them as the dialogue opens; letting go - the visit's end, a panel's
    /// close - lets go only of a heading an ask gave, so a talk spot's or a ceremony's stays.</para>
    ///
    /// <para><b>Presentation only.</b> Visits, hearing, the dialogue's opening, Think it over, Not right now, misses,
    /// retries, gaps and caps commit nothing and roll nothing of their own; the answers are the deal table's own
    /// controls. Like every panel the player opens, an opening flushes the NPC ticks that are due and writes the house's
    /// owed seconds (LIVE-SAVE-PLAN), so the save on disk is the season in memory.</para>
    ///
    /// <para><b>Off where the audited behaviour must hold.</b> <see cref="AsksEnabled"/> false - every PlayMode fixture
    /// that binds a director, every PortVerification route, and by default every batch run - and the director runs
    /// the invitation as it always did (EpisodeDirector.NpcInvitations.cs), its invited view included.</para>
    ///
    /// <para>The owner's open questions are each one named choice here: <see cref="AskOpensByItself"/> (question 1),
    /// <see cref="AsksWaitWhileSeated"/> (question 4), <see cref="AskPullYieldSeconds"/> (question 5) and
    /// <see cref="AskClickHears"/> (the lead's call on a click on the asker).</para>
    /// </summary>
    public sealed partial class EpisodeDirector
    {
        /// <summary>
        /// How the ask the player is facing came to them. Chained (slice 4b): the player asked for it with "There's something
        /// else", after answering another ask from the same houseguest, in the same dialogue or card. Values are appended.
        /// </summary>
        public enum AskWay { None, WalkOver, Raised, Card, Chained }

        // ---------------------------------------------------------------- the switch

        private bool AsksOn => AsksEnabled ?? !Application.isBatchMode;

        /// <summary>Whether houseguests bring their asks to the player now: <see cref="AsksEnabled"/>, or its default. A read for tests.</summary>
        public bool AsksAreOn => AsksOn;

        /// <summary>
        /// Whether a houseguest with an ask walks over to the player (the default). False: every ask comes as a card where
        /// the player stands, as one does whose asker cannot come (OFFERS-COME-TO-YOU-PLAN §B). Nothing saves it.
        /// </summary>
        public bool AskWalkOvers { get; set; } = true;

        /// <summary>
        /// Whether a houseguest with a reply card - a confrontation, gossip or a plea (offers slice 4a), or a pitch to the
        /// player Head of Household (slice 4p) - brings it to the player as an ask. Null, the default, follows
        /// <see cref="AsksEnabled"/>, as every ask does; false keeps the cards and the pitches on the screens that have always
        /// drawn them, and the queue is the offers' alone. The reader still lists them. Nothing saves it.
        /// </summary>
        public bool? ReplyAsksEnabled { get; set; }

        private bool ReplyAsksOn => ReplyAsksEnabled ?? AsksOn;

        // ---------------------------------------------------------------- the owner's choices

        /// <summary>
        /// Owner question 1: the dialogue opens by itself once the asker's line has been on screen for
        /// <see cref="AskSpeakBeatSeconds"/> and the player has stood still (the default). False: it waits for Hear, E or
        /// a click on the asker.
        /// </summary>
        private const bool AskOpensByItself = true;

        /// <summary>
        /// Owner question 4: while the player sits, lies, soaks or cooks, asks wait until they get up (the default). False
        /// lifts this gate only; the coordinator still refuses a visit to a player with an activity owner, and Hear would
        /// have to get the player up first, so coming over needs both of those too.
        /// </summary>
        private const bool AsksWaitWhileSeated = true;

        /// <summary>
        /// The lead's call (critique disposition 23): a click on the asker while their line is up hears the ask, the way E
        /// does. False: the click takes its usual route, which opens the raised dialogue without Think it over.
        /// </summary>
        private const bool AskClickHears = true;

        // ---------------------------------------------------------------- the clocks (free-house seconds unless stated)

        /// <summary>Continuous free-house time before a new visit starts.</summary>
        public const float AskSettleSeconds = 2f;
        /// <summary>How long the player has stood still before a visit starts or the dialogue opens.</summary>
        public const float AskStillSeconds = 1f;
        /// <summary>Stillness is time spent within this radius of one spot, so it does not depend on the frame rate.</summary>
        public const float AskStillRadiusMetres = .1f;
        /// <summary>How long the asker's line is on screen before the dialogue opens by itself, in unscaled seconds.</summary>
        public const float AskSpeakBeatSeconds = 1.2f;
        /// <summary>The gap after a presentation, a Think it over or a closed dialogue. The web build waits 30 s; ours also walks.</summary>
        public const float AskGapSeconds = 20f;
        /// <summary>After a miss: the ask's own retry, and the next scan.</summary>
        public const float AskRetrySeconds = 8f;
        /// <summary>The gap after a houseguest brought an ask over, before they bring another.</summary>
        public const float AskerGapSeconds = 120f;
        /// <summary>How often the queue is scanned for a visit to start.</summary>
        public const float AskScanSeconds = 1f;
        /// <summary>Misses before an ask stops being walked over this phase and comes as a card instead.</summary>
        public const int AskMissesBeforeCard = 2;
        /// <summary>
        /// Seconds of its asker's own refusals (busy, no route, not bound) before the same; and seconds the player's own
        /// spot has fitted no visitor before the first ask listed comes as a card.
        /// </summary>
        public const float AskUnreachableSecondsBeforeCard = 10f;
        /// <summary>Unasked presentations of one record in a session, of all records in a phase, and in a week.</summary>
        public const int AskPresentationsPerRecord = 2, AskPresentationsPerPhase = 3, AskPresentationsPerWeek = 6;
        /// <summary>The most one frame adds to any ask clock, unscaled: the cap a body's assembly bound uses.</summary>
        public const float AskFrameAllowanceSeconds = .25f;
        /// <summary>A frame longer than this, in unscaled seconds, is a stalled player loop: a lease it outlived is no miss.</summary>
        public const float AskStalledFrameSeconds = 1f;
        /// <summary>
        /// Owner question 5, answered 2026-10-30 with the default: a Story Pull on screen holds new asks back for this many
        /// free, still seconds, then yields; the clock restarts only when the Pull changes. ComesToYou_APullYieldsAfterItsTime
        /// pins the value.
        /// </summary>
        public const float AskPullYieldSeconds = 20f;

        // The caps, copied so a test can lower them.
        private int askRecordCap = AskPresentationsPerRecord, askPhaseCap = AskPresentationsPerPhase, askWeekCap = AskPresentationsPerWeek;

        // ---------------------------------------------------------------- state (instance only: statics outlive play sessions)

        private bool asksWereOn;
        // The visit in flight.
        private ComesToYou.Ask askNow;
        private HouseNpcInvitationLease askVisit;
        private HouseMeetingCoordinator askCoordinator;
        private object askView;
        private long askLoad;
        private float askNextPresentation;
        private float askSpokeFor;
        private EpisodeState askCheckedSource;
        private bool askStillCurrent;
        // The ask a TryOpenNpc opens on, and the asker held out of pairing while it opens.
        private ComesToYou.Ask askOpenWith;
        private string askOpeningFor;
        // The free-house clock, its continuous run, stillness, and when the next scan may start a visit.
        private float askClock, askFreeRun, askStillFor, askNextAt, askScanAt;
        private Vector3 askStillAnchor = new Vector3(float.NaN, float.NaN, float.NaN);
        private bool askPlayerInFrame;
        // What the player has seen or put off this phase; per record this phase; per record and asker this session.
        private readonly HashSet<string> askSetAside = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> askMisses = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> askRetryAt = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> askUnreachable = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> askPresentations = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> askerNextAt = new Dictionary<string, float>(StringComparer.Ordinal);
        private string askSession;
        private int askWeek, askPhaseShown, askWeekShown;
        private EpisodePhase askPhase;
        // The in-person dialogue on screen, and how it opened.
        private string askDialogueWith, askDialogueRecordId;
        private AskWay askDialogueWay;
        private bool askDialogueFirstRender;
        // The queue, read again whenever the installed state is another, or the reply cards' switch is turned.
        private IReadOnlyList<ComesToYou.Ask> asksCache = Array.Empty<ComesToYou.Ask>();
        private EpisodeState asksCacheSource;
        private bool asksCacheReplies;
        // The source of the ask the in-person dialogue is open on: an offer's frame, or a reply card's (slice 4a).
        private ComesToYou.Source askDialogueSource;
        // A reply card answered on the card: the answer's own log line, for the card's page (slice 4a).
        private string askCardOutcome;
        // What that answer also brought - an opinion said back, a deal struck or turned down - a line each. Read only with the outcome, and set with it.
        private List<string> askCardPayoff;
        // How long the Story Pull now up has held asks back (owner question 5).
        private float askPullHeld;
        private string askPullKey;
        // The card on screen: its ask, the reply once answered, and whether it has drawn yet. A panel of its own.
        private bool askCardOpen;
        private ComesToYou.Ask askCard;
        private ConversationExchange askCardReply;
        private bool askCardFirstRender;
        // Free, still seconds the player's own spot has fitted no visitor: one count for the spot, never per ask.
        private float askSpotBlockedFor;
        // The card's own settle: free-house seconds with no closable chrome up. The overview lets the free-house clock
        // run beneath it, so new visits may start there, but the card waits the settle time once it has closed.
        private float askCardSettle;
        // The headings an ask gave (NaN when none) and the bodies it gave them to: the asker turned to the player as they
        // arrive, and the player turned to the asker as the dialogue opens. ClearAskFacing lets go only of these.
        private float askPlayerYaw = float.NaN, askAskerYaw = float.NaN;
        private CharacterPresentation askPlayerFacing, askAskerFacing;
        // Same-asker chaining (slice 4b). The in-person dialogue's mark: the session, week, phase and last accepted command of
        // the state it was last drawn on while its record still waited - so a record gone with a command of the player's
        // since, in the same phase, is one the dialogue's own answers took (nothing else is on that page). The record the
        // chain page was last drawn for (its first draw puts the keyboard on "There's something else"). The card host's
        // answer, and whether the card on screen came by the chain.
        private string askDialogueMarkSession, askDialogueMarkCommand, askChainPageFor;
        private int askDialogueMarkWeek;
        private EpisodePhase askDialogueMarkPhase;
        private bool askDialogueMarked, askCardAnswered, askCardChained;
        private string askCardChainFor;

        // ---------------------------------------------------------------- public reads, for tests

        /// <summary>Whether an ask's card is up where the player stands.</summary>
        public bool IsAskCardOpen => askCardOpen;
        /// <summary>How many times this ask's walk-over has missed this phase.</summary>
        public int AskMissCount(string recordId) => recordId != null && askMisses.TryGetValue(recordId, out int count) ? count : 0;
        /// <summary>Whether the player has seen or put off this ask this phase.</summary>
        public bool IsAskSetAside(string recordId) => recordId != null && askSetAside.Contains(recordId);
        /// <summary>
        /// The ask the player is facing: the card's, else the dialogue's, else the visit's in flight. Hearing the ask lets
        /// the visit go before the conversation opens on it, so the dialogue's is read before the visit's.
        /// </summary>
        public string CurrentAskRecordId => askCardOpen ? askCard?.recordId : askDialogueWith != null ? askDialogueRecordId : askNow?.recordId;
        /// <summary>Who is asking: the card's houseguest, else the dialogue's, else the visitor's.</summary>
        public string CurrentAskerId => askCardOpen ? askCard?.askerId : askDialogueWith ?? askNow?.askerId;
        /// <summary>How the ask on screen came: the card, else how the dialogue opened; None for a visit still on its way, or nothing.</summary>
        public AskWay CurrentAskWay => askCardOpen ? (askCardChained ? AskWay.Chained : AskWay.Card)
            : askDialogueWith != null ? askDialogueWay : AskWay.None;

        // ---------------------------------------------------------------- gates

        /// <summary>
        /// The house free for an ask: the invitation's own gate with the Story Pull's term replaced by a bounded yield
        /// (<see cref="AskPullYieldSeconds"/>), and the player's furniture by <see cref="AsksWaitWhileSeated"/>.
        /// </summary>
        private bool AskHouseAvailable => VisitHouseFree(false, AsksWaitWhileSeated)
            && !(hud != null && hud.PullShowing && askPullHeld < AskPullYieldSeconds);

        /// <summary>Nothing of the player's own up: the emote menu, a chip's card, a storm-off, an embrace or listening in on offer.</summary>
        private bool AskMayHold => AskHouseAvailable && !emoteMenuOpen && castMenuFor == null
            && StormingId == null && CurrentEmbrace == null && !NearbyOfferUp;

        /// <summary>The clocks and the scan run, so a new visit may start: no scene waiting to stage, the player in frame.</summary>
        private bool AskMayStart => AskMayHold && !SceneStageWaiting && askPlayerInFrame;

        /// <summary>The visit in flight may open its dialogue: no closable chrome up, the player still. A waiting scene does not hold it.</summary>
        private bool AskMayOpen => AskMayHold && !ClosableChromeUp && askStillFor >= AskStillSeconds;

        /// <summary>
        /// The card may open: a new visit could start and an in-person dialogue could open, and no closable chrome has
        /// been up for the settle time, so the card never pops up the moment the overview closes.
        /// </summary>
        private bool AskCardMayOpen => AskMayStart && AskMayOpen && askCardSettle >= AskSettleSeconds;

        /// <summary>A story scene that could stage now: the beat TickSceneStage wants, not yet tried, and a house that could take it.</summary>
        private bool SceneStageWaiting
        {
            get
            {
                if (npcMeetings == null || projected == null) return false;
                StagedRoom(projected, out _);
                var beat = stagedBeat;
                bool freeTime = projected.phase == EpisodePhase.Social || projected.phase == EpisodePhase.Campaign;
                bool wanted = beat != null && freeTime && !declinedPulls.Contains(beat.id);
                return wanted && sceneStagedBeat != beat.id && !npcMeetings.HasSceneStage && npcMeetings.CanBeginSceneStage;
            }
        }

        /// <summary>A houseguest on their way to the player or up in front of them: the invitation's or an ask's.</summary>
        private bool NpcVisitInFlight => npcInvitationNow != null || askNow != null;

        /// <summary>
        /// The player's head on the view camera's screen, in a view that has not looked away from them. Worked out once a
        /// frame. A view of another room that leaves the player out (a follow elsewhere, a watch: RS5's
        /// <see cref="LookingAwayFromThePlayer"/>) is out of frame however the room's framing happens to take in the head,
        /// so this read and the house's gate, which waits on the same view, never disagree.
        /// </summary>
        private bool AskPlayerInFrameNow()
        {
            var view = cameraRig != null ? cameraRig.ViewCamera : null;
            if (view == null || player == null || LookingAwayFromThePlayer) return false;
            var point = view.WorldToViewportPoint(player.transform.position + Vector3.up * 1.7f);
            return point.z > 0f && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f;
        }

        private float AskFrameTime => ComesToYouStillness.FrameTime(Time.unscaledDeltaTime);

        // ---------------------------------------------------------------- the tick

        /// <summary>
        /// Every frame the director is ready: the asks with <see cref="AsksEnabled"/> on, the invitation as it always ran
        /// with it off. A change of the switch lets any visit go and starts both afresh.
        /// </summary>
        private void TickAsks()
        {
            bool on = AsksOn;
            if (on != asksWereOn)
            {
                // A card up goes the way every panel goes, so the player's input and the camera come back with it.
                if (askCardOpen) ClosePanels();
                CancelNpcInvitation();
                ResetNpcInvitationsForLoad();
                ResetAsksForLoad();
                asksWereOn = on;
            }
            // The line goes where the player looks, the invitation's as an ask's: on the view camera, aimed after the
            // invitation's own tick, which may have made the bubble this frame.
            if (!on) { TickNpcInvitations(); AimNpcInvitationBubble(); return; }
            AimNpcInvitationBubble();

            // A new session, week or phase: nothing is set aside, missed or held off any more.
            if (projected != null && (askSession != projected.sessionId || askWeek != projected.week || askPhase != projected.phase))
            {
                bool newSession = askSession != projected.sessionId, newWeek = newSession || askWeek != projected.week;
                CancelAskVisit();
                askSetAside.Clear(); askMisses.Clear(); askRetryAt.Clear(); askUnreachable.Clear();
                if (newSession) { askPresentations.Clear(); askerNextAt.Clear(); }
                askSession = projected.sessionId; askWeek = projected.week; askPhase = projected.phase;
                askPhaseShown = 0;
                if (newWeek) askWeekShown = 0;
            }

            float frame = AskFrameTime;
            // The player's spot is counted from where they stand still: it starts again with the stillness anchor.
            if (player == null || !ComesToYouStillness.Holds(askStillAnchor, player.transform.position, player.HasArrived))
                askSpotBlockedFor = 0f;
            askStillFor = player == null ? 0f
                : ComesToYouStillness.Step(ref askStillAnchor, askStillFor, player.transform.position, player.HasArrived, Time.unscaledDeltaTime);
            askPlayerInFrame = AskPlayerInFrameNow();

            // The Pull's yield clock (owner question 5), then the free-house clock. Only another Pull starts it again:
            // the same Pull hides under every panel and behind the ask's own line, and comes back as it was.
            string pullKey = pullNow?.Key;
            if (pullKey != null && pullKey != askPullKey) { askPullKey = pullKey; askPullHeld = 0f; }
            if (hud != null && hud.PullShowing && askStillFor >= AskStillSeconds && VisitHouseFree(false, AsksWaitWhileSeated))
                askPullHeld += frame;
            bool mayStart = AskMayStart;
            if (mayStart) { askClock += frame; askFreeRun += frame; }
            else askFreeRun = 0f;
            if (mayStart && !ClosableChromeUp) askCardSettle += frame;
            else askCardSettle = 0f;

            // The dialogue closed, or the conversation is with somebody else: the next ask waits its gap.
            if (askDialogueWith != null && (focusedNpc == null || focusedNpc.Id != askDialogueWith))
            { askNextAt = askClock + AskGapSeconds; ClearAskDialogue(); }

            // A panel, a stage, a walk, the player out of frame: the visit goes, as no miss. The camera is never moved
            // for an ask; the scan's own frame gate waits the settle time again once the player is back.
            if (!AskHouseAvailable || (askNow != null && !askPlayerInFrame)) { CancelAskVisit(); return; }

            if (askNow != null) { TickAskVisit(frame); return; }
            ScanAsks();
        }

        /// <summary>The visit in flight: immediate cancellations, the line's clock every frame, then a 10 Hz step.</summary>
        private void TickAskVisit(float frame)
        {
            if (askLoad != loadGeneration || !AskCurrentInInstalledState() || !ReferenceEquals(askCoordinator, npcMeetings))
            { CancelAskVisit(); return; }
            if (askVisit == null || askVisit.Released) { AskVisitLost(); return; }
            // Every frame, never per step: one frame's delta per 10 Hz step would stretch the beat many times over.
            if (NpcInvitationIsVisible) askSpokeFor += frame;
            if (Time.unscaledTime < askNextPresentation) return;
            askNextPresentation = Time.unscaledTime + .1f;
            if (!npcMeetings.NpcInvitationValid(askVisit)) { AskVisitLost(); return; }
            if (npcMeetings.NpcInvitationCanSpeak(askVisit, out var anchor))
            {
                if (npcInvitationBubble == null) { npcInvitationBubble = gameObject.AddComponent<HouseNpcInvitationBubble>(); AimNpcInvitationBubble(); }
                object view = askView; long generation = askLoad;
                var ask = askNow;
                // There, close and in sight: they turn to the player, the house's own presentation leaving them be.
                if (float.IsNaN(askAskerYaw)) TurnAskerToPlayer(ask.askerId, true);
                // Read before the gate, never between it and the Show: the gate is the statement just before the Show
                // (RoomScopeBubbleScanTests reads it there).
                var captions = AskBubbleCaptions(ask.source);
                // Only over an asker the room scope draws (RS4), as the invitation's line: withheld, the line's clock
                // waits with it, so nothing opens on a line the player was never shown.
                npcInvitationBubble.SpeakerDrawn = IsBodyDrawn(HousemateBody(ask.askerId));
                npcInvitationBubble.Show(projected.Find(ask.askerId).name, ask.line, TextScale, anchor,
                    () => HearAsk(view, generation, ask), () => DeferAsk(view, generation, ask), captions.hear, captions.notNow, view);
            }
            else
            {
                npcInvitationBubble?.Hide();
                askSpokeFor = 0f;
            }
            if (AskOpensByItself && askSpokeFor >= AskSpeakBeatSeconds && AskMayOpen) HearAsk(askView, askLoad, askNow);
        }

        /// <summary>
        /// The lease went: a miss, retried after <see cref="AskRetrySeconds"/>. Not a miss when the dialogue would have
        /// opened by itself, the player still and no closable chrome of theirs up - a gate the player did not raise
        /// (Nearby, a storm-off, an embrace) held it until the lease ran out - or when the frame was a stalled player
        /// loop. A line left unanswered under the overview, or with <see cref="AskOpensByItself"/> false, is a miss, so
        /// after <see cref="AskMissesBeforeCard"/> of them the ask comes as a card instead.
        /// </summary>
        private void AskVisitLost()
        {
            var ask = askNow;
            if (ask == null) { CancelAskVisit(); return; }
            bool openWasDue = AskOpensByItself && !ClosableChromeUp
                && askSpokeFor >= AskSpeakBeatSeconds && askStillFor >= AskStillSeconds;
            if (openWasDue || Time.unscaledDeltaTime > AskStalledFrameSeconds)
            {
                askRetryAt[ask.recordId] = askNextAt = askClock + AskRetrySeconds;
                CancelAskVisit();
                return;
            }
            RecordAskMiss(ask.recordId);
        }

        /// <summary>
        /// Starts the first ask in public order that can come now: one visit at a time, each asker charged only for
        /// refusals of their own. A refusal every asker would meet - the house, the player, the player's spot - ends
        /// the scan and charges nobody. An ask whose asker cannot come opens as a card where the player stands.
        /// </summary>
        private void ScanAsks()
        {
            if (!AskMayStart || askFreeRun < AskSettleSeconds || askStillFor < AskStillSeconds
                || askClock < askNextAt || askClock < askScanAt || AskCapReached || player == null) return;
            askScanAt = askClock + AskScanSeconds;
            foreach (var ask in CurrentAsks())
            {
                if (!AskMayCome(ask)) continue;
                // Missed twice, out of its asker's own reach for long enough, or walk-overs off: it comes as a card, at
                // the first free, still moment with no closable chrome up for the settle time. It keeps its place in the
                // order meanwhile: nothing after it is walked over first. A pitch has no card - the card host would only
                // stand in for the nomination screen, where it stays - so it is walked over no more this phase.
                if (AskCardDue(ask.recordId))
                {
                    if (!AskComesAsACard(ask)) continue;
                    if (AskCardMayOpen) OpenAskCard(ask);
                    return;
                }
                // Answered from arrival: the walk has a budget of its own route, and the time to answer starts there.
                if (npcMeetings.TryReserveNpcInvitation(ask.askerId, player, true, out var visit, out _, out var refusal))
                {
                    askNow = ask; askVisit = visit; askCoordinator = npcMeetings;
                    askLoad = loadGeneration; askView = new object();
                    askNextPresentation = 0f; askSpokeFor = 0f; askCheckedSource = null;
                    return;
                }
                if (refusal == HouseNpcInvitationRefusal.Busy || refusal == HouseNpcInvitationRefusal.NoRoute
                    || refusal == HouseNpcInvitationRefusal.Asker)
                {
                    askUnreachable[ask.recordId] = AskUnreachableFor(ask.recordId) + AskScanSeconds;
                    // Due on this very scan: it comes as a card now, in its place, before anything listed after it. A pitch
                    // has none (above).
                    if (AskCardDue(ask.recordId))
                    {
                        if (!AskComesAsACard(ask)) continue;
                        if (AskCardMayOpen) OpenAskCard(ask);
                        return;
                    }
                    continue;
                }
                // The player's own spot fits no visitor: one count for the spot, charged to no ask. Once it has held for
                // the card's time, the ask listed first that can still come and has a card - even one whose own asker is
                // busy - comes as one; no ask is made due by it. A pitch has none (above), and does not hold back what
                // waits behind it.
                if (refusal == HouseNpcInvitationRefusal.PlayerSpot)
                {
                    askSpotBlockedFor += AskScanSeconds;
                    if (askSpotBlockedFor >= AskUnreachableSecondsBeforeCard && AskCardMayOpen)
                        OpenAskCard(CurrentAsks().FirstOrDefault(waiting => AskMayCome(waiting) && AskComesAsACard(waiting)));
                }
                return;
            }
        }

        /// <summary>
        /// The queue in public order, read again whenever the installed state is another; without the reply cards'
        /// switch (<see cref="ReplyAsksEnabled"/>), the offers' alone: no card and no pitch.
        /// </summary>
        private IReadOnlyList<ComesToYou.Ask> CurrentAsks()
        {
            bool replies = ReplyAsksOn;
            if (!ReferenceEquals(asksCacheSource, projected) || asksCacheReplies != replies)
            {
                asksCacheSource = projected; asksCacheReplies = replies;
                var read = projected != null ? ComesToYou.Read(projected) : Array.Empty<ComesToYou.Ask>();
                asksCache = replies ? read : read.Where(ask => !IsReplySource(ask.source)).ToList().AsReadOnly();
            }
            return asksCache;
        }

        /// <summary>Whether a source is the reply cards' switch's (<see cref="ReplyAsksEnabled"/>): a reply card or a pitch.</summary>
        private static bool IsReplySource(ComesToYou.Source source) => source == ComesToYou.Source.Card || source == ComesToYou.Source.Pitch;

        private bool AskCurrentInInstalledState()
        {
            if (!ReferenceEquals(askCheckedSource, projected))
            {
                askCheckedSource = projected;
                askStillCurrent = askNow != null && askNow.IsCurrent(projected) && AskWayInOpen(askNow);
            }
            return askStillCurrent;
        }

        /// <summary>
        /// Whether the way an ask opens is open now: the conversation's own phase and window gate for the sources that open
        /// on a conversation (<see cref="NpcInvitationConversationAvailable"/>); a pitch opens no conversation, so it is held
        /// to no conversation gate - its gate is its own IsCurrent (OFFERS-COME-TO-YOU-PLAN §C.4, the Pitch source); nor is a
        /// story beat, which opens the scene card (<see cref="AskOpensTheSceneCard"/>).
        /// </summary>
        private bool AskWayInOpen(ComesToYou.Ask ask) => AskOpensInPerson(ask)
            ? NpcInvitationConversationAvailable(projected, ask.askerId) : AskOpensThePitches(ask) || AskOpensTheSceneCard(ask);

        /// <summary>Whether an ask can be walked over now: current, not set aside or turned down, under its cap, past its retry and its asker's gap, and the way it opens is open.</summary>
        private bool AskMayCome(ComesToYou.Ask ask) => ask != null && ask.IsCurrent(projected) && !askSetAside.Contains(ask.recordId)
            && !AskTurnedDown(ask) && AskPresentationsOf(ask.recordId) < askRecordCap
            && askClock >= (askRetryAt.TryGetValue(ask.recordId, out float retry) ? retry : 0f)
            && askClock >= (askerNextAt.TryGetValue(ask.askerId, out float asker) ? asker : 0f)
            && AskWayInOpen(ask);

        /// <summary>
        /// Whether an ask could still come to the player this phase, for the "N more" line: walked over, or as a card
        /// when its asker cannot come.
        /// </summary>
        private bool AskCanStillCome(ComesToYou.Ask ask) => ask != null && ask.IsCurrent(projected)
            && !askSetAside.Contains(ask.recordId) && !AskTurnedDown(ask) && AskPresentationsOf(ask.recordId) < askRecordCap
            && AskWayInOpen(ask);

        /// <summary>
        /// A story beat the player said "Maybe later" to: turned down as the Pull's "Not now" turns one down
        /// (<c>declinedPulls</c>, never cleared by a phase), so it waits on the episode screen and never walks up again.
        /// </summary>
        private bool AskTurnedDown(ComesToYou.Ask ask) => AskOpensTheSceneCard(ask) && declinedPulls.Contains(ask.recordId);

        /// <summary>
        /// Whether an ask could still come to the player by itself this phase, for the "N more" line: one that can still come
        /// (<see cref="AskCanStillCome"/>), less a pitch that is due as a card - out of its pitcher's reach long enough, missed
        /// twice, or every pitch with walk-overs off - because a pitch has no card (<see cref="AskComesAsACard"/>): it stays on
        /// the nomination screen and is walked over no more this phase. "There's something else" keeps
        /// <see cref="AskCanStillCome"/>: the player asks for it there, and a pitch then opens the pitches as Hear does.
        /// </summary>
        private bool AskMayStillWalkUp(ComesToYou.Ask ask) => AskCanStillCome(ask) && (AskComesAsACard(ask) || !AskCardDue(ask.recordId));

        /// <summary>How many other houseguests the "N more" line says still want a word, beside <paramref name="npcId"/>; none at the cap.</summary>
        private int AskMoreWaitingCount(string npcId) => AskCapReached ? 0 : ComesToYou.OtherAskers(CurrentAsks(), npcId, AskMayStillWalkUp);

        /// <summary>The "N more" line's count beside <paramref name="npcId"/> as a dialogue or card would draw it now; 0 with asks off. A read for tests.</summary>
        public int AskMoreWaitingForDiagnostics(string npcId) => AsksOn && projected != null ? AskMoreWaitingCount(npcId) : 0;

        /// <summary>Whether an ask comes as a card rather than walked over: missed twice, its asker out of reach long enough, or walk-overs off.</summary>
        private bool AskCardDue(string recordId) => !AskWalkOvers || AskMissCount(recordId) >= AskMissesBeforeCard
            || AskUnreachableFor(recordId) >= AskUnreachableSecondsBeforeCard;

        private float AskUnreachableFor(string recordId) => askUnreachable.TryGetValue(recordId, out float seconds) ? seconds : 0f;

        private int AskPresentationsOf(string recordId) => askPresentations.TryGetValue(recordId, out int count) ? count : 0;

        private bool AskCapReached => askPhaseShown >= askPhaseCap || askWeekShown >= askWeekCap;

        /// <summary>One more unasked presentation: of the record this session, and toward the phase's and the week's caps.</summary>
        private void CountAskPresentation(ComesToYou.Ask ask)
        {
            askPresentations[ask.recordId] = AskPresentationsOf(ask.recordId) + 1;
            askPhaseShown++; askWeekShown++;
        }

        /// <summary>A walk-over that missed: counted, retried after <see cref="AskRetrySeconds"/>, never set aside.</summary>
        private void RecordAskMiss(string recordId)
        {
            askMisses[recordId] = AskMissCount(recordId) + 1;
            askRetryAt[recordId] = askNextAt = askClock + AskRetrySeconds;
            CancelAskVisit();
        }

        // ---------------------------------------------------------------- the bubble's answers, E and the click

        private bool AskCallbackCurrent(object view, long generation, ComesToYou.Ask ask) =>
            AsksOn && view != null && ReferenceEquals(view, askView) && ask != null && ReferenceEquals(ask, askNow)
            && generation == loadGeneration && AskHouseAvailable && ask.IsCurrent(projected) && AskWayInOpen(ask)
            && askCoordinator != null && askCoordinator.NpcInvitationCanSpeak(askVisit, out _);

        /// <summary>
        /// Hear their offer, E, a click on the asker, or the dialogue opening by itself: the visit goes and the
        /// conversation opens on the ask (<see cref="OpenOnAsk"/>), the asker held out of pairing across the open. A
        /// conversation that cannot open is a miss. A pitch opens the pitches instead (<see cref="HearPitch"/>), and a story
        /// beat its scene card (<see cref="HearStory"/>).
        /// </summary>
        private void HearAsk(object view, long generation, ComesToYou.Ask ask)
        {
            if (!AskCallbackCurrent(view, generation, ask)) return;
            if (AskOpensThePitches(ask)) { HearPitch(ask); return; }
            if (AskOpensTheSceneCard(ask)) { HearStory(ask); return; }
            bool opened;
            askOpenWith = ask; askOpeningFor = ask.askerId;
            try
            {
                CancelAskVisit();
                opened = TryOpenNpc(ask.askerId);
            }
            finally { askOpenWith = null; askOpeningFor = null; }
            if (!opened) RecordAskMiss(ask.recordId);
        }

        /// <summary>
        /// Hear their pitch (slice 4p): the visit goes and the nomination screen opens on the pitches, as "Hear houseguest
        /// pitches" leaves it (<see cref="OpenHoHPitches"/>) - under the role moments the board, every card in its dealt
        /// order and unchanged; before them the one-at-a-time answer on the pitch waiting first, which is the walker's.
        /// Nothing is answered or committed by the hearing: the board's own answers commit, as they always have. One
        /// presentation is counted for the walker's pitch, which is set aside for the phase, its pitcher waits the asker's
        /// gap and the next ask the gap. A screen that cannot open is a miss.
        /// </summary>
        private void HearPitch(ComesToYou.Ask ask)
        {
            CancelAskVisit();
            if (!OpenHoHPitches()) { RecordAskMiss(ask.recordId); return; }
            askSetAside.Add(ask.recordId);
            CountAskPresentation(ask);
            askerNextAt[ask.askerId] = askClock + AskerGapSeconds;
            askNextAt = askClock + AskGapSeconds;
        }

        /// <summary>
        /// Hear a houseguest who came with a story beat (walk-ups name the houseguest): the visit goes and the beat opens as
        /// the scene card where the player stands, the card the Pull's "Hear them out" opens (<see cref="OpenSceneCard"/>),
        /// its answers the beat's own. Nothing is answered or committed by the hearing. As a pitch's hearing does
        /// (<see cref="HearPitch"/>): one presentation counted, the beat set aside for the phase, its asker's gap and the next
        /// ask's gap. A card that cannot open is a miss.
        /// </summary>
        private void HearStory(ComesToYou.Ask ask)
        {
            CancelAskVisit();
            if (!OpenSceneCard(ask.recordId)) { RecordAskMiss(ask.recordId); return; }
            askSetAside.Add(ask.recordId);
            CountAskPresentation(ask);
            askerNextAt[ask.askerId] = askClock + AskerGapSeconds;
            askNextAt = askClock + AskGapSeconds;
        }

        /// <summary>
        /// Plan HR-2: the player Head of Household went up to a pitcher waiting in or by the suite
        /// (<see cref="SuitePitcherStandsThere"/>) and hears them there, as the walk-up's Hear does (<see cref="HearPitch"/>):
        /// the nomination's own panel on the pitches (<see cref="OpenHoHPitches"/>) - the board in a role-moments season, the
        /// one-at-a-time answer before, which is this pitcher's, since only the pitch waiting first is listed then. It opens the
        /// pitches and never a conversation, so it costs nothing and meets no window refusal; nothing is answered or committed
        /// by it. The player went to them, so no presentation is counted and no asker's gap is set (as a chained ask, slice
        /// 4b): their pitch is set aside for the phase, so they do not walk up with it as well, and the next walk-up waits the
        /// gap any heard ask starts. A visit on its way lets go first. False, and nothing changed, when the pitch is no longer
        /// heard.
        /// </summary>
        private bool HearSuitePitch(string npcId)
        {
            if (!AsksOn || !ReplyAsksOn || projected == null || npcId == null) return false;
            var ask = CurrentAsks().FirstOrDefault(row => row.askerId == npcId && AskOpensThePitches(row) && row.IsCurrent(projected));
            if (ask == null) return false;
            CancelAskVisit();
            if (!OpenHoHPitches()) return false;
            askSetAside.Add(ask.recordId);
            askNextAt = askClock + AskGapSeconds;
            return true;
        }

        /// <summary>
        /// A click, or E, on a pitcher standing in or by the suite for the player Head of Household (plan HR-2): within talking
        /// reach their pitch opens at once (<see cref="HearSuitePitch"/>); farther off the player walks over, as a click on
        /// anybody does, but straight to them and never to a talk spot, and the pitch opens on arrival (the walk's own tick,
        /// EpisodeDirector.Conversation.cs). False for anybody else, or when neither can start: the click goes its usual way.
        /// </summary>
        private bool TryApproachSuitePitcher(HouseNpc npc)
        {
            if (npc == null || player == null || !SuitePitcherStandsThere(npc.Id)) return false;
            if (CanTalk(npc))
            {
                if (!HearSuitePitch(npc.Id)) return false;
                CancelTravel();
                player.StopHere();
                return true;
            }
            if (!TryApproach(npc, out var approach) || !player.TryRunTo(approach)) return false;
            CancelTravel();
            headingToNpcId = npc.Id;
            headingToNpcAt = npc.transform.position;
            headingToNpcDeadline = Time.unscaledTime + WalkTimeout;
            cameraRig?.FocusSubject(player.transform, false);
            message = "Heading over to " + npc.DisplayName;
            Render();
            return true;
        }

        /// <summary>
        /// Not right now, or Escape on the line: put off for the phase, counted, and the next ask waits its gap. For a pitch
        /// ("Let it wait") as for any ask: silence on a pitch costs nothing. A story beat's "Maybe later" turns it down as the
        /// Pull's "Not now" does (<c>declinedPulls</c>): it stays on the episode screen, answerable until it closes.
        /// </summary>
        private void DeferAsk(object view, long generation, ComesToYou.Ask ask)
        {
            if (!AskCallbackCurrent(view, generation, ask)) return;
            if (AskOpensTheSceneCard(ask)) declinedPulls.Add(ask.recordId);
            askSetAside.Add(ask.recordId);
            CountAskPresentation(ask);
            askNextAt = askClock + AskGapSeconds;
            CancelAskVisit();
        }

        private bool TryHearVisibleAsk()
        {
            if (!NpcInvitationIsVisible || !AskCallbackCurrent(askView, askLoad, askNow)) return false;
            HearAsk(askView, askLoad, askNow);
            return true;
        }

        private bool TryDeferVisibleAsk()
        {
            if (!NpcInvitationIsVisible || !AskCallbackCurrent(askView, askLoad, askNow)) return false;
            DeferAsk(askView, askLoad, askNow);
            return true;
        }

        private HouseNpc VisibleAskSpeaker()
        {
            if (!NpcInvitationIsVisible || askNow == null || askLoad != loadGeneration
                || !AskHouseAvailable || !AskCurrentInInstalledState()) return null;
            string id = askNow.askerId;
            return housemates.FirstOrDefault(npc => npc != null && npc.Id == id && npc.gameObject.activeInHierarchy);
        }

        // ---------------------------------------------------------------- opening on the ask

        /// <summary>
        /// Called by TryOpenNpc once the conversation is set up, before its render. The ask the houseguest walked over
        /// with (a walk-over); otherwise the first of theirs the player has not seen this phase, where the conversation
        /// can show it (raised) - not when the player came from the houseguest's screen to ask or pitch, whose page
        /// already shows the offer first, and not over a beat this conversation is. Either is then set aside for the
        /// phase. Nothing with asks off.
        /// </summary>
        private void OpenOnAsk(string npcId)
        {
            if (!AsksOn || projected == null || npcId == null) return;
            // A dialogue left over from the last conversation goes, its gap with it.
            if (askDialogueWith != null) { askNextAt = askClock + AskGapSeconds; ClearAskDialogue(); }
            ComesToYou.Ask ask = null;
            bool walkOver = false;
            if (askOpenWith != null && askOpenWith.askerId == npcId && askOpenWith.IsCurrent(projected) && AskOpensInPerson(askOpenWith))
            { ask = askOpenWith; walkOver = true; }
            else if (conversationIntent == null && NpcInvitationConversationAvailable(projected, npcId) && !HasConversationBeat(projected, npcId))
                ask = CurrentAsks().FirstOrDefault(row => row.askerId == npcId && row.IsCurrent(projected)
                    && !askSetAside.Contains(row.recordId) && AskOpensInPerson(row));
            if (ask == null) return;
            var person = projected.Find(npcId);
            if (person == null) return;
            PrepareConversationNavigation(projected, person);
            conversationCategory = DealsCategoryCaption; invitedDealId = ask.recordId;
            askDialogueWith = npcId; askDialogueRecordId = ask.recordId; askDialogueSource = ask.source;
            askDialogueWay = walkOver ? AskWay.WalkOver : AskWay.Raised;
            askDialogueFirstRender = true;
            askSetAside.Add(ask.recordId);
            // Face to face: the player turns to the asker, and an asker who walked over stays turned to the player - the
            // heading they arrived with went with the visit. A heading somebody else set (a talk spot's) stays.
            TurnPlayerToAsker(npcId);
            if (walkOver)
            {
                TurnAskerToPlayer(npcId, false);
                CountAskPresentation(ask);
                askerNextAt[npcId] = askClock + AskerGapSeconds;
            }
        }

        /// <summary>Think it over: nothing answered, the conversation closes, and the next ask waits its gap.</summary>
        private void ThinkItOver(string recordId)
        {
            if (recordId == null || recordId != askDialogueRecordId) return;
            askNextAt = askClock + AskGapSeconds;
            hud.DropFocusAsked();
            ClearAskDialogue();
            ClosePanels();
        }

        /// <summary>Back to topics, from the control or Escape, Start or B: out of the dialogue, into the conversation.</summary>
        private void LeaveAskDialogue()
        {
            askNextAt = askClock + AskGapSeconds;
            ClearAskDialogue();
            if (hud != null) { hud.DropFocusAsked(); hud.EndPointerHold(); }
        }

        private void ClearAskDialogue()
        {
            askDialogueWith = null; askDialogueRecordId = null; askDialogueWay = AskWay.None; askDialogueFirstRender = false;
            askDialogueSource = ComesToYou.Source.Offer;
            askDialogueMarked = false; askDialogueMarkSession = null; askDialogueMarkCommand = null; askChainPageFor = null;
        }

        /// <summary>
        /// The dialogue in the conversation: the frame, the deal table's own answers with their readings, Think it over
        /// for a walk-over, Back to topics, and who else wants a word. The keyboard opens on the way out that answers
        /// nothing, and pointer presses are held off the panel a moment, so a press already on its way commits nothing.
        /// False, with the dialogue let go, once the offer is no longer waiting: the Deals page draws as it always has.
        /// </summary>
        private bool RenderAskDialogue(EpisodeState state, ContestantState npc, object token)
        {
            // Answered, with something else from the same houseguest waiting: the chain's page (slice 4b).
            if (RenderAskChainPage(state, npc, token)) return true;
            if (askDialogueSource == ComesToYou.Source.Card) return RenderCardDialogue(state, npc, token);
            var offer = NpcDeals.Pending(state).FirstOrDefault(d => d.proposerId == npc.id && d.id == invitedDealId);
            if (offer == null)
            {
                invitedDealId = null; askDialogueRecordId = null; askDialogueWay = AskWay.None;
                askDialogueMarked = false; askChainPageFor = null;
                hud.DropFocusAsked(); hud.EndPointerHold();
                return false;
            }
            MarkAskDialogue(state);
            bool walkOver = askDialogueWay == AskWay.WalkOver;
            string first = FinalistRead.FirstName(npc.name);
            var ask = AskFrame(state, npc, offer, walkOver ? EpisodeHud.AskWalkOverEyebrow(first) : EpisodeHud.AskRaisedEyebrow(first), true);
            AskBody(state, ask, offer);
            AskDialogueWays(state, npc, token, walkOver, offer.id);
            return true;
        }

        /// <summary>
        /// A reply card's dialogue in the conversation (slice 4a): the frame under the card's title, the card's three
        /// answers - the same captions, keys and command every card surface sends - Think it over for a walk-over, Back to
        /// topics, and who else wants a word. Once the card is gone - answered, cleared, or no longer the one the player
        /// can answer - the dialogue is let go and the conversation leaves the Deals page, which invites nothing for a
        /// card: what happened (the answer's own line) with Back to topics, or the topics on the next render.
        /// </summary>
        private bool RenderCardDialogue(EpisodeState state, ContestantState npc, object token)
        {
            var card = state.replyCards.FirstOrDefault(c => c != null && c.id == invitedDealId && c.fromId == npc.id);
            if (card == null || !HoHPitches.Answerable(state, card.id))
            {
                invitedDealId = null; askDialogueRecordId = null; askDialogueWay = AskWay.None;
                askDialogueSource = ComesToYou.Source.Offer; conversationCategory = null;
                askDialogueMarked = false; askChainPageFor = null;
                hud.DropFocusAsked(); hud.EndPointerHold();
                hud.SpeakerTitle(npc.id, npc.name, npc.pronouns);
                if (!string.IsNullOrEmpty(conversationNarration)) { hud.Heading("WHAT HAPPENED"); hud.Paragraph(conversationNarration); }
                hud.DecisionPageBack(ConversationTopicsBackCaption, () =>
                {
                    if (!ConversationNavigationCurrent(token, state, npc.id)) return;
                    // With nothing said to clear, the topics are simply the next render.
                    if (!BackConversationNavigation(true)) Render();
                });
                if (cameraRig != null) cameraRig.ConversationWindowOffset = hud.ConversationWindowOffset;
                return true;
            }
            MarkAskDialogue(state);
            bool walkOver = askDialogueWay == AskWay.WalkOver;
            string first = FinalistRead.FirstName(npc.name);
            CardFrame(state, npc, card, walkOver ? EpisodeHud.AskWalkOverEyebrow(first) : EpisodeHud.AskCardRaisedEyebrow(first), true);
            CardBody(state, card);
            AskDialogueWays(state, npc, token, walkOver, card.id);
            return true;
        }

        /// <summary>
        /// The dialogue's ways past its answers, for every source: Think it over for a walk-over, Back to topics, who else
        /// wants a word; the keyboard on the way out that answers nothing and the pointer held off the panel as it opens.
        /// </summary>
        private void AskDialogueWays(EpisodeState state, ContestantState npc, object token, bool walkOver, string id)
        {
            if (walkOver)
                hud.Action(EpisodeHud.ThinkItOverCaption, () =>
                {
                    if (ConversationNavigationCurrent(token, state, npc.id)) ThinkItOver(id);
                });
            hud.DecisionPageBack(ConversationTopicsBackCaption, () =>
            {
                if (ConversationNavigationCurrent(token, state, npc.id)) BackConversationNavigation(true);
            });
            hud.AskMoreWaiting(AskMoreWaitingCount(npc.id));
            if (askDialogueFirstRender)
            {
                askDialogueFirstRender = false;
                hud.HoldPointerOffPanel(EpisodeHud.PointerHoldSeconds);
                hud.FocusWhenWired(walkOver ? EpisodeHud.ThinkItOverCaption : WayOut.BackObjectName);
            }
            else
            {
                hud.KeepPointerHold();
                hud.KeepFocusAsked();
            }
            if (cameraRig != null) cameraRig.ConversationWindowOffset = hud.ConversationWindowOffset;
        }

        // ---------------------------------------------------------------- same-asker chaining (slice 4b)

        /// <summary>
        /// The ask "There's something else" opens after <paramref name="afterRecordId"/>: the same houseguest's next listed ask
        /// in the queue read on the committed state, of any source, that could still come (<see cref="AskCanStillCome"/>:
        /// current, not set aside, under its own cap, its way in open) - <see cref="ComesToYou.NextFrom"/>. Null when there
        /// is none, and with asks off. A source added to the queue chains with no change here.
        /// </summary>
        private ComesToYou.Ask AskChainNext(string askerId, string afterRecordId) =>
            AsksOn && projected != null && askerId != null
                ? ComesToYou.NextFrom(CurrentAsks(), askerId, afterRecordId, AskCanStillCome) : null;

        /// <summary>
        /// The record "There's something else" would open now, or null: on the in-person dialogue once its ask is answered, or
        /// on the card once its ask is answered. A read for tests.
        /// </summary>
        public string AskChainNextRecordId => askCardOpen
            ? (askCardAnswered && askCard != null ? AskChainNext(askCard.askerId, askCard.recordId)?.recordId : null)
            : askDialogueWith != null && askDialogueRecordId != null && AskDialogueAnswered(projected)
                ? AskChainNext(askDialogueWith, askDialogueRecordId)?.recordId : null;

        /// <summary>
        /// Notes the state the in-person dialogue is drawn on while its record still waits: its session, week, phase and the
        /// last command the season accepted. The page draws only the ask's answers and the ways out that answer nothing, so
        /// a record gone after a command of the player's since, in the same phase, went by one of those answers.
        /// </summary>
        private void MarkAskDialogue(EpisodeState state)
        {
            askDialogueMarked = true;
            askDialogueMarkSession = state.sessionId; askDialogueMarkWeek = state.week; askDialogueMarkPhase = state.phase;
            askDialogueMarkCommand = state.acceptedCommandIds?.LastOrDefault();
        }

        /// <summary>
        /// Whether the dialogue's ask was answered in it: drawn while it waited (<see cref="MarkAskDialogue"/>), gone now, and a
        /// command accepted since in the same session, week and phase. A card or an offer the phase took away is not answered
        /// (the lead's ruling 1 on OF-a: the conversation says what happened), nor is anything after a load.
        /// </summary>
        private bool AskDialogueAnswered(EpisodeState state) => askDialogueMarked && state != null
            && state.sessionId == askDialogueMarkSession && state.week == askDialogueMarkWeek && state.phase == askDialogueMarkPhase
            && state.acceptedCommandIds?.LastOrDefault() != askDialogueMarkCommand
            && !AskRecordWaiting(state, askDialogueSource, askDialogueRecordId, askDialogueWith);

        /// <summary>Whether an in-person ask's record still waits on the player: a reply card still the one they can answer, or the offer still pending.</summary>
        private static bool AskRecordWaiting(EpisodeState state, ComesToYou.Source source, string recordId, string askerId)
        {
            if (state == null || recordId == null) return false;
            if (source == ComesToYou.Source.Card)
                return state.replyCards.Any(c => c != null && c.id == recordId && c.fromId == askerId) && HoHPitches.Answerable(state, recordId);
            return NpcDeals.Pending(state).Any(d => d.proposerId == askerId && d.id == recordId);
        }

        /// <summary>
        /// The in-person dialogue once its ask is answered, when the same houseguest has something else waiting (slice 4b,
        /// OFFERS-COME-TO-YOU-PLAN §C.4 "Same-asker chaining"): the dialogue stays up one more page - what happened (the
        /// answer's own line; a deal's exchange has played before it), then "There's something else", then Back to topics.
        /// The keyboard opens on "There's something else"; no pointer hold, because the answer has been given. False, and
        /// the dialogue goes as it always has, when it was not answered here or nothing else from them can come.
        /// </summary>
        private bool RenderAskChainPage(EpisodeState state, ContestantState npc, object token)
        {
            if (askDialogueRecordId == null || askDialogueWith != npc.id || !AskDialogueAnswered(state)) return false;
            if (AskChainNext(npc.id, askDialogueRecordId) == null) return false;
            bool first = askChainPageFor != askDialogueRecordId;
            askChainPageFor = askDialogueRecordId;
            hud.EndPointerHold();
            hud.SpeakerTitle(npc.id, npc.name, npc.pronouns);
            if (!string.IsNullOrEmpty(conversationNarration)) { hud.Heading("WHAT HAPPENED"); hud.Paragraph(conversationNarration); }
            hud.Action(EpisodeHud.AskSomethingElseCaption, () =>
            {
                if (ConversationNavigationCurrent(token, state, npc.id)) ChainAsk(npc.id);
            });
            hud.DecisionPageBack(ConversationTopicsBackCaption, () =>
            {
                if (ConversationNavigationCurrent(token, state, npc.id)) BackConversationNavigation(true);
            });
            if (first) hud.FocusWhenWired(EpisodeHud.AskSomethingElseCaption);
            else hud.KeepFocusAsked();
            if (cameraRig != null) cameraRig.ConversationWindowOffset = hud.ConversationWindowOffset;
            return true;
        }

        /// <summary>
        /// "There's something else" in the conversation: the same houseguest's next ask opens in the same conversation, with
        /// way <see cref="AskWay.Chained"/> and the raised eyebrow of its source; a pitch opens the pitches as Hear does
        /// (<see cref="OpenHoHPitches"/>), and the conversation goes with the gap any close starts. The player asked for it,
        /// so no presentation is counted and no asker gap set, and no cap applies; the ask is set aside as it opens.
        /// Nothing is committed: its answers are its source's own.
        /// </summary>
        private void ChainAsk(string npcId)
        {
            if (askDialogueWith != npcId || askDialogueRecordId == null || !AskDialogueAnswered(projected)) return;
            var next = AskChainNext(npcId, askDialogueRecordId);
            if (next == null) { Render(); return; }
            askSetAside.Add(next.recordId);
            if (AskOpensThePitches(next))
            {
                askNextAt = askClock + AskGapSeconds;
                ClearAskDialogue();
                hud.DropFocusAsked();
                if (!OpenHoHPitches()) Render();
                return;
            }
            // A story beat opens its scene card, as Hear does; the conversation goes with the gap any close starts.
            if (AskOpensTheSceneCard(next))
            {
                askNextAt = askClock + AskGapSeconds;
                ClearAskDialogue();
                hud.DropFocusAsked();
                if (!OpenSceneCard(next.recordId)) Render();
                return;
            }
            conversationNarration = null; lastSocialAction = null;
            conversationCategory = DealsCategoryCaption; invitedDealId = next.recordId;
            askDialogueRecordId = next.recordId; askDialogueSource = next.source; askDialogueWay = AskWay.Chained;
            askDialogueFirstRender = true; askDialogueMarked = false; askChainPageFor = null;
            conversationMenuToken = new object();
            Render();
        }

        /// <summary>
        /// The card once its ask is answered: a card over the house, its one way out is the panel's own Close (menu
        /// slice 2, change 1: the "Back to the house" row beside it went, as it did from the story's scene card). When the
        /// same houseguest has another ask that can come, "There's something else" is the way on, the keyboard on it as
        /// the page first draws.
        /// </summary>
        private void AskCardWaysOut()
        {
            var answered = askCard;
            var next = askCardAnswered && answered != null ? AskChainNext(answered.askerId, answered.recordId) : null;
            if (next != null) hud.Action(EpisodeHud.AskSomethingElseCaption, () => ChainAskCard(answered));
            if (next == null) { hud.DropFocusAsked(); return; }
            if (askCardChainFor != answered.recordId) { askCardChainFor = answered.recordId; hud.FocusWhenWired(EpisodeHud.AskSomethingElseCaption); }
            else hud.KeepFocusAsked();
        }

        /// <summary>
        /// "There's something else" on the card: the same houseguest's next ask on the same card, way
        /// <see cref="AskWay.Chained"/> with its source's raised eyebrow, or the pitches as Hear opens them (the card closes as
        /// any panel does). No presentation, no asker gap, no cap; set aside as it opens.
        /// </summary>
        private void ChainAskCard(ComesToYou.Ask answered)
        {
            if (!askCardOpen || answered == null || !ReferenceEquals(askCard, answered) || !askCardAnswered) return;
            var next = AskChainNext(answered.askerId, answered.recordId);
            if (next == null) { Render(); return; }
            askSetAside.Add(next.recordId);
            if (AskOpensThePitches(next)) { if (!OpenHoHPitches()) Render(); return; }
            if (AskOpensTheSceneCard(next)) { if (!OpenSceneCard(next.recordId)) Render(); return; }
            askCard = next; askCardReply = null; askCardOutcome = null; askCardAnswered = false; askCardChained = true;
            askCardChainFor = null; askCardFirstRender = true;
            Render();
        }

        /// <summary>
        /// A reply card's frame, in the conversation or on the card (slice 4a): the eyebrow, the sender, their standing and
        /// mood, their opening line, then the card's own title and words - what the free-time hero and the campaign board
        /// say - and how long it stands. The queue's row, or null once it no longer lists the card.
        /// </summary>
        private ComesToYou.Ask CardFrame(EpisodeState state, ContestantState npc, ReplyCardState card, string eyebrow, bool inConversation)
        {
            var ask = ComesToYou.Find(state, card.id);
            string line = ask != null ? ask.line : ComesToYou.CardLine(card.kind);
            string mood = npc.mood != "Neutral" ? MoodLine(state, npc) : null;
            string standing = Standing(state, npc.id) + (mood != null ? " · " + mood.Substring("Mood: ".Length) : "");
            hud.AskDialogue(npc.id, eyebrow, npc.pronouns, standing, line, false, ReplyCards.Title(state, card),
                ReplyCards.Message(state, card), ask?.lapseLine, inConversation);
            return ask;
        }

        /// <summary>
        /// A reply card's three answers, as every card surface draws them (the strategy page's PendingReplyCard): the
        /// answer's caption, what it does, its risk, and the one command every surface sends, ReplyToHouseguest with the
        /// card's id and the answer's key (<see cref="ReplyChoice"/>); each with what a screen reader says for it.
        /// </summary>
        private void CardBody(EpisodeState state, ReplyCardState card)
        {
            object view = BeginReplyChoices();
            string name = state.Find(card.fromId)?.name ?? "";
            string title = ReplyCards.Title(state, card), cardId = card.id;
            hud.AskChoices(ReplyCards.Replies(card.kind).Select(reply =>
            {
                string caption = EpisodeHud.ReplyCaption(reply.Label);
                return (caption, ReplyCardPayoffs.Description(state, card, reply), EpisodeHud.RiskTag(reply.Risk),
                    ReplyChoice(state, cardId, reply.Key, view), EpisodeHud.AskReading(caption, name, title));
            }).ToList());
        }

        /// <summary>
        /// Whether the in-person dialogue is the conversation with this houseguest, as an invited offer is, so a story beat
        /// does not take it over: open on their reply card, or (slice 4b) on the page that offers their something else once
        /// an ask is answered.
        /// </summary>
        private bool AskCardDialogueOpen(EpisodeState state, string npcId) => AsksOn
            && invitedDealId != null && invitedDealId == askDialogueRecordId && askDialogueWith == npcId
            && ((askDialogueSource == ComesToYou.Source.Card
                    && state?.replyCards != null && state.replyCards.Any(c => c != null && c.id == invitedDealId && c.fromId == npcId))
                || (conversationCategory == DealsCategoryCaption && AskDialogueAnswered(state) && AskChainNext(npcId, askDialogueRecordId) != null));

        /// <summary>
        /// An ask's frame, in the conversation or on the card: the eyebrow, the asker, their standing and mood, their
        /// line, the terms and how long the offer stands. The line and the lapse line are the queue's; an offer the
        /// queue no longer lists keeps the invitation's line and says nothing of its lapse. The queue's row, or null.
        /// </summary>
        private ComesToYou.Ask AskFrame(EpisodeState state, ContestantState npc, DealState offer, string eyebrow, bool inConversation)
        {
            var ask = ComesToYou.Find(state, offer.id);
            string line = ask != null ? ask.line
                : NpcInvitation.Available(state).FirstOrDefault(row => row.RecordId == offer.id && row.NpcId == npc.id)?.OpeningLine;
            string mood = npc.mood != "Neutral" ? MoodLine(state, npc) : null;
            string standing = Standing(state, npc.id) + (mood != null ? " · " + mood.Substring("Mood: ".Length) : "");
            hud.AskDialogue(npc.id, eyebrow, npc.pronouns, standing, line, ask != null ? ask.whisper : ComesToYou.Whispered(offer.type),
                DealSentence(state, offer), ask?.lapseLine, inConversation);
            return ask;
        }

        // ---------------------------------------------------------------- the card (when they cannot come)

        /// <summary>
        /// The ask as a card where the player stands, when its asker cannot come over. Like the scene card, the house's
        /// due time is flushed and the world paused under it, and the player's input and the camera's controls are off.
        /// It is a presentation, and the ask is set aside for the phase as it opens. False when the ask has gone by the
        /// time the house's time is flushed. A story beat's card is its scene card (<see cref="OpenStoryCard"/>).
        /// </summary>
        private bool OpenAskCard(ComesToYou.Ask ask)
        {
            if (ask == null || !AskComesAsACard(ask)) return false;
            if (AskOpensTheSceneCard(ask)) return OpenStoryCard(ask);
            PauseNpcSocialForPanel();
            if (blockedRecovery) return false;
            // The flush may have installed the house's time: the ask must still be the one waiting.
            if (projected == null || !ask.IsCurrent(projected)) return false;
            ClosePanels();
            askCardOpen = true; askCard = ask; askCardReply = null; askCardOutcome = null; askCardFirstRender = true;
            askCardAnswered = false; askCardChained = false; askCardChainFor = null;
            askSetAside.Add(ask.recordId);
            CountAskPresentation(ask);
            if (player != null) player.SetInputEnabled(false);
            if (cameraRig != null) cameraRig.ControlsEnabled = false;
            Render();
            return true;
        }

        /// <summary>
        /// A story beat whose houseguest cannot come over: the beat opens as the scene card where the player stands, the card
        /// "Hear them out" opens (<see cref="OpenSceneCard"/>), never the ask card, which hosts no story. Like the ask card it
        /// is a presentation: the beat is set aside for the phase as it opens, and the next ask waits its gap, which runs once
        /// the card has closed (the ask clock stands still under a panel). False when the card does not open.
        /// </summary>
        private bool OpenStoryCard(ComesToYou.Ask ask)
        {
            if (projected == null || !ask.IsCurrent(projected) || !OpenSceneCard(ask.recordId)) return false;
            askSetAside.Add(ask.recordId);
            CountAskPresentation(ask);
            askNextAt = askClock + AskGapSeconds;
            return true;
        }

        /// <summary>
        /// The card's page, on the Stage layout, which frames no two-shot. Under "A WORD IN PRIVATE": the dialogue, the
        /// deal table's own answers with their readings, Think it over and who else wants a word. Once answered, the
        /// player's words and the reply; once the offer has gone, a line saying so; either way, the panel's Close.
        /// The keyboard opens on Think it over and pointer presses are held off a moment, so a press already on its way
        /// answers nothing.
        /// </summary>
        private void AskCard(EpisodeState state)
        {
            hud.SetActivityLayout(EpisodeHud.ActivityLayout.Stage);
            var ask = askCard;
            if (ask != null && ask.source == ComesToYou.Source.Card) { ReplyAskCard(state, ask); return; }
            var offer = ask == null ? null
                : NpcDeals.Pending(state).FirstOrDefault(d => d.id == ask.recordId && d.proposerId == ask.askerId);
            var npc = ask != null ? state.Find(ask.askerId) : null;
            if (askCardReply != null || offer == null || npc == null)
            {
                // Nothing left to answer, so nothing to hold the keyboard or the pointer off: the way back is the page's control
                // (and, after an answer, the same houseguest's something else).
                hud.EndPointerHold();
                if (askCardReply != null) hud.AskReply(askCardReply.NpcId, askCardReply.PlayerLine, askCardReply.NpcLine);
                else hud.Paragraph(EpisodeHud.AskGoneLine);
                AskCardWaysOut();
                return;
            }
            var shown = AskFrame(state, npc, offer,
                askCardChained ? EpisodeHud.AskRaisedEyebrow(FinalistRead.FirstName(npc.name)) : EpisodeHud.AskDirectEyebrow, false);
            AskBody(state, shown ?? ask, offer);
            hud.Action(EpisodeHud.ThinkItOverCaption, ClosePanels);
            hud.AskMoreWaiting(AskMoreWaitingCount(npc.id));
            if (askCardFirstRender)
            {
                askCardFirstRender = false;
                hud.HoldPointerOffPanel(EpisodeHud.PointerHoldSeconds);
                hud.FocusWhenWired(EpisodeHud.ThinkItOverCaption);
            }
            else
            {
                hud.KeepPointerHold();
                hud.KeepFocusAsked();
            }
        }

        /// <summary>
        /// A reply card's page on the card host (slice 4a): the card's frame and its three answers, Think it over and who
        /// else wants a word. Once answered, the answer's own log line under <see cref="EpisodeHud.AskOutcomeName"/> - an
        /// answer to a card plays no exchange - with what it brought under it, and never the offer's "no longer on the
        /// table"; once the card went before any answer, <see cref="EpisodeHud.AskCardGoneLine"/>; either way, the panel's
        /// Close.
        /// </summary>
        private void ReplyAskCard(EpisodeState state, ComesToYou.Ask ask)
        {
            var card = state.replyCards.FirstOrDefault(c => c != null && c.id == ask.recordId && c.fromId == ask.askerId);
            var npc = state.Find(ask.askerId);
            if (askCardOutcome != null || card == null || npc == null || !HoHPitches.Answerable(state, card.id))
            {
                hud.EndPointerHold();
                if (askCardOutcome != null) hud.AskOutcome(askCardOutcome, askCardPayoff);
                else hud.Paragraph(EpisodeHud.AskCardGoneLine);
                AskCardWaysOut();
                return;
            }
            CardFrame(state, npc, card,
                askCardChained ? EpisodeHud.AskCardRaisedEyebrow(FinalistRead.FirstName(npc.name)) : EpisodeHud.AskDirectEyebrow, false);
            CardBody(state, card);
            hud.Action(EpisodeHud.ThinkItOverCaption, ClosePanels);
            hud.AskMoreWaiting(AskMoreWaitingCount(npc.id));
            if (askCardFirstRender)
            {
                askCardFirstRender = false;
                hud.HoldPointerOffPanel(EpisodeHud.PointerHoldSeconds);
                hud.FocusWhenWired(EpisodeHud.ThinkItOverCaption);
            }
            else
            {
                hud.KeepPointerHold();
                hud.KeepFocusAsked();
            }
        }

        /// <summary>
        /// The card goes, as every panel does (ClosePanelsInternal): Think it over, Escape, Close. An ask still
        /// waiting unanswered is set aside for the phase, and after any card the next ask waits its gap.
        /// </summary>
        private void EndAskCard()
        {
            if (!askCardOpen) return;
            var ask = askCard;
            if (ask != null)
            {
                if (askCardReply == null && askCardOutcome == null && projected != null && ask.IsCurrent(projected)) askSetAside.Add(ask.recordId);
                askNextAt = askClock + AskGapSeconds;
            }
            askCardOpen = false; askCard = null; askCardReply = null; askCardOutcome = null; askCardFirstRender = false;
            askCardAnswered = false; askCardChained = false; askCardChainFor = null;
        }

        /// <summary>
        /// An answer on the card, once it is saved: what the conversation would have played - the player's words and the
        /// asker's reply - kept for the card's reply page when the asker is the one answered. Nothing is narrated, so
        /// nothing reaches the next conversation.
        /// </summary>
        private void CaptureAskCardReply(EpisodeState before, CommandResult result, EpisodeCommand command)
        {
            var ask = askCard;
            if (ask == null || before == null || result?.state == null) return;
            // The card's ask is answered: its page may offer the same houseguest's something else (slice 4b).
            if (command != null && command.targetId == ask.recordId) askCardAnswered = true;
            var state = result.state;
            var visible = state.events.Where(e => e.sequence >= before.nextSequence
                && (result.beatsFromSequence <= 0 || e.sequence < result.beatsFromSequence)
                && (e.audienceIds.Count == 0 || e.audienceIds.Contains(state.playerId))
                && !KnownBallots.TellsAnUnknownBallot(state, e)).ToList();
            // A reply card's answer plays no exchange: the card keeps the answer's own log line instead (slice 4a), and the
            // lines the rules write after it for what the answer brought.
            if (ask.source == ComesToYou.Source.Card)
            {
                if (command == null || command.kind != EpisodeCommandKind.ReplyToHouseguest || command.targetId != ask.recordId) return;
                var reply = visible.LastOrDefault(e => e.kind == "reply");
                if (reply != null)
                {
                    askCardOutcome = EventLine(state, reply);
                    askCardPayoff = visible.Where(e => e.sequence > reply.sequence && ReplyCardPayoffs.IsPayoff(e.kind))
                        .Select(e => EventLine(state, e)).ToList();
                }
                return;
            }
            var exchange = ConversationExchange.Create(before, state, command, visible);
            if (exchange != null && exchange.NpcId == ask.askerId) askCardReply = exchange;
        }

        // ---------------------------------------------------------------- the sources (plan §C.4)

        /// <summary>Whether an ask opens on the in-person dialogue through <see cref="OpenOnAsk"/>: an offer, a veto ask and a reply card do; a pitch does not (<see cref="AskOpensThePitches"/>).</summary>
        private static bool AskOpensInPerson(ComesToYou.Ask ask)
        {
            if (ask == null) return false;
            switch (ask.source)
            {
                case ComesToYou.Source.Offer:
                case ComesToYou.Source.VetoAsk:
                case ComesToYou.Source.Card:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether an ask opens the Head of Household's pitches rather than a conversation (slice 4p): a pitch does, through
        /// <see cref="HearPitch"/>, and is held to no conversation gate.
        /// </summary>
        private static bool AskOpensThePitches(ComesToYou.Ask ask) => ask != null && ask.source == ComesToYou.Source.Pitch;

        /// <summary>
        /// Whether an ask opens a story beat's scene card rather than a conversation (walk-ups name the houseguest): a story
        /// row does, through <see cref="HearStory"/>, and is held to no conversation gate.
        /// </summary>
        private static bool AskOpensTheSceneCard(ComesToYou.Ask ask) => ask != null && ask.source == ComesToYou.Source.Story;

        /// <summary>
        /// Whether an ask whose asker cannot come is put to the player as a card where they stand: every source but a pitch,
        /// which stays on the nomination screen ("Hear houseguest pitches") and is walked over no more this phase.
        /// </summary>
        private static bool AskComesAsACard(ComesToYou.Ask ask) => ask != null && !AskOpensThePitches(ask);

        /// <summary>
        /// The bubble's two captions for an ask's source, each pair its own and none of the Pull's. The deal sources keep
        /// the invitation's; a reply card says "Hear what they want" and "Not this minute" (slice 4a); a pitch "Hear their
        /// pitch" and "Let it wait" (slice 4p); a story beat "What's on your mind?" and "Maybe later".
        /// </summary>
        private static (string hear, string notNow) AskBubbleCaptions(ComesToYou.Source source)
        {
            switch (source)
            {
                case ComesToYou.Source.Card:
                    return (HouseNpcInvitationBubble.ReplyHearCaption, HouseNpcInvitationBubble.ReplyNotNowCaption);
                case ComesToYou.Source.Pitch:
                    return (HouseNpcInvitationBubble.PitchHearCaption, HouseNpcInvitationBubble.PitchNotNowCaption);
                case ComesToYou.Source.Story:
                    return (HouseNpcInvitationBubble.StoryHearCaption, HouseNpcInvitationBubble.StoryNotNowCaption);
                default:
                    return (HouseNpcInvitationBubble.HearCaption, HouseNpcInvitationBubble.NotNowCaption);
            }
        }

        /// <summary>
        /// The answers an ask's source draws under the frame: for an offer or a veto ask, the deal table's own Accept and
        /// Turn down (free), which register as the offer's controls, each with what a screen reader says for it.
        /// </summary>
        private void AskBody(EpisodeState state, ComesToYou.Ask ask, DealState offer)
        {
            switch (ask != null ? ask.source : ComesToYou.Source.Offer)
            {
                default:
                    string name = state.Find(offer.proposerId)?.name ?? "";
                    string terms = DealSentence(state, offer);
                    var accept = OfferAccept(state, offer);
                    if (accept.interactable) hud.Tag(accept, FreeTag);
                    hud.ReadAskControl(accept, EpisodeHud.AskReading(EpisodeHud.DealAcceptCaption, name, terms));
                    var decline = OfferDecline(state, offer);
                    hud.Tag(decline, FreeTag);
                    hud.ReadAskControl(decline, EpisodeHud.AskReading(EpisodeHud.DealDeclineCaption, name, terms));
                    break;
            }
        }

        // ---------------------------------------------------------------- facing, and the line's view

        /// <summary>
        /// The asker turns to the player - their head with them a moment, when <paramref name="look"/>, as they arrive -
        /// and the heading is the ask's to let go (<see cref="ClearAskFacing"/>). Nothing while a heading somebody else
        /// set holds them, or with no body to turn.
        /// </summary>
        private void TurnAskerToPlayer(string askerId, bool look)
        {
            var body = BodyFor(askerId);
            var visual = body != null ? body.GetComponent<CharacterPresentation>() : null;
            if (visual == null || player == null || !float.IsNaN(visual.FacingYaw)) return;
            float yaw = FacingToward(body.position, player.transform.position);
            visual.SetFacing(yaw);
            if (look) visual.LookAt(player.transform, 2f);
            askAskerFacing = visual; askAskerYaw = yaw;
        }

        /// <summary>
        /// The player turns to the asker as the dialogue opens, the heading the ask's to let go. Nothing while the player
        /// is at furniture or holds a heading somebody else set - a talk spot's, a seat's, a ceremony's.
        /// </summary>
        private void TurnPlayerToAsker(string askerId)
        {
            if (player == null || player.HasActivityOwner) return;
            var mine = player.GetComponent<CharacterPresentation>();
            var body = BodyFor(askerId);
            if (mine == null || body == null || !float.IsNaN(mine.FacingYaw)) return;
            float yaw = FacingToward(player.transform.position, body.position);
            mine.SetFacing(yaw);
            askPlayerFacing = mine; askPlayerYaw = yaw;
        }

        /// <summary>
        /// Lets go of the headings an ask gave - the visit's end, a panel's close, a load: each body still on the heading
        /// the ask gave it has its own again; one somebody has turned since keeps theirs. Never a heading it did not give.
        /// </summary>
        private void ClearAskFacing()
        {
            if (askPlayerFacing != null && ComesToYouFacing.StillGiven(askPlayerFacing.FacingYaw, askPlayerYaw)) askPlayerFacing.SetFacing(float.NaN);
            if (askAskerFacing != null && ComesToYouFacing.StillGiven(askAskerFacing.FacingYaw, askAskerYaw)) askAskerFacing.SetFacing(float.NaN);
            askPlayerFacing = null; askAskerFacing = null;
            askPlayerYaw = float.NaN; askAskerYaw = float.NaN;
        }

        /// <summary>
        /// Whether this body is the asker an ask has turned to the player: the house's own presentation leaves their
        /// heading be meanwhile (EpisodeDirector.NpcSocial.cs).
        /// </summary>
        private bool AskHoldsFacing(CharacterPresentation visual) =>
            AsksOn && visual != null && ReferenceEquals(visual, askAskerFacing) && !float.IsNaN(askAskerYaw);

        /// <summary>The line is placed on the view the player sees, the camera rig's; the bubble falls back to the main camera only while it has none.</summary>
        private void AimNpcInvitationBubble()
        {
            if (npcInvitationBubble != null && cameraRig != null) npcInvitationBubble.ViewCamera = cameraRig.ViewCamera;
        }

        // ---------------------------------------------------------------- letting go

        /// <summary>Lets the visit in flight go: its line hidden, its lease released, the asker's heading theirs again (not a dialogue's). Never a miss on its own.</summary>
        private void CancelAskVisit()
        {
            askSpokeFor = 0f;
            if (askNow == null && askVisit == null && askCoordinator == null) return;
            askView = null;
            askCheckedSource = null;
            npcInvitationBubble?.Hide();
            askCoordinator?.ReleaseNpcInvitation(askVisit);
            askNow = null; askVisit = null; askCoordinator = null;
            // A dialogue open on an ask keeps the headings its open gave until its panel closes: a raised open beside a
            // visit still in flight lets that visit go on the next frame's cancel, and the player stays turned to whom
            // they talk to. The open's own ClosePanels has already let the visit's arrival heading go.
            if (askDialogueWith == null) ClearAskFacing();
        }

        /// <summary>A load, or the switch turned: every ask clock, count and set starts again. Nothing is saved, so a reload presents waiting asks again.</summary>
        private void ResetAsksForLoad()
        {
            CancelAskVisit();
            ClearAskFacing();
            askSetAside.Clear(); askMisses.Clear(); askRetryAt.Clear(); askUnreachable.Clear();
            askPresentations.Clear(); askerNextAt.Clear();
            askClock = 0f; askFreeRun = 0f; askStillFor = 0f; askNextAt = 0f; askScanAt = 0f;
            askStillAnchor = new Vector3(float.NaN, float.NaN, float.NaN);
            askSession = null; askPhaseShown = 0; askWeekShown = 0;
            ClearAskDialogue();
            asksCache = Array.Empty<ComesToYou.Ask>(); asksCacheSource = null;
            askPullHeld = 0f; askPullKey = null;
            askSpotBlockedFor = 0f; askCardSettle = 0f;
            // A card up is the old season's: what it asked goes now, so closing it sets nothing aside and starts no gap.
            // The panel itself closes with the panels (the load's, or the switch's).
            askCard = null; askCardReply = null; askCardOutcome = null;
            askCardAnswered = false; askCardChained = false; askCardChainFor = null;
        }
    }

    /// <summary>
    /// Whether the player is standing still, the same at any frame rate: the time spent within
    /// <see cref="EpisodeDirector.AskStillRadiusMetres"/> of one spot with their walk arrived, each frame adding its own
    /// unscaled time up to <see cref="EpisodeDirector.AskFrameAllowanceSeconds"/>, so a window out of focus credits no
    /// stall in one frame. Pure, so EditMode can drive it.
    /// </summary>
    public static class ComesToYouStillness
    {
        /// <summary>The time a frame adds to an ask's clock: its own, at most <see cref="EpisodeDirector.AskFrameAllowanceSeconds"/>.</summary>
        public static float FrameTime(float unscaledDeltaTime) =>
            Mathf.Clamp(unscaledDeltaTime, 0f, EpisodeDirector.AskFrameAllowanceSeconds);

        /// <summary>
        /// One frame of stillness: the seconds still so far, given where the player stands, whether their walk has
        /// arrived and the frame's unscaled time. Walking, or leaving the radius of <paramref name="anchor"/>, starts
        /// again from here (the anchor moves to the player and the time is zero).
        /// </summary>
        public static float Step(ref Vector3 anchor, float stillFor, Vector3 position, bool arrived, float unscaledDeltaTime)
        {
            if (!Holds(anchor, position, arrived))
            {
                anchor = position;
                return 0f;
            }
            return stillFor + FrameTime(unscaledDeltaTime);
        }

        /// <summary>
        /// Whether the player is still where they stood: their walk arrived and within
        /// <see cref="EpisodeDirector.AskStillRadiusMetres"/> of <paramref name="anchor"/>. False starts the stillness
        /// again, and with it the count of the player's spot (EpisodeDirector.ComesToYou.cs).
        /// </summary>
        public static bool Holds(Vector3 anchor, Vector3 position, bool arrived)
        {
            const float radius = EpisodeDirector.AskStillRadiusMetres;
            return arrived && (position - anchor).sqrMagnitude <= radius * radius;
        }
    }

    /// <summary>
    /// Whether letting go of an ask hands a body its heading back (EpisodeDirector.ComesToYou.cs, ClearAskFacing): the
    /// ask gave it one and nobody has turned it since - a talk spot, a ceremony, a seat. The test the furious turn uses
    /// before it hands a heading back (EpisodeDirector.Fallout.cs). Pure, so EditMode can drive it.
    /// </summary>
    public static class ComesToYouFacing
    {
        /// <summary>True when the ask gave <paramref name="given"/> (not NaN) and the body is still on it (<paramref name="current"/>).</summary>
        public static bool StillGiven(float current, float given) =>
            !float.IsNaN(given) && !float.IsNaN(current) && Mathf.Approximately(current, given);
    }
}
