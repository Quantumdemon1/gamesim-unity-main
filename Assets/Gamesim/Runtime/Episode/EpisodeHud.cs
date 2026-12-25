using System;
using System.Collections.Generic;
using System.Linq;
using Gamesim.Presentation;
using Gamesim.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Gamesim.Episode
{
    /// <summary>Native screen-space UI with scrollable content and keyboard-selectable controls.</summary>
    /// <remarks>
    /// The fixed chrome the mockups call a top bar and a right column lives in
    /// <c>EpisodeHud.Chrome.cs</c>, and the conversation dial in <c>EpisodeHud.Radial.cs</c>; both
    /// are partials of this class because they need its private drawing helpers and its localisation
    /// sink, not a second set of them.
    /// </remarks>
    public sealed partial class EpisodeHud : MonoBehaviour
    {
        public const string JuryContinueCaption = "Continue jury questioning";
        public const string JurySkipCaption = "Skip remaining questions";
        public const string SpeechSubmitCaption = "Submit final speech";
        public const string EvictionSpeechCaption = "Deliver your speech";
        public const string EvictionSpeechSkipCaption = "Say nothing";
        /// <summary>The block speech a pad can give without typing (PLAN A, A6): the chosen approach's own authored line.</summary>
        public const string PreparedSpeechCaption = "Deliver a prepared speech";
        public const string BlockSpeechDraftName = "Block speech draft";
        public const string BlockSpeechApproachesName = "Block speech approaches";
        public const string BlockSpeechReadbackHeading = "SPEECHES FROM THE BLOCK";
        public const string SpeechSkipCaption = "Skip my final speech";
        public const string SpeechContinueCaption = "Continue to jury voting";
        public const string DiaryTravelCaption = "Diary Room [R]";
        public const string CompetitionTravelCaption = "Competition";
        public const string EpisodeTravelCaption = "Episode (Nominations Room)";
        public static string PhaseTravelCaption(EpisodePhase phase) =>
            EpisodeEngine.IsCompetition(phase) ? CompetitionTravelCaption : EpisodeTravelCaption;
        /// <summary>The read (STRATEGY-LOOP-PLAN.md section 2): a question and a look, both free, once a week each.</summary>
        public const string AskVoteCaption = "Where's your head at on the vote?";
        public const string ReadPersonCaption = "Read them";
        /// <summary>The vote page's read tab, its whip count, the prefix of each voter's card, and the board's line per voter.</summary>
        public const string VoteReadTabCaption = "The read";
        public const string WhipCountName = "Whip count";
        public const string VoteReadCardPrefix = "Read \u00b7 ";
        public const string VoteReadLineName = "Read";
        public const string DiaryReviewNominationsCaption = "Review nominations";
        public const string DiaryConfirmCaption = "Confirm diary decision";
        // The review steps' ways back say where they return and, truthfully, what leaving there throws
        // away (menu slice 2, the review's change 1): the draft is discarded, not kept.
        public const string DiaryCancelCaption = WayOut.BackPrefix + "the diary (choice discarded)";
        public const string DiarySkipReflectionCaption = "Skip this reflection";
        public const string DiaryVisitReflectionCaption = "Visit diary room to answer";
        public const string DiaryConfirmReflectionCaption = "Confirm private reflection";
        public const string DiaryCancelReflectionCaption = WayOut.BackPrefix + "the reflection (answer discarded)";
        public const string OathDeclareCaption = "Declare my loyalty";
        public const string OathDeclineCaption = "Pass on this loyalty declaration";
        // Captioned by what they do: the "· review" the cards wore explained nothing - the press
        // opens the review under the pending tab, which the diary says itself (UI-UX-PASS-PLAN D0).
        public const string StudyMemorizeCaption = "Memorize the layout";
        public const string StudySneakCaption = "Sneak a peek at production notes";
        public const string StudyConfirmCaption = "Confirm study · use 1 action";
        public const string StudyCancelCaption = WayOut.BackPrefix + "the diary (study discarded)";
        /// <summary>
        /// What it does is the card's own line, in the player's words (CompetitionWords.SimulateDescription); the caption
        /// used to add "weighted rules", which is the engine's word for the same thing.
        /// </summary>
        public const string SimulateCompetitionCaption = "Simulate this competition";
        /// <summary>
        /// Throwing is a real strategic option in the reference build, sitting beside playing and
        /// simulating. It is a competition entered at the floor rather than a refusal to enter.
        /// </summary>
        public const string ThrowCompetitionCaption = "Throw this competition on purpose";
        /// <summary>
        /// The words on a deal control. Captions are a contract — tests and screen readers find a
        /// control by what it says — so the deal type is spelled out here once and the chance is
        /// drawn as a tag beside the button rather than appended to it.
        /// </summary>
        public const string DealAcceptCaption = "Accept this offer";
        public const string DealDeclineCaption = "Turn this offer down";

        /// <summary>Identity of one actually rendered offer control; never a command or callback.</summary>
        public sealed class OfferControlDescription
        {
            public string OfferId { get; }
            public string ProposerId { get; }
            public string RecipientId { get; }
            public bool Accept { get; }
            public string SessionId { get; }
            public int Revision { get; }
            public EpisodePhase Phase { get; }
            public long RenderGeneration { get; }
            internal OfferControlDescription(DealState offer, bool accept, string sessionId,
                int revision, EpisodePhase phase, long generation)
            {
                OfferId = offer.id; ProposerId = offer.proposerId; RecipientId = offer.recipientId;
                Accept = accept; SessionId = sessionId; Revision = revision; Phase = phase;
                RenderGeneration = generation;
            }
        }

        private readonly Dictionary<UnityEngine.UI.Button, OfferControlDescription> offerControls =
            new Dictionary<UnityEngine.UI.Button, OfferControlDescription>();
        /// <summary>
        /// The offer and the answer whose control had the keyboard when the HUD last rebuilt, beside its name
        /// (<see cref="preferredSelection"/>): two offers' answers share their captions, so the name alone puts the
        /// keyboard back on the first offer's, and Enter would answer somebody else (ROLE-MOMENTS-PLAN R2).
        /// </summary>
        private (string OfferId, bool Accept) preferredOffer;
        private string offerRenderSession;
        private int offerRenderRevision = -1;
        private EpisodePhase offerRenderPhase;
        private long offerRenderGeneration;

        // Only the real offer producers in this assembly register their already-created rows.
        // Registration adds no listener, changes no interactability and carries no state authority.
        internal UnityEngine.UI.Button DescribeOfferControl(UnityEngine.UI.Button button,
            EpisodeState state, DealState offer, bool accept)
        {
            if (button == null || modal == null || !button.transform.IsChildOf(modal)
                || state == null || offer == null || string.IsNullOrEmpty(offer.id)
                || state.sessionId != offerRenderSession || state.revision != offerRenderRevision
                || state.phase != offerRenderPhase || offer.status != DealStatus.Proposed
                || !NpcDeals.Pending(state).Any(row => row.id == offer.id && row.proposerId == offer.proposerId
                    && row.recipientId == offer.recipientId)
                || !button.GetComponentsInChildren<TMP_Text>().Any(label =>
                    label.text == Localisation.Text(accept ? DealAcceptCaption : DealDeclineCaption)))
                throw new InvalidOperationException("Only a current HUD-rendered proposed offer may describe its control.");
            offerControls.Add(button, new OfferControlDescription(offer, accept, offerRenderSession,
                offerRenderRevision, offerRenderPhase, offerRenderGeneration));
            return button;
        }

        /// <summary>Read current HUD-owned semantics, including a genuine disabled lock row.</summary>
        public bool TryDescribeOfferControl(UnityEngine.UI.Button button, out OfferControlDescription description)
        {
            description = null;
            if (button == null || !button.IsActive() || !button.gameObject.activeInHierarchy
                || modal == null || !button.transform.IsChildOf(modal) || ActiveOverlay() != null
                || !OfferControlPresentationOwned(button)
                || !offerControls.TryGetValue(button, out var row) || row.RenderGeneration != offerRenderGeneration)
                return false;
            var current = director != null ? director.Snapshot : null;
            if (current == null || current.sessionId != row.SessionId || current.revision != row.Revision
                || current.phase != row.Phase) return false;
            description = row;
            return true;
        }
        /// <summary>Whether a control of this render answers the offer whose answer had the keyboard before it, the same way (<see cref="preferredOffer"/>).</summary>
        private bool AnswersThePreferredOffer(Selectable item) =>
            (preferredOffer.OfferId != null && item is UnityEngine.UI.Button button && offerControls.TryGetValue(button, out var row)
                && row.OfferId == preferredOffer.OfferId && row.Accept == preferredOffer.Accept)
            // Or a board card's own answer, the same card's and the same answer (R5).
            || (preferredBoardAnswer.CardId != null && item is UnityEngine.UI.Button answerButton && boardAnswers.TryGetValue(answerButton, out var answer)
                && answer.CardId == preferredBoardAnswer.CardId && answer.Key == preferredBoardAnswer.Key);

        // A readable lock is a disabled Button in an otherwise visible/input-owned HUD, not
        // a live Button behind a cinematic, reveal or non-owning CanvasGroup. Never change the
        // row, group, focus or callbacks to obtain these facts.
        private bool HudSurfaceOwnsInput()
        {
            if (canvas == null || !canvas.isActiveAndEnabled || IsCinematic || IsHeldForReveal) return false;
            var group = canvas.GetComponent<CanvasGroup>();
            return group == null || !group.enabled || (group.alpha > .01f && group.interactable && group.blocksRaycasts);
        }

        private bool OfferControlPresentationOwned(UnityEngine.UI.Button button)
        {
            if (!HudSurfaceOwnsInput()) return false;
            var renderer = button.GetComponent<CanvasRenderer>();
            if (renderer == null || !(renderer.GetInheritedAlpha() > .01f)) return false;

            // Use the real ancestry for input inheritance. A child may ignore other parent
            // groups, but cannot turn this HUD's explicit ownership/suppression back on.
            bool parentInput = true;
            for (Transform current = button.transform; current != null; current = current.parent)
            {
                bool ignoreAbove = false;
                foreach (var group in current.GetComponents<CanvasGroup>())
                {
                    if (!group.enabled) continue;
                    if (parentInput && (!group.interactable || !group.blocksRaycasts)) return false;
                    if (parentInput && group.ignoreParentGroups) ignoreAbove = true;
                }
                if (ignoreAbove) parentInput = false;
            }
            return true;
        }
        public static string DealProposeCaption(string title) => "Propose " + Article(title) + title;
        /// <summary>A vote deal names who it is about: "Propose a vote to keep Jo", "Propose a vote to evict Jo".</summary>
        public static string VoteDealCaption(string kind, string who) =>
            DealProposeCaption((kind == Gamesim.Simulation.DealKind.VoteSave ? "vote to keep " : "vote to evict ") + who);
        /// <summary>Calling the vote in an alliance: "Call the vote in The Pact: evict Jo".</summary>
        public static string CallTheVoteCaption(string alliance, string who) => "Call the vote in " + alliance + ": evict " + who;

        /// <summary>
        /// The answers to a counter-offer (ACTIONS-DEALS-ALLIANCES-PLAN C7), by the first name of whoever
        /// made it: "Take Maya's counter-offer", "Turn down Maya's counter-offer". New words, no other
        /// control's: an offer's own answers keep theirs.
        /// </summary>
        public static string CounterAcceptCaption(string first) => "Take " + first + "'s counter-offer";
        public static string CounterDeclineCaption(string first) => "Turn down " + first + "'s counter-offer";

        /// <summary>
        /// Calling in a promise a houseguest made the player (C7), each of the web's three ways, naming
        /// them and what they promised: "Remind Maya of their promise of safety", "Demand Maya keep their
        /// promise of safety", "Threaten to tell the house if Maya breaks their promise of safety".
        /// </summary>
        public static string CallInCaption(string approach, string first, string promised)
        {
            string promise = "their promise of " + promised;
            switch (approach)
            {
                case Gamesim.Simulation.Negotiation.Remind: return "Remind " + first + " of " + promise;
                case Gamesim.Simulation.Negotiation.Demand: return "Demand " + first + " keep " + promise;
                default: return "Threaten to tell the house if " + first + " breaks " + promise;
            }
        }

        /// <summary>Mending fences with a houseguest the player broke their word to (C7): "Mend fences with Maya".</summary>
        public static string MendFencesCaption(string first) => "Mend fences with " + first;

        /// <summary>
        /// A veto for a price (C7), the holder's word to a nominee and what it costs them: "Use the veto on
        /// Maya, for their vote to keep you", "Use the veto on Maya, for a final two".
        /// </summary>
        public static string VetoPriceCaption(string first, string kind) =>
            "Use the veto on " + first + (kind == Gamesim.Simulation.DealKind.FinalTwo ? ", for a final two" : ", for their vote to keep you");

        /// <summary>
        /// "a " or "an ", so a caption built from a deal's own title reads as English.
        ///
        /// <para>Two of the ten deal kinds begin with a vowel - Alliance Invitation and Information
        /// Sharing - and both are offered in an ordinary unallied week, so "Propose a alliance
        /// invitation" was on a real button. The rule lives in the helper rather than at the call
        /// sites because every caller, the standalone verification and the deal test included,
        /// derives the caption from this one method: fixing it here fixes what they all look for,
        /// and fixing it anywhere else would have broken them.</para>
        /// </summary>
        private static string Article(string title) =>
            !string.IsNullOrEmpty(title) && "aeiou".IndexOf(char.ToLowerInvariant(title[0])) >= 0
                ? "an " : "a ";
        /// <summary>
        /// The words on a plea to whoever is deciding. Built here once, like the deal captions, so a
        /// test and a screen reader look for exactly what the button says; the chance rides beside it.
        /// </summary>
        public static string LobbyAskCaption(EpisodeState state, string decider, string ask, string subjectId)
        {
            string about = state?.Find(subjectId)?.name ?? "them";
            bool naming = state != null && state.phase == EpisodePhase.Nomination;
            switch (ask)
            {
                case LobbyAsk.Spare:
                    if (subjectId != null && subjectId != state?.playerId)
                        return naming ? "Ask " + decider + " to keep " + about + " off the block" : "Ask " + decider + " not to name " + about + " as the replacement";
                    return naming ? "Ask " + decider + " to keep you off the block" : "Ask " + decider + " not to name you as the replacement";
                case LobbyAsk.Vote: return "Ask " + decider + " to vote to keep you";
                case LobbyAsk.Target: return naming ? "Ask " + decider + " to nominate " + about : "Ask " + decider + " to name " + about + " as the replacement";
                case LobbyAsk.Save: return subjectId == state?.playerId ? "Ask " + decider + " to use the veto on you" : "Ask " + decider + " to use the veto on " + about;
                default: return "Ask " + decider + " to keep the nominations the same";
            }
        }

        /// <summary>The four ways of putting a plea, in the reference's words: a plea for yourself has its own.</summary>
        public static string LobbyApproachCaption(string approach, bool forYourself)
        {
            switch (approach)
            {
                case LobbyApproach.Emotional: return forYourself ? "Desperate plea" : "Emotional plea";
                case LobbyApproach.Strategic: return forYourself ? "Shield pitch" : "Strategic pitch";
                case LobbyApproach.Deal: return forYourself ? "All-in deal" : "Make a deal";
                default: return forYourself ? "Veiled threat" : "Apply pressure";
            }
        }

        /// <summary>The words on one answer to a houseguest who came to you: the answer's own label.</summary>
        public static string ReplyCaption(string label) => label;

        /// <summary>What a reply card is, above its heading: the house came to the player this time.</summary>
        public const string ReplyCardEyebrow = "SOMEBODY CAME TO YOU";

        /// <summary>The words on a week-review control, one per week the notebook lists.</summary>
        public static string ReviewWeekCaption(int week) => "Read the week " + week + " recap";
        /// <summary>
        /// The five ways of having a conversation, and the two house-wide moves.
        ///
        /// <para>Each says what it is for rather than what it is called, because the difference
        /// between them is the whole point: small talk is safe and slight, a secret is the largest
        /// swing in the game in either direction.</para>
        ///
        /// <para>"Build the bond" was "Spend real time with them", a petal the dial seated beside
        /// "Spend time together" (Talk, the plain conversation the walks press): two commands under
        /// indistinguishable captions. Renamed deliberately, with its tests (UI-UX-PASS-PLAN
        /// decision 18); Talk's petal keeps its words.</para>
        /// </summary>
        public const string SmallTalkCaption = "Make small talk";
        public const string PersonalChatCaption = "Tell them something personal";
        public const string RelationshipBuildingCaption = "Build the bond";
        public const string StrategicDiscussionCaption = "Talk tactics";
        public const string DiscussGameCaption = "Talk game openly";
        public const string ShareSecretCaption = "Trust them with a secret";
        /// <summary>
        /// The free conversation (free talk slice 1, talk rules 1): first on the Connect page and a tile on a houseguest's
        /// free-time screen. Free, once per housemate per window; never shown at talk rules 0. A contract like the rest.
        /// </summary>
        public const string JustTalkCaption = "Just talk";
        public static string WhisperCaption(string about) => "Whisper about " + about;
        public static string CalloutCaption(string about) => "Call " + about + " out publicly";
        public const string RallyHouseCaption = "Call a house meeting and rally the room";
        public const string AirLaundryCaption = "Call a house meeting and air everything";
        /// <summary>Buying a turn, which says what it costs before it is pressed.</summary>
        public const string BuyBurnOneCaption = "Buy an action by burning one bridge";
        public const string BuySpreadCaption = "Buy an action at the whole house's expense";

        /// <summary>
        /// The words on one way of answering a situation.
        ///
        /// <para>The option's own label, unchanged. It comes from the save, and a screen that
        /// decorated it would be showing something other than what the engine will match against.
        /// </para>
        /// </summary>
        public static string EventChoiceCaption(string label) => label;

        /// <summary>
        /// How far a choice could rebound, in a word.
        ///
        /// <para>Said rather than only coloured: a warning that exists only as a shade of red is a
        /// warning some players never receive.</para>
        /// </summary>
        public static string RiskTag(string risk) =>
            risk == HouseEventRisk.High ? "high risk"
            : risk == HouseEventRisk.Medium ? "some risk"
            : "low risk";

        /// <summary>The words on each competition minigame's controls.</summary>
        public const string HoldGripCaption = "Hold on  [hold Space]";
        public const string ReleaseGripCaption = "Let go  [release Space]";
        public const string TapTargetCaption = "Hit the target  [Space]";
        /// <summary>
        /// A memory card, named by what it shows once it is face up.
        ///
        /// <para>In words, not only in colour: this screen is the only place the board exists, so a
        /// player reading it aloud has no other way to know what they just turned over.</para>
        /// </summary>
        public static string CardCaption(int index, string face) =>
            "Card " + (index + 1) + (face == null ? "" : ": " + face);
        // Palette lives in UiTheme so the HUD and the 3D set stay in step; these aliases keep
        // the existing call sites unchanged.
        private static readonly Color Ink = UiTheme.Ink;
        private static readonly Color Surface = UiTheme.Surface;
        private static readonly Color Accent = UiTheme.Accent;
        private static readonly Color Paper = UiTheme.Paper;
        private EpisodeDirector director;
        private Canvas canvas;
        private TMP_FontAsset font;
        private RectTransform content;
        private TMP_Text prompt, challengeCaption;
        /// <summary>The interaction prompt's button, kept out of the Tab ring: E is its key.</summary>
        private Button interactButton;
        private Slider challengeMeter;
        private RectTransform modal;
        private ScrollRect modalScroll;
        /// <summary>The status line this render built: the live one, which a name lookup after a rebuild does not find first.</summary>
        private RectTransform statusRoot;
        private string preferredSelection, retainedImportPath = "";
        private string retainedSpeech = "", speechSession, speechSpeaker;
        /// <summary>The locked argument the speech editor was last filled from, so a draft the player cleared stays clear.</summary>
        private string speechSeededFor;
        private bool restoreSelection;
        /// <summary>
        /// True while the HUD hands the keyboard to a control on its own account - a panel opening
        /// on its first control, a rebuild or a closed overlay giving it back - so a control that
        /// answers being selected can tell that from the player's own move (<see cref="RestoreFocus"/>).
        /// </summary>
        private bool restoringFocus;
        /// <summary>
        /// The finalist choice's control the player last moved the keyboard to, by name: a rebuild
        /// lights that column again, and a panel's own opening focus lights none.
        /// </summary>
        private string litChoice;
        private GameObject lastSelection;
        public float FontScale { get; set; } = 1;
        /// <summary>Mirrors the director's accessibility preference; suppresses every HUD animation.</summary>
        public bool ReducedMotion { get; set; }
        // The canvas is rebuilt on every render, so motion is driven off genuine transitions
        // rather than off the rebuild itself.
        private bool modalWasOpen;
        private string lastStatusMessage;
        public bool IsTyping => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null;

        public readonly struct Option
        {
            public readonly string Id, Label;
            public Option(string id, string label) { Id = id; Label = label; }
        }

        public void Initialize(EpisodeDirector owner)
        {
            director = owner;
            // The mockups' face (VISUAL-TARGET.md §4). UiTheme.Font falls back to the TMP default,
            // so a clone without Resources/Fonts still draws every label.
            font = UiTheme.Font(UiTheme.Weight.Regular);
            var root = new GameObject("Gamesim Episode HUD", typeof(RectTransform), typeof(Canvas), typeof(FrameScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false); canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 70;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth,ReferenceHeight); scaler.matchWidthOrHeight = .5f;
        }

        /// <summary>
        /// The size the HUD is laid out at, whatever the text size: the larger-text preference grows
        /// rows, never the reference. A screen on a canvas of its own that has to stand clear of the
        /// HUD's chrome converts through this (the season report beside the rail, MOCKUP-PASS M5).
        /// </summary>
        public const float ReferenceWidth = 1600f, ReferenceHeight = 900f;

        /// <summary>
        /// Where the panel column starts: clear of the left gutter. The ceremony card insets
        /// against this too, so it lives here rather than as a literal in two places.
        ///
        /// <para>The gutter used to hold twelve faces at 184 wide, then a strip of unlabelled marks
        /// at 52. It holds the mockups' labelled rail now, which is wider than either because its
        /// rows carry words.</para>
        /// </summary>
        public const float LeftColumnX = 14f + IconRail.Width + 12f;

        /// <summary>
        /// Rebuilds the chrome, and the panel when <paramref name="open"/>. <paramref name="recovery"/>
        /// is a blocked save only: it builds the panel the recovery is made in and locks the travel.
        /// <paramref name="warning"/> tints the status line amber - a stopped house world, a save
        /// that failed - and changes nothing else.
        /// </summary>
        public void Begin(EpisodeState state, string message, bool recovery, bool open, bool warning = false)
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            // An offer's answer that had the keyboard keeps it on the same offer, read before its control is forgotten.
            preferredOffer = selected != null && selected.TryGetComponent<Button>(out var held) && offerControls.TryGetValue(held, out var heldOffer)
                ? (heldOffer.OfferId, heldOffer.Accept) : default;
            // So does a board card's own answer, a pitch's (ROLE-MOMENTS-PLAN R5): the same card's, not the first of that caption.
            preferredBoardAnswer = selected != null && selected.TryGetComponent<Button>(out var heldAnswer) && boardAnswers.TryGetValue(heldAnswer, out var answer)
                ? answer : default;
            offerControls.Clear();
            offerReadings.Clear();
            boardAnswers.Clear();
            offerRenderGeneration = checked(offerRenderGeneration + 1);
            offerRenderSession = state?.sessionId;
            offerRenderRevision = state?.revision ?? -1;
            offerRenderPhase = state != null ? state.phase : default;
            statusGuidanceVisible = !string.IsNullOrEmpty(message);
            statusNoticePriority = recovery || warning;
            // Whatever had the keyboard keeps it by name, chrome as well as panel. The HUD rebuilds
            // itself for reasons that have nothing to do with the player - a houseguest's body
            // finishing its assembly is one - and a rebuild that moved the focus off the control
            // someone was about to press lost the press with it.
            preferredSelection = selected != null && canvas != null && selected.transform.IsChildOf(canvas.transform)
                ? selected.name : null;
            // A panel that is closing fades out for a few frames instead of vanishing. The old
            // modal goes to a ghost canvas that owns no controls (HudFade strips them), so the
            // rebuild below can throw the rest away as it always has.
            if (modal != null && !open && !recovery) HudFade.Ghost(modal, canvas, ReducedMotion);
            // UI foley: a panel arriving or leaving says so. A rebuild of an open panel is neither.
            if (open && modal == null) Foley(HouseAudio.Cue.PanelOpen);
            else if (!open && modal != null && !recovery) Foley(HouseAudio.Cue.PanelClose);
            // A panel arriving has no finalist's column the player lit on it yet; a rebuild of an
            // open one keeps the one they did.
            if (!open || modal == null) litChoice = null;
            // Nor a page of the largest text's turned on it yet (EpisodeHud.LargestPages.cs).
            if (!open || modal == null) ForgetLargestPages();
            foreach (Transform child in canvas.transform) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            MarkChromeChanged();
            challengeMeter = null; challengeCaption = null;
            ClosePhoneDecision();
            if (director == null || !director.HasDiaryDecisionDraft) lastDiaryDraft = null;
            modal = null; modalScroll = null; lastSelection = null; restoreSelection = true;
            ForgetWayBack();
            fitToContent = false; pinnedAction = null; pinnedNoteHeight = 0f; pinnedExtra = 0f; contentCap = 0f; nearbyCard = null; nearbyBar = null; statusRoot = null;
            ForgetStrategyStage();
            activityLayout = ActivityLayout.Standard; relationshipRoot = null;
            ResetColumns(); columnsRow = mainColumn = sideColumn = null; sideCard = null;
            bandTitle = bandLine = null; bandGlyph = bandStroke = null;
            // The dial belongs to the panel that was just thrown away; a stale one would seat the
            // next screen's petals on a destroyed rectangle.
            dialRoot = null; dialSeat = null; conversationColumn = null; topicSeats = topicTaken = 0;
            tagUnder.Clear(); readingRows.Clear(); readingUnder.Clear();
            // So do a person picker and a row it asked to bring to the top (EpisodeHud.ConversationGroups.cs).
            picker = null; revealAtTop = null;
            // Brand and Objective used to be placed at hard-coded offsets, so Objective's -143
            // silently assumed Brand's exact height; growing either one overlapped them. Stacking
            // them in a column makes that impossible to get wrong.
            // The cast strip runs along the bottom of the frame, above the lower third. Every face
            // on screen at all times is what makes the rest of the HUD able to say "the replacement
            // nominee" and have that mean a person rather than a name.
            // A chip opens its houseguest's card (EpisodeDirector.PressCastChip), drawn over the strip.
            // At the endgame the strip's quote card is the jury's (MOCKUP-PASS M14), counted as the
            // pill and the objectives card count it.
            bool endgame = IsEndgame(state);
            CastRail.Build(canvas.transform, state, FontScale, font, Portrait, director.PressCastChip,
                director.FollowedId, endgame, endgame ? state.contestants.Where(IsJuror).ToList() : null);
            FollowChip(director.FollowedName);

            // The top bar: the brand, the week, the objective and the house's numbers,
            // as separate chips on one band - never a button among them. The
            // buttons that lived at its right-hand end are rows of the left rail now, which is
            // where every mockup puts navigation.
            TopShade();
            BrandCard(canvas.transform, state);
            WeekChip(state);
            if (!Compact) ObjectiveChip(state);
            HousePill(state);

            // The left gutter: the notebook's pages, the two places to go next and the notebook,
            // save and settings, as one list on one ground.
            LeftGutter(state, recovery);
            if (Compact) CompactObjective(state, recovery);

            // Settled before the column, which gives way to an open controls card (FoldColumn).
            if (open || Compact) helpExpanded = false;
            RightColumn(state);

            // Seven lines on the keyboard (the lead's ruling L14: the map, the notebook, your moves and
            // the follow keys joined the five), and the box grows with them: it is a fixed 258 wide and
            // the accessibility suite fails any copy that clips at any text size. Thirty-five
            // characters is the proven ceiling — a forty character line is what broke it — so the card
            // grows downward, by its lines at the size the text is drawn (ExpandedHelpHeight). It stays
            // in the lower right, well clear of the ceremony banner that must not overlap the chrome.
            BuildExplorationHelp();
            // Spans the viewport with margins instead of assuming a 1200px width, so the caption
            // still fits when the window is narrower than the reference resolution.
            // The lower third sits ABOVE the cast strip now rather than on the floor, and it no
            // longer runs the full width: the controls box occupies the same band at the right-hand
            // end, and fixed chrome may not overlap. It stops a gap short of it instead.
            // A lower third as wide as what it says, centred over the strip: the mockups leave the
            // band above the faces to the house, and a caption spanning 1255 units to say one line
            // was the widest thing in the frame. Never wider than the room between the controls on
            // either side, so the expanded help box still cannot reach it.
            var status = Chrome("Status",canvas.transform);
            statusRoot = status;
            var statusBounds = ((RectTransform)canvas.transform).rect;
            // Never narrower than a caption: on a run's first frame the canvas can still be the raw
            // screen, and at 640 wide the room between the gutters came to -2 - the toast was built
            // at a negative width and its line truncated away until the next render.
            float statusRoom = Mathf.Max(420f, (statusBounds.width > 0 ? statusBounds.width : 1600f) - 2f * HelpGutter);
            if (message != lastStatusMessage) { HudReveal.Play(status,ReducedMotion,10f); lastStatusMessage = message; }
            // Lower third: a coloured rule leads the caption, and turns amber on recovery so the
            // state of the save is legible at a glance rather than only in the wording.
            bool amber = recovery || warning;
            var rule = Panel("Caption rule",status,amber ? UiTheme.Warning : Accent,2);
            Anchor(rule,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(16,0),new Vector2(4,28*FontScale));
            rule.GetComponent<Image>().raycastTarget = false;
            var caption = FixedText(status,message,16,amber ? UiTheme.Warning : Paper,new Vector2(32,-9),new Vector2(1150,48));
            AutoSize(caption,12);
            float wanted = caption.GetPreferredValues(caption.text).x + 64f;
            float statusWidth = Mathf.Clamp(wanted, Mathf.Min(420f, statusRoom), statusRoom);
            Anchor(status,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,StatusBottom),new Vector2(statusWidth,StatusHeight*FontScale));
            Stretch(caption.rectTransform,32,6,20,6);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            ClickThrough(status);
            // Above the cast strip, in the band the docked panel also uses. They never share the
            // screen: the director clears the prompt outright while a panel is open, which is why
            // one band can carry both.
            var promptRoot = Chrome("Interaction prompt",canvas.transform); Anchor(promptRoot,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,PromptLift),new Vector2(425,PromptHeight));
            prompt = FixedText(promptRoot,"",21,Accent,new Vector2(14,-7),new Vector2(397,39)); prompt.alignment = TextAlignmentOptions.Center;
            // The muted line a prompt can carry under its words (MOCKUP-PASS M14): a label of its
            // own, so the prompt's words and the control's caption are what they always were. 22
            // tall: a 13 is a 16 at the larger text size, and the box has to be 1.3 times that.
            promptHint = FixedText(promptRoot,"",13,UiTheme.Muted,new Vector2(14,-46),new Vector2(397,22)); promptHint.alignment = TextAlignmentOptions.Center;
            promptHint.name = PromptHintName;
            promptHint.gameObject.SetActive(false);
            // The prompt is also the thing it prompts: a click on "E · Get up" gets up. Its words
            // change with what E would do, so the control carries a fixed caption of its own, and
            // the keyboard keeps the key rather than a stop in the Tab ring.
            var pressPrompt = promptRoot.gameObject.AddComponent<Button>();
            interactButton = pressPrompt;
            pressPrompt.targetGraphic = promptRoot.GetComponent<Image>();
            pressPrompt.navigation = new Navigation { mode = Navigation.Mode.None };
            pressPrompt.onClick.AddListener(() =>
            {
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == promptRoot.gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
                director.Interact();
            });
            var promptCaption = FixedText(promptRoot, InteractCaption, 12, Accent, Vector2.zero, new Vector2(10, 10));
            promptCaption.gameObject.SetActive(false);
            promptRoot.gameObject.SetActive(false);
            // The prompt as last asked for, as the Nearby card is below: a render between the
            // director's ticks left it down until the next one, so it blinked out for a frame on
            // every render, and the map's chips placed in that frame were placed without it - a
            // chip read under the prompt in a capture's frame (UI-UX-PASS-PLAN H0, the wave's first
            // full run). Never under the gate: opening a panel renders before the tick clears it.
            if (!string.IsNullOrEmpty(promptAsked) && director != null && !director.IsHouseUnderChrome)
                SetPrompt(promptAsked, promptHintAsked);
            // The line down under a ceremony's card that says the same beat (UI-UX-PASS-PLAN V0),
            // asked of the director now - the render a commit makes comes in the frame its card
            // begins, before the director's next tick says so - and before the Nearby card is put
            // back, which stands the line down by the same rule.
            SetStatusUnderCard(director != null && director.CeremonyCardAnnouncing);
            // The Nearby card and its bar as last asked for, now that the status line they stand
            // in for is built: a render between the director's ticks used to leave the new status
            // over the bar until the next tick, and a frame is what a capture photographs.
            ApplyNearby();
            ApplyStatusLine();
            content = null;
            if (!open && !recovery)
            {
                modalWasOpen = false;
                // A chip's card, last of the chrome so it draws over it: a houseguest's, or your moves.
                if (director.CastMenuFor != null) CastMenu(state, director.CastMenuFor);
                else if (director.EmoteMenuOpen) EmoteMenu(state);
                return;
            }
            // Low and wide, not centred (VISUAL-TARGET.md V2, mockup-04). The panel used to be a
            // 790x680 block in the middle of the screen, which covered 63% of the frame's height
            // and put the house - the thing every one of these decisions is about - behind it. The
            // mockups never do that: the set fills the frame and the decision is a wide, short card
            // low in it, above the cast strip. Docking it here costs nothing but a reflow and is
            // the single change that most affects how every screen reads.
            //
            // Every number here is in the canvas's own 1600x900 reference, not in pixels. A lift of
            // 170 clears the bottom chrome: the status band owns y 20..84 and the interaction prompt
            // y 107..159. 900 wide centres on x 350..1250, which stops short of the exploration
            // controls at x 1291 and is narrower on the right than the old centred panel was.
            modal = Chrome("Episode panel",canvas.transform); Anchor(modal,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,ModalLift),new Vector2(ModalWidth,ModalHeight));
            // Only on closed -> open. Re-renders of an already-open panel must not re-animate.
            if (!modalWasOpen) HudReveal.Play(modal,ReducedMotion);
            modalWasOpen = true;
            // The phase band. Fixed chrome rather than the first thing in the scroll, so the beat
            // the player is in stays on screen while they read past it — and coloured, because
            // "which part of the week is this" is the question every panel is answered against.
            // Built before the Close button so it sits behind it in the hierarchy.
            var band = PhaseBand(modal, state);
            // The panel's one way out (menu slice 2, the review's change 1): "Close" at the top right,
            // drawn by the shared helper so it looks and sits the same on every panel, with the key
            // it answers to as a hint beside the words, never in them. A page reached from another
            // page inside the panel adds its way back at the top left and takes the hint (WayBack).
            panelClose = WayOut.AddClose(modal,director.ClosePanels,FontScale,InputGlossary.BackKeyHint);
            // LiberationSans SDF is a static atlas without U+2191/U+2193, so the arrow glyphs
            // would render as tofu. Words also read better to a screen reader.
            // "Scroll for more" is said only of a panel that scrolls (FitStandardPanel).
            // In the device's words (U7); RewordPanelHint keeps it so as the panel fits and the device changes.
            panelScrolls = true;
            var controlHint = FixedText(modal,InputGlossary.PanelHint(padHints, true, PhoneDisplay.Active),15,UiTheme.Muted,new Vector2(24,-72),new Vector2(550,26));
            controlHint.name = PanelHintName;
            var scrollRoot = new GameObject("Episode scroll",typeof(RectTransform),typeof(ScrollRect)); scrollRoot.transform.SetParent(modal,false);
            var scrollRect = (RectTransform)scrollRoot.transform; Stretch(scrollRect,20,104,20,22);
            var viewport = Panel("Viewport",scrollRect,new Color(0,0,0,0)); Stretch(viewport,0,0,18,0); viewport.gameObject.AddComponent<RectMask2D>();
            content = new GameObject("Episode content",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(ContentSizeFitter)).GetComponent<RectTransform>(); content.SetParent(viewport,false);
            content.anchorMin = new Vector2(0,1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f,1); content.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>(); layout.padding = new RectOffset(8,8,6,18); layout.spacing = 12;
            layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = scrollRoot.GetComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false; scroll.vertical = true;
            scroll.scrollSensitivity = 30; scroll.movementType = ScrollRect.MovementType.Clamped;
            var track = Panel("Episode scrollbar",scrollRect,Surface);
            track.anchorMin = new Vector2(1,0); track.anchorMax = Vector2.one; track.pivot = new Vector2(1,.5f); track.sizeDelta = new Vector2(10,0);
            track.anchoredPosition = Vector2.zero;
            var handle = Panel("Scroll handle",track,Accent); Stretch(handle,0,0,0,0);
            var scrollbar = track.gameObject.AddComponent<Scrollbar>(); scrollbar.handleRect = handle; scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar; scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            modalScroll = scroll;
        }

        /// <summary>
        /// The docked panel's shape. Wide and short, sitting above the bottom chrome, so the set
        /// stays visible over it - the mockups draw every decision this way and the panel is the
        /// one piece of chrome big enough to hide the house on its own.
        /// </summary>
        private const float ModalWidth = 900f;
        private const float ModalHeight = 300f;
        /// <summary>
        /// The floor of the frame, in bands, from the bottom up.
        ///
        /// <para>The cast strip owns y 14..110 and runs the full width. Above it, sharing one band,
        /// are the status caption on the left and the controls box on the right. The panel and the
        /// proximity prompt start above both - they never share the screen with each other, because
        /// the director clears the prompt outright while a panel is open.</para>
        ///
        /// <para>It cost the panel twenty units of house. That is the price of having every face on
        /// screen while a decision is being made, and every decision is about one of those faces.</para>
        /// </summary>
        /// <remarks>
        /// Not a constant, because the strip is not a constant height: a chip scales with the
        /// player's text preference, so at the larger size the strip is 115 deep rather than 96 and
        /// a band reserved against the resting height is nineteen units short. That is exactly how
        /// this was found - the overlap test reported 'Status' sitting on 'Cast rail' by 5.18
        /// screen pixels, at larger text only.
        /// </remarks>
        private float StatusBottom => CastRail.Bottom + CastRail.Height * FontScale + 14f;
        private const float StatusHeight = 50f;
        /// <summary>The controls box shares the status band and owns the right-hand end of it.</summary>
        public float HelpBottom => StatusBottom;
        public const float HelpWidth = 285f;
        private const float HelpGutter = 24f + HelpWidth + 12f;
        private float ModalLift => PanelFloor(FontScale);
        /// <summary>The proximity prompt shares the panel's band; see <see cref="ModalLift"/>.</summary>
        private float PromptLift => ModalLift;

        public void PanelTitle(string title, string subtitle) { Heading(title); Paragraph(subtitle); }
        /// <summary>The caption a spectating player sees above everything else.</summary>
        public const string SpectatorCaption = "WATCHING AS A SPECTATOR";

        /// <summary>
        /// Standing notice that the player is out of the game and the season is continuing without
        /// them.
        ///
        /// <para>The mechanism for spectating already worked — an evicted player's input is gated
        /// and the season plays on — but nothing said so, so the controls simply stopped answering.
        /// That reads as a bug rather than an ending, which is the difference this repairs.</para>
        /// </summary>
        public void SpectatorNote(string detail)
        {
            // Only into an open panel: with none open there is no column, and the labels were made
            // with no parent and piled up. The frame carries the line then (the objectives card).
            if (content == null) return;
            FlowText(SpectatorCaption,18,UiTheme.Warning).gameObject.name = "Spectator banner";
            FlowText(detail,19,UiTheme.Muted);
        }

        public void Heading(string value) { Heading(value,Accent); }

        /// <summary>
        /// The body and heading sizes a panel's copy is set at. A docked panel reads as a card at
        /// 21 and 26; a conversation, a decision band or the diary's column is a HUD surface over
        /// the house, where those sizes read as a document someone left open (mockup-04, -08,
        /// -11, -12 all set their copy at 15 to 17).
        /// </summary>
        private bool CompactCopy => activityLayout == ActivityLayout.Conversation || activityLayout == ActivityLayout.Diary
            || activityLayout == ActivityLayout.Nominations || activityLayout == ActivityLayout.HouseEvent
            || activityLayout == ActivityLayout.Ballot || activityLayout == ActivityLayout.Settings
            || activityLayout == ActivityLayout.Competition;
        private int BodySize => CompactCopy ? 17 : 21;
        private int HeadingSize => CompactCopy ? 20 : 26;

        /// <summary>A heading in a given colour. The recap uses gold, as the reference build does.</summary>
        public void Heading(string value,Color colour)
        {
            var text = FlowText(value,HeadingSize,colour);
            // Headings take the semibold cut, the weight the mockups title every card in.
            var weight = UiTheme.Font(UiTheme.Weight.SemiBold);
            if (weight != null) text.font = weight;
        }

        /// <summary>Small letterspaced copy above a section, the reference build's eyebrow.</summary>
        public void Eyebrow(string value,Color colour)
        {
            var text = FlowText(value,15,colour);
            text.characterSpacing = 10f;
        }
        public void Paragraph(string value) { FlowText(value,BodySize,Paper); }

        /// <summary>
        /// A panel title fronted by the speaker's face.
        ///
        /// <para>The same information as <see cref="PanelTitle"/>, but a conversation is with a
        /// person and the cast rail has just taught the player which face that is. The face is bound
        /// rather than read once, the way the cast rail's are: a generated body's portrait is queued
        /// and lands a few frames later, and a header that asked once kept its no-portrait layout for
        /// as long as the conversation stayed open. Only a speaker the state does not know falls
        /// back to the plain title.</para>
        /// </summary>
        public void SpeakerTitle(string contestantId, string title, string subtitle)
        {
            SetActivityLayout(ActivityLayout.Conversation);
            SpeakerRow(contestantId, title, subtitle);
        }

        /// <summary>
        /// The speaker's face, name and subtitle, in whatever layout the panel already has: <see cref="SpeakerTitle"/>
        /// without the Conversation layout it sets, for a card that frames no two-shot (an ask's card,
        /// EpisodeHud.AskDialogue.cs). A speaker the state does not know gets the plain title.
        /// </summary>
        public void SpeakerRow(string contestantId, string title, string subtitle)
        {
            var state = director != null ? director.Snapshot : null;
            var speaker = state != null ? state.Find(contestantId) : null;
            if (speaker == null) { PanelTitle(title, subtitle); return; }
            var portrait = CharacterPortraits.Get(speaker);

            var row = new GameObject("Speaker",typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(content,false);
            float side = 64f * FontScale;
            row.gameObject.AddComponent<LayoutElement>().minHeight = side + 8f * FontScale;

            var frame = new GameObject("Speaker portrait",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
            frame.SetParent(row,false);
            frame.anchorMin = new Vector2(0,1); frame.anchorMax = new Vector2(0,1); frame.pivot = new Vector2(0,1);
            frame.anchoredPosition = new Vector2(4f,0f);
            frame.sizeDelta = new Vector2(side,side);
            var disc = frame.GetComponent<Image>();
            disc.sprite = UiTheme.Circle(); disc.type = Image.Type.Simple; disc.raycastTarget = false;
            // What shows while the face is still on its way: the cast rail's empty-seat ground,
            // not a white disc that reads as a rendering fault.
            disc.color = UiTheme.SurfaceRaised;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            var face = new GameObject("Face",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            face.rectTransform.SetParent(frame,false);
            face.rectTransform.anchorMin = Vector2.zero; face.rectTransform.anchorMax = Vector2.one;
            face.rectTransform.offsetMin = Vector2.zero; face.rectTransform.offsetMax = Vector2.zero;
            face.texture = portrait; face.raycastTarget = false;
            CharacterPortraits.Bind(face, speaker);

            float text = side + 16f * FontScale;
            float room = Mathf.Max(160f, ContentWidth() - text - 8f);
            var name = FixedText(row,title,22,UiTheme.Heading,new Vector2(text,-6f),new Vector2(room,30f * FontScale));
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            if (semibold != null) name.font = semibold;
            AutoSize(name,14);
            var line = FixedText(row,subtitle,15,UiTheme.Muted,new Vector2(text,-36f * FontScale),new Vector2(room,24f * FontScale));
            AutoSize(line,11);
        }

        /// <summary>The houseguest's second line after a Talk, drawn only when it is news.</summary>
        public const string FollowUpDialogueName = "NPC follow-up dialogue";

        /// <summary>
        /// What the houseguest says: a greeting, or their reply to what the player just did.
        ///
        /// <para>After time spent together the reply is two things, and they are said as two. The
        /// acknowledgement always; then where the houseguest stands now, but only when
        /// <paramref name="standingBefore"/> - the same sentence read from the state before the
        /// command - differs from it. Joined, that second sentence was the one the greeting had
        /// just ended on nearly every time, so the reply read as the greeting said twice; the one
        /// time it was news - the talk moved them - it was buried at the end of a line the player
        /// had learned to skim. Nothing here draws a roll or reads anything but committed state.</para>
        /// </summary>
        public void NpcDialogue(EpisodeState state, string npcId, EpisodeCommandKind? acceptedAction = null,
            string standingBefore = null)
        {
            var npc = state.Find(npcId) ?? (npcId == "maya" ? state.Find(ContentCatalog.MayaId) : null);
            if (npc == null) return;
            if (acceptedAction == EpisodeCommandKind.Talk && standingBefore != null)
            {
                string said = HouseDialogue.TalkAcknowledgement(state, npc.id);
                if (said.Length > 0)
                {
                    Speech("\"" + said + "\"", "NPC spoken dialogue", false);
                    string now = HouseDialogue.Response(state, npc.id);
                    if (!string.IsNullOrEmpty(now) && now != standingBefore)
                        Speech("\"" + now + "\"", FollowUpDialogueName, false);
                    return;
                }
            }
            string line = acceptedAction.HasValue
                ? HouseDialogue.Response(state, npc.id, acceptedAction.Value)
                : HouseDialogue.Greeting(state, npc.id);
            bool confided = acceptedAction == EpisodeCommandKind.ShareSecret || acceptedAction == EpisodeCommandKind.SpreadRumor;
            if (!string.IsNullOrEmpty(line)) Speech("\"" + line + "\"", "NPC spoken dialogue", confided);
        }

        /// <summary>
        /// A line somebody says, in a speech card: the pack's bubble - the whisper bubble for a
        /// confidence - with the words in italic inside it. The label keeps the name it is found
        /// by, and the card grows with what it holds, so a long reply wraps rather than clips.
        /// </summary>
        private TMP_Text Speech(string quoted, string name, bool whisper)
        {
            var card = new GameObject("Speech card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            card.SetParent(content, false);
            var ground = card.GetComponent<Image>();
            ground.raycastTarget = false;
            if (!UiTheme.PackSliced(ground, whisper ? PackArt.WhisperBubble : PackArt.SpeechBubble, 14f))
                UiTheme.Style(ground, UiTheme.SurfaceRaised, 12);
            var layout = card.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 12, 14);
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;

            var text = NewText(card, quoted, 17, Paper);
            text.gameObject.name = name;
            text.fontStyle = FontStyles.Italic;
            return text;
        }

        /// <summary>The width a line in the panel's column has, past its padding and scrollbar.</summary>
        private float ContentWidth()
        {
            // A screen's own column, while its rows are being laid in it (EpisodeHud.FreeTime.cs).
            if (contentWidthOverride > 0f) return contentWidthOverride;
            if (conversationColumn != null) return conversationColumn.sizeDelta.x - 14f - 10f - 18f - 16f;
            float width = modal != null ? modal.sizeDelta.x - 40f - 18f - 16f : 420f;
            return contentCap > 0f ? Mathf.Min(width, contentCap) : width;
        }

        /// <summary>
        /// The result of the exchange as a chip, the way the web build reports it.
        ///
        /// <para>A conversation that changes a number silently reads as flavour text. This is the
        /// committed difference in trust, not a predicted or nominal one — the engine scales every
        /// delta by the actor's social stat and rolls a separate reciprocal value, so the figure a
        /// design document would quote is routinely not the figure the save holds.</para>
        ///
        /// <para>Nothing is drawn when nothing moved. A chip reading "+0" would be worse than
        /// silence: it implies the action was wasted when it may have done something the notebook
        /// records elsewhere.</para>
        /// </summary>
        public void OutcomeChips(double trustDelta)
        {
            int rounded = Mathf.RoundToInt((float)trustDelta);

            var row = new GameObject("Outcome",typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(content,false);
            row.gameObject.AddComponent<LayoutElement>().minHeight = 30f * FontScale;

            // The outcome of a social action is a relationship moving, so it takes the relationship
            // colours rather than navigation blue - and a relationship NOT moving is still an outcome.
            // This used to return early when the delta rounded to zero, so an action that shifted
            // trust by under half a point, or not at all, drew nothing: the player spent one of six
            // actions for the week and the panel said nothing about what it bought. "No change" is
            // information; silence is not.
            var tint = rounded > 0 ? UiTheme.Allied : rounded < 0 ? UiTheme.Conflict : UiTheme.Muted;
            var chip = Panel("Trust chip",row,new Color(tint.r,tint.g,tint.b,.18f));
            Anchor(chip,new Vector2(0,1),new Vector2(0,1),new Vector2(4f,-1f),new Vector2(214f * FontScale,28f * FontScale));
            chip.GetComponent<Image>().raycastTarget = false;

            FixedText(chip,
                rounded == 0 ? "No change in trust"
                    : (rounded > 0 ? "+" : "") + rounded + (rounded > 0 ? " trust gained" : " trust lost"),
                15,tint,new Vector2(10f,-4f),new Vector2(194f * FontScale,20f * FontScale));
        }

        /// <summary>
        /// Adds the relationship graph to the current panel.
        ///
        /// <para>Placed above the list it summarises rather than instead of it. The graph answers
        /// "where do I stand" at a glance; the list still carries the exact numbers, and a player
        /// deciding a nomination wants both.</para>
        /// </summary>
        public void SocialGraphPanel(EpisodeState state)
        {
            if (content == null || state == null) return;
            SetActivityLayout(ActivityLayout.Reading);
            Canvas.ForceUpdateCanvases();
            relationshipRoot = RelationshipWeb.Build(content, state, FontScale, font, Portrait,
                id => director.ShowNotebookSection(EpisodeDirector.NotebookSection.Network), modalScroll.viewport.rect.height,
                modalScroll.viewport.rect.width, () => director.ShowNotebookSection(EpisodeDirector.NotebookSection.Alliances));
            // The graph is the notebook's entry view. Its explanatory heading belongs after the
            // complete graph instead of consuming the top of its only visible viewport.
            relationshipRoot.SetAsFirstSibling();
            // Its people open their profiles, from Relationships (menu slice 3, N6 ii).
            WireWebProfiles(relationshipRoot, state);
        }

        /// <summary>Adds the room-occupancy cards to the current panel.</summary>
        public void HouseMapPanel(System.Collections.Generic.IList<HouseMap.Room> rooms,
            System.Collections.Generic.IList<HouseMap.Occupant> unplaced = null, HouseMap.Filter filter = HouseMap.Filter.All)
        {
            if (content == null) return;
            WireRoomProfiles(HouseMap.Build(content, rooms, unplaced, filter, FontScale, font, ContentWidth()));
        }

        /// <summary>
        /// A read-only row fronted by a houseguest's face: who they are, and what they did.
        ///
        /// <para>Distinct from <see cref="Action(string,Texture,Action)"/>, which looks similar and
        /// is a button. A vote that has already been cast is a fact to read, and making it clickable
        /// would invite a player to try to change it.</para>
        /// </summary>
        public void PortraitRow(string contestantId, string heading, string body)
        {
            var portrait = Portrait(contestantId);
            var rect = Chrome("Voter", content);
            rect.GetComponent<Image>().raycastTarget = false;
            float height = (portrait != null ? 66f : 52f) * FontScale;
            rect.gameObject.AddComponent<LayoutElement>().minHeight = height;

            float textLeft = 14f;
            if (portrait != null)
            {
                float side = 46f * FontScale;
                var frame = new GameObject("Face", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                frame.SetParent(rect, false);
                frame.anchorMin = new Vector2(0, .5f); frame.anchorMax = new Vector2(0, .5f); frame.pivot = new Vector2(0, .5f);
                frame.anchoredPosition = new Vector2(10f, 0f);
                frame.sizeDelta = new Vector2(side, side);
                var disc = frame.GetComponent<Image>();
                disc.sprite = UiTheme.Circle(); disc.type = Image.Type.Simple; disc.raycastTarget = false;
                frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;

                var face = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                face.rectTransform.SetParent(frame, false);
                face.rectTransform.anchorMin = Vector2.zero; face.rectTransform.anchorMax = Vector2.one;
                face.rectTransform.offsetMin = Vector2.zero; face.rectTransform.offsetMax = Vector2.zero;
                face.texture = portrait; face.raycastTarget = false;
                textLeft = 10f + side + 12f;
            }

            FixedText(rect, heading, 19, Paper, new Vector2(textLeft, -8f * FontScale), new Vector2(560f * FontScale, 24f * FontScale));
            if (!string.IsNullOrEmpty(body))
                FixedText(rect, body, 15, UiTheme.Muted, new Vector2(textLeft, -32f * FontScale), new Vector2(560f * FontScale, 26f * FontScale));
        }

        private string pendingScroll;

        /// <summary>
        /// The live feed's card (V5): the second camera's picture and its caption, lower right
        /// above the exploration help, where the modal never reaches. Rebuilt with the rest of the
        /// chrome; the texture it shows is the director's and outlives every rebuild.
        /// </summary>
        private TMP_Text liveFeedCaption;
        private TMP_Text liveFeedHeading;
        private Image liveFeedDot;

        private TMP_Text liveFeedBadge;

        private float LiveFeedCard(Transform parent, float top)
        {
            // The feed's own 16:9 at the column's width, with a two-line caption under it.
            float pictureWidth = RightColumnWidth - 24f;
            float pictureHeight = Mathf.Round(pictureWidth * LiveFeed.Height / LiveFeed.Width);
            // 42 + the picture + 8 + 38: the column's fold reckons with the same (LiveFeedHeight).
            float height = LiveFeedHeight;
            var card = Chrome(EpisodeDirector.LiveFeedCardName, parent);
            Anchor(card, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-RightColumnInset, -top), new Vector2(RightColumnWidth, height));
            liveFeedHeading = CardHeading(card, "Live Feed", Paper);

            // The mockups' "● LIVE" at the heading's end: the dot and the word, in the red a
            // broadcast bug is. Paused, both go grey and the word says so.
            var dot = HudPrimitives.Disc("Live dot", card, UiTheme.Conflict);
            Anchor(dot, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-72f, -17f), new Vector2(8f, 8f));
            dot.GetComponent<Image>().raycastTarget = false;
            liveFeedDot = dot.GetComponent<Image>();
            // Wide enough for PAUSED, the longer of its two words.
            liveFeedBadge = FixedText(card, "LIVE", 12, UiTheme.Conflict, new Vector2(RightColumnWidth - 68f, -11f), new Vector2(56f, 20f));
            AutoSize(liveFeedBadge, 9);
            liveFeedBadge.alignment = TextAlignmentOptions.Left;
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            if (semibold != null) liveFeedBadge.font = semibold;

            // Rounded, as the mockups crop every picture: a masked frame rather than a border drawn
            // over square corners.
            var frame = Panel("Picture frame", card, Color.white, 8);
            Anchor(frame, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12f, -40f), new Vector2(pictureWidth, pictureHeight));
            frame.GetComponent<Image>().raycastTarget = false;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var picture = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            picture.transform.SetParent(frame, false);
            picture.texture = director.LiveFeedTexture;
            picture.raycastTarget = false;
            Stretch(picture.rectTransform, 0, 0, 0, 0);

            // The feeds' holding card (plan §5.1, 08:89): what the live feeds cut to while
            // production deals with something. Built hidden over the picture.
            liveFeedHolding = Panel(LiveFeedHoldingName, frame, new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, .96f), 0);
            Stretch(liveFeedHolding, 0, 0, 0, 0);
            liveFeedHolding.GetComponent<Image>().raycastTarget = false;
            HudPrimitives.Glyph("Holding mark", liveFeedHolding, "camera", UiTheme.Muted,
                new Vector2(pictureWidth * .5f - 14f, -pictureHeight * .5f + 30f), 28f);
            var holdingWords = FixedText(liveFeedHolding, LiveFeedHoldingCaption, 13, UiTheme.Paper,
                new Vector2(8f, -pictureHeight * .5f + 2f), new Vector2(pictureWidth - 16f, 40f));
            holdingWords.alignment = TextAlignmentOptions.Center;
            AutoSize(holdingWords, 10);
            liveFeedHolding.gameObject.SetActive(director.LiveFeedHolding);

            liveFeedCaption = FixedText(card, director.LiveFeedCaption, 13, Paper,
                new Vector2(14f, -(40f + pictureHeight + 8f)), new Vector2(RightColumnWidth - 28f, 34f));
            AutoSize(liveFeedCaption, 11);
            SetLiveFeedPaused(director.IsPanelOpen);
            return height;
        }

        /// <summary>The feed's caption changes with the house; the card is not rebuilt for it.</summary>
        public void SetLiveFeedCaption(string text)
        {
            if (liveFeedCaption != null) liveFeedCaption.text = text ?? "";
        }

        public void SetLiveFeedPaused(bool paused)
        {
            bool holding = liveFeedHolding != null && liveFeedHolding.gameObject.activeSelf;
            if (liveFeedBadge != null)
            {
                liveFeedBadge.text = holding ? "OFF AIR" : paused ? "PAUSED" : "LIVE";
                liveFeedBadge.color = paused || holding ? UiTheme.Muted : UiTheme.Conflict;
            }
            if (liveFeedDot != null) liveFeedDot.color = paused || holding ? UiTheme.Muted : UiTheme.Conflict;
        }

        /// <summary>The holding card's name and words, for the tests.</summary>
        public const string LiveFeedHoldingName = "Feeds holding card";
        public const string LiveFeedHoldingCaption = "The feeds will return shortly.";
        private RectTransform liveFeedHolding;

        /// <summary>Cuts the live feed to its holding card, or back to the house.</summary>
        public void SetLiveFeedHolding(bool holding)
        {
            if (liveFeedHolding == null || liveFeedHolding.gameObject.activeSelf == holding) return;
            liveFeedHolding.gameObject.SetActive(holding);
            SetLiveFeedPaused(director.IsPanelOpen);
        }

        /// <summary>The overview's side column (V5): who is where, one row a room, beside the labelled house.</summary>
        public const string OverviewColumnName = "Overview column";

        private void OverviewColumn(Transform parent, float top)
        {
            var rooms = director.WhoIsWhere();
            // Two lines a room, closer together when the live feed above leaves less than eight
            // full rows between it and the help card.
            var root = (RectTransform)canvas.transform;
            // With the briefing put away, its way back is a row at the foot of the list, out of the
            // rows' own space so the card still clears the help card.
            bool briefingRow = !Compact && director.IsOverview && !director.IsBriefing;
            float footer = briefingRow ? 44f : 0f;
            // The house's map, with the briefing put away, is a screen over the house: its one way out
            // is "Close" at this card's top right (menu slice 2), on a line of its own under the heading
            // - the card is too narrow for both on one line at the larger text sizes - and the rooms
            // start under it. Without the key hint, for the same reason; Escape and B close the map
            // as they always did. The briefing's own Close, with its hint, is on its sheet.
            bool closeHere = director.IsOverview && !director.IsBriefing;
            const float closeTop = 36f;
            float lead = closeHere ? WayOut.Height(FontScale) + 4f : 0f;
            float space = (root.rect.height > 0 ? root.rect.height : 900f) - top - 40f - footer - lead - (CastRail.Bottom + CastRail.Height + 64f);
            float rowHeight = rooms.Count > 0 ? Mathf.Clamp(space / rooms.Count, 38f, 44f) : 44f;
            var column = Chrome(OverviewColumnName, parent);
            Anchor(column, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-RightColumnInset, -top),
                new Vector2(RightColumnWidth, 40 + lead + rooms.Count * rowHeight + footer));
            CardHeading(column, "Who Is Where");
            if (closeHere)
            {
                var close = (RectTransform)WayOut.AddClose(column, director.EndOverview, FontScale).transform;
                close.anchoredPosition = new Vector2(close.anchoredPosition.x, -closeTop);
            }
            if (briefingRow)
                FixedButton(column, EpisodeDirector.ShowBriefingCaption, new Vector2(14f, -(40f + lead + rooms.Count * rowHeight)),
                    new Vector2(RightColumnWidth - 28f, 36f), () => director.ShowBriefing());
            for (int i = 0; i < rooms.Count; i++)
            {
                var room = rooms[i];
                float y = -(36 + lead + i * rowHeight);
                // The mark each room's chip wears on the map, so a row and its room read as one.
                HudPrimitives.Glyph("Room mark", column, RoomLabels.Glyph(room.Name), Accent, new Vector2(14, y - 1), 18);
                // "NOMINATION ROOM" wants 146 at 15; the count keeps a two-digit box at the end.
                var title = FixedText(column, RoomLabels.Title(room.Name), 15, Paper, new Vector2(40, y), new Vector2(RightColumnWidth - 88f, 20));
                AutoSize(title, 12);
                var count = FixedText(column, room.Occupants.Count.ToString(), 15, Accent, new Vector2(RightColumnWidth - 44f, y), new Vector2(28, 20));
                count.alignment = TextAlignmentOptions.Right;
                // Trimmed: a room holding the whole house is a line of eight names, and this row is
                // 192 px wide beside the room's mark, at a size that has nowhere left to shrink to.
                string who = room.Occupants.Count == 0 ? "empty"
                    : Excerpt(string.Join(", ", room.Occupants.Select(o => CharacterNames.FirstName(o.Name))), 30);
                FixedText(column, who, 13, UiTheme.Muted, new Vector2(40, y - 19), new Vector2(RightColumnWidth - 56f, 18));
            }
        }

        /// <summary>
        /// Names the most recent thing added to the panel, so the icon rail can scroll back to it.
        /// </summary>
        public void Mark(string sectionName)
        {
            if (sectionName == EpisodeDirector.NotebookSection.Network && relationshipRoot != null)
            { relationshipRoot.name = sectionName; return; }
            if (content == null || content.childCount == 0) return;
            content.GetChild(content.childCount - 1).gameObject.name = sectionName;
        }

        /// <summary>
        /// Asks for the panel to be scrolled to a named section once it has been rebuilt.
        ///
        /// <para>Deferred rather than immediate because a rail click re-renders the whole panel:
        /// scrolling now would move a ScrollRect that is about to be destroyed.</para>
        /// </summary>
        public void RequestScrollTo(string sectionName) => pendingScroll = sectionName;

        /// <summary>Applies a deferred scroll. Called once the panel's content is complete.</summary>
        public void ApplyPendingScroll()
        {
            if (string.IsNullOrEmpty(pendingScroll) || modalScroll == null) return;
            var target = pendingScroll;
            pendingScroll = null;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);

            var section = content.GetComponentsInChildren<RectTransform>(true)
                .FirstOrDefault(rect => rect.name == target);
            if (section == null) return;

            float travel = content.rect.height - modalScroll.viewport.rect.height;
            if (travel <= 1f) { modalScroll.verticalNormalizedPosition = 1f; return; }
            // Layout children do not all use a top pivot. Their anchored position may name the
            // centre of a tall graph, so measure the actual top in content coordinates instead.
            var sectionTop = content.InverseTransformPoint(section.TransformPoint(
                new Vector3(section.rect.center.x, section.rect.yMax, 0f)));
            float offset = content.rect.yMax - sectionTop.y;
            modalScroll.verticalNormalizedPosition =
                Mathf.Clamp01(1f - offset / travel);
        }

        /// <summary>
        /// The questioning's panel. <paramref name="after"/> draws the director's doors - the final
        /// case, the jury house - into the thin row of ways on, after Skip (MOCKUP-PASS M11).
        /// </summary>
        public void JuryQuestioning(EpisodeState state, Action after = null)
        {
            const string disclaimer = "Public questions and recorded answers. A response is not a guaranteed jury vote.";
            if (state.juryExchanges == null || state.juryQuestionIndex < 0 || state.juryQuestionIndex >= state.juryExchanges.Count)
            {
                Paragraph(disclaimer);
                Paragraph("The questions are complete. Continue to the final speeches.");
                Action(JuryContinueCaption,director.ContinueEpisode);
                after?.Invoke();
                return;
            }
            var exchange = state.juryExchanges[state.juryQuestionIndex];
            var questioner = state.Find(exchange.questionerId);
            var finalist = state.Find(exchange.finalistId);
            int questionCount = state.Active.Any(actor => actor.isPlayer)
                ? state.contestants.Count(actor => actor.status == ContestantStatus.Jury || actor.status == ContestantStatus.Evicted)
                : state.Active.Count();
            // "You ask", not "You asks": the default player is called "You".
            string asks = exchange.questionerId == state.playerId ? "You ask " + (finalist?.name ?? "the finalist")
                : exchange.finalistId == state.playerId ? (questioner?.name ?? "Juror") + " asks you"
                : (questioner?.name ?? "Juror") + " asks " + (finalist?.name ?? "Finalist");
            // The live layout (EpisodeHud.JuryLive.cs; ENDGAME-PLAN F5, MOCKUP-PASS M11): the asker's
            // card - the heading and the line above, word for word - and the question left, these
            // controls in the centre exactly as they were, the season's receipt right.
            JuryLive(state, exchange, questioner, finalist, state.juryQuestionIndex + 1, questionCount, asks, () =>
            {
                if (exchange.completed)
                {
                    if (!string.IsNullOrEmpty(exchange.answer))
                    {
                        Heading(finalist?.name ?? "Finalist");
                        FlowText(exchange.answer,21,Paper).gameObject.name = "Jury answer";
                    }
                    if (!string.IsNullOrEmpty(exchange.opponentAnswer))
                    {
                        var opponent = state.Active.FirstOrDefault(actor => actor.id != exchange.finalistId);
                        Heading(opponent?.name ?? "Other finalist");
                        FlowText(exchange.opponentAnswer,21,Paper).gameObject.name = "Other finalist answer";
                    }
                    Action(JuryContinueCaption,director.ContinueEpisode);
                }
                else if (exchange.questionerId == state.playerId)
                {
                    Paragraph("Choose the question you want to put to this finalist.");
                    foreach (var option in WebJuryQuestioning.GetJurorQuestionOptions(state.juryQuestionIndex))
                    {
                        string tone = option.tone;
                        Action(tone + " · " + option.text,() => director.AnswerJury(tone));
                    }
                }
                else if (exchange.finalistId == state.playerId && EpisodeEngine.FinaleOn(state))
                {
                    // A history question (ENDGAME-PLAN F5b): the five responses, one to a compact
                    // row under their eyebrow (MOCKUP-PASS M11).
                    ReceiptEyebrow("YOUR RESPONSE");
                    ResponseTiles(state, exchange);
                }
                else if (exchange.finalistId == state.playerId)
                {
                    Paragraph("Choose your answer. Only the committed response changes the record.");
                    Action("A · " + exchange.optionA,() => director.AnswerJury("A"));
                    Action("B · " + exchange.optionB,() => director.AnswerJury("B"));
                }
                else
                {
                    Paragraph("The finalists are ready to answer this question.");
                    Action(JuryContinueCaption,director.ContinueEpisode);
                }
            });
            // The hint, framed, with what to take care over while a choice is open and the line the
            // panel used to open with.
            string care = exchange.completed ? "" : exchange.finalistId == state.playerId ? "Choose your response carefully. "
                : exchange.questionerId == state.playerId ? "Choose your question carefully. " : "";
            JuryFooter(care + JuryHintWords + " " + disclaimer);
            var ways = BeginWaysOn();
            Action(JurySkipCaption,director.SkipQuestioning);
            after?.Invoke();
            EndWaysOn(ways);
        }

        public void FinalSpeech(EpisodeState state)
        {
            Paragraph("The finalists make their final case before the jury votes.");
            if (speechSession != state.sessionId || speechSpeaker != state.playerId)
            {
                speechSession = state.sessionId; speechSpeaker = state.playerId; retainedSpeech = ""; speechSeededFor = null;
            }
            // The locked final argument fills the editor once (ENDGAME-PLAN F4b): a draft already
            // there is the player's and stays, and one they clear is not filled again.
            var argument = state.finalArgument;
            string seed = argument == null ? null : argument.theme + "|" + string.Join("|", argument.momentRefs);
            if (seed != null && seed != speechSeededFor)
            {
                if (retainedSpeech.Length == 0) retainedSpeech = FinalArgument.Speech(state);
                speechSeededFor = seed;
            }
            foreach (var speech in state.finalSpeeches)
            {
                Heading(state.Find(speech.speakerId)?.name ?? "Finalist");
                Paragraph(string.IsNullOrWhiteSpace(speech.text) ? "No final speech was given." : speech.text);
            }
            bool playerFinalist = state.Find(state.playerId)?.status == ContestantStatus.Active;
            bool playerSpoke = state.finalSpeeches.Any(speech => speech.speakerId == state.playerId);
            if (!playerFinalist || playerSpoke)
            {
                retainedSpeech = "";
                Action(SpeechContinueCaption,director.ContinueEpisode);
                return;
            }
            Paragraph("Write your final speech, or skip it. Your speech becomes part of the saved record; no jury result is promised.");
            Paragraph("Up to 2,000 characters. Enter adds a line; Tab or Shift+Tab moves to another control.");
            var input = SpeechDraft("Final speech draft","What do you want the jury to remember about your game?",
                "Final speech character count", retainedSpeech, value => retainedSpeech = value);
            Action(SpeechSubmitCaption,() => director.SubmitSpeech(input.text));
            Action(SpeechSkipCaption,() => director.SubmitSpeech(""));
        }
        /// <summary>
        /// The speech editor: a retained multi-line draft with a character count.
        ///
        /// <para>Shared by the finale and by a nominee's speech from the block. The two are
        /// different speeches with different captions and different stakes, but the widget is the
        /// same one, and it carries behaviour worth having in one place — Tab moves focus rather
        /// than inserting a tab, and the draft survives a HUD rebuild, so a repaint cannot silently
        /// erase what someone was part way through writing.</para>
        /// </summary>
        private EpisodeSpeechInputField SpeechDraft(string panelName,string hintText,string counterName,
            string draft, Action<string> changed)
        {
            var rect = Panel(panelName,content,Surface);
            // TMP creates its selection caret and registers the text callbacks in OnEnable. Keep
            // the field inactive until its text and viewport exist, as a serialized field would.
            rect.gameObject.SetActive(false);
            var fieldLayout = rect.gameObject.AddComponent<LayoutElement>();
            fieldLayout.minHeight = fieldLayout.preferredHeight = 210 * FontScale;
            fieldLayout.flexibleHeight = 0f;
            var input = rect.gameObject.AddComponent<EpisodeSpeechInputField>();
            // TMP itself advertises the entire draft's preferred height at layout priority 1.
            // This bounded editor must outrank it; equal priorities take the larger height.
            fieldLayout.layoutPriority = input.layoutPriority + 1;
            var viewport = new GameObject("Speech text viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(rect, false); Stretch(viewport,14,12,14,12);
            var text = NewText(viewport,"",21,Paper); Stretch(text.rectTransform,0,0,0,0);
            text.alignment = TextAlignmentOptions.TopLeft;
            // The viewport clips the full text geometry. The HUD's usual Truncate mode drops
            // lines that TMP_InputField needs to calculate wheel movement and the caret position.
            text.overflowMode = TextOverflowModes.Overflow;
            var hint = NewText(viewport,hintText,21,UiTheme.Muted);
            Stretch(hint.rectTransform,0,0,0,0);
            input.textViewport = viewport; input.textComponent = text; input.placeholder = hint;
            input.characterLimit = 2000; input.lineType = TMP_InputField.LineType.MultiLineNewline;
            input.onValidateInput = (value,index,character) => character == '\t' ? '\0' : character;
            input.customCaretColor = true; input.caretColor = Accent;
            input.selectionColor = new Color(Accent.r,Accent.g,Accent.b,.3f);
            input.text = draft ?? "";
            var count = FlowText(input.text.Length + " / 2000 characters",17,Paper);
            count.gameObject.name = counterName;
            input.onValueChanged.AddListener(value =>
            {
                changed?.Invoke(value);
                if (count != null) count.text = value.Length + " / 2000 characters";
            });
            rect.gameObject.SetActive(true);
            return input;
        }

        /// <summary>
        /// A nominee's speech from the block, using the editor the finale uses. With
        /// <paramref name="prepared"/>, a third way after "Say nothing": the prepared speech a pad
        /// player gives without typing (PLAN A, A6).
        /// </summary>
        public void EvictionSpeech(string draft, Action<string> changed, Action deliver, Action skip, Action prepared = null)
        {
            Paragraph("Up to 2,000 characters. Enter adds a line; Tab or Shift+Tab moves to another control.");
            SpeechDraft(BlockSpeechDraftName,
                "What do you want the house to have heard before it votes?","Block speech character count", draft, changed);
            Action(EvictionSpeechCaption, deliver);
            Action(EvictionSpeechSkipCaption, skip);
            if (prepared != null) Action(PreparedSpeechCaption, prepared);
        }

        private TMP_Text FlowText(string value,int size,Color color)
        {
            var text = NewText(content,value,size,color); var element = text.gameObject.AddComponent<LayoutElement>(); element.minHeight = size * FontScale + 8;
            return text;
        }

        /// <summary>
        /// Where a category pill sits: at the end of a row, or along the foot of a card. A petal on
        /// the conversation dial is a card, and a pill hung off its right-hand edge would sit over
        /// the caption rather than beside it.
        /// </summary>
        public enum TagSeat { RowEnd, CardFoot, PastReading }

        /// <summary>
        /// Pins a small category pill to a control, the way the web build tags its action list.
        ///
        /// <para>It is drawn as a separate graphic rather than folded into the caption, because the
        /// caption is how tests and a screen reader identify the control — appending to it renamed
        /// every button and broke six tests that look one up by the words on it.</para>
        /// </summary>
        public void Tag(Button target,string text) => Tag(target,text,TagSeat.RowEnd);

        /// <inheritdoc cref="Tag(Button,string)"/>
        public void Tag(Button target,string text,TagSeat seat)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;
            if (dialRoot != null && target.transform.parent == dialRoot) { PetalTag(target, text); return; }
            // One of a person picker's people carries its tag on its foot (EpisodeHud.ConversationGroups.cs).
            if (PickerTag(target, text)) return;
            // A row carrying a trust reading has already spent its right-hand end on it: a tag
            // seated at the row's end sat on top of "Trust 9" (the Vent and rumour rows).
            if (seat == TagSeat.RowEnd && readingRows.ContainsKey(target)) seat = TagSeat.PastReading;
            var chip = Panel("Tag",target.transform,new Color(Accent.r,Accent.g,Accent.b,.16f));
            // Wide enough for what is in it. A row-end tag was a fixed 104, which was right while it
            // held one word and wrong the moment a deal row started carrying its stakes as well as
            // its odds: "high stakes - about even" wants about 176 and got 104, so it overlapped
            // itself and ran off the panel truncated mid-word. Nothing caught it - the accessibility
            // sweep that looks for clipped copy never reaches this panel - and it is plainly visible
            // in a captured frame. The ceiling stops a long tag eating the caption beside it.
            var size = seat == TagSeat.CardFoot
                ? new Vector2(130f * FontScale,20f * FontScale)
                : new Vector2(Mathf.Clamp(text.Length * 6.6f + 20f,104f,196f) * FontScale,22f * FontScale);
            if (seat == TagSeat.CardFoot)
                Anchor(chip,new Vector2(0,0),new Vector2(0,0),new Vector2(10f * FontScale,6f * FontScale),size);
            else
                // Clear of whatever already owns the row's right-hand end, which is not the same for
                // every row. A plain row spends it on the chevron Action() pins 18 wide at -16. An
                // annotated row spends it on the trust reading, the chevron it stands left of and,
                // when the two are allied, an ALLY tag - the reserve Annotate recorded for the row.
                // A tag anchored at -12 sat on top of all of them: invisible while it held one
                // short word, plainly wrong once it held stakes AND odds. isTextOverflowing cannot
                // see any of this, because nothing is clipped - the labels are simply in one place.
                Anchor(chip,new Vector2(1,.5f),new Vector2(1,.5f),new Vector2(-TagSeatX(target, seat),0f),size);
            chip.GetComponent<Image>().raycastTarget = false;
            var label = FixedText(chip,text,12,Accent,Vector2.zero,size);
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(6f,0f); label.rectTransform.offsetMax = new Vector2(-6f,0f);
            if (seat == TagSeat.CardFoot) return;
            // The caption stops short of the tag, and wraps rather than running under it. A row in
            // a wide panel never met its tag; in the conversation's column it ran straight under
            // it, "Talk game openly" behind "risky".
            var caption = target.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(text => text.transform.parent == target.transform && text.text == Localisation.Text(target.name));
            if (caption != null)
            {
                float clear = -chip.anchoredPosition.x + size.x + 8f;
                caption.enableAutoSizing = false;
                caption.textWrappingMode = TextWrappingModes.Normal;
                float left = caption.rectTransform.offsetMin.x;
                if (ContentWidth() - left - clear >= MinCaptionWidth * FontScale)
                {
                    caption.rectTransform.offsetMax = new Vector2(-clear, caption.rectTransform.offsetMax.y);
                    return;
                }
                // Beside the words there is no room for them: the tag goes under them instead. Its
                // reserve was fixed and the row's width was not, and a row fronted by a portrait,
                // with a trust reading and a long tag, left its caption 20 units - or less than
                // nothing - so the words stood one letter a line in a row grown 860 tall (playtest,
                // 2026-09-27). The caption keeps what the row's right-hand end already reserved.
                chip.anchorMin = chip.anchorMax = Vector2.zero; chip.pivot = Vector2.zero;
                float readingLift = readingUnder.TryGetValue(target, out float footerLift) ? footerLift : 0f;
                chip.anchoredPosition = new Vector2(left, readingLift + TagUnderInset * FontScale);
                float lift = size.y + 2f * TagUnderInset * FontScale;
                caption.rectTransform.offsetMin = new Vector2(left, caption.rectTransform.offsetMin.y + lift);
                var element = target.GetComponent<LayoutElement>();
                if (element != null)
                {
                    element.minHeight += lift;
                    tagUnder[element] = (tagUnder.TryGetValue(element, out float priorLift) ? priorLift : 0f) + lift;
                }
            }
        }

        /// <summary>How far in from a row's right edge a tag seats: past the chevron, or past the reading, the chevron and any ALLY tag on an annotated row.</summary>
        private float TagSeatX(Button target, TagSeat seat)
        {
            float rowEnd = 16f + 18f * FontScale + RowEndAir;
            return seat == TagSeat.PastReading && readingRows.TryGetValue(target, out float reserve) ? reserve + 2f : rowEnd;
        }

        /// <summary>The narrowest a row's caption may be left beside its tag, at the resting text size; narrower, the tag goes under it.</summary>
        public const float MinCaptionWidth = 200f;
        private const float TagUnderInset = 6f;
        /// <summary>The rows whose tag went under the caption, and the room it takes there; cleared with each rebuild.</summary>
        private readonly Dictionary<LayoutElement, float> tagUnder = new Dictionary<LayoutElement, float>();
        /// <summary>
        /// The rows <see cref="Annotate"/> gave a trust reading, and how much of each row's right-hand
        /// end the reading, the chevron and any ALLY tag take between them; cleared with each rebuild.
        /// </summary>
        private readonly Dictionary<Button, float> readingRows = new Dictionary<Button, float>();
        /// <summary>Conversation rows whose reading moved under the caption, and the vertical room it reserves.</summary>
        private readonly Dictionary<Button, float> readingUnder = new Dictionary<Button, float>();

        /// <summary>The name of the trust reading on an annotated row, so a test can find it beside the chevron.</summary>
        public const string TrustReadingName = "Trust reading";

        /// <summary>
        /// The words of an annotated row's trust reading. The number is the player's own feeling
        /// (<c>Score(player -> them)</c>), and the words say so: beside "Save Riley Johnson" a bare
        /// "Trust -4" read as a forecast of the save (UI-UX-PASS-PLAN T0, sweep row 25).
        /// </summary>
        public static string TrustReading(double trust) => "Your trust " + trust.ToString("0");

        /// <summary>The reading's box and the ALLY tag's beside it, at the resting text size, and the air between the row's end pieces.</summary>
        private const float TrustReadingWidth = 112f, AllyTagWidth = 48f, RowEndAir = 8f;

        /// <summary>A petal's category: a small badge seated on the disc's lower rim.</summary>
        private void PetalTag(Button petal, string text)
        {
            var size = new Vector2(60f * dialScale, 16f * dialScale);
            var chip = Panel("Tag", petal.transform, UiTheme.SurfaceRaised, 5);
            Anchor(chip, new Vector2(.5f, 0f), new Vector2(.5f, .5f), Vector2.zero, size);
            chip.GetComponent<Image>().raycastTarget = false;
            UiTheme.AddBorder(chip, 5, UiTheme.Edge(UiTheme.Emphasis.Resting));
            var label = FixedText(chip, text, 10, Accent, Vector2.zero, size);
            AutoSize(label, 8);
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(3f, 0f); label.rectTransform.offsetMax = new Vector2(-3f, 0f);
        }

        /// <summary>
        /// One of the modal's option cards (mockup-04, mockup-11): the glass ground, the cyan
        /// hairline, and a chevron at the end saying the row leads somewhere.
        ///
        /// <para>The chevron costs the caption 26 px of width, which is why it is only on the rows
        /// that have the width to give: a row fronted by a portrait already spends its right-hand
        /// end on the trust reading.</para>
        /// </summary>
        public Button Action(string caption,Action action) => ActionIn(content,caption,action);

        private Button ActionIn(Transform parent,string caption,Action action)
        {
            var rect = Chrome(caption,parent,UiTheme.Emphasis.Interactive); HudEmphasis.Promote(rect, UiTheme.Emphasis.Interactive);
            var element = rect.gameObject.AddComponent<LayoutElement>(); element.minHeight = 57 * FontScale;
            float mark = 18f * FontScale;
            var button = FinishButton(rect,caption,action,16f,16f + mark + 10f);
            HudPrimitives.Chevron(rect,UiTheme.Hairline,mark).anchoredPosition = new Vector2(-16f,0f);
            return button;
        }

        /// <summary>
        /// An action row fronted by a houseguest's portrait, as the nominee cards and the ballot
        /// draw one (mockup-08, mockup-10): the face in a ring, with the role badge the house has
        /// given them. Falls back to a plain row when the persona has no art.
        /// </summary>
        public Button Action(string caption,Texture portrait,Action action) => ActionIn(content,caption,portrait,action);

        private Button ActionIn(Transform parent,string caption,Texture portrait,Action action)
        {
            if (portrait == null) return ActionIn(parent,caption,action);
            var rect = Chrome(caption,parent,UiTheme.Emphasis.Interactive);
            HudEmphasis.Promote(rect, UiTheme.Emphasis.Interactive);
            rect.gameObject.AddComponent<LayoutElement>().minHeight = 68 * FontScale;
            var button = FinishButton(rect,caption,action,68f * FontScale);

            float side = 52f * FontScale;
            var rim = HudPrimitives.Portrait(rect,portrait,UiTheme.Outline,side,3f * FontScale,false);
            // Kept under the old name: this is the child every screen and test knows as the row's
            // face, and the change here is the frame around it, not what it is.
            rim.gameObject.name = "Portrait";
            rim.anchorMin = new Vector2(0,.5f); rim.anchorMax = new Vector2(0,.5f); rim.pivot = new Vector2(0,.5f);
            rim.anchoredPosition = new Vector2(8f,0f);
            return button;
        }

        public void ChoosePair(Option[] options,Action<string,string> commit,string commitCaption = "Commit nominations",
            Action<string,string> selectionChanged = null, string firstPicked = null, string secondPicked = null)
        {
            string first = options.Any(o => o.Id == firstPicked) ? firstPicked : null;
            string second = secondPicked != first && options.Any(o => o.Id == secondPicked) ? secondPicked : null;
            // Same framing the notebook uses, so a trust number is never mistaken for fact.
            Paragraph("Trust readings are your own perspective; another housemate may feel differently.");
            string Label(string id) => id == null ? "—" : Array.Find(options, o => o.Id == id).Label ?? "—";
            var selection = FlowText(first == null && second == null ? "Choose two houseguests below."
                : "Selected: " + Label(first) + " and " + Label(second),21,Accent);
            selection.gameObject.name = SelectedNomineesName;

            // The candidates as cards (mockup-09): a photo, the name, where the player stands with
            // them and the trust reading, in a grid as wide as the panel allows. A card is pressed
            // to pick and pressed again to put back; the pick lights the card in place - nothing is
            // rebuilt, so the control a test or the keyboard is holding stays the one it held.
            float cellWidth = NomineeCardWidth * FontScale, cellHeight = NomineeCardHeight * FontScale, spacing = 10f * FontScale;
            int columns = Mathf.Max(1, Mathf.FloorToInt((ContentWidth() + spacing) / (cellWidth + spacing)));
            int rows = Mathf.Max(1, Mathf.CeilToInt(options.Length / (float)columns));
            var grid = new GameObject(NomineeGridName, typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement)).GetComponent<RectTransform>();
            grid.SetParent(content,false);
            var layout = grid.GetComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(cellWidth,cellHeight);
            layout.spacing = new Vector2(spacing,spacing);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = columns;
            layout.childAlignment = TextAnchor.UpperLeft;
            var size = grid.GetComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = rows * cellHeight + (rows - 1) * spacing;

            var cards = new System.Collections.Generic.Dictionary<string, RectTransform>();
            foreach (var option in options)
            {
                var captured = option;
                var card = NomineeCard(grid, option, () =>
                {
                    if (first == captured.Id) first = null;
                    else if (second == captured.Id) second = null;
                    else if (first == null) first = captured.Id;
                    else second = captured.Id;
                    selection.text = "Selected: " + Label(first) + " and " + Label(second);
                    foreach (var pair in cards) MarkPicked(pair.Value, pair.Key == first || pair.Key == second);
                    selectionChanged?.Invoke(first,second);
                });
                cards[option.Id] = (RectTransform)card.transform;
            }
            foreach (var pair in cards) MarkPicked(pair.Value, pair.Key == first || pair.Key == second);
            Action(commitCaption,() => commit(first,second));
        }

        /// <summary>The candidate grid, so a test can find it the way it finds a named panel.</summary>
        public const string NomineeGridName = "Nominee grid";
        private const float NomineeCardWidth = 132f;
        private const float NomineeCardHeight = 184f;

        /// <summary>
        /// One candidate: the photo, the name, the standing the player has with them in the web's
        /// word and colour, and the trust reading as a bar and a number - the player's own record,
        /// nothing a houseguest thinks in return. The card is named, and captioned, by the name.
        /// </summary>
        private Button NomineeCard(RectTransform grid, Option option, Action press)
        {
            var rect = Chrome(option.Label, grid, UiTheme.Emphasis.Interactive);
            HudEmphasis.Promote(rect, UiTheme.Emphasis.Interactive);
            var button = Pressable(rect, press);
            // The pointer's tint only: the card the keyboard is on wears the accent edge and ring.
            var colours = button.colors;
            colours.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            button.colors = colours;

            var state = director != null ? director.Snapshot : null;
            var actor = state != null ? state.Find(option.Id) : null;
            float s = FontScale, width = NomineeCardWidth * s;

            var photo = HudPrimitives.RectPortrait(rect, "Photo", Portrait(option.Id), actor, new Vector2(width - 12f * s, 96f * s), 7);
            photo.anchorMin = photo.anchorMax = new Vector2(.5f, 1f);
            photo.pivot = new Vector2(.5f, 1f);
            photo.anchoredPosition = new Vector2(0f, -6f * s);
            // The week's role, as a pill on the photo's foot: the crown, the veto, the block.
            var role = state != null ? RoleOf(state, option.Id) : HudPrimitives.RoleMark.None;
            if (role != HudPrimitives.RoleMark.None)
            {
                var pill = Panel("Role", photo, role == HudPrimitives.RoleMark.Nominee ? UiTheme.Danger : UiTheme.Gold, 4);
                Anchor(pill, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 4f * s), new Vector2(46f * s, 15f * s));
                pill.GetComponent<Image>().raycastTarget = false;
                var word = FixedText(pill, role == HudPrimitives.RoleMark.HeadOfHousehold ? "HOH"
                    : role == HudPrimitives.RoleMark.VetoHolder ? "VETO" : "NOM", 10, UiTheme.Ink, Vector2.zero, pill.sizeDelta);
                word.alignment = TextAlignmentOptions.Center;
            }

            var name = NewText(rect, option.Label, 14, Paper);
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            if (semibold != null) name.font = semibold;
            name.alignment = TextAlignmentOptions.Top;
            AutoSize(name, 10);
            Anchor(name.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(0f, -106f * s), new Vector2(width - 10f * s, 34f * s));

            if (actor == null || state == null) return button;
            var kind = RelationshipWeb.KindOf(state, option.Id);
            var tint = kind == RelationshipWeb.Kind.Neutral ? UiTheme.Muted : RelationshipWeb.StandingColour(kind);
            var standing = FixedText(rect, RelationshipWeb.StandingWord(kind), 12, tint, new Vector2(8f * s, -142f * s), new Vector2(width - 16f * s, 16f * s));
            standing.alignment = TextAlignmentOptions.Center;
            double trust = state.Score(state.playerId, option.Id);
            var track = Panel("Trust track", rect, new Color(UiTheme.Outline.r, UiTheme.Outline.g, UiTheme.Outline.b, .55f), 2);
            Anchor(track, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12f * s, -161f * s), new Vector2(width - 24f * s, 4f * s));
            track.GetComponent<Image>().raycastTarget = false;
            float fill = Mathf.Clamp01((float)(trust + 100.0) / 200f);
            if (fill > 0f)
            {
                var bar = Panel("Trust fill", rect, trust > 5 ? UiTheme.Allied : trust < -5 ? UiTheme.Conflict : UiTheme.Muted, 2);
                Anchor(bar, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12f * s, -161f * s), new Vector2((width - 24f * s) * fill, 4f * s));
                bar.GetComponent<Image>().raycastTarget = false;
            }
            var reading = FixedText(rect, TrustReading(trust), 11, UiTheme.Muted, new Vector2(8f * s, -167f * s), new Vector2(width - 16f * s, 15f * s));
            reading.alignment = TextAlignmentOptions.Center;
            return button;
        }

        /// <summary>A picked card's edge is lit and it carries the pack's check; a put-back one is not.</summary>
        private static void MarkPicked(RectTransform card, bool picked)
        {
            if (card == null) return;
            HudEmphasis.Promote(card, picked ? UiTheme.Emphasis.Active : UiTheme.Emphasis.Interactive);
            var mark = card.Find("Picked");
            if (picked && mark == null)
            {
                var check = UiTheme.Pack(PackArt.BadgeSelected);
                var image = new GameObject("Picked", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.rectTransform.SetParent(card, false);
                Anchor(image.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-4f, -4f), new Vector2(26f, 26f));
                image.sprite = check != null ? check : UiTheme.Circle();
                image.color = check != null ? Color.white : UiTheme.Accent;
                image.preserveAspect = true; image.raycastTarget = false;
            }
            else if (!picked && mark != null)
            {
                mark.gameObject.SetActive(false);
                Destroy(mark.gameObject);
            }
        }

        /// <summary>
        /// An action row about a specific houseguest, fronted by their portrait. Callers pass the
        /// contestant id rather than a texture so portrait resolution stays in one place.
        /// </summary>
        public Button ActionFor(string contestantId,string caption,Action action)
        {
            // Inside a person picker the row is one of the picker's people (EpisodeHud.ConversationGroups.cs).
            if (PickerTakes(caption)) return PickerChoice(contestantId,caption,action);
            var button = Action(caption,Portrait(contestantId),action);
            Annotate(button,contestantId);
            return button;
        }

        /// <summary>
        /// Adds the player's own read of a houseguest to a decision row: their trust score and,
        /// when it applies, an alliance tag.
        ///
        /// Strictly bounded by what the character knows, matching the notebook: the score is
        /// <c>Score(player -> them)</c>, the player's own feeling, never theirs in return, and the
        /// alliance tag only covers alliances the player is actually in. Nothing here exposes
        /// NPC-to-NPC bonds, hidden blocs, or promises the player is not party to.
        /// </summary>
        private void Annotate(Button button,string contestantId)
        {
            var state = director != null ? director.Snapshot : null;
            if (state == null || string.IsNullOrEmpty(state.playerId)) return;
            if (contestantId == state.playerId || state.Find(contestantId) == null) return;

            double trust = state.Score(state.playerId, contestantId);
            bool allied = state.Allied(state.playerId, contestantId);
            var rect = (RectTransform)button.transform;
            float s = FontScale;
            // The reading stands left of the row's chevron where the row has one - the plain row a
            // houseguest without art gets, and every PairedActionFor row on such a copy. Both used
            // to sit at -16, and the chevron drew over the digit: "Trust -N" on "Save Riley Johnson
            // (HoH chooses replacement)" and "Trust 0" on "Propose a vote to keep Emma Brown"
            // (phase-veto, conversation-grouped-promise; UI-UX-PASS-PLAN T0). A row fronted by a
            // face has no chevron, and the reading keeps the end. The boxes are 1.3 times their type
            // at either text size: Inter draws nothing in a box under 1.21 of it, and the old 22 for
            // an 18 at the larger text was 1.22.
            var chevron = rect.Find("Chevron") as RectTransform;
            float readingRight = 16f + (chevron != null ? chevron.sizeDelta.x + RowEndAir : 0f);
            float allyWidth = AllyTagWidth * s;
            float box = Mathf.RoundToInt(15 * s) * 1.3f;
            // The reading as wide as its own words, never wider than the widest there could be
            // ("Your trust -100"): every row kept that widest, and beside a face and the ALLY tag a
            // long caption at the larger text was left 227 of the 240 its words need ("Propose a
            // vote to keep Jordan Taylor", a house of sixteen's campaign, the wave's UMA run).
            string words = TrustReading(trust);
            var reading = NewText(rect, words, 15,
                // The same set as the portrait ring and the ALLY tag below.
                trust > 5 ? UiTheme.Allied : trust < -5 ? UiTheme.Conflict : UiTheme.Muted);
            reading.name = TrustReadingName;
            reading.textWrappingMode = TextWrappingModes.NoWrap;
            float readingWidth = Mathf.Min(TrustReadingWidth * s, Mathf.Ceil(reading.GetPreferredValues(words).x) + 4f);
            float allyRight = readingRight + readingWidth + RowEndAir;
            float reserved = (allied ? allyRight + allyWidth : readingRight + readingWidth) + RowEndAir;

            // The card's face carries what the house has done to this person: the ring reads the
            // player's own standing with them, the badge reads the role the week has given them.
            // Both are decoration over facts the row already states in words - the trust chip below,
            // and the nomination or the veto in the panel's own copy.
            var rim = rect.Find("Portrait") as RectTransform;
            if (rim != null)
            {
                var ring = rim.GetComponent<Image>();
                if (ring != null)
                    // One fact, one set. This row states the player's standing with a houseguest
                    // three times - ring, ALLY tag, trust number - and the three used to disagree:
                    // the ring went cyan for trust while the number went blue and the tag went gold.
                    ring.color = allied || trust > 5 ? UiTheme.Allied
                        : trust < -5 ? UiTheme.Conflict : UiTheme.Muted;
                HudPrimitives.AddRoleMark(rim, RoleOf(state, contestantId), rim.sizeDelta.x * .82f);
            }

            // Keep a long caption from running underneath the chips.
            var caption = button.GetComponentInChildren<TMP_Text>();
            bool footer = activityLayout == ActivityLayout.Conversation && caption != null
                && ContentWidth() - caption.rectTransform.offsetMin.x - reserved < MinCaptionWidth * s;
            float captionReserve = footer ? readingRight + RowEndAir : reserved;
            if (caption != null)
                caption.rectTransform.offsetMax = new Vector2(-captionReserve, caption.rectTransform.offsetMax.y);
            if (footer)
            {
                // The trust reading and ALLY mark remain readable without taking the caption's
                // minimum width. A later tag takes a separate line above this same footer.
                float lift = box + 2f * TagUnderInset * s;
                readingUnder[button] = lift;
                caption.rectTransform.offsetMin += Vector2.up * lift;
                var element = button.GetComponent<LayoutElement>();
                if (element != null)
                {
                    element.minHeight += lift;
                    tagUnder[element] = (tagUnder.TryGetValue(element, out float priorLift) ? priorLift : 0f) + lift;
                }
            }
            var readingAnchor = new Vector2(1f, footer ? 0f : .5f);
            float readingY = footer ? TagUnderInset * s : 0f;

            if (allied)
            {
                var tag = NewText(rect,"ALLY",14,UiTheme.Allied);
                Anchor(tag.rectTransform,readingAnchor,readingAnchor,new Vector2(-allyRight,readingY),new Vector2(allyWidth,box));
                tag.alignment = TextAlignmentOptions.Right;
            }

            readingRows[button] = captionReserve;
            Anchor(reading.rectTransform,readingAnchor,readingAnchor,new Vector2(-readingRight,readingY),new Vector2(readingWidth,box));
            reading.alignment = TextAlignmentOptions.Right;
        }

        /// <summary>
        /// The badge a houseguest's face carries this week: the block, the crown, or the veto.
        /// Read from committed state, never from a projection.
        /// </summary>
        private static HudPrimitives.RoleMark RoleOf(EpisodeState state, string contestantId)
        {
            if (state == null || string.IsNullOrEmpty(contestantId)) return HudPrimitives.RoleMark.None;
            if (contestantId == state.hohId) return HudPrimitives.RoleMark.HeadOfHousehold;
            if (contestantId == state.vetoHolderId) return HudPrimitives.RoleMark.VetoHolder;
            if (state.nominees != null && state.nominees.Contains(contestantId)) return HudPrimitives.RoleMark.Nominee;
            return HudPrimitives.RoleMark.None;
        }

        /// <summary>
        /// Resolves a houseguest's portrait through the same persona mapping the in-world model
        /// uses. Returns null when the cast or the art is unavailable, and the row degrades to text.
        /// </summary>
        private Texture Portrait(string contestantId)
        {
            var state = director != null ? director.Snapshot : null;
            var contestant = state != null ? state.Find(contestantId) : null;
            if (contestant == null) return null;

            return CharacterPortraits.Get(contestant);
        }

        public void PathInput(string placeholder,Action<string> submit)
        {
            var rect = Panel("Import path",content,Surface); var element = rect.gameObject.AddComponent<LayoutElement>(); element.minHeight = 58;
            var input = rect.gameObject.AddComponent<EpisodeTextField>(); var text = NewText(rect,"",19,Paper); Stretch(text.rectTransform,14,9,14,9);
            var hint = NewText(rect,placeholder,19,UiTheme.Muted); Stretch(hint.rectTransform,14,9,14,9);
            input.textComponent = text; input.placeholder = hint; input.characterLimit = 1024; input.lineType = TMP_InputField.LineType.SingleLine;
            input.text = retainedImportPath;
            input.onValueChanged.AddListener(value => retainedImportPath = value);
            Action("Archive and import this file",() => submit(input.text));
        }

        /// <summary>
        /// A labelled progress bar: the caption on the left, the remaining count on the right, and
        /// a filled track under both.
        ///
        /// <para>The web build shows the action budget this way — a number you can see draining
        /// rather than a sentence you have to read and subtract. The count is stated in the caption
        /// as well as drawn, because a bar on its own is not something a screen reader can report.
        /// </para>
        /// </summary>
        public void Meter(string caption, int remaining, int total, Color tint)
        {
            int held = Mathf.Clamp(remaining, 0, Mathf.Max(1, total));
            var rect = Panel("Meter", content, Surface);
            rect.gameObject.AddComponent<LayoutElement>().minHeight = Mathf.RoundToInt(58 * FontScale);

            FixedText(rect, caption, 16, Paper, new Vector2(16, -10), new Vector2(360, 22));
            var countText = FixedText(rect, held + " of " + total, 16, tint, new Vector2(-16, -10), new Vector2(160, 22));
            countText.alignment = TextAlignmentOptions.Right;
            var countRect = countText.rectTransform;
            countRect.anchorMin = new Vector2(1, 1); countRect.anchorMax = new Vector2(1, 1); countRect.pivot = new Vector2(1, 1);

            var track = Panel("Track", rect, new Color(UiTheme.Outline.r, UiTheme.Outline.g, UiTheme.Outline.b, .55f), 3);
            track.anchorMin = new Vector2(0, 0); track.anchorMax = new Vector2(1, 0); track.pivot = new Vector2(.5f, 0);
            track.offsetMin = new Vector2(16, 14); track.offsetMax = new Vector2(-16, 22);
            track.GetComponent<Image>().raycastTarget = false;

            // The fill travels from where this meter was last drawn to where it is now, so a
            // budget that just spent an action is seen draining. The last value survives the
            // rebuild by caption; a meter seen for the first time is drawn where it is.
            float target = total <= 0 ? 0f : (float)held / total;
            float shown = meterShown.TryGetValue(caption, out var previous) ? previous : target;
            meterShown[caption] = target;
            var fill = Panel("Fill", track, tint, 3);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(target, 1f);
            fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().raycastTarget = false;
            if (!ReducedMotion && Mathf.Abs(shown - target) > 0.001f) fill.gameObject.AddComponent<HudFill>().Play(shown, target);
        }
        private readonly Dictionary<string, float> meterShown = new Dictionary<string, float>();

        /// <summary>
        /// A literal whole-percent control; left/right adjust it, up/down leave it in the panel's focus
        /// ring. <paramref name="changed"/> hears every value as it moves. <paramref name="settled"/>,
        /// when given, hears a value once it is chosen: at once for a key, a pad or a value set in code,
        /// and for a pointer drag only once it is let go - so what is kept is written once a drag, not
        /// once a percent (PR-10).
        /// </summary>
        public Slider VolumeSlider(string caption, int percent, Color tint, Action<int> changed, Action<int> settled = null)
        {
            var row = Panel(caption + " slider", content, Surface);
            // Before the slider, so it hears a press before the slider moves on it: the jump a click
            // makes is part of the drag, not a value of its own.
            var drag = settled != null ? row.gameObject.AddComponent<SliderSettle>() : null;
            row.gameObject.AddComponent<LayoutElement>().minHeight = Mathf.RoundToInt(78 * FontScale);
            var label = NewText(row, caption, 16, Paper);
            var count = NewText(row, SoundPictures.Clamp(percent) + "%", 16, tint);
            float top = 10 * FontScale, line = 24 * FontScale;
            label.rectTransform.anchorMin = new Vector2(0, 1); label.rectTransform.anchorMax = new Vector2(1, 1);
            label.rectTransform.offsetMin = new Vector2(16, -top - line); label.rectTransform.offsetMax = new Vector2(-100 * FontScale, -top);
            count.alignment = TextAlignmentOptions.Right;
            count.rectTransform.anchorMin = new Vector2(1, 1); count.rectTransform.anchorMax = new Vector2(1, 1);
            count.rectTransform.pivot = new Vector2(1, 1);
            count.rectTransform.anchoredPosition = new Vector2(-16, -top - line / 2);
            count.rectTransform.sizeDelta = new Vector2(80 * FontScale, line);

            var track = Panel("Track", row, UiTheme.Outline, 3);
            track.anchorMin = new Vector2(0, 0); track.anchorMax = new Vector2(1, 0);
            track.offsetMin = new Vector2(28, 22 * FontScale); track.offsetMax = new Vector2(-28, 30 * FontScale);
            track.GetComponent<Image>().raycastTarget = false;
            var fill = Panel("Fill", track, tint, 3);
            Stretch(fill, 0, 0, 0, 0); fill.GetComponent<Image>().raycastTarget = false;
            var handles = new GameObject("Handle area", typeof(RectTransform)).GetComponent<RectTransform>();
            handles.SetParent(row, false);
            handles.anchorMin = new Vector2(0, 0); handles.anchorMax = new Vector2(1, 0);
            handles.offsetMin = new Vector2(28, 12 * FontScale); handles.offsetMax = new Vector2(-28, 40 * FontScale);
            var handle = Panel("Handle", handles, Paper);
            handle.sizeDelta = new Vector2(24 * FontScale, 0);
            var slider = row.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle.GetComponent<Image>(); slider.handleRect = handle; slider.fillRect = fill;
            slider.direction = Slider.Direction.LeftToRight; slider.minValue = 0; slider.maxValue = 100; slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(SoundPictures.Clamp(percent));
            if (drag != null) drag.Settled = () => settled(Mathf.RoundToInt(slider.value));
            slider.onValueChanged.AddListener(value =>
            {
                int held = Mathf.RoundToInt(value);
                count.text = held + "%";
                changed?.Invoke(held);
                if (drag == null) return;
                if (drag.Dragging) drag.Pending = true;
                else settled(held);
            });
            return slider;
        }

        public const string FollowChipName = "Follow chip";

        private HouseAudio foley;
        /// <summary>The director's audio, for the HUD's own sounds; found once, absent in a bare test.</summary>
        private void Foley(HouseAudio.Cue cue)
        {
            if (foley == null && director != null) foley = director.GetComponent<HouseAudio>();
            if (foley != null) foley.PlayCue(cue);
        }

        /// <summary>
        /// The chip under the house pill naming who the camera is following, and how to stop.
        /// Rebuilt with the chrome, and redrawn on its own when the subject changes between
        /// renders - a click on a body changes the camera without changing the episode.
        /// </summary>
        public void ShowFollowing(string name)
        {
            if (canvas == null) return;
            // Every chip, not the first one found. Destroy is deferred to the end of the frame, so a
            // rebuild in the same frame leaves an old chip still parented and still named: taking one
            // of the two away left the other on screen naming a houseguest nobody was following.
            foreach (var child in canvas.transform.Cast<Transform>().Where(t => t.name == FollowChipName).ToArray())
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            FollowChip(name);
            MarkChromeChanged();
        }

        private void FollowChip(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            var chip = Chrome(FollowChipName, canvas.transform);
            Anchor(chip, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -78), new Vector2(FollowChipWidth, 34));
            var text = FixedText(chip, FollowChipWords(name), 13, UiTheme.Accent,
                new Vector2(12, -8), new Vector2(FollowChipWidth - 24f, 20));
            text.alignment = TextAlignmentOptions.Center;
            ClickThrough(chip);
            followChipText = text;
            followChipName = name;
            FitFollowChip();
        }

        /// <summary>The follow chip's width as it always was, which it keeps whenever its words fit.</summary>
        private const float FollowChipWidth = 360f;
        /// <summary>The widest the chip grows for a long name with the pad's longer keys; past it the words shrink to fit.</summary>
        private const float FollowChipWidest = 520f;

        /// <summary>The newest follow chip's words and whom they name, so a device change rewords it in place.</summary>
        private TMP_Text followChipText;
        private string followChipName;

        /// <summary>"FOLLOWING · MAYA   F recenter · ]/[ follow", the keys in the device last used (InputGlossary.FollowHint).</summary>
        private string FollowChipWords(string name) => "FOLLOWING · " + name.ToUpperInvariant() + "   " + InputGlossary.FollowHint(padHints);

        /// <summary>The follow chip in the device last used, reworded in place and widened as its words need (RewordPanelHint).</summary>
        private void RewordFollowChip()
        {
            if (followChipText == null || string.IsNullOrEmpty(followChipName)) return;
            string said = Localisation.Text(FollowChipWords(followChipName));
            if (followChipText.text == said) return;
            followChipText.text = said;
            FitFollowChip();
        }

        /// <summary>
        /// Widens the chip, centred where it stands, to hold its words on one line at the size they
        /// are drawn: never narrower than it always was, never wider than <see cref="FollowChipWidest"/>.
        /// </summary>
        private void FitFollowChip()
        {
            if (followChipText == null) return;
            var chip = followChipText.rectTransform.parent as RectTransform;
            if (chip == null) return;
            float needed = followChipText.GetPreferredValues(followChipText.text, float.PositiveInfinity, 20f).x + 24f + 8f;
            float width = Mathf.Clamp(needed, FollowChipWidth, FollowChipWidest);
            if (Mathf.Abs(chip.sizeDelta.x - width) > .5f) chip.sizeDelta = new Vector2(width, chip.sizeDelta.y);
            var words = followChipText.rectTransform;
            if (Mathf.Abs(words.sizeDelta.x - (width - 24f)) > .5f) words.sizeDelta = new Vector2(width - 24f, words.sizeDelta.y);
        }

        public void ChallengeMeter()
        {
            var rect = Panel("Precision meter",content,Surface); rect.gameObject.AddComponent<LayoutElement>().minHeight = 58;
            challengeMeter = rect.gameObject.AddComponent<Slider>(); challengeMeter.interactable = false; challengeMeter.minValue = 0; challengeMeter.maxValue = 1;
            var target = Panel("Center target",rect,new Color(.28f,.6f,.47f)); Anchor(target,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(90,48));
            var slideArea = new GameObject("Handle area",typeof(RectTransform)).GetComponent<RectTransform>(); slideArea.SetParent(rect,false); Stretch(slideArea,10,6,10,6);
            var handle = Panel("Marker",slideArea,Accent); handle.sizeDelta = new Vector2(12,0); challengeMeter.handleRect = handle;
            challengeCaption = FlowText("Attempt 1 of 3",21,Accent);
        }
        public void SetChallenge(float value,int hits)
        { if(challengeMeter!=null) challengeMeter.value=value; if(challengeCaption!=null) challengeCaption.text="Attempt " + (hits+1) + " of 3 · Aim for the center"; }
        public void SetPrompt(string value) => SetPrompt(value, null);

        /// <summary>
        /// The prompt's words, and a muted line under them when there is a <paramref name="hint"/>.
        /// The box grows upward to hold the line - its foot stays on the band it shares with the
        /// docked panel - and back when the line goes. Called every frame, so nothing is touched
        /// that has not changed.
        /// </summary>
        public void SetPrompt(string value, string hint)
        {
            promptAsked = value; promptHintAsked = hint;
            if (prompt == null) return;
            prompt.text = Localisation.Text(value);
            var root = (RectTransform)prompt.transform.parent;
            bool shown = !string.IsNullOrEmpty(value);
            if (root.gameObject.activeSelf != shown) { root.gameObject.SetActive(shown); MarkChromeChanged(); }
            if (promptHint == null) return;
            bool hinted = !string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(hint);
            if (hinted)
            {
                string words = Localisation.Text(hint);
                if (promptHint.text != words) promptHint.text = words;
            }
            if (promptHint.gameObject.activeSelf == hinted) return;
            promptHint.gameObject.SetActive(hinted);
            root.sizeDelta = new Vector2(root.sizeDelta.x, hinted ? PromptHintedHeight : PromptHeight);
        }

        /// <summary>The Talk prompt's line at the Final 3 (MOCKUP-PASS M14, mockup 60): what a conversation there is for.</summary>
        public const string TalkHint = "Talk, strategize, or spend time together.";
        /// <summary>The prompt's hint line, so a test can find it.</summary>
        public const string PromptHintName = "Prompt hint";
        private TMP_Text promptHint;
        /// <summary>What the director last asked the prompt to say, for a render to put back (Begin).</summary>
        private string promptAsked, promptHintAsked;
        /// <summary>The prompt's height, and its height with a hint line under its words: the line's 22 and the same 6 of air under it.</summary>
        private const float PromptHeight = 52f, PromptHintedHeight = 74f;
        public void SetVisible(bool value)
        {
            if (canvas != null) canvas.gameObject.SetActive(value);
            SyncPhoneDecisionVisibility();
            MarkChromeChanged();
        }
        public bool IsVisible => canvas != null && canvas.gameObject.activeSelf;

        /// <summary>
        /// Steps the HUD aside for a cinematic - the opening's titles, reveals and introductions -
        /// without switching it off. Only its alpha and its raycasts: an inactive canvas stops the
        /// keyboard ring the opening's own controls are on, and a group made non-interactable bakes
        /// the disabled tint into every control under it for good.
        ///
        /// <para>Shown again, it stays out of reach unless <paramref name="interactive"/>: the tour
        /// points at the HUD while the opening still owns the house, and a panel opened from it
        /// would run underneath the opening.</para>
        public void SetCinematic(bool on, bool interactive = false)
        {
            if (canvas == null) return;
            var group = canvas.GetComponent<CanvasGroup>();
            if (group == null) group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.alpha = on ? 0f : 1f;
            group.blocksRaycasts = !on && interactive;
            IsCinematic = on;
            SyncPhoneDecisionVisibility();
            MarkChromeChanged();
        }

        /// <summary>Whether the HUD is stepped aside for a cinematic.</summary>
        public bool IsCinematic { get; private set; }

        private bool revealHold, heldRaycasts = true;
        private float heldAlpha = 1f;

        /// <summary>
        /// Steps the chrome aside for a ceremony reveal and puts it back as it was. The status line,
        /// the house panel and the cast strip are drawn from the committed result, so while a key
        /// ceremony or a live eviction counts towards it they named the outcome first.
        /// </summary>
        public void HoldForReveal(bool on)
        {
            if (canvas == null || on == revealHold) return;
            var group = canvas.GetComponent<CanvasGroup>();
            if (group == null) group = canvas.gameObject.AddComponent<CanvasGroup>();
            revealHold = on;
            if (on)
            {
                heldAlpha = group.alpha; heldRaycasts = group.blocksRaycasts;
                group.alpha = 0f; group.blocksRaycasts = false;
            }
            else { group.alpha = heldAlpha; group.blocksRaycasts = heldRaycasts; }
            SyncPhoneDecisionVisibility();
            MarkChromeChanged();
        }

        /// <summary>Whether the chrome is stepped aside for a ceremony reveal.</summary>
        public bool IsHeldForReveal => revealHold;

        /// <summary>The interaction prompt's fixed caption, beside the words that change with what E would do.</summary>
        public const string InteractCaption = "Interact [E]";

        /// <summary>
        /// Whether a piece of the HUD's chrome stands over this screen point. Whatever the house
        /// draws there is behind it: seen through a gap at best, and - where the chrome takes no
        /// click - clickable without being seen. Containers the size of the frame are not chrome.
        /// </summary>
        public bool Covers(Vector2 screen)
        {
            GatherChrome();
            for (int i = 0; i < chromeRects.Count; i++)
                if (chromeRects[i].Contains(screen)) return true;
            return false;
        }

        /// <summary>
        /// Whether a piece of the chrome stands over any of a screen rect, in pixels: an icon over a
        /// room with the name under it, a room's chip on the map, an endgame name chip. Half under a
        /// card, a name reads as another name, so the house asks about the whole of a thing, not the
        /// point it hangs from. With <paramref name="containers"/>, a panel the size of the frame
        /// counts too. The shade under the top bar counts, as it always has for the icons.
        /// </summary>
        public bool CoversAny(Rect box, bool containers = false)
        {
            GatherChrome();
            for (int i = 0; i < chromeRects.Count; i++)
                if (chromeRects[i].Overlaps(box)) return true;
            if (containers)
                for (int i = 0; i < chromeContainers.Count; i++)
                    if (chromeContainers[i].Overlaps(box)) return true;
            return false;
        }

        /// <summary>
        /// Whether the chrome covers a houseguest's name plate, in pixels: every piece and every
        /// panel, however much of the frame it takes - a plate behind the notebook's glass is behind
        /// glass - but two. The shade under the top bar is a gradient fading to nothing, and
        /// mockup-12 hangs the name of the one you are talking to just under the bar. And a
        /// conversation's stage is a scrim the pair are seen through, not a card: there a plate
        /// stands clear of the conversation's column and its dial instead (UI-UX-PASS-PLAN H0).
        /// </summary>
        public bool CoversPlate(Rect box)
        {
            GatherChrome();
            for (int i = 0; i < plateChrome.Count; i++)
                if (plateChrome[i].Overlaps(box)) return true;
            return false;
        }

        /// <summary>
        /// The screen rects of the chrome on screen now, into <paramref name="into"/>, for a piece on
        /// a canvas of its own to stand clear of (the staged ceremonies' skip chip, while the chrome
        /// is back for a walk out). None while the HUD is off, held for a reveal or stepped aside for
        /// a cinematic: nothing of it is drawn then. Containers the size of the frame are not
        /// chrome, as <see cref="Covers"/> has it, and a rebuild's old copies are inactive.
        /// </summary>
        public void ChromeOnScreen(List<Rect> into)
        {
            into.Clear();
            GatherChrome();
            into.AddRange(chromeRects);
        }

        /// <summary><see cref="GatherChrome"/>'s corners, asked for on every frame something stands clear of the chrome. Reused.</summary>
        private readonly Vector3[] chromeCorners = new Vector3[4];

        /// <summary>
        /// The chrome's screen rects this frame: the pieces, the containers the size of the frame
        /// apart from them, and what a name plate stands clear of (<see cref="CoversPlate"/>).
        /// </summary>
        private readonly List<Rect> chromeRects = new List<Rect>(), chromeContainers = new List<Rect>(), plateChrome = new List<Rect>();
        private int chromeFrame = -1, chromeVersion, chromeSeen;

        /// <summary>
        /// Says the chrome changed under a reader this frame - a rebuild, a card shown or put away,
        /// the HUD stepping aside - so the next <see cref="Covers"/> gathers it again.
        /// </summary>
        private void MarkChromeChanged() => chromeVersion++;

        /// <summary>
        /// The camera a screen point is measured against: none for the overlay the HUD is, the
        /// canvas's own when something - a test capture - has turned it into a camera canvas. An
        /// overlay's world corners are its screen pixels; through a camera they are metres in front
        /// of the lens, and asked as pixels they covered nothing, so every icon and plate drew under
        /// the cards in every frame photographed.
        /// </summary>
        private Camera UiCamera => canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        /// <summary>
        /// Collects the chrome's screen rects once a frame: every active child of the canvas, by its
        /// world corners through the canvas's camera. All four corners, for a piece turned on its
        /// canvas. Asked first whether this frame's are already gathered: the icons over the rooms
        /// ask twice an icon a frame, and a next stop waiting for a clear spot up to fifty times
        /// more. Gathered again when the chrome is marked changed, and empty while the HUD is off,
        /// held for a reveal or stepped aside for a cinematic, since none of it is drawn then.
        /// </summary>
        private void GatherChrome()
        {
            if (chromeFrame == Time.frameCount && chromeSeen == chromeVersion) return;
            chromeFrame = Time.frameCount; chromeSeen = chromeVersion;
            chromeRects.Clear(); chromeContainers.Clear(); plateChrome.Clear();
            if (canvas == null || !canvas.gameObject.activeInHierarchy || revealHold) return;
            if (canvas.TryGetComponent<CanvasGroup>(out var group) && group.alpha <= .01f) return;
            var root = (RectTransform)canvas.transform;
            var frame = root.rect;
            float whole = Mathf.Max(1f, frame.width * frame.height);
            var eye = UiCamera;
            bool conversation = activityLayout == ActivityLayout.Conversation;
            // By index: a foreach over a Transform makes an enumerator every time it is asked.
            for (int i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (!child.gameObject.activeInHierarchy || !(child is RectTransform rect)) continue;
                // Faded out by a group of its own, a piece draws nothing to stand clear of - unless
                // it is arriving: a reveal starts at nothing, and the status line it brings in is
                // chrome from its first frame, or every icon under it would blink up as it lands.
                if (child.TryGetComponent<CanvasGroup>(out var own) && own.alpha <= .01f && !child.TryGetComponent<HudReveal>(out _)) continue;
                var size = rect.rect.size;
                // A holder with no size draws nothing to stand clear of.
                if (size.x <= 0f || size.y <= 0f) continue;
                var box = ScreenBox(rect, eye);
                (size.x * size.y > whole * .6f ? chromeContainers : chromeRects).Add(box);
                // A plate's chrome is everything but two (CoversPlate): the shade under the top bar,
                // a gradient fading to nothing, and a conversation's stage, a scrim the pair are seen
                // through - whose column and dial stand in for it.
                if (child.name == TopShadeName) continue;
                if (conversation && rect == modal)
                {
                    if (conversationColumn != null && conversationColumn.gameObject.activeInHierarchy) plateChrome.Add(ScreenBox(conversationColumn, eye));
                    if (dialRoot != null && dialRoot.gameObject.activeInHierarchy) plateChrome.Add(ScreenBox(dialRoot, eye));
                    continue;
                }
                plateChrome.Add(box);
            }
        }

        /// <summary>A rect's screen rect, in pixels, through <paramref name="eye"/>; none for an overlay, whose world corners are its pixels.</summary>
        private Rect ScreenBox(RectTransform rect, Camera eye)
        {
            var corners = chromeCorners;
            rect.GetWorldCorners(corners);
            float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector2 at = eye == null ? (Vector2)corners[i] : RectTransformUtility.WorldToScreenPoint(eye, corners[i]);
                left = Mathf.Min(left, at.x); right = Mathf.Max(right, at.x);
                bottom = Mathf.Min(bottom, at.y); top = Mathf.Max(top, at.y);
            }
            return Rect.MinMaxRect(left, bottom, right, top);
        }

        private void OnDestroy()
        {
            offerControls.Clear();
            ClosePhoneDecision();
            if (phoneDecisionHost != null) Destroy(phoneDecisionHost.gameObject);
            if (canvas != null) Destroy(canvas.gameObject);
        }

        // Full-screen screens that sit over the HUD: the weekly recap and the season report. While
        // one is up it is the keyboard's whole world - its controls get the ring and the HUD's get
        // none - so Enter cannot press a button behind a scrim. Before this, a recap opened with
        // the selection still on a HUD control underneath it.
        private readonly List<CanvasGroup> overlays = new List<CanvasGroup>();
        private RectTransform lastOverlay;
        private int overlayControls;

        public void RegisterOverlay(CanvasGroup group)
        {
            if (group != null && !overlays.Contains(group)) overlays.Add(group);
        }

        /// <summary>The topmost visible overlay, by canvas sorting order; null when the HUD is on top.</summary>
        private RectTransform ActiveOverlay()
        {
            RectTransform top = null; int order = int.MinValue;
            foreach (var group in overlays)
            {
                if (group == null || group.alpha <= 0f || !group.gameObject.activeInHierarchy) continue;
                var owner = group.GetComponent<Canvas>();
                int sorting = owner != null ? owner.sortingOrder : 0;
                if (sorting >= order) { order = sorting; top = group.transform as RectTransform; }
            }
            return top;
        }

        private void LateUpdate()
        {
            // A panel redrawn under the pointer takes its presses back once the hold's time is up
            // (EpisodeHud.FreeTimeBoard.cs), whether or not anything renders again.
            if (pointerHeldUntil > 0f) ApplyPointerHold();
            // A name a picker drew over a card that a row drawn after it uses as its caption comes off
            // now the render is done (EpisodeHud.ConversationGroups.cs).
            if (pickerNames.Count > 0) StandDownNamesThatAreCaptions();
            // A page's way back stands in the panel's top-left corner once the render's layout is done (EpisodeHud.WayOut.cs).
            if (wayBackRoomOwed) MakeRoomForWayBack();
            // The pad's buttons beside the captions that name a key (EpisodeHud.Glyphs.cs).
            SyncGlyphChips();
            var events = EventSystem.current;
            if (canvas == null || !canvas.gameObject.activeInHierarchy || events == null) return;
            var overlay = ActiveOverlay();
            if (overlay != lastOverlay) { lastOverlay = overlay; restoreSelection = true; }
            // A screen that rebuilds its form on every press (the character creator) hands the ring
            // a new set of controls each time. Count eligible controls: an asynchronous preview can
            // enable Retry without adding an object, and that newly usable control needs a place.
            int controls = overlay != null ? overlay.GetComponentsInChildren<Selectable>()
                .Count(item => item.IsActive() && item.IsInteractable() && !(item is Scrollbar) && item != interactButton) : 0;
            if (controls != overlayControls) { overlayControls = controls; if (overlay != null) restoreSelection = true; }
            // A screen can also redraw itself with exactly as many controls as it had - the season
            // report sorting its table does - and then the count says nothing while the ring still
            // holds the controls it threw away. Tab walks the ring, finds the new selection nowhere
            // in it and does nothing. A control in the ring that is gone or hidden is as good a
            // reason to rewire as a count that moved. Not for a competition board, which keeps its
            // own focus and walks its own controls; this ring is not the one it uses.
            if (overlay != null && !restoreSelection && RingHoldsLeftovers()
                && overlay.GetComponent<CompetitionGameScreen>() == null) restoreSelection = true;
            var scope = overlay != null ? overlay : modal;
            if (restoreSelection)
            {
                Canvas.ForceUpdateCanvases();
                if (content != null)
                {
                    // Authored jury options may wrap to several lines, especially with large
                    // text. Grow action rows after their final width is known; never clip choices.
                    foreach (var button in content.GetComponentsInChildren<Button>())
                    {
                        var label = button.GetComponentInChildren<TMP_Text>();
                        var element = button.GetComponent<LayoutElement>();
                        // Plus the room a tag moved under the caption takes (Tag).
                        if (label != null && element != null)
                            element.preferredHeight = Mathf.Max(element.minHeight,
                                label.preferredHeight + 14f + (tagUnder.TryGetValue(element, out float lift) ? lift : 0f));
                    }
                    Canvas.ForceUpdateCanvases();
                    // With the rows at their final heights, the panel can take its own.
                    FitStandardPanel();
                    // And a picker just opened can take the top of its column (EpisodeHud.ConversationGroups.cs).
                    ApplyRevealAtTop();
                }
                // Scrollbars stay out of the ring: the panel scrolls to whatever is selected, and a
                // scrollbar the ScrollRect auto-hides after layout would sit in the ring inactive,
                // where Down and Tab both refuse to land - the keyboard stuck on the control before it.
                // The interaction prompt stays out for the same reason: it comes and goes with what
                // E would do, and E is the keyboard's way to it.
                var all = canvas.GetComponentsInChildren<Selectable>()
                    .Concat(overlay != null ? overlay.GetComponentsInChildren<Selectable>() : Enumerable.Empty<Selectable>())
                    .Where(item => item.IsActive() && item.IsInteractable() && !(item is Scrollbar) && item != interactButton).ToArray();
                var eligible = scope == null ? all : all.Where(item => item.transform.IsChildOf(scope)).ToArray();
                bool spatialOverlay = overlay != null && overlay.GetComponent<CompetitionGameScreen>() != null;
                foreach (var item in all)
                {
                    // A memory board supplies genuine two-dimensional navigation. Keep it, while
                    // still taking every control behind the competition out of the input scope.
                    if (spatialOverlay && item.transform.IsChildOf(scope)) continue;
                    var navigation = item.navigation;
                    navigation.mode = scope != null && !item.transform.IsChildOf(scope) ? Navigation.Mode.None : Navigation.Mode.Explicit;
                    navigation.selectOnLeft = null; navigation.selectOnRight = null;
                    navigation.selectOnUp = null; navigation.selectOnDown = null;
                    item.navigation = navigation;
                }
                for (var index = 0; index < eligible.Length; index++)
                {
                    if (spatialOverlay) break;
                    var navigation = eligible[index].navigation;
                    navigation.selectOnUp = eligible[(index + eligible.Length - 1) % eligible.Length];
                    navigation.selectOnDown = eligible[(index + 1) % eligible.Length];
                    eligible[index].navigation = navigation;
                }
                tabOrder = eligible;
                if (!spatialOverlay) WireConversationRing();
                // Whatever is already selected and still eligible keeps the focus: a rewire is not a
                // reason to move the keyboard. The HUD's own rebuilds destroy the old selection, so
                // for them this is null and the named restore below takes over as before.
                var current = events.currentSelectedGameObject;
                // Never, of the HUD's own accord, a control that commits the final choice: the
                // final Head of Household's page opens on Close (MayFocusOnItsOwn).
                var focus = eligible.FirstOrDefault(item => current != null && item.gameObject == current)
                    ?? eligible.FirstOrDefault(item => item.name == preferredSelection && MayFocusOnItsOwn(item) && AnswersThePreferredOffer(item))
                    ?? eligible.FirstOrDefault(item => item.name == preferredSelection && MayFocusOnItsOwn(item))
                    ?? OpeningControl(eligible.Where(MayFocusOnItsOwn).ToArray())
                    ?? PinnedSelectable(eligible)
                    ?? eligible.FirstOrDefault(item => item.name == PhaseTravelCaption(director.Snapshot.phase))
                    ?? eligible.FirstOrDefault(MayFocusOnItsOwn);
                RestoreFocus(events, focus != null ? focus.gameObject : null);
                restoreSelection = false;
            }

            var selected = events.currentSelectedGameObject;
            // Tab, through the camera's Next and Previous (HouseInput.TabStep): the ring's while a
            // control is focused, the camera's while none is. Shift+Tab walks back.
            if (Gamesim.House.HouseInput.TabStep(out bool reverse) && selected != null
                && (overlay == null || overlay.GetComponent<CompetitionGameScreen>() == null))
            {
                var current = selected.GetComponent<Selectable>();
                int index = System.Array.IndexOf(tabOrder, current);
                var next = index < 0 || tabOrder.Length == 0 ? null
                    : tabOrder[(index + (reverse ? tabOrder.Length - 1 : 1)) % tabOrder.Length];
                if (next != null && next.IsActive() && next.IsInteractable())
                {
                    selected.GetComponent<TMP_InputField>()?.DeactivateInputField();
                    events.SetSelectedGameObject(next.gameObject);
                    selected = next.gameObject;
                }
            }
            if (scope != null && (selected == null || !selected.transform.IsChildOf(scope)))
            {
                var focus = (overlay != null ? overlay : content).GetComponentsInChildren<Selectable>().FirstOrDefault(item => item.IsActive() && item.IsInteractable() && MayFocusOnItsOwn(item))
                    ?? (overlay == null && pinnedAction != null ? pinnedAction.GetComponent<Selectable>() : null)
                    ?? scope.GetComponentsInChildren<Selectable>().FirstOrDefault(item => item.IsActive() && item.IsInteractable() && MayFocusOnItsOwn(item));
                RestoreFocus(events, focus != null ? focus.gameObject : null);
                selected = events.currentSelectedGameObject;
            }
            if (selected != lastSelection)
            {
                lastSelection = selected;
                if (selected != null && content != null && modalScroll != null && selected.transform.IsChildOf(content))
                    RevealSelection(selected.transform);
            }
        }

        /// <summary>
        /// Whether the HUD may put the keyboard on <paramref name="item"/> on its own account - a
        /// panel opening, a rebuild's restore, a lost selection's fallback. Never a control that
        /// commits the final Head of Household's choice (it wears a <see cref="ChoiceLight"/>), unless
        /// it is the one the player lit, handed back across a rebuild: an irreversible choice is never
        /// left under an Enter the player did not aim (UI-UX-PASS-PLAN Q0's review). That page opens
        /// on Close, which commits nothing; Tab or an arrow takes the keyboard to a choice, which
        /// lights its card.
        /// </summary>
        private bool MayFocusOnItsOwn(Selectable item) =>
            item != null && (item.GetComponent<ChoiceLight>() == null || (litChoice != null && item.name == litChoice));

        /// <summary>
        /// Selects <paramref name="target"/> on the HUD's own account rather than the player's: a
        /// panel's opening control, a rebuild's restore, the scope's fallback. A finalist's column
        /// lights only for the player's own moves (<see cref="ChoiceLight"/>), so it is told which
        /// this is.
        /// </summary>
        private void RestoreFocus(EventSystem events, GameObject target)
        {
            restoringFocus = true;
            try { events.SetSelectedGameObject(target); }
            finally { restoringFocus = false; }
        }

        /// <summary>Whether the keyboard ring holds a control that is no longer eligible since it was wired.</summary>
        private bool RingHoldsLeftovers()
        {
            foreach (var item in tabOrder)
                if (item == null || !item.IsActive() || !item.IsInteractable()) return true;
            return false;
        }

        private void RevealSelection(Transform selected)
        {
            Canvas.ForceUpdateCanvases();
            var viewport = modalScroll.viewport;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selected);
            var offset = bounds.min.y < viewport.rect.yMin ? viewport.rect.yMin - bounds.min.y
                : bounds.max.y > viewport.rect.yMax ? viewport.rect.yMax - bounds.max.y : 0f;
            if (Mathf.Abs(offset) < 0.01f) return;
            var position = content.anchoredPosition;
            position.y = Mathf.Clamp(position.y + offset, 0f, Mathf.Max(0f, content.rect.height - viewport.rect.height));
            modalScroll.StopMovement();
            content.anchoredPosition = position;
        }

        /// <summary>
        /// A button of a fixed size and place, in the kit's secondary chrome: the glass and the
        /// resting edge the strategy footer's secondary slot wears (<see cref="PinnedSecondary"/>),
        /// with no hover step. It was a panel in the Surface colour, which is the stage's own ground
        /// to within a shade, so "Plan a backdoor" under the picker, "Show the briefing" on the
        /// overview's card and the compact objective's travel rows were bare words with nothing to
        /// press (UI-UX-PASS-PLAN T0, sweep row 32). A button that cannot be pressed dims its edge
        /// with its glass (<see cref="EdgeWithGlass"/>): the Button's tint reaches its target
        /// graphic, the glass, and nothing else.
        ///
        /// <para>No pack face of its own. The campaign's talk buttons wear Pack 8's talk face, which
        /// carries its own edge, so they put this chrome's away (<see cref="WearFace"/>); the talk
        /// buttons on free time's and the vote read's cards wear this chrome as it is. The caption is
        /// unchanged: it is the control's name and the words a test and a screen reader find it by.</para>
        /// </summary>
        private Button FixedButton(RectTransform parent,string caption,Vector2 position,Vector2 size,Action action)
        {
            var rect=Chrome(caption,parent);
            Anchor(rect,new Vector2(0,1),new Vector2(0,1),position,size);
            var button = FinishButton(rect,caption,action);
            var label = button.GetComponentInChildren<TMP_Text>();
            AutoSize(label, 18);
            var edge = rect.Find("Border") is Transform border ? border.GetComponent<Image>() : null;
            // The keyboard's control is told by the accent edge and the ring (EdgeWithGlass), never by
            // the pointer's tint, so its ground stays as it is under focus.
            var colours = button.colors;
            colours.selectedColor = colours.normalColor;
            button.colors = colours;
            var follow = rect.gameObject.AddComponent<EdgeWithGlass>();
            follow.Button = button; follow.Edge = edge; follow.Resting = edge != null ? edge.color : Color.clear;
            return button;
        }

        /// <summary>
        /// Frames a fixed button in a pack face that carries its own edge, and puts the chrome's
        /// edge away, so the button has one edge rather than the face's under the chrome's.
        /// </summary>
        private void WearFace(Button button, string face, float border, Color fallback, Color edge)
        {
            if (button == null) return;
            var rect = (RectTransform)button.transform;
            EndScreenKit.Frame(rect, face, border, fallback, edge);
            var chrome = rect.Find("Border");
            if (chrome == null) return;
            chrome.gameObject.SetActive(false);
            Destroy(chrome.gameObject);
        }

        /// <summary>
        /// Dims a fixed button's edge with its glass while the button cannot be pressed - set so, or
        /// in a group that stands its controls down - by the Button's own disabled tint, and puts it
        /// back when it can. Read on change only: nothing is written while the state holds.
        ///
        /// <para>And shows the keyboard on it as every HUD control does (<see cref="HudEmphasis"/>):
        /// the accent edge and the focus ring while it is selected, dimmed with the glass too. Still
        /// no hover step: the secondary slot's chrome takes none. A button whose pack face put the
        /// chrome's edge away (<see cref="WearFace"/>) still wears the ring.</para>
        /// </summary>
        private sealed class EdgeWithGlass : MonoBehaviour, ISelectHandler, IDeselectHandler
        {
            public Selectable Button;
            public Image Edge;
            public Color Resting;
            private int shown = -1;
            private bool focused;
            private Image ring;

            public void OnSelect(BaseEventData eventData) { focused = true; Show(); }
            public void OnDeselect(BaseEventData eventData) { focused = false; Show(); }
            private void LateUpdate() => Show();

            private void Show()
            {
                if (Button == null) return;
                int now = (Button.IsInteractable() ? 1 : 0) | (focused ? 2 : 0);
                if (now == shown) return;
                shown = now;
                var lit = focused ? UiTheme.Edge(UiTheme.Emphasis.Active) : Resting;
                if (Edge != null) Edge.color = (now & 1) == 1 ? lit : lit * Button.colors.disabledColor;
                ring = HudEmphasis.ShowRing((RectTransform)transform, ring, Edge, focused);
            }
        }
        private Button FinishButton(RectTransform rect,string caption,Action action,float leftInset = 16f,float rightInset = 16f)
        {
            var button = Pressable(rect,action);
            var text=NewText(rect,caption,20,Paper); Stretch(text.rectTransform,leftInset,5,rightInset,5); text.alignment=TextAlignmentOptions.Left;
            return button;
        }
        private TMP_Text FixedText(RectTransform parent,string value,int size,Color color,Vector2 position,Vector2 dimensions)
        {
            var text=NewText(parent,value,size,color); Anchor(text.rectTransform,new Vector2(0,1),new Vector2(0,1),position,dimensions);
            // Fixed chrome fits its bounds; scrollable panel copy keeps the full requested font scale.
            AutoSize(text, size);
            return text;
        }
        /// <summary>TMP's auto-sizing replaces legacy best-fit; the floor keeps small chrome readable.</summary>
        private static void AutoSize(TMP_Text text,float floor)
        {
            if (text == null) return;
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Min(floor, text.fontSize);
            text.fontSizeMax = text.fontSize;
        }
        private TMP_Text NewText(Transform parent,string value,int size,Color color)
        {
            // The one place the HUD turns a string into text on screen: the caption stays the
            // control's name and key, and the table decides the words (MASTER-PLAN §3.D).
            value = Localisation.Text(value);
            var text=new GameObject("Text",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>(); text.transform.SetParent(parent,false);
            text.font=font;
            // Rounded so the scaled size stays an exact integer, which the HUD scaling tests assert.
            text.fontSize=Mathf.RoundToInt(size*FontScale); text.color=color; text.text=value; text.richText=false; text.raycastTarget=false;
            text.textWrappingMode=TextWrappingModes.Normal; text.overflowMode=TextOverflowModes.Truncate; return text;
        }
        /// <summary>
        /// The colour a phase announces itself in. Deliberately the same vocabulary the ceremony
        /// takeover uses — gold for the veto, red for the block and the vote — so a player learns
        /// one palette rather than two.
        ///
        /// <para>Read from the state, not the phase alone: the final eviction is the block's red
        /// when somebody else holds the house, and the crown's gold when the player does and the
        /// choice is theirs (MOCKUP-PASS M3).</para>
        /// </summary>
        private static Color PhaseTint(EpisodeState state)
        {
            if (PlayerDecidesTheFinalEviction(state)) return UiTheme.Gold;
            switch (state.phase)
            {
                case EpisodePhase.Nomination:
                case EpisodePhase.Eviction:
                case EpisodePhase.FinalEviction:
                    return UiTheme.Danger;
                // The veto arc is three different colours in the web build, not one: the draw and the
                // competition are blue, and the meeting — the beat that resolves the block — is
                // green. Tinting all three gold made a week's most consequential turn look identical
                // to the draw that set it up.
                case EpisodePhase.VetoSelection:
                case EpisodePhase.Veto:
                    return UiTheme.AccentDeep;
                case EpisodePhase.VetoMeeting:
                    return UiTheme.PositiveDeep;
                case EpisodePhase.Finished:
                    return UiTheme.Gold;
                case EpisodePhase.HoH:
                case EpisodePhase.FinalHoHPart1:
                case EpisodePhase.FinalHoHPart2:
                case EpisodePhase.FinalHoHPart3:
                    return UiTheme.Accent;
                default:
                    return UiTheme.AccentDeep;
            }
        }

        /// <summary>Whether the season is at its final eviction with the player holding the house: the choice is theirs.</summary>
        private static bool PlayerDecidesTheFinalEviction(EpisodeState state) =>
            state != null && state.phase == EpisodePhase.FinalEviction && !string.IsNullOrEmpty(state.hohId) && state.hohId == state.playerId;

        /// <summary>The glyph a phase's header carries, drawn in its <see cref="PhaseTint"/>.</summary>
        private static string PhaseGlyph(EpisodeState state)
        {
            // The final Head of Household's choice wears the crown it was won with.
            if (PlayerDecidesTheFinalEviction(state)) return "crown";
            switch (state.phase)
            {
                case EpisodePhase.Nomination: return "target";
                case EpisodePhase.Eviction:
                case EpisodePhase.FinalEviction: return "gavel";
                case EpisodePhase.VetoSelection:
                case EpisodePhase.Veto:
                case EpisodePhase.VetoMeeting: return "veto-token";
                case EpisodePhase.Finished: return "trophy";
                case EpisodePhase.HoH:
                case EpisodePhase.FinalHoHPart1:
                case EpisodePhase.FinalHoHPart2:
                case EpisodePhase.FinalHoHPart3: return "crown";
                default: return "house";
            }
        }

        /// <summary>
        /// The panel's fixed header: phase, week, and how many are left.
        ///
        /// <para>A header on the glass, not a painted bar. It used to fill the panel's top 62 units
        /// with the phase colour and pick Ink or Paper for the words by luminance; the mockups never
        /// paint a header - their section titles are white caps on the glass and the colour lives on
        /// an icon and a line (mockup-08, -09, -11). A saturated band was also the brightest thing
        /// in every frame it appeared in, which spent the eye on "which part of the week is this"
        /// rather than on the decision under it. The phase keeps its colour, on the glyph and the
        /// underline, so the vocabulary the ceremonies use - red for the block and the vote, blue
        /// and green for the veto, gold for the finish - still reads at a glance.</para>
        /// </summary>
        private RectTransform PhaseBand(RectTransform parent, EpisodeState state)
        {
            var tint = PhaseTint(state);

            var rect = Panel("Phase band",parent,new Color(0,0,0,0),UiTheme.PanelRadius);
            rect.anchorMin = new Vector2(0,1); rect.anchorMax = new Vector2(1,1); rect.pivot = new Vector2(.5f,1);
            rect.offsetMin = new Vector2(0,-62); rect.offsetMax = new Vector2(0,0);
            rect.GetComponent<Image>().raycastTarget = false;

            // Where the words start: past the glyph when there is one, flush when a clone without
            // the icon set draws none.
            var glyph = HudPrimitives.Glyph("Phase glyph",rect,PhaseGlyph(state),tint,new Vector2(22,-14),26);
            float words = glyph != null ? 58f : 22f;
            var title = FixedText(rect,EpisodeDirector.PhaseTitle(state).ToUpperInvariant(),20,Paper,
                new Vector2(words,-9),new Vector2(540,27));
            var bold = UiTheme.Font(UiTheme.Weight.Bold);
            if (bold != null) title.font = bold;
            title.characterSpacing = 4f;
            // A final part says which of the three it is and what it tests, in the gold the final
            // Head of Household is played for: the title is the same over all three (MOCKUP-PASS M3).
            string part = EpisodeDirector.FinalHoHPartLabel(state.phase);
            if (part != null)
                bandLine = FixedText(rect,part + " · " + EpisodeEngine.CompetitionCategory(state),13,UiTheme.Gold,new Vector2(words,-36),new Vector2(540,20));
            else
                bandLine = FixedText(rect,"WEEK " + state.week + " · " + (state.phase == EpisodePhase.Finished
                        ? "Season complete"
                        : state.Active.Count() + " houseguests remain"),
                    13,UiTheme.Muted,new Vector2(words,-36),new Vector2(540,20));
            // Kept, so a screen that takes the station over can name itself here (StationScreen).
            bandGlyph = glyph; bandTitle = title;

            // The phase's colour as a short stroke under the title, over a hairline the width of
            // the panel that separates the header from what it heads.
            var rule = Panel("Phase rule",rect,new Color(UiTheme.Outline.r,UiTheme.Outline.g,UiTheme.Outline.b,.55f),0);
            rule.anchorMin = new Vector2(0,0); rule.anchorMax = new Vector2(1,0); rule.pivot = new Vector2(.5f,0);
            rule.offsetMin = new Vector2(18,0); rule.offsetMax = new Vector2(-18,1);
            rule.GetComponent<Image>().raycastTarget = false;
            var stroke = Panel("Phase stroke",rect,tint,1);
            stroke.anchorMin = new Vector2(0,0); stroke.anchorMax = new Vector2(0,0); stroke.pivot = new Vector2(0,0);
            stroke.anchoredPosition = new Vector2(18,-1); stroke.sizeDelta = new Vector2(120,3);
            bandStroke = stroke.GetComponent<Image>();
            bandStroke.raycastTarget = false;
            return rect;
        }

        private static RectTransform Panel(string name,Transform parent,Color color,int radius = UiTheme.ControlRadius)
        {
            var panel=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>(); panel.SetParent(parent,false);
            var image=panel.GetComponent<Image>();
            UiTheme.Style(image,color,radius); image.raycastTarget=true; return panel;
        }
        /// <summary>
        /// Major chrome: a larger corner radius plus a hairline border, so panel edges stay legible
        /// against the set's bloom instead of dissolving into it. The border never takes raycasts.
        /// </summary>
        /// <summary>
        /// A quiet, readable card. The edge says how much this panel is asking for: leave it out
        /// and it rests, pass <see cref="UiTheme.EdgeActive"/> for the one panel the player is
        /// meant to act on, or pass a semantic colour where the panel IS that thing - the
        /// conversation petals pass their action's own tint.
        ///
        /// <para>This used to take a Color it never read. Every one of the seventeen call sites
        /// passed Ink into the void and every panel came out wearing the same cyan hairline, so a
        /// resting frame carried eighteen identical lit rectangles and nothing could be emphasised
        /// by colour at all. The mockups do the opposite: in mockup-01 no persistent panel has a
        /// lit edge, and in mockup-04 exactly one element in the frame does.</para>
        ///
        /// <para>Containers rest. A container does not become important because the thing inside
        /// it is: the semantic colours belong on the badge, the crown, the glyph or the word, not
        /// on the frame around them.</para>
        /// </summary>
        /// <summary>
        /// Chrome that only says something takes no click, so the click lands on the house behind
        /// it.
        ///
        /// <para>A glass panel is a raycast target by default, and the lower third spans the middle
        /// of the frame over the floor the player walks on: a click on the floor behind the Status
        /// line was eaten by the line and the player stood still. With something to click in the
        /// house itself, a label in the way is not a label, it is a wall.</para>
        /// </summary>
        private static void ClickThrough(RectTransform rect)
        {
            foreach (var graphic in rect.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        private static RectTransform Chrome(string name,Transform parent,
            UiTheme.Emphasis emphasis=UiTheme.Emphasis.Resting)
        {
            var fill = UiTheme.GlassFill; fill.a = .94f;
            var rect=Panel(name,parent,fill,UiTheme.GlassRadius);
            UiTheme.AddBorder(rect,UiTheme.GlassRadius,UiTheme.Edge(emphasis));
            return rect;
        }
        /// <summary>
        /// Fixes the size of a layout-group child. The group reads LayoutElement rather than
        /// sizeDelta, so both are set: the element drives layout, the sizeDelta keeps the panel's
        /// own absolutely-positioned contents correct before the first rebuild.
        /// </summary>
        private static void Size(RectTransform rect,float width,float height)
        {
            rect.sizeDelta = new Vector2(width,height);
            var element = rect.gameObject.GetComponent<LayoutElement>();
            if (element == null) element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width; element.preferredHeight = height;
        }
        private static void Anchor(RectTransform rect,Vector2 anchor,Vector2 pivot,Vector2 position,Vector2 size)
        { rect.anchorMin=anchor; rect.anchorMax=anchor; rect.pivot=pivot; rect.anchoredPosition=position; rect.sizeDelta=size; }
        private static void Stretch(RectTransform rect,float left,float top,float right,float bottom)
        { rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one; rect.offsetMin=new Vector2(left,bottom); rect.offsetMax=new Vector2(-right,-top); }
    }

    /// <summary>
    /// A runtime-created text field a pad can pass over (PLAN A, A6, Risk R7). TMP starts editing a
    /// field the moment it is selected and drops every UI move while it edits, so a d-pad or a stick
    /// that reached one could never leave it: the settings' import path held the pad's walk down the
    /// settings, the block speech's draft its walk down the speech. A pad cannot type, so a move that
    /// is not the keyboard's ends the edit and moves on. The keyboard's arrows stay the field's own -
    /// TMP takes them as caret keys before any move is sent - and Tab is the HUD's.
    /// </summary>
    public class EpisodeTextField : TMP_InputField
    {
        public override void OnMove(AxisEventData eventData)
        {
            if (isFocused && !MovedByKeyboard()) DeactivateInputField();
            base.OnMove(eventData);
        }

        /// <summary>Whether this frame's UI move came from the keyboard, read off the UI module's own Move action.</summary>
        private static bool MovedByKeyboard()
        {
            var module = EventSystem.current != null ? EventSystem.current.currentInputModule as UnityEngine.InputSystem.UI.InputSystemUIInputModule : null;
            var move = module != null && module.move != null ? module.move.action : null;
            var control = move != null ? move.activeControl : null;
            return control != null && control.device is UnityEngine.InputSystem.Keyboard;
        }
    }

    /// <summary>
    /// Runtime-created speech field. The director owns Escape and the HUD owns Tab; do not let
    /// uGUI's default Escape rollback discard the retained draft or Tab insert a literal tab. A pad's
    /// d-pad passes over it, as over every HUD field (<see cref="EpisodeTextField"/>).
    /// </summary>
    public sealed class EpisodeSpeechInputField : EpisodeTextField
    {
        public override void OnUpdateSelected(BaseEventData eventData)
        {
            // The director's Menu (Escape) and the ring's Tab, read through the same actions they are.
            if (Gamesim.House.HouseInput.Actions.Menu.WasPressedThisFrame() || Gamesim.House.HouseInput.TabStep(out _))
            {
                eventData.Use();
                return;
            }
            base.OnUpdateSelected(eventData);
        }
    }
}
