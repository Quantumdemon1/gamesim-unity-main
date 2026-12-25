using System;
using System.Collections.Generic;
using System.Linq;
using Gamesim.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gamesim.Presentation
{
    /// <summary>
    /// The notebook's Network section as mockup-07 draws it: the house as a web around the player,
    /// an edge per relationship coloured by what kind of relationship it is, and a glass column
    /// beside the web that reads one houseguest — the player by default, or whichever portrait was
    /// pressed — as key allies, top rivals and what they know.
    ///
    /// <para>Strictly the player's own perspective, as the graph it replaces was. The engine stores
    /// relationships directionally and the two directions routinely disagree, so every edge here is
    /// the player's outbound score, and the column never reads an NPC's feelings, their private
    /// alliances or a promise the player is not party to. Selecting a houseguest changes which
    /// facts about the player's own record are in view; it does not open theirs. The one line drawn
    /// between two others is a pact the player has evidence of (<see cref="AllianceRead.SuspectedPairs"/>):
    /// what the player heard, never what either of them feels.</para>
    ///
    /// <para>The selection lives here rather than in the director because it is presentation
    /// state: it survives the HUD's per-render rebuild, and it resets on its own when the season
    /// changes or the chosen houseguest leaves the house.</para>
    /// </summary>
    public static class RelationshipWeb
    {
        public const string RootName = "Relationship web";
        public const string GraphName = "Relationship graph";
        public const string ColumnName = "Relationship column";
        public const string LegendName = "Relationship legend";
        public const string EdgeName = "Edge";
        /// <summary>A bar of an edge: one for a solid line, two side by side for a double, a run of them for a dashed one.</summary>
        public const string SegmentName = "Segment";
        /// <summary>A line's sample in the key.</summary>
        public const string LegendSampleName = "Sample";
        public const string DetailsScrollName = "Relationship detail scroll";
        /// <summary>
        /// The dashed line between two houseguests whose pact the player has evidence of
        /// (<see cref="AllianceRead.SuspectedPairs"/>). Not an <see cref="EdgeName"/>: an edge is the
        /// player's own reading of somebody, and this is the one line the web draws between two others.
        /// </summary>
        public const string SuspectedMarkerName = "Suspected pact";
        /// <summary>The key's word for that line.</summary>
        public const string SuspectedLegendCopy = "Suspected pact";
        /// <summary>
        /// A hunch between two houseguests (story rules 12, plan 32 §I4): what the player noticed them doing together,
        /// read from their own sightings alone (<see cref="Overhearing.Hunches"/>), never from the real pacts. Dashed in a
        /// pattern per tone that reads without colour - warm a long dash, scheming dotted with a "?", tense a zigzag - and
        /// faded when no sighting is current. Not an <see cref="EdgeName"/>, and never a <see cref="SuspectedMarkerName"/>.
        /// </summary>
        public const string HunchMarkerName = "Hunch line";
        /// <summary>The label at a hunch line's middle: its confidence, "maybe", "probably" or "often".</summary>
        public const string HunchLabelName = "Hunch label";
        /// <summary>The filter chip that shows or hides the hunch lines; its caption is <see cref="Overhearing.HunchesCaption"/>.</summary>
        public const string HunchesChipName = "Filter relationships: " + Overhearing.HunchesCaption;
        public const string HunchesHeading = "Your hunches";
        /// <summary>The column's door to the notebook's alliances page, under the player's counts.</summary>
        public const string AlliancesDoorCaption = "Your alliances";
        /// <summary>
        /// A row of the column that names a houseguest and opens their profile (menu slice 3, ruling
        /// N6 ii): this prefix and their id. The HUD wires the press, from Relationships.
        /// </summary>
        public const string ProfileRowPrefix = "Profile row · ";
        /// <summary>The caption of the link under a chosen houseguest's head: "Dana's profile", as the cast's menu says it.</summary>
        public static string ProfileLinkCaption(string first) => first + "'s profile";

        public const string TitleCopy = "RELATIONSHIP WEB";
        public const string StrapCopy = "See how everyone in the house really connects.";
        public const string PerspectiveCopy = "Your perspective. Another housemate may feel differently.";
        public const string AlliesHeading = "Key allies";
        public const string RivalsHeading = "Top rivals";
        public const string SecretsHeading = "Secrets known";
        public const string BetweenHeading = "Between you";
        public const string KnownHeading = "What you know";
        public const string HistoryHeading = "Recent history";

        /// <summary>The score at which the player's own reading becomes a friendship.</summary>
        public const double FriendThreshold = 15d;
        /// <summary>Below this the player distrusts them; below <see cref="RivalThreshold"/> it is a rivalry.</summary>
        public const double DistrustThreshold = -15d;
        public const double RivalThreshold = -40d;
        /// <summary>The strongest word in either direction wants more than the threshold.</summary>
        public const double StrongThreshold = 40d;

        /// <summary>How many allies, rivals or secrets the column lists before it stops.</summary>
        public const int ListLimit = 3;

        // The reading column, as wide as mockup-07's card needs for a face and a name beside it.
        private const float ColumnWidth = 300f;
        private const float Gap = 14f;
        private const float NodeSize = 46f;
        private const float PlayerSize = 62f;
        private const float RingWidth = 3f;
        private const float ChipDrop = 26f;
        private const float TitleHeight = 56f;
        private const float LegendHeight = 100f;
        /// <summary>The key's card at the web's lower left (mockup-07), at the resting text size.</summary>
        private const float LegendWidth = 196f, LegendTall = 278f;
        /// <summary>The largest a face gets, and the share of the ring's reach it takes.</summary>
        private const float LargestNode = 118f, NodeShare = .42f;

        /// <summary>
        /// The web's geometry for the room it has: how far the ring reaches, how big a face is, and
        /// where the hub stands. Mockup-07's faces are a hundred units across on a ring that fills
        /// the page; the web drew them at 46 on a fixed 112-unit ring whatever the page's size,
        /// a small cluster in the middle of an empty notebook.
        /// </summary>
        private struct Shape
        {
            public float Radius, Node, Player, Height, HubShift, Top;
            /// <summary>How much wider than tall the ring is: 1 is a circle.</summary>
            public float Stretch;
            /// <summary>Whether the tab pills stand beside the title (mockup-07) or on a row under it.</summary>
            public bool TabsBeside;
        }

        /// <summary>The tab pills' width, and the title's, when they share the top line.</summary>
        private const float TabsWidth = 440f, TitleBlockWidth = 440f, TabsRow = 44f;

        private static Shape Measure(EpisodeState state, float scale, float availableWidth, float availableHeight)
        {
            int count = Others(state).Count;
            var shape = new Shape();
            // The tabs beside the title where the web has the width for both, as mockup-07 draws
            // them; on a row of their own under it where it does not (a 4:3 frame, larger text).
            shape.TabsBeside = float.IsInfinity(availableWidth) || availableWidth <= 0f
                || availableWidth - (ColumnWidth + Gap) * scale - 14f >= (TabsWidth + TitleBlockWidth + 20f) * scale;
            shape.Top = (TitleHeight + (shape.TabsBeside ? 0f : TabsRow)) * scale;
            if (float.IsInfinity(availableHeight) || availableHeight <= 0f)
            {
                // No room given: the ring the web always drew.
                shape.Radius = Radius(count, scale);
                shape.Stretch = 1f;
                shape.Node = NodeSize * scale; shape.Player = PlayerSize * scale;
                shape.Height = shape.Top + 2f * (shape.Radius + shape.Node * .5f + ChipDrop * scale) + 12f * scale;
                shape.HubShift = LegendWidth * scale * .5f;
                return shape;
            }
            shape.Height = availableHeight - 2f;
            float reachY = (shape.Height - shape.Top - 12f * scale) * .5f;
            float reachX = float.PositiveInfinity;
            if (!float.IsInfinity(availableWidth) && availableWidth > 0f)
            {
                // Beside the column, and clear of the key's card at the lower left: the hub stands
                // half the card's width right of the area's centre.
                float area = availableWidth - (ColumnWidth + Gap) * scale - 14f;
                reachX = (area - LegendWidth * scale) * .5f - 8f * scale;
            }
            float reach = Mathf.Min(reachY, reachX);
            float least = NodeSize * scale;
            float node = Mathf.Clamp(reach * NodeShare, least, LargestNode * scale);
            // Neighbours on the ring keep their name chips apart: a chip is as wide as its node's hit area.
            float step = count > 1 ? 2f * Mathf.Sin(Mathf.PI / count) : 2f;
            while (node > least && (reach - node * .5f - ChipDrop * scale) * step < node + 18f * scale) node -= 2f;
            shape.Node = Mathf.Max(least, node);
            shape.Player = Mathf.Max(PlayerSize * scale, shape.Node * 1.1f);
            shape.Radius = Mathf.Max(shape.Player * .5f + shape.Node * .5f + ChipDrop * scale, reach - shape.Node * .5f - ChipDrop * scale);
            shape.HubShift = LegendWidth * scale * .5f;
            // Where the page is wider than it is tall the ring widens into an ellipse, as mockup-07's
            // web spreads across its page rather than standing in a circle in the middle of it.
            float radiusX = float.IsInfinity(reachX) ? shape.Radius : reachX - shape.Node * .5f;
            shape.Stretch = Mathf.Clamp(radiusX / Mathf.Max(1f, shape.Radius), 1f, 1.6f);
            return shape;
        }

        /// <summary>What the player's own record says a relationship is.</summary>
        public enum Kind { Neutral, Friendship, Alliance, Rivalry, Distrust }
        public enum Filter { All, Allies, Friends, Tension }

        // ------------------------------------------------------------------ selection

        private static string selectedSession, selectedId;
        private static string filterSession;
        private static Filter filter;
        public static Filter CurrentFilter => filter;

        /// <summary>Whether the hunch lines are hidden by their chip, for one session; a new session shows them.</summary>
        private static string hunchSession;
        private static bool hunchesHidden;
        public static bool HunchesShown(EpisodeState state) => !(hunchSession == state?.sessionId && hunchesHidden);
        public static void ToggleHunches(EpisodeState state)
        {
            bool shown = HunchesShown(state);
            hunchSession = state?.sessionId; hunchesHidden = shown;
        }
        /// <summary>Domain reload is off at play start: the chip's state does not outlive a play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHunches() { hunchSession = null; hunchesHidden = false; }

        public static void SetFilter(EpisodeState state,Filter value)
        {
            filterSession=state?.sessionId; filter=value;
            var selected=SelectedFor(state);
            if(selected!=null && selected.id!=state.playerId && !MatchesFilter(state,selected.id,value))Select(state,state.playerId);
        }

        public static List<ContestantState> FilteredOthers(EpisodeState state)
        {
            var activeFilter=filterSession==state?.sessionId ? filter : Filter.All;
            return Others(state).Where(actor=>MatchesFilter(state,actor.id,activeFilter)).ToList();
        }

        private static bool MatchesFilter(EpisodeState state,string id,Filter value)
        {
            var kind=KindOf(state,id);
            return value==Filter.All || value==Filter.Allies && kind==Kind.Alliance
                || value==Filter.Friends && kind==Kind.Friendship
                || value==Filter.Tension && (kind==Kind.Rivalry || kind==Kind.Distrust);
        }

        /// <summary>The houseguest whose relationships the column reads, or null for the player.</summary>
        public static string Selected => selectedId;

        public static void Select(EpisodeState state, string id)
        {
            selectedSession = state?.sessionId;
            selectedId = id;
        }

        public static void ClearSelection()
        {
            selectedSession = null;
            selectedId = null;
            filterSession=null; filter=Filter.All;
        }

        /// <summary>
        /// The houseguest the column reads: the selection while it is still in this season's house,
        /// and the player otherwise. A selection from another season, or of someone since evicted,
        /// falls back rather than lingering.
        /// </summary>
        public static ContestantState SelectedFor(EpisodeState state)
        {
            if (state == null) return null;
            if (!string.IsNullOrEmpty(selectedId) && selectedSession == state.sessionId)
            {
                var chosen = state.Find(selectedId);
                if (chosen != null && chosen.status == ContestantStatus.Active) return chosen;
            }
            return state.Find(state.playerId);
        }

        // ------------------------------------------------------------------ the reading

        /// <summary>The GameObject name of a houseguest's node: their name, decorated, never changed.</summary>
        public static string NodeName(string name) => (name ?? string.Empty) + " · relationships";

        /// <summary>The player's own outbound reading of a houseguest, as a kind of edge.</summary>
        public static Kind KindOf(EpisodeState state, string otherId)
        {
            if (state == null || string.IsNullOrEmpty(otherId) || otherId == state.playerId) return Kind.Neutral;
            if (state.Allied(state.playerId, otherId)) return Kind.Alliance;
            double score = state.Score(state.playerId, otherId);
            if (score >= FriendThreshold) return Kind.Friendship;
            if (score <= RivalThreshold) return Kind.Rivalry;
            if (score <= DistrustThreshold) return Kind.Distrust;
            return Kind.Neutral;
        }

        /// <summary>Everyone still in the house other than the player, in cast order.</summary>
        public static List<ContestantState> Others(EpisodeState state)
        {
            var others = new List<ContestantState>();
            if (state == null) return others;
            foreach (var actor in state.contestants)
            {
                if (actor.isPlayer || actor.id == state.playerId) continue;
                if (actor.status != ContestantStatus.Active) continue;
                others.Add(actor);
            }
            return others;
        }

        /// <summary>The houseguests the player reads as friends or alliance-mates, closest first.</summary>
        public static List<ContestantState> Allies(EpisodeState state)
        {
            return Others(state)
                .Where(actor => { var kind = KindOf(state, actor.id); return kind == Kind.Alliance || kind == Kind.Friendship; })
                .OrderByDescending(actor => state.Score(state.playerId, actor.id))
                .ToList();
        }

        /// <summary>The houseguests the player distrusts, most hostile first.</summary>
        public static List<ContestantState> Rivals(EpisodeState state)
        {
            return Others(state)
                .Where(actor => { var kind = KindOf(state, actor.id); return kind == Kind.Rivalry || kind == Kind.Distrust; })
                .OrderBy(actor => state.Score(state.playerId, actor.id))
                .ToList();
        }

        /// <summary>The one-line reason a houseguest is listed as an ally.</summary>
        public static string AllyWord(EpisodeState state, string otherId)
        {
            if (state.Allied(state.playerId, otherId)) return "Strong alliance";
            return state.Score(state.playerId, otherId) >= StrongThreshold ? "Close friend" : "Friendly";
        }

        /// <summary>
        /// What breaking a deal of this weight would cost, in words.
        ///
        /// <para>The same vocabulary the conversation panel tags a propose button with, so a
        /// commitment reads the same where it is made and where it is remembered.</para>
        /// </summary>
        private static string DealStakes(string trust)
        {
            switch (trust)
            {
                case DealTrust.Critical: return "highest stakes";
                case DealTrust.High: return "high stakes";
                case DealTrust.Low: return "low stakes";
                default: return "medium stakes";
            }
        }

        /// <summary>The one-line reason a houseguest is listed as a rival.</summary>
        public static string RivalWord(EpisodeState state, string otherId) =>
            state.Score(state.playerId, otherId) <= RivalThreshold ? "High tension" : "Distrust";

        /// <summary>Where the player stands with someone, in one word.</summary>
        public static string StandingWord(Kind kind)
        {
            switch (kind)
            {
                case Kind.Alliance: return "Allied";
                case Kind.Friendship: return "Friendly";
                case Kind.Distrust: return "Wary";
                case Kind.Rivalry: return "Hostile";
                default: return "Neutral";
            }
        }

        /// <summary>
        /// The colour the web draws this reading's edge in. Public so the cast strip tints its
        /// standing tag from this switch rather than from a copy of it that could drift.
        /// </summary>
        public static Color StandingColour(Kind kind) => EdgeColour(kind);

        /// <summary>The generated glyph for a mood word, in the icon set's vocabulary.</summary>
        public static string MoodIcon(string mood)
        {
            switch ((mood ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "": return "mood-neutral";
                case "upset": return "mood-sad";
                case "content": return "mood-relieved";
                default: return "mood-" + mood.Trim().ToLowerInvariant();
            }
        }

        /// <summary>The colour a mood is drawn in: green when things are good, red when they are not.</summary>
        public static Color MoodColour(string mood)
        {
            switch ((mood ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "happy":
                case "content": return UiTheme.Allied;
                // Muted, not Joke: Joke is #FFC93C and Gold is #FFC726, twenty-two parts apart, and
                // neutral is the mood the engine leaves nearly everyone in nearly all the time - so
                // the whole cast read as though the whole cast were Head of Household.
                case "neutral": return UiTheme.Muted;
                case "upset": return UiTheme.Warning;
                case "angry": return UiTheme.Conflict;
                default: return UiTheme.Muted;
            }
        }

        /// <summary>How a line is drawn beside its colour: the cue a player who cannot tell the colours apart reads (A9).</summary>
        public enum Stroke { Solid, Dashed, Double }

        /// <summary>
        /// A kind's stroke: distrust is a broken connection, drawn dashed; a rivalry is drawn double,
        /// two lines where a friendship has one, because under deuteranopia rivalry's red and
        /// friendship's green are 15.5 apart in CIE76 and 1.42:1 in luminance - one colour (A9, the
        /// lead's decision 16). The rest are solid. The stroke says only what the tint already says,
        /// the player's own reading of the houseguest.
        /// </summary>
        public static Stroke StrokeOf(Kind kind) =>
            kind == Kind.Distrust ? Stroke.Dashed : kind == Kind.Rivalry ? Stroke.Double : Stroke.Solid;

        /// <summary>
        /// A double line's two bars for a line <paramref name="weight"/> thick: each bar's thickness and
        /// its offset either side of the line's middle, so the pair reads as two lines at any strength.
        /// </summary>
        public static void DoubleBars(float weight, float scale, out float bar, out float offset)
        {
            bar = Mathf.Max(1.5f * scale, weight * .5f);
            float gap = Mathf.Max(2f * scale, weight * .6f);
            offset = (gap + bar) * .5f;
        }

        /// <summary>A kind's line as drawn, its alpha included: a neutral line is faint, a felt one strong.</summary>
        public static Color EdgeTint(Kind kind)
        {
            var tint = EdgeColour(kind);
            return new Color(tint.r, tint.g, tint.b, kind == Kind.Neutral ? .35f : .8f);
        }

        private static Color EdgeColour(Kind kind)
        {
            switch (kind)
            {
                case Kind.Alliance: return UiTheme.AccentDeep;
                case Kind.Friendship: return UiTheme.Allied;
                case Kind.Rivalry:
                case Kind.Distrust: return UiTheme.Conflict;
                default: return UiTheme.Muted;
            }
        }

        private static Color RingColour(Kind kind) => kind == Kind.Neutral ? UiTheme.Outline : EdgeColour(kind);

        // ------------------------------------------------------------------ building

        /// <summary>
        /// Builds the section into <paramref name="parent"/>: the web on the left, the column on
        /// the right, sized by their own content so the notebook's scroll takes the taller of the
        /// two. <paramref name="select"/> is raised after a node is pressed and the selection has
        /// been recorded, so the caller can repaint. <paramref name="openAlliances"/>, when given,
        /// is the column's door to the alliances page.
        /// </summary>
        public static RectTransform Build(
            Transform parent, EpisodeState state, float scale, TMP_FontAsset font,
            Func<string, Texture> portrait, Action<string> select, float availableHeight = float.PositiveInfinity,
            float availableWidth = float.PositiveInfinity, Action openAlliances = null)
        {
            var root = new GameObject(RootName, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            var row = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = Gap * scale;
            row.childAlignment = TextAnchor.UpperLeft;
            row.childControlWidth = true; row.childControlHeight = true;
            row.childForceExpandWidth = false; row.childForceExpandHeight = false;
            if (state == null) return root;
            if(filterSession!=state.sessionId){filterSession=state.sessionId;filter=Filter.All;}

            var focus = SelectedFor(state);
            var shape = Measure(state, scale, availableWidth, availableHeight);
            Graph(root, state, focus, scale, font, portrait, select, shape);
            Column(root, state, focus, scale, font, portrait, shape.Height, openAlliances);
            Filters(root,state,scale,font,select,shape.TabsBeside);
            return root;
        }

        private static float Radius(int count, float scale) =>
            Mathf.Min((112f + Mathf.Max(0, count - 6) * 6f) * scale, 140f);


        private static void Filters(RectTransform root,EpisodeState state,float scale,TMP_FontAsset font,Action<string> refresh,bool beside)
        {
            var toolbar=new GameObject("Relationship filters",typeof(RectTransform)).GetComponent<RectTransform>();
            toolbar.SetParent(root,false);toolbar.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            toolbar.anchorMin=toolbar.anchorMax=Vector2.one;toolbar.pivot=Vector2.one;
            toolbar.anchoredPosition=new Vector2(-((ColumnWidth+Gap)*scale+14f),0);
            if(!beside)
            {
                // Under the title and its strap, from the web's left edge.
                toolbar.anchorMin=toolbar.anchorMax=new Vector2(0f,1f);toolbar.pivot=new Vector2(0f,1f);
                toolbar.anchoredPosition=new Vector2(4f*scale,-TitleHeight*scale);
            }
            // The mockup's tab pills: a glyph and a word each, the one showing in the action blue.
            const float pill = 104f, step = 110f;
            // At story rules 12, once the player holds a hunch, a fifth chip shows or hides the hunch lines (§I4).
            bool hunchChip=Overhearing.Hunches(state).Count>0;
            toolbar.sizeDelta=new Vector2((hunchChip?5f:4f)*step*scale,34f*scale);
            if(hunchChip)HunchesChip(toolbar,state,4f*step*scale,pill*scale,scale,font,refresh);
            var values=new[]{Filter.All,Filter.Allies,Filter.Friends,Filter.Tension};
            var glyphs=new[]{"people","handshake","heart","target"};
            for(int i=0;i<values.Length;i++)
            {
                var value=values[i];
                bool on=filter==value;
                var rect=HudPrimitives.Fill("Filter relationships: "+value,toolbar,on ? UiTheme.ActionBlue : UiTheme.GlassFill,16);
                Place(rect,i*step*scale,0,pill*scale,34f*scale);
                UiTheme.AddBorder(rect,16,on ? UiTheme.Glow : new Color(UiTheme.Hairline.r,UiTheme.Hairline.g,UiTheme.Hairline.b,.45f));
                if(on)UiTheme.AddGlow(rect,16);
                var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=rect.GetComponent<Image>();
                button.targetGraphic.raycastTarget=true;
                button.onClick.AddListener(()=>{SetFilter(state,value);refresh?.Invoke(SelectedFor(state)?.id);});
                float lead=10f*scale;
                var icon=UiTheme.Icon(glyphs[i]);
                if(icon!=null)
                {
                    var mark=new GameObject("Filter mark",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                    mark.rectTransform.SetParent(rect,false);
                    mark.rectTransform.anchorMin=mark.rectTransform.anchorMax=new Vector2(0f,.5f);mark.rectTransform.pivot=new Vector2(0f,.5f);
                    mark.rectTransform.anchoredPosition=new Vector2(12f*scale,0f);mark.rectTransform.sizeDelta=new Vector2(16f*scale,16f*scale);
                    mark.sprite=icon;mark.color=on?Color.white:UiTheme.Heading;mark.preserveAspect=true;mark.raycastTarget=false;
                    lead=32f*scale;
                }
                var label=Text(rect,value.ToString(),13,on?Color.white:UiTheme.Paper,on?UiTheme.Weight.SemiBold:UiTheme.Weight.Medium,scale,font,TextAlignmentOptions.MidlineLeft);
                label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;
                label.rectTransform.offsetMin=new Vector2(lead,0f);label.rectTransform.offsetMax=new Vector2(-6f*scale,0f);
                if (filter == value)
                {
                    var selectedMark = HudPrimitives.Fill("Selected relationship filter",rect,UiTheme.Paper,1);
                    selectedMark.anchorMin = new Vector2(0,0); selectedMark.anchorMax = new Vector2(1,0);
                    selectedMark.pivot = new Vector2(.5f,0); selectedMark.anchoredPosition = new Vector2(0,2f*scale);
                    selectedMark.sizeDelta = new Vector2(-16f*scale,3f*scale);
                    selectedMark.GetComponent<Image>().raycastTarget = false;
                }
            }
        }

        /// <summary>
        /// The hunch lines' chip (§I4), after the four filters and drawn as they are: the action blue while the lines show.
        /// A toggle, not a fifth filter: the faces on the ring stay as the filter has them. Its caption, "Hunches", is the
        /// control's name after the filters' own "Filter relationships: " and is never decorated.
        /// </summary>
        private static void HunchesChip(RectTransform toolbar,EpisodeState state,float x,float width,float scale,TMP_FontAsset font,Action<string> refresh)
        {
            bool on=HunchesShown(state);
            var rect=HudPrimitives.Fill(HunchesChipName,toolbar,on ? UiTheme.ActionBlue : UiTheme.GlassFill,16);
            Place(rect,x,0,width,34f*scale);
            UiTheme.AddBorder(rect,16,on ? UiTheme.Glow : new Color(UiTheme.Hairline.r,UiTheme.Hairline.g,UiTheme.Hairline.b,.45f));
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=rect.GetComponent<Image>();
            button.targetGraphic.raycastTarget=true;
            button.onClick.AddListener(()=>{ToggleHunches(state);refresh?.Invoke(SelectedFor(state)?.id);});
            float lead=10f*scale;
            var icon=UiTheme.Icon("eye");
            if(icon!=null)
            {
                var mark=new GameObject("Filter mark",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                mark.rectTransform.SetParent(rect,false);
                mark.rectTransform.anchorMin=mark.rectTransform.anchorMax=new Vector2(0f,.5f);mark.rectTransform.pivot=new Vector2(0f,.5f);
                mark.rectTransform.anchoredPosition=new Vector2(12f*scale,0f);mark.rectTransform.sizeDelta=new Vector2(16f*scale,16f*scale);
                mark.sprite=icon;mark.color=on?Color.white:UiTheme.Heading;mark.preserveAspect=true;mark.raycastTarget=false;
                lead=32f*scale;
            }
            var label=Text(rect,Overhearing.HunchesCaption,13,on?Color.white:UiTheme.Paper,on?UiTheme.Weight.SemiBold:UiTheme.Weight.Medium,scale,font,TextAlignmentOptions.MidlineLeft);
            label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;
            label.rectTransform.offsetMin=new Vector2(lead,0f);label.rectTransform.offsetMax=new Vector2(-6f*scale,0f);
        }

        private static Vector2 Ring(int index, int count, float radius, float stretch)
        {
            if (count <= 0) return Vector2.zero;
            // Top first, clockwise: stable between renders, so the player can build the same
            // spatial memory the cast rail gives them.
            float angle = Mathf.PI * 0.5f - index * (Mathf.PI * 2f / count);
            return new Vector2(Mathf.Cos(angle) * stretch, Mathf.Sin(angle)) * radius;
        }

        private static void Graph(
            RectTransform root, EpisodeState state, ContestantState focus, float scale, TMP_FontAsset font,
            Func<string, Texture> portrait, Action<string> select, Shape shape)
        {
            var area = new GameObject(GraphName, typeof(RectTransform)).GetComponent<RectTransform>();
            area.SetParent(root, false);

            var all = Others(state);
            var others = FilteredOthers(state);
            float radius = shape.Radius;
            float ringExtent = radius + shape.Node * .5f + ChipDrop * scale;
            float height = Mathf.Max(shape.Height, shape.Top + ringExtent * 2f + 12f * scale);
            var element = area.gameObject.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            element.minHeight = height; element.preferredHeight = height;

            // The mockup's title: bold, in the heading blue, lit from above.
            var title = Heading(area, TitleCopy, 22, UiTheme.Heading, scale, font);
            var display = UiTheme.Font(UiTheme.Weight.Bold); if (display != null) title.font = display;
            title.characterSpacing = 2f;
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(UiTheme.Glow, UiTheme.Glow, UiTheme.Heading, UiTheme.Heading);
            title.color = Color.white;
            Place(title.rectTransform, 4f * scale, 0f, 420f * scale, 30f * scale);
            var strap = Text(area, StrapCopy, 13, new Color(UiTheme.Paper.r, UiTheme.Paper.g, UiTheme.Paper.b, .78f), UiTheme.Weight.Regular, scale, font);
            Place(strap.rectTransform, 4f * scale, -32f * scale, 430f * scale, 18f * scale);

            var hub = new GameObject("Hub", typeof(RectTransform)).GetComponent<RectTransform>();
            hub.SetParent(area, false);
            hub.anchorMin = new Vector2(.5f, 1f); hub.anchorMax = new Vector2(.5f, 1f);
            hub.pivot = new Vector2(.5f, .5f);
            // Centred in the room the title leaves, and half the key's width right of centre so
            // the key's card at the lower left stands clear of the ring.
            hub.anchoredPosition = new Vector2(shape.HubShift, -(shape.Top + (height - shape.Top) * .5f));
            hub.sizeDelta = Vector2.zero;

            // Edges first, so the portraits draw over them.
            for (int i = 0; i < others.Count; i++)
                Edge(hub, Vector2.zero, Ring(all.IndexOf(others[i]), all.Count, radius, shape.Stretch), KindOf(state, others[i].id),
                    state.Score(state.playerId, others[i].id), scale);
            // Then the pacts the player has evidence of, between two houseguests both in view: only
            // the pairs AllianceRead returns, so a pact the player has not heard of draws nothing.
            foreach (var (first, second) in AllianceRead.SuspectedPairs(state))
            {
                var a = others.FirstOrDefault(actor => actor.id == first);
                var b = others.FirstOrDefault(actor => actor.id == second);
                if (a == null || b == null) continue;
                SuspectedMarker(hub, Ring(all.IndexOf(a), all.Count, radius, shape.Stretch),
                    Ring(all.IndexOf(b), all.Count, radius, shape.Stretch), scale);
            }
            // And the player's hunches (story rules 12), while their chip shows them: what the player saw, between two
            // houseguests both in view. Never filtered by the real pacts, so a missing line proves nothing.
            if (HunchesShown(state))
                foreach (var hunch in Overhearing.Hunches(state))
                {
                    var a = others.FirstOrDefault(actor => actor.id == hunch.firstId);
                    var b = others.FirstOrDefault(actor => actor.id == hunch.secondId);
                    if (a == null || b == null) continue;
                    HunchMarker(hub, Ring(all.IndexOf(a), all.Count, radius, shape.Stretch),
                        Ring(all.IndexOf(b), all.Count, radius, shape.Stretch), hunch, scale, font);
                }

            string focusId = focus != null ? focus.id : null;
            for (int i = 0; i < others.Count; i++)
                Node(hub, state, others[i], Ring(all.IndexOf(others[i]), all.Count, radius, shape.Stretch), shape.Node, scale, font, portrait,
                    false, others[i].id == focusId, select);

            var player = state.Find(state.playerId);
            if (player != null)
                Node(hub, state, player, Vector2.zero, shape.Player, scale, font, portrait,
                    true, player.id == focusId, select);

            Legend(area, scale, font);
        }

        private static void Edge(RectTransform hub, Vector2 from, Vector2 to, Kind kind, double score, float scale)
        {
            var delta = to - from;
            float length = delta.magnitude;
            if (length <= 1f) return;

            // Thickness carries strength; a neutral edge still draws, thin, because "no strong
            // feeling" and "no relationship recorded" are different states.
            float weight = kind == Kind.Neutral
                ? 1.5f * scale
                : Mathf.Lerp(2f, 5f, Mathf.Clamp01((float)(Math.Abs(score) / 60d))) * scale;
            var tint = EdgeColour(kind);
            var colour = EdgeTint(kind);

            var edge = new GameObject(EdgeName, typeof(RectTransform)).GetComponent<RectTransform>();
            edge.SetParent(hub, false);
            edge.anchorMin = new Vector2(.5f, .5f); edge.anchorMax = new Vector2(.5f, .5f);
            edge.pivot = new Vector2(0f, .5f);
            edge.anchoredPosition = from;
            edge.sizeDelta = new Vector2(length, weight);
            edge.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);

            if (kind != Kind.Neutral)
            {
                // The mockup's lines glow: a soft band of the same hue under the line itself.
                var glow = new GameObject("Segment glow", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                glow.SetParent(edge, false);
                glow.anchorMin = glow.anchorMax = new Vector2(0f, .5f); glow.pivot = new Vector2(0f, .5f);
                glow.anchoredPosition = Vector2.zero; glow.sizeDelta = new Vector2(length, weight * 4.5f);
                var image = glow.GetComponent<Image>();
                image.sprite = UiTheme.SoftLine(); image.color = new Color(tint.r, tint.g, tint.b, .3f); image.raycastTarget = false;
            }
            if (StrokeOf(kind) == Stroke.Dashed)
            {
                // The mockup's dashed line: distrust is a broken connection, drawn as one.
                float dash = 9f * scale, gap = 6f * scale;
                for (float at = 0f; at < length; at += dash + gap)
                    Segment(edge, at, Mathf.Min(dash, length - at), weight, colour);
            }
            else if (StrokeOf(kind) == Stroke.Double)
            {
                // A rivalry, two lines either side of the line's middle, inside the one Edge: a
                // colour-blind player tells it from a friendship by its stroke (A9).
                DoubleBars(weight, scale, out float bar, out float offset);
                Segment(edge, 0f, length, bar, colour, offset);
                Segment(edge, 0f, length, bar, colour, -offset);
            }
            else
            {
                Segment(edge, 0f, length, weight, colour);
            }
        }

        /// <summary>
        /// A pact the player has evidence of, between two faces on the ring: a dashed line in the
        /// secrets' purple, thin, under the faces - a mark of what the player heard, never a reading
        /// of what either of them feels. Its dashes are short and its gaps long, so it never reads as
        /// the key's red distrust.
        /// </summary>
        private static void SuspectedMarker(RectTransform hub, Vector2 from, Vector2 to, float scale)
        {
            var delta = to - from;
            float length = delta.magnitude;
            if (length <= 1f) return;
            float weight = 2f * scale;
            var tint = new Color(UiTheme.Strategic.r, UiTheme.Strategic.g, UiTheme.Strategic.b, .85f);
            var marker = new GameObject(SuspectedMarkerName, typeof(RectTransform)).GetComponent<RectTransform>();
            marker.SetParent(hub, false);
            marker.anchorMin = new Vector2(.5f, .5f); marker.anchorMax = new Vector2(.5f, .5f);
            marker.pivot = new Vector2(0f, .5f);
            marker.anchoredPosition = from;
            marker.sizeDelta = new Vector2(length, weight);
            marker.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            float dash = 6f * scale, gap = 7f * scale;
            for (float at = 0f; at < length; at += dash + gap)
                Segment(marker, at, Mathf.Min(dash, length - at), weight, tint);
        }

        /// <summary>
        /// A hunch between two faces on the ring (§I4): thin, in the paper's ink rather than any standing's hue, so it never
        /// reads as the key's distrust or the purple pact. Its pattern carries the tone without colour: warm a long dash,
        /// scheming short dots, tense a zigzag. Two tones on one pair sit side by side. A hunch with no current sighting
        /// fades. The label at its middle says how sure the player can be: "maybe", "probably", "often", with a "?" on a
        /// scheming one.
        /// </summary>
        private static void HunchMarker(RectTransform hub, Vector2 from, Vector2 to, Overhearing.Hunch hunch, float scale, TMP_FontAsset font)
        {
            var delta = to - from;
            float length = delta.magnitude;
            if (length <= 1f) return;
            float weight = 2f * scale, side = (hunch.tone - HunchTone.Scheming) * 5f * scale;
            var ink = UiTheme.Paper;
            var tint = new Color(ink.r, ink.g, ink.b, hunch.current ? .8f : .3f);
            var marker = new GameObject(HunchMarkerName, typeof(RectTransform)).GetComponent<RectTransform>();
            marker.SetParent(hub, false);
            marker.anchorMin = new Vector2(.5f, .5f); marker.anchorMax = new Vector2(.5f, .5f);
            marker.pivot = new Vector2(0f, .5f);
            marker.anchoredPosition = from;
            marker.sizeDelta = new Vector2(length, weight);
            marker.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            if (hunch.tone == HunchTone.Scheming)
            {
                float dot = 3f * scale, gap = 5f * scale;
                for (float at = 0f; at < length; at += dot + gap)
                    Segment(marker, at, Mathf.Min(dot, length - at), weight, tint, side);
            }
            else if (hunch.tone == HunchTone.Tense)
            {
                // A zigzag: short dashes stepping either side of the line in turn.
                float dash = 6f * scale, step = 2.5f * scale; int turn = 0;
                for (float at = 0f; at < length; at += dash, turn++)
                    Segment(marker, at, Mathf.Min(dash, length - at), weight, tint, side + (turn % 2 == 0 ? step : -step));
            }
            else
            {
                float dash = 16f * scale, gap = 6f * scale;
                for (float at = 0f; at < length; at += dash + gap)
                    Segment(marker, at, Mathf.Min(dash, length - at), weight, tint, side);
            }
            // Upright at the middle, on the hub rather than the turned line.
            var label = Text(hub, Overhearing.Label(hunch), 11, tint, UiTheme.Weight.Medium, scale, font, TextAlignmentOptions.Center);
            label.gameObject.name = HunchLabelName;
            label.raycastTarget = false;
            var normal = new Vector2(-delta.y, delta.x) / length;
            Centre(label.rectTransform, from + delta * .5f + normal * (side + 9f * scale), 72f * scale, 16f * scale);
        }

        /// <summary>One bar of a line, <paramref name="offset"/> across it from its middle (a double line's two bars).</summary>
        private static void Segment(RectTransform edge, float at, float length, float weight, Color colour, float offset = 0f)
        {
            var bar = HudPrimitives.Fill(SegmentName, edge, colour, 1);
            bar.anchorMin = new Vector2(0f, .5f); bar.anchorMax = new Vector2(0f, .5f);
            bar.pivot = new Vector2(0f, .5f);
            bar.anchoredPosition = new Vector2(at, offset);
            bar.sizeDelta = new Vector2(length, weight);
        }

        private static void Node(
            RectTransform hub, EpisodeState state, ContestantState actor, Vector2 position, float diameter,
            float scale, TMP_FontAsset font, Func<string, Texture> portrait, bool isPlayer, bool selected,
            Action<string> select)
        {
            // One rim for everyone - the mockup's glowing blue - and the accent for the player. The
            // reading is the line's colour and the column's tile; on the face it was a third copy
            // that made the web read as a ring of different-coloured coins.
            var ring = isPlayer ? UiTheme.Accent : UiTheme.Glow;

            // The node is a button so the column can be pointed at anyone. Its GameObject carries
            // the houseguest's name, decorated, which is what the keyboard restore and a screen
            // reader identify it by; the chip below carries the given name the mockup shows.
            float hit = diameter + 14f * scale;
            var holder = new GameObject(NodeName(actor.name), typeof(RectTransform), typeof(Image), typeof(Button))
                .GetComponent<RectTransform>();
            holder.SetParent(hub, false);
            Centre(holder, position, hit, hit);
            var image = holder.GetComponent<Image>();
            image.sprite = UiTheme.Circle();
            image.type = Image.Type.Simple;
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            var button = holder.GetComponent<Button>();
            button.targetGraphic = image;
            var colours = button.colors;
            colours.normalColor = new Color(1f, 1f, 1f, 0f);
            colours.highlightedColor = new Color(1f, 1f, 1f, .12f);
            colours.selectedColor = colours.highlightedColor;
            colours.pressedColor = new Color(1f, 1f, 1f, .25f);
            button.colors = colours;
            string id = actor.id;
            button.onClick.AddListener(() =>
            {
                Select(state, id);
                select?.Invoke(id);
            });

            // A soft glow behind every face, strongest on the player's: the mockup's nodes are lit.
            var lit = UiTheme.Pack(PackArt.GlowCyan);
            if (lit != null)
            {
                var glow = new GameObject("Node glow", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                glow.SetParent(holder, false);
                float reach = (diameter + 2f * RingWidth * scale) * 1.55f;
                Centre(glow, Vector2.zero, reach, reach);
                var glowImage = glow.GetComponent<Image>();
                glowImage.sprite = lit; glowImage.preserveAspect = true; glowImage.raycastTarget = false;
                glowImage.color = new Color(1f, 1f, 1f, isPlayer ? .7f : .28f);
            }
            if (selected)
            {
                // The mockup's selection ring on the houseguest being read: the pack's ring, its
                // bright rim a few units outside the portrait's.
                var ringArt = UiTheme.Pack(PackArt.NodeSelected);
                float across = ringArt != null ? 1.364f * (diameter + 2f * RingWidth * scale) + 8f * scale : diameter + 18f * scale;
                var halo = HudPrimitives.Disc("Halo", holder, ringArt != null ? Color.white : new Color(UiTheme.Glow.r, UiTheme.Glow.g, UiTheme.Glow.b, .35f));
                if (ringArt != null) { var ringImage = halo.GetComponent<Image>(); ringImage.sprite = ringArt; ringImage.preserveAspect = true; }
                Centre(halo, Vector2.zero, across, across);
            }

            var rim = HudPrimitives.Portrait(holder, portrait != null ? portrait(actor.id) : null, ring, diameter, RingWidth * scale, false);
            Centre(rim, Vector2.zero, rim.sizeDelta.x, rim.sizeDelta.y);
            HudPrimitives.AddRoleMark(rim, MarkFor(state, actor), rim.sizeDelta.x);
            MoodBadge(rim, actor.mood, diameter, scale);

            var chip = NameChip(holder, isPlayer ? "YOU" : GivenName(actor.name),
                isPlayer ? UiTheme.Accent : UiTheme.Paper, hit, scale, font, diameter >= 80f * scale);
            chip.anchorMin = new Vector2(.5f, 0f); chip.anchorMax = new Vector2(.5f, 0f);
            chip.pivot = new Vector2(.5f, 1f);
            chip.anchoredPosition = new Vector2(0f, 4f * scale);
        }

        private static HudPrimitives.RoleMark MarkFor(EpisodeState state, ContestantState actor)
        {
            if (actor.id == state.hohId) return HudPrimitives.RoleMark.HeadOfHousehold;
            if (actor.id == state.vetoHolderId) return HudPrimitives.RoleMark.VetoHolder;
            if (state.nominees != null && state.nominees.Contains(actor.id)) return HudPrimitives.RoleMark.Nominee;
            return HudPrimitives.RoleMark.None;
        }

        /// <summary>The mood face on a portrait's lower shoulder, in the mood's colour.</summary>
        private static void MoodBadge(RectTransform rim, string mood, float diameter, float scale)
        {
            float size = Mathf.Max(16f, diameter * .36f);
            var outline = HudPrimitives.Disc("Mood rim", rim, UiTheme.Ink);
            outline.anchorMin = new Vector2(1f, 0f); outline.anchorMax = new Vector2(1f, 0f);
            outline.pivot = new Vector2(.5f, .5f);
            outline.anchoredPosition = new Vector2(-size * .3f, size * .3f);
            outline.sizeDelta = new Vector2(size + 3f * scale, size + 3f * scale);
            var badge = HudPrimitives.Disc("Mood", rim, MoodColour(mood));
            badge.anchorMin = new Vector2(1f, 0f); badge.anchorMax = new Vector2(1f, 0f);
            badge.pivot = new Vector2(.5f, .5f);
            badge.anchoredPosition = new Vector2(-size * .3f, size * .3f);
            badge.sizeDelta = new Vector2(size, size);

            var glyph = UiTheme.Icon(MoodIcon(mood)) ?? UiTheme.Icon("mood-neutral");
            if (glyph == null)
            {
                var pip = HudPrimitives.Disc("Face", badge, MoodColour(mood));
                Centre(pip, Vector2.zero, size * .55f, size * .55f);
                return;
            }
            var art = new GameObject("Face", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            art.SetParent(badge, false);
            Centre(art, Vector2.zero, size * .82f, size * .82f);
            var image = art.GetComponent<Image>();
            // The face drawn dark on the mood's colour, as the mockup draws its mood badges.
            image.sprite = glyph; image.color = UiTheme.Ink;
            image.preserveAspect = true; image.raycastTarget = false;
        }

        private static RectTransform NameChip(Transform parent, string word, Color tint, float availableWidth, float scale, TMP_FontAsset font,
            bool large = false)
        {
            // A legal custom name may be a 100-character word. Keep its label within its
            // node's reserved width; selecting the named button reveals the full identity.
            float letter = large ? 9f : 7.4f;
            float width = Mathf.Min(availableWidth,Mathf.Max(40f, word.Length * letter + 20f) * scale);
            float height = (large ? 24f : 19f) * scale;
            var chip = HudPrimitives.Fill("Name chip", parent, new Color(UiTheme.Background.r, UiTheme.Background.g, UiTheme.Background.b, .92f), 7);
            chip.sizeDelta = new Vector2(width, height);
            UiTheme.PackSliced(chip.GetComponent<Image>(), PackArt.Nameplate, 6f * scale);
            UiTheme.AddBorder(chip, 7, new Color(UiTheme.Hairline.r, UiTheme.Hairline.g, UiTheme.Hairline.b, .7f));
            var label = Text(chip, word, large ? 15 : 12, tint, UiTheme.Weight.Medium, scale, font, TextAlignmentOptions.Center);
            label.enableAutoSizing = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(4f, 0f); label.rectTransform.offsetMax = new Vector2(-4f, 0f);
            return chip;
        }

        /// <summary>
        /// The key, on its own card at the web's lower left as mockup-07 draws it: what each line
        /// means, what each mark on a face means, and the caveat that all of it is the player's
        /// reading. It was a strip under the ring, which cost the ring a hundred units of height.
        /// </summary>
        private static void Legend(RectTransform area, float scale, TMP_FontAsset font)
        {
            const bool side = true;
            var legend = new GameObject(LegendName, typeof(RectTransform)).GetComponent<RectTransform>();
            legend.SetParent(area, false);
            legend.anchorMin = legend.anchorMax = Vector2.zero; legend.pivot = Vector2.zero;
            legend.anchoredPosition = Vector2.zero;
            legend.sizeDelta = new Vector2(LegendWidth * scale, LegendTall * scale);

            // The key on a card of its own, as the mockup draws it, behind everything it holds.
            var card = new GameObject("Legend card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            card.SetParent(legend, false);
            card.SetAsFirstSibling();
            card.anchorMin = Vector2.zero; card.anchorMax = Vector2.one;
            card.offsetMin = Vector2.zero; card.offsetMax = Vector2.zero;
            var ground = card.GetComponent<Image>();
            ground.raycastTarget = false;
            if (!UiTheme.PackSliced(ground, PackArt.PanelResting, 12f * scale)) UiTheme.Style(ground, UiTheme.GlassFill, 10);

            var heading = Text(legend, "Relationship legend", 14, UiTheme.Paper, UiTheme.Weight.SemiBold, scale, font);
            Place(heading.rectTransform, 12f * scale, -10f * scale, (LegendWidth - 24f) * scale, 20f * scale);
            // Six lines, three marks and the caveat in the card's 278 units: a row is 19 units so the
            // suspected pact's line fits without the card growing over the ring.
            float cell = 128f * scale, rowHeight = 19f * scale, top = 38f * scale;
            var lines = new[]
            {
                ("Friendship", Kind.Friendship),
                ("Alliance", Kind.Alliance),
                ("Rivalry", Kind.Rivalry),
                ("Distrust", Kind.Distrust),
                ("Neutral", Kind.Neutral),
            };
            for (int i = 0; i < lines.Length; i++)
            {
                float x = 12f * scale + (side ? 0 : i % 3) * cell;
                float y = -top - (side ? i : i / 3) * rowHeight;
                var (caption, kind) = lines[i];
                var tint = EdgeColour(kind);
                float weight = (kind == Kind.Neutral ? 1.5f : 3f) * scale;
                // Each sample in its line's own stroke (StrokeOf), centred 10 units down its 19-unit row.
                var stroke = StrokeOf(kind);
                if (stroke == Stroke.Dashed)
                {
                    for (float at = 0f; at < 22f; at += 8f)
                    {
                        var dash = HudPrimitives.Fill(LegendSampleName, legend, tint, 1);
                        Place(dash, x + at * scale, y - (10f * scale - weight * .5f), 5f * scale, weight);
                    }
                }
                else if (stroke == Stroke.Double)
                {
                    // Rivalry's two lines, as the web draws them (A9).
                    DoubleBars(weight, scale, out float bar, out float offset);
                    foreach (float across in new[] { offset, -offset })
                    {
                        var sample = HudPrimitives.Fill(LegendSampleName, legend, tint, 1);
                        Place(sample, x, y - (10f * scale - across - bar * .5f), 22f * scale, bar);
                    }
                }
                else
                {
                    var sample = HudPrimitives.Fill(LegendSampleName, legend, tint, 1);
                    Place(sample, x, y - (10f * scale - weight * .5f), 22f * scale, weight);
                }
                var text = Text(legend, caption, 12, UiTheme.Muted, UiTheme.Weight.Regular, scale, font);
                Place(text.rectTransform, x + 28f * scale, y - 1f * scale, cell - 30f * scale, 18f * scale);
            }
            {
                // The one line between two others: a pact the player has heard of (SuspectedMarker),
                // short purple dashes, thinner than distrust's red.
                float x = 12f * scale, y = -top - lines.Length * rowHeight;
                var tint = new Color(UiTheme.Strategic.r, UiTheme.Strategic.g, UiTheme.Strategic.b, .85f);
                for (float at = 0f; at < 22f; at += 6.5f)
                {
                    var dash = HudPrimitives.Fill("Sample", legend, tint, 1);
                    Place(dash, x + at * scale, y - 9f * scale, 3f * scale, 2f * scale);
                }
                var text = Text(legend, SuspectedLegendCopy, 12, UiTheme.Muted, UiTheme.Weight.Regular, scale, font);
                Place(text.rectTransform, x + 28f * scale, y - 1f * scale, (LegendWidth - 40f) * scale, 18f * scale);
            }

            // The marks a face can carry. Drawn from the same sprites the cast rail pins on.
            var marks = new[]
            {
                ("crown", "HoH", UiTheme.Gold),
                ("veto-token", "Veto", UiTheme.Gold),
                ("target", "Nominee", UiTheme.Danger),
            };
            float markRow = -top - (side ? 6.3f : 2f) * rowHeight;
            for (int i = 0; i < marks.Length; i++)
            {
                float x = 12f * scale + (side ? 0 : i) * cell;
                float markY = markRow - (side ? i * rowHeight : 0f);
                var (icon, caption, tint) = marks[i];
                var glyph = UiTheme.Icon(icon);
                if (glyph != null)
                {
                    var art = new GameObject("Key glyph", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                    art.SetParent(legend, false);
                    Place(art, x + 4f * scale, markY - 3f * scale, 13f * scale, 13f * scale);
                    var image = art.GetComponent<Image>();
                    image.sprite = glyph; image.color = tint;
                    image.raycastTarget = false; image.preserveAspect = true;
                }
                else
                {
                    var pip = HudPrimitives.Disc("Key", legend, tint);
                    Place(pip, x + 5f * scale, markY - 4f * scale, 10f * scale, 10f * scale);
                }
                var text = Text(legend, caption, 12, UiTheme.Muted, UiTheme.Weight.Regular, scale, font);
                Place(text.rectTransform, x + 28f * scale, markY - 1f * scale, cell - 30f * scale, 18f * scale);
            }

            // The caveat the notebook used to repeat in its title: it belongs with the key.
            var note = Text(legend, PerspectiveCopy, 12, UiTheme.Muted, UiTheme.Weight.Regular, scale, font);
            note.textWrappingMode = TextWrappingModes.Normal;
            note.rectTransform.anchorMin = new Vector2(0f, 1f); note.rectTransform.anchorMax = new Vector2(1f, 1f);
            note.rectTransform.pivot = new Vector2(.5f, 1f);
            note.rectTransform.anchoredPosition = new Vector2(0f, -top - (side ? 9.4f : 3f) * rowHeight - 2f * scale);
            note.rectTransform.offsetMin = new Vector2(12f * scale, note.rectTransform.offsetMin.y);
            note.rectTransform.offsetMax = new Vector2(-12f * scale, note.rectTransform.offsetMax.y);
            note.rectTransform.sizeDelta = new Vector2(note.rectTransform.sizeDelta.x, (side ? 54f : 36f) * scale);
        }

        // ------------------------------------------------------------------ the column

        private static void Column(
            RectTransform root, EpisodeState state, ContestantState focus, float scale, TMP_FontAsset font,
            Func<string, Texture> portrait, float height, Action openAlliances = null)
        {
            var scrollRoot=HudPrimitives.Fill(DetailsScrollName,root,new Color(0,0,0,0),UiTheme.GlassRadius);
            scrollRoot.GetComponent<Image>().raycastTarget=true;
            var element=scrollRoot.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth=element.minWidth=ColumnWidth*scale+14f;
            element.preferredHeight=element.minHeight=height;element.flexibleWidth=0;
            var scroll=scrollRoot.gameObject.AddComponent<ScrollRect>();
            var viewport=new GameObject("Details viewport",typeof(RectTransform),typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(scrollRoot,false);viewport.anchorMin=Vector2.zero;viewport.anchorMax=Vector2.one;
            viewport.offsetMin=new Vector2(0,36f*scale);viewport.offsetMax=new Vector2(-14,0);
            var column = new GameObject(ColumnName, typeof(RectTransform)).GetComponent<RectTransform>();
            column.SetParent(viewport, false);
            column.anchorMin=new Vector2(0,1);column.anchorMax=Vector2.one;column.pivot=new Vector2(.5f,1);column.sizeDelta=Vector2.zero;
            column.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll.content=column;scroll.viewport=viewport;scroll.horizontal=false;scroll.vertical=true;
            scroll.scrollSensitivity=28;scroll.movementType=ScrollRect.MovementType.Clamped;
            var track=HudPrimitives.Fill("Details scrollbar",scrollRoot,UiTheme.Surface,3);
            track.anchorMin=new Vector2(1,0);track.anchorMax=Vector2.one;track.pivot=new Vector2(1,.5f);
            track.offsetMin=new Vector2(-9,36f*scale);track.offsetMax=Vector2.zero;
            var handle=HudPrimitives.Fill("Details handle",track,UiTheme.Accent,3);
            handle.anchorMin=Vector2.zero;handle.anchorMax=Vector2.one;handle.offsetMin=handle.offsetMax=Vector2.zero;
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;
            bar.handleRect=handle;bar.targetGraphic=handle.GetComponent<Image>();bar.targetGraphic.raycastTarget=true;
            scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            DetailsScrollButton(scrollRoot,scroll,"Read earlier details",0,1,scale,font);
            DetailsScrollButton(scrollRoot,scroll,"Read later details",1,-1,scale,font);
            var stack = column.gameObject.AddComponent<VerticalLayoutGroup>();
            int pad = Mathf.RoundToInt(12f * scale);
            stack.padding = new RectOffset(pad, pad, pad, pad);
            stack.spacing = 6f * scale;
            stack.childAlignment = TextAnchor.UpperLeft;
            stack.childControlWidth = true; stack.childControlHeight = true;
            stack.childForceExpandWidth = true; stack.childForceExpandHeight = false;

            // The glass sits behind the stack, outside the layout, stretched to whatever height the
            // rows come to. Glass() adds its glow and hairline as children of the panel, which is
            // why the panel is not the layout group itself.
            var glass = HudPrimitives.Fill("Glass", column, UiTheme.GlassFill, UiTheme.GlassRadius);
            UiTheme.PackSliced(glass.GetComponent<Image>(), PackArt.SideInfoPanel, 14f * scale);
            UiTheme.AddBorder(glass, UiTheme.GlassRadius, new Color(UiTheme.Hairline.r,UiTheme.Hairline.g,UiTheme.Hairline.b,.3f));
            glass.anchorMin = Vector2.zero; glass.anchorMax = Vector2.one;
            glass.offsetMin = Vector2.zero; glass.offsetMax = Vector2.zero;
            glass.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            glass.SetAsFirstSibling();

            if (focus == null)
            {
                Note(column, "Nothing to read yet.", scale, font);
                return;
            }

            bool isPlayer = focus.isPlayer || focus.id == state.playerId;
            Header(column, state, focus, isPlayer, scale, font, portrait);
            Stats(column, state, focus, isPlayer, scale, font);
            if (!isPlayer) ProfileLinkRow(column, focus, scale, font);

            if (isPlayer)
            {
                // Under the player's own counts, the way to every pact behind the Alliances figure.
                if (openAlliances != null) AlliancesDoor(column, scale, font, openAlliances);
                var allies = Allies(state);
                SectionHeading(column, AlliesHeading, allies.Count, scale, font);
                if (allies.Count == 0) Note(column, "No one yet.", scale, font);
                foreach (var ally in allies.Take(ListLimit))
                    PersonRow(column, state, ally, UiTheme.Allied, scale, font, portrait);

                var rivals = Rivals(state);
                SectionHeading(column, RivalsHeading, rivals.Count, scale, font);
                if (rivals.Count == 0) Note(column, "No one yet.", scale, font);
                foreach (var rival in rivals.Take(ListLimit))
                    PersonRow(column, state, rival, UiTheme.Conflict, scale, font, portrait);

                // The player's memories as they may know them (KnownBallots.PlayerMemories; decision 4).
                var secrets = KnownBallots.PlayerMemories(state)
                    .OrderByDescending(m => m.week).ToList();
                SectionHeading(column, SecretsHeading, secrets.Count, scale, font);
                if (secrets.Count == 0) Note(column, "Nothing yet.", scale, font);
                foreach (var secret in secrets.Take(ListLimit))
                    TextRow(column, secret.isPrivate ? "eye" : "journal", UiTheme.Strategic,
                        NarrativeDisplay.Render(state, MemoryWords.Said(state, secret)), scale, font);
                HunchRows(column, state, null, scale, font);
            }
            else
            {
                var between = new List<string>();
                foreach (var alliance in state.alliances.Where(a => a.active && a.members.Contains(state.playerId) && a.members.Contains(focus.id)))
                    between.Add(alliance.name + " · " + Localisation.Text("alliance"));
                // Their vote promise, ended by their ballot, is told once the player knows that ballot
                // (KnownBallots.PromiseOutcomeKnown; decision 4), as the houseguest's notes tell it.
                foreach (var promise in CommitmentReferences.Promises(state).Where(p =>
                             (p.fromId == state.playerId && p.toId == focus.id) || (p.fromId == focus.id && p.toId == state.playerId)))
                    between.Add((promise.fromId == state.playerId
                                    ? Localisation.Text("You promised") + " " + PromiseWord(promise.kind)
                                    : GivenName(focus.name) + " " + Localisation.Text("promised you") + " " + PromiseWord(promise.kind))
                                + " · " + (KnownBallots.PromiseOutcomeKnown(state, promise) ? promise.status.ToString() : KnownBallots.Unresolved));
                // Deals, which this block has never listed. A player can stake their word on not
                // nominating somebody, or on using the veto for them, and the only place that
                // commitment appeared was the panel where it was made - so it was forgotten until
                // DealResolution took up to forty-five points off for breaking it. Promises and
                // alliances were both here from the start; the newer of the two systems was not.
                foreach (var deal in CommitmentReferences.Deals(state).Where(item => DealStatus.Binds(item.status)
                             && ((item.proposerId == state.playerId && item.recipientId == focus.id)
                                 || (item.proposerId == focus.id && item.recipientId == state.playerId))))
                {
                    string subject = string.IsNullOrEmpty(deal.targetId) ? null
                        : state.Find(deal.targetId)?.name;
                    between.Add(DealKind.Title(deal.type)
                        + (subject == null ? string.Empty : " \u00b7 " + subject)
                        + " \u00b7 " + Localisation.Text(DealStakes(deal.trustImpact)));
                }
                SectionHeading(column, BetweenHeading, between.Count, scale, font);
                if (between.Count == 0) Note(column, "No deals, promises or alliances between you.", scale, font);
                foreach (var line in between.Take(ListLimit))
                    TextRow(column, "handshake", UiTheme.AccentDeep, line, scale, font);

                // A memory of a vote deal's or a vote promise's ending tells the ballot that ended
                // it: left out while that ballot is not the player's to know (KnownBallots; decision 4).
                var known = KnownBallots.PlayerMemories(state).Where(m => m.subjectId == focus.id)
                    .OrderByDescending(m => m.week).ToList();
                SectionHeading(column, KnownHeading, known.Count, scale, font);
                if (known.Count == 0) Note(column, "Nothing recorded yet.", scale, font);
                foreach (var memory in known.Take(ListLimit))
                    TextRow(column, memory.isPrivate ? "eye" : "journal", UiTheme.Strategic,
                        Localisation.Text("Week") + " " + memory.week + ": " + NarrativeDisplay.Render(state, MemoryWords.Said(state, memory)), scale, font);
                HunchRows(column, state, focus.id, scale, font);

                var record = state.relationships.FirstOrDefault(r => r.fromId == state.playerId && r.toId == focus.id);
                var history = record != null
                    ? record.events.Where(e => !string.IsNullOrEmpty(e.description)
                        && !KnownBallots.TellsAnUnknownBallot(state, focus.id, e.description, e.week)).OrderByDescending(e => e.sequence).ToList()
                    : new List<RelationshipEventState>();
                SectionHeading(column, HistoryHeading, history.Count, scale, font);
                if (history.Count == 0) Note(column, "Nothing yet.", scale, font);
                foreach (var entry in history.Take(ListLimit))
                    TextRow(column, entry.impactScore >= 0 ? "heart" : "target",
                        entry.impactScore >= 0 ? UiTheme.Allied : UiTheme.Conflict,
                        Localisation.Text("Week") + " " + entry.week + " · " + NarrativeDisplay.Render(state, entry.description), scale, font);
            }
        }

        /// <summary>
        /// The player's hunches in the side column (story rules 12, §I4): "Your hunch: Maya and Taylor seem close (noticed
        /// in weeks 4 and 5).", those naming <paramref name="aboutId"/> when given. Nothing at all, heading included, while
        /// there are none, so a season below 12 reads as it always has.
        /// </summary>
        private static void HunchRows(RectTransform column, EpisodeState state, string aboutId, float scale, TMP_FontAsset font)
        {
            var hunches = Overhearing.Hunches(state).Where(h => aboutId == null || h.firstId == aboutId || h.secondId == aboutId).ToList();
            if (hunches.Count == 0) return;
            SectionHeading(column, HunchesHeading, hunches.Count, scale, font);
            foreach (var hunch in hunches.Take(ListLimit))
                TextRow(column, "eye", hunch.current ? UiTheme.Paper : UiTheme.Muted, Overhearing.Line(state, hunch), scale, font);
        }

        /// <summary>
        /// The column's link to the notebook's alliances page (menu slice 3: a plain link, no longer a
        /// door): the pact mark and its caption underlined in the accent, on a quiet ground that shows
        /// the keyboard's focus. It opens the same page, with its tab strip, as the strip itself. The
        /// caption is the control's name and its key; nothing is ever appended to it.
        /// </summary>
        private static void AlliancesDoor(RectTransform column, float scale, TMP_FontAsset font, Action open)
        {
            var row = Row(column, 42f * scale);
            var rect = HudPrimitives.Fill(AlliancesDoorCaption, row, UiTheme.GlassFill, 8);
            rect.anchorMin = new Vector2(0f, .5f); rect.anchorMax = new Vector2(1f, .5f); rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(0f, 36f * scale);
            var ground = rect.GetComponent<Image>();
            ground.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = ground;
            button.onClick.AddListener(() => open());
            float lead = 12f * scale;
            var glyph = UiTheme.Icon("handshake");
            if (glyph != null)
            {
                var mark = new GameObject("Door mark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                mark.rectTransform.SetParent(rect, false);
                mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(0f, .5f);
                mark.rectTransform.pivot = new Vector2(0f, .5f);
                mark.rectTransform.anchoredPosition = new Vector2(12f * scale, 0f);
                mark.rectTransform.sizeDelta = new Vector2(16f * scale, 16f * scale);
                mark.sprite = glyph; mark.color = UiTheme.AccentDeep; mark.preserveAspect = true; mark.raycastTarget = false;
                lead = 36f * scale;
            }
            var label = Text(rect, AlliancesDoorCaption, 14, UiTheme.Accent, UiTheme.Weight.Medium, scale, font, TextAlignmentOptions.MidlineLeft);
            label.fontStyle |= FontStyles.Underline;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(lead, 0f); label.rectTransform.offsetMax = new Vector2(-30f * scale, 0f);
        }

        private static void DetailsScrollButton(RectTransform parent,ScrollRect scroll,string caption,int slot,int direction,float scale,TMP_FontAsset font)
        {
            // A quiet glass pill with the way it scrolls drawn on it, as the rest of the column's
            // controls are. A bare fill read as two stray words under the column.
            var rect=HudPrimitives.Fill(caption,parent,UiTheme.GlassFill,6);
            UiTheme.AddBorder(rect,6,new Color(UiTheme.Hairline.r,UiTheme.Hairline.g,UiTheme.Hairline.b,.45f));
            rect.anchorMin=rect.anchorMax=new Vector2(slot*.5f,0);rect.pivot=Vector2.zero;
            // Clear of the page's foot, which clipped the pills' lower edges.
            rect.anchoredPosition=new Vector2(slot==0?0:3f,6f*scale);rect.sizeDelta=new Vector2((ColumnWidth*scale+14f)/2f-3f,30f*scale);
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=rect.GetComponent<Image>();button.targetGraphic.raycastTarget=true;
            button.onClick.AddListener(()=>{Canvas.ForceUpdateCanvases();float travel=scroll.content.rect.height-scroll.viewport.rect.height;
                if(travel>1){scroll.StopMovement();scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+direction*scroll.viewport.rect.height*.75f/travel);}});
            var label=Text(rect,slot==0?"Scroll up":"Scroll down",12,UiTheme.Paper,UiTheme.Weight.Medium,scale,font,TextAlignmentOptions.Center);
            label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;
            label.rectTransform.offsetMin=new Vector2(22f*scale,0f);label.rectTransform.offsetMax=Vector2.zero;
            var mark=HudPrimitives.Chevron(rect,UiTheme.Accent,10f*scale);
            mark.anchorMin=mark.anchorMax=new Vector2(0f,.5f);mark.pivot=new Vector2(.5f,.5f);
            mark.anchoredPosition=new Vector2(20f*scale,0f);
            // The chevron points right; a quarter turn either way points it up or down.
            mark.localRotation=Quaternion.Euler(0f,0f,slot==0?90f:-90f);
        }

        /// <summary>
        /// What a promise was for, in the words the player was given when they made it.
        ///
        /// <para>Public because the notebook printed the raw C# enum instead - "AllianceLoyalty ·
        /// Dana → You · Active" - and a third private copy of this switch is how the first two came
        /// to disagree. This one is localised; DecisionContext has an unlocalised twin that should
        /// come here too.</para>
        /// </summary>
        public static string PromiseWord(PromiseKind kind)
        {
            switch (kind)
            {
                case PromiseKind.Safety: return Localisation.Text("safety");
                case PromiseKind.Vote: return Localisation.Text("a vote");
                case PromiseKind.FinalTwo: return Localisation.Text("a final two");
                case PromiseKind.AllianceLoyalty: return Localisation.Text("alliance loyalty");
                case PromiseKind.Information: return Localisation.Text("information");
                default: return kind.ToString();
            }
        }

        /// <summary>The portrait, the name, who they are, and the mood and status chips.</summary>
        private static void Header(
            RectTransform column, EpisodeState state, ContestantState focus, bool isPlayer, float scale,
            TMP_FontAsset font, Func<string, Texture> portrait)
        {
            var row = Row(column, 84f * scale);
            // The face the column reads, large and lit as mockup-07's card leads with it.
            float face = 96f * scale;
            var kind = isPlayer ? Kind.Neutral : KindOf(state, focus.id);
            var lit = UiTheme.Pack(PackArt.GlowCyan);
            if (lit != null)
            {
                var glow = new GameObject("Face glow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                glow.rectTransform.SetParent(row, false);
                glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0f, 1f);
                glow.rectTransform.pivot = new Vector2(.5f, .5f);
                glow.rectTransform.sizeDelta = new Vector2(face * 1.7f, face * 1.7f);
                glow.rectTransform.anchoredPosition = new Vector2(face * .5f, -face * .5f);
                glow.sprite = lit; glow.color = new Color(1f, 1f, 1f, .45f); glow.preserveAspect = true; glow.raycastTarget = false;
            }
            var rim = HudPrimitives.Portrait(row, portrait != null ? portrait(focus.id) : null,
                isPlayer ? UiTheme.Accent : RingColour(kind), face, RingWidth * scale, false);
            rim.anchorMin = new Vector2(0f, 1f); rim.anchorMax = new Vector2(0f, 1f);
            rim.pivot = new Vector2(0f, 1f);
            rim.anchoredPosition = new Vector2(0f, 0f);
            HudPrimitives.AddRoleMark(rim, MarkFor(state, focus), rim.sizeDelta.x);

            float left = face + 14f * scale;
            float width = (ColumnWidth - 24f) * scale - left;
            var name = Heading(row, focus.name ?? string.Empty, 17, UiTheme.Paper, scale, font);
            name.characterSpacing = 0f;
            name.enableAutoSizing = false;
            name.textWrappingMode = TextWrappingModes.Normal;
            float nameHeight = Mathf.Max(24f * scale,name.GetPreferredValues(name.text,width,float.PositiveInfinity).y + 2f * scale);
            Place(name.rectTransform, left, -1f * scale, width, nameHeight);
            var rowSize = row.GetComponent<LayoutElement>();
            rowSize.minHeight = rowSize.preferredHeight = Mathf.Max(face + 8f * scale, nameHeight + 60f * scale);

            string line = isPlayer ? Localisation.Text("You") : CardLine(focus) ?? Localisation.Text("Houseguest");
            var who = Text(row, line, 12, UiTheme.Muted, UiTheme.Weight.Regular, scale, font);
            Fit(who, 9f * scale);
            Place(who.rectTransform, left, -nameHeight - 2f * scale, width, 18f * scale);

            // Mood and status as pills, the way the mockup tags a houseguest. Both restate what
            // the glyphs on the portrait already show, in words.
            float x = left;
            string mood = string.IsNullOrEmpty(focus.mood) ? "Neutral" : focus.mood;
            x += Chip(row, mood, MoodColour(mood), x, -nameHeight - 24f * scale, scale) + 6f * scale;
            string badge = focus.id == state.hohId ? "HOH"
                : focus.id == state.vetoHolderId ? "VETO"
                : state.nominees != null && state.nominees.Contains(focus.id) ? "NOM" : null;
            if (badge != null) Chip(row, badge, badge == "NOM" ? UiTheme.Danger : UiTheme.Gold, x, -nameHeight - 24f * scale, scale);
        }

        /// <summary>Three tiles: counts for the player, the reading for anyone else.</summary>
        private static void Stats(
            RectTransform column, EpisodeState state, ContestantState focus, bool isPlayer, float scale, TMP_FontAsset font)
        {
            var row = Row(column, 66f * scale);
            var rule = HudPrimitives.Fill("Rule", row, UiTheme.Outline, 1);
            rule.anchorMin = new Vector2(0f, 1f); rule.anchorMax = new Vector2(1f, 1f);
            rule.pivot = new Vector2(.5f, 1f);
            rule.anchoredPosition = Vector2.zero;
            rule.sizeDelta = new Vector2(0f, 1f);

            (string icon, string value, string caption, Color tint)[] tiles;
            if (isPlayer)
            {
                tiles = new[]
                {
                    ("handshake", Allies(state).Count.ToString(), "Allies", UiTheme.Allied),
                    ("target", Rivals(state).Count.ToString(), "Rivals", UiTheme.Conflict),
                    ("people", state.alliances.Count(a => a.active && a.members.Contains(state.playerId)).ToString(), "Alliances", UiTheme.AccentDeep),
                };
            }
            else
            {
                // Your trust is the one trust chip (menu slice 3): its figure, sign and shape, drawn
                // below in place of the tile's number. The five-band "Standing" word said it a second way.
                tiles = new[]
                {
                    (TrustTile, TrustChip.Figure(state.Score(state.playerId, focus.id)), TrustChip.Label, UiTheme.Muted),
                    ("people", state.alliances.Count(a => a.active && a.members.Contains(state.playerId) && a.members.Contains(focus.id)).ToString(), "Shared", UiTheme.AccentDeep),
                };
            }

            float width = (ColumnWidth - 24f) * scale / tiles.Length;
            for (int i = 0; i < tiles.Length; i++)
            {
                var (icon, value, caption, tint) = tiles[i];
                float x = i * width;
                if (icon == TrustTile)
                {
                    var chip = TrustChip.Build(row, state.Score(state.playerId, focus.id), Mathf.Round(16f * scale), scale, false);
                    chip.anchorMin = chip.anchorMax = new Vector2(0f, 1f);
                    chip.pivot = new Vector2(.5f, .5f);
                    chip.anchoredPosition = new Vector2(x + width * .5f, -18f * scale);
                    var trustCaption = Text(row, caption, 10, UiTheme.Muted, UiTheme.Weight.Regular, scale, font, TextAlignmentOptions.Center);
                    Fit(trustCaption, 8f * scale);
                    Place(trustCaption.rectTransform, x, -46f * scale, width, 16f * scale);
                    continue;
                }
                var glyph = UiTheme.Icon(icon);
                if (glyph != null)
                {
                    var art = new GameObject("Stat glyph", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                    art.SetParent(row, false);
                    Place(art, x + width * .5f - 7f * scale, -7f * scale, 14f * scale, 14f * scale);
                    var image = art.GetComponent<Image>();
                    image.sprite = glyph; image.color = tint;
                    image.raycastTarget = false; image.preserveAspect = true;
                }
                var number = Heading(row, value, 16, UiTheme.Paper, scale, font, TextAlignmentOptions.Center);
                number.characterSpacing = 0f;
                Fit(number, 10f * scale);
                Place(number.rectTransform, x, -23f * scale, width, 22f * scale);
                var label = Text(row, caption, 10, UiTheme.Muted, UiTheme.Weight.Regular, scale, font, TextAlignmentOptions.Center);
                Fit(label, 8f * scale);
                Place(label.rectTransform, x, -46f * scale, width, 16f * scale);
            }
        }

        /// <summary>The stats tile that is the trust chip, by a name no icon has.</summary>
        private const string TrustTile = "trust chip";

        /// <summary>
        /// The link under a chosen houseguest's head to their profile (menu slice 3, N6 ii): their
        /// name's caption, underlined, with a chevron saying it leads somewhere. The HUD wires it.
        /// </summary>
        private static void ProfileLinkRow(RectTransform column, ContestantState focus, float scale, TMP_FontAsset font)
        {
            var row = Row(column, Mathf.Ceil(14f * 1.3f * scale) + 12f * scale);
            row.name = ProfileRowPrefix + focus.id;
            var label = Text(row, ProfileLinkCaption(GivenName(focus.name)), 14, UiTheme.Paper, UiTheme.Weight.Medium, scale, font);
            label.fontStyle |= FontStyles.Underline;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(4f * scale, 0f); label.rectTransform.offsetMax = new Vector2(-24f * scale, 0f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            var chevron = UiTheme.Icon("chevron-right");
            if (chevron != null)
            {
                var art = new GameObject("Chevron", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                art.SetParent(row, false);
                art.anchorMin = art.anchorMax = new Vector2(1f, .5f); art.pivot = new Vector2(1f, .5f);
                art.sizeDelta = new Vector2(12f * scale, 12f * scale); art.anchoredPosition = new Vector2(-6f * scale, 0f);
                var image = art.GetComponent<Image>();
                image.sprite = chevron; image.color = UiTheme.Muted; image.raycastTarget = false; image.preserveAspect = true;
            }
        }

        private static void SectionHeading(RectTransform column, string caption, int count, float scale, TMP_FontAsset font)
        {
            var row = Row(column, 28f * scale);
            var heading = Heading(row, caption, 13, UiTheme.Paper, scale, font);
            Fit(heading, 9f * scale);
            Place(heading.rectTransform, 0f, -4f * scale, (ColumnWidth - 24f - 40f) * scale, 20f * scale);
            var tally = Text(row, count.ToString(), 12, UiTheme.Accent, UiTheme.Weight.Medium, scale, font, TextAlignmentOptions.Right);
            tally.rectTransform.anchorMin = new Vector2(1f, 1f); tally.rectTransform.anchorMax = new Vector2(1f, 1f);
            tally.rectTransform.pivot = new Vector2(1f, 1f);
            tally.rectTransform.anchoredPosition = new Vector2(0f, -5f * scale);
            tally.rectTransform.sizeDelta = new Vector2(36f * scale, 18f * scale);
            var rule = HudPrimitives.Fill("Rule", row, new Color(UiTheme.Hairline.r, UiTheme.Hairline.g, UiTheme.Hairline.b, .45f), 1);
            rule.anchorMin = new Vector2(0f, 0f); rule.anchorMax = new Vector2(1f, 0f);
            rule.pivot = new Vector2(.5f, 0f);
            rule.anchoredPosition = Vector2.zero;
            rule.sizeDelta = new Vector2(0f, 1f);
        }

        /// <summary>A face, a name, and one line in a colour: an ally or a rival.</summary>
        /// <summary>
        /// One of the player's allies or rivals: face, name and mood, and your trust in them as the
        /// one trust chip (menu slice 3; "Close friend", "Friendly", "High tension" and "Distrust" said
        /// it in words of their own). Named for the profile it opens, which the HUD wires.
        /// </summary>
        private static void PersonRow(
            RectTransform column, EpisodeState state, ContestantState actor, Color tint, float scale, TMP_FontAsset font,
            Func<string, Texture> portrait)
        {
            float chipSize = Mathf.Round(14f * scale);
            var row = Row(column, Mathf.Max(40f * scale, 20f * scale + Mathf.Ceil(chipSize * 1.3f) + 2f));
            row.name = ProfileRowPrefix + actor.id;
            float face = 30f * scale;
            var rim = HudPrimitives.Portrait(row, portrait != null ? portrait(actor.id) : null, tint, face, 2f * scale, false);
            rim.anchorMin = new Vector2(0f, .5f); rim.anchorMax = new Vector2(0f, .5f);
            rim.pivot = new Vector2(0f, .5f);
            rim.anchoredPosition = new Vector2(0f, 0f);

            float left = face + 12f * scale;
            float width = (ColumnWidth - 24f) * scale - left;
            var name = Text(row, actor.name ?? string.Empty, 13, UiTheme.Paper, UiTheme.Weight.Medium, scale, font);
            Fit(name, 9f * scale);
            Place(name.rectTransform, left, -1f * scale, width, 18f * scale);

            var glyph = UiTheme.Icon(MoodIcon(actor.mood)) ?? UiTheme.Icon("mood-neutral");
            float textLeft = left;
            if (glyph != null)
            {
                var art = new GameObject("Mood", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                art.SetParent(row, false);
                Place(art, left, -20f * scale, 12f * scale, 12f * scale);
                var image = art.GetComponent<Image>();
                image.sprite = glyph; image.color = MoodColour(actor.mood);
                image.raycastTarget = false; image.preserveAspect = true;
                textLeft += 16f * scale;
            }
            var chip = TrustChip.Build(row, state.Score(state.playerId, actor.id), chipSize, scale, false);
            chip.anchorMin = chip.anchorMax = new Vector2(0f, 1f);
            chip.pivot = new Vector2(0f, 1f);
            chip.anchoredPosition = new Vector2(textLeft, -18f * scale);
        }

        /// <summary>A glyph and a sentence that wraps to as many lines as it needs.</summary>
        private static void TextRow(RectTransform column, string icon, Color tint, string copy, float scale, TMP_FontAsset font)
        {
            var row = new GameObject("Line", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(column, false);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f * scale;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;

            var glyph = UiTheme.Icon(icon);
            var mark = new GameObject("Glyph", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            mark.SetParent(row, false);
            var markElement = mark.gameObject.AddComponent<LayoutElement>();
            markElement.preferredWidth = 14f * scale; markElement.minWidth = 14f * scale;
            markElement.preferredHeight = 14f * scale; markElement.minHeight = 14f * scale;
            var image = mark.GetComponent<Image>();
            image.raycastTarget = false; image.preserveAspect = true;
            if (glyph != null) { image.sprite = glyph; image.color = tint; }
            else { image.sprite = UiTheme.Circle(); image.color = tint; }

            var text = Text(row, copy, 12, UiTheme.Paper, UiTheme.Weight.Regular, scale, font);
            text.textWrappingMode = TextWrappingModes.Normal;
            var textElement = text.gameObject.AddComponent<LayoutElement>();
            textElement.flexibleWidth = 1f;
        }

        private static void Note(RectTransform column, string copy, float scale, TMP_FontAsset font)
        {
            var text = Text(column, copy, 12, UiTheme.Muted, UiTheme.Weight.Regular, scale, font);
            text.textWrappingMode = TextWrappingModes.Normal;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>A fixed-height row in the column, positioned by the stack.</summary>
        private static RectTransform Row(RectTransform column, float height)
        {
            var row = new GameObject("Row", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(column, false);
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height; element.preferredHeight = height;
            return row;
        }

        /// <summary>A pill at a position; returns its width so the next one can follow it.</summary>
        private static float Chip(RectTransform parent, string word, Color tint, float x, float y, float scale)
        {
            string shown = Localisation.Text(word);
            float width = Mathf.Max(44f, shown.Length * 6.8f + 20f) * scale;
            var chip = HudPrimitives.Chip("Chip", parent, shown, tint, width, 22f * scale);
            chip.anchorMin = new Vector2(0f, 1f); chip.anchorMax = new Vector2(0f, 1f);
            chip.pivot = new Vector2(0f, 1f);
            chip.anchoredPosition = new Vector2(x, y);
            var label = chip.GetComponentInChildren<TMP_Text>();
            if (label != null) label.textWrappingMode = TextWrappingModes.NoWrap;
            return width;
        }

        /// <summary>"The Diplomat · 31 · Mediator", or as much of it as the save holds.</summary>
        private static string CardLine(ContestantState actor)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(actor.archetype)) parts.Add(actor.archetype);
            if (actor.age > 0) parts.Add(actor.age.ToString());
            if (!string.IsNullOrEmpty(actor.occupation)) parts.Add(actor.occupation);
            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }

        private static string GivenName(string name) => CharacterNames.FirstName(name);

        /// <summary>Lets a label shrink to fit its box, so a long name never clips.</summary>
        private static void Fit(TMP_Text label, float minimum)
        {
            label.enableAutoSizing = true;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = Mathf.Min(minimum, label.fontSize);
        }

        private static TMP_Text Heading(
            Transform parent, string value, int size, Color colour, float scale, TMP_FontAsset font,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = HudPrimitives.Heading("Text", parent, Mathf.RoundToInt(size * scale), colour, alignment);
            if (label.font == null && font != null) label.font = font;
            label.text = Localisation.Text(value);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        /// <summary>Every string on screen goes through the localisation table here.</summary>
        private static TMP_Text Text(
            Transform parent, string value, int size, Color colour, UiTheme.Weight weight, float scale,
            TMP_FontAsset font, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = HudPrimitives.Label("Text", parent, Mathf.RoundToInt(size * scale), colour, alignment);
            var face = UiTheme.Font(weight);
            if (face != null) label.font = face;
            else if (font != null) label.font = font;
            label.text = Localisation.Text(value);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        /// <summary>Top-left anchored placement, so a row reads left to right.</summary>
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Centre(RectTransform rect, Vector2 position, float width, float height)
        {
            rect.anchorMin = new Vector2(.5f, .5f);
            rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
