using System;
using System.Collections.Generic;
using System.Linq;
using Gamesim.Presentation;
using Gamesim.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gamesim.Episode
{
    /// <summary>
    /// Prepare your final case as a screen (MOCKUP-PASS M15, mockup 57; UI-UX-PASS-PLAN E1): the
    /// station's band named for it, a head with the case's state, and the jury chip, then three
    /// columns - the narratives, the season's résumé, the moments as cards with the faces they are
    /// about - and under them the tray of the moments chosen and the gold lock.
    ///
    /// <para>One page at the resting text (E1): with the columns side by side the screen holds in its
    /// frame, so nothing on it waits under a scroll. The résumé shows as much as its column holds
    /// (<see cref="ResumeTiers"/>), the moments turn a page at a time (<see cref="MomentPages"/>), and
    /// the tray stands beside the lock on one row (<see cref="FinalCaseFoot"/>). At the larger text the
    /// columns stand one under another, the résumé whole, and the panel scrolls as it always has.</para>
    ///
    /// <para>Every control is the one the screen always had, under the caption it always had: a
    /// narrative is still a row captioned by its label, a moment still a control captioned by its
    /// words, the lock still "Lock final argument" (its capitals are the font style's, not the
    /// text's). No moment is left out: the ones that back the chosen narrative come first, and the
    /// rest are a page away. Nothing scrolls on its own.</para>
    ///
    /// <para>Faces come from the portrait studio, bound so a face still being built lands when it is
    /// ready. Nothing here reads past the player's own record, and nothing here commits: the lock is
    /// the director's.</para>
    /// </summary>
    public sealed partial class EpisodeHud
    {
        /// <summary>The final case's parts a test finds by name.</summary>
        public const string FinalCaseHeadName = "Final case head", FinalCaseChipName = "Final case chip",
            FinalCaseColumnsName = "Final case columns", FinalCaseStatsName = "Résumé stats", FinalCaseTrayName = "Final case tray",
            FinalCaseSlotPrefix = "Tray slot · ", FinalCaseLockRowName = "Final case lock", FinalCaseLockedName = "Locked narrative",
            FinalCaseFootName = "Final case foot", FinalCaseMomentPagerName = "Final case moment pager", FinalCaseMomentCountName = "Moment page count";

        /// <summary>The moments' pager, the way back before the way on, each only where there is somewhere to go.</summary>
        public const string PreviousMomentsCaption = "Previous moments", NextMomentsCaption = "Next moments";

        /// <summary>
        /// The height of what stands under the columns at the resting text, which they leave room for:
        /// the tray beside the lock, or the one line a locked case has there.
        /// </summary>
        public const float FinalCaseFootHeight = 82f, FinalCaseLockedLineHeight = 21f;

        /// <summary>The word a chosen card wears beside its ring: the signal that is not a colour.</summary>
        public const string ChosenWord = "Chosen";

        /// <summary>A radio ring's side at the resting text size.</summary>
        private const float RadioSide = 22f;

        /// <summary>Where the scroll starts once the station's hint has gone: under the band, as a house event's does.</summary>
        private const float StationScreenTop = 72f;

        /// <summary>The selected panel's corners, in canvas units, and how deep its baked glow runs in the sprite's pixels.</summary>
        private const float SelectedEdgeBorder = 18f, SelectedGlowPixels = 40f;

        /// <summary>The band's parts, as <see cref="PhaseBand"/> built them this render.</summary>
        private TMP_Text bandTitle, bandLine;
        private Image bandGlyph, bandStroke;

        // ------------------------------------------------------------ the frame

        /// <summary>
        /// Makes the station's panel a screen of its own: the band's title becomes the screen's name,
        /// with its glyph and its line in place of the week's; the control hint goes, as a house
        /// event's does, and the scroll rises into its row; and the stage's reading cap lifts, so a
        /// screen of columns has the frame's width. Called before the screen's rows, which measure
        /// the column as they are built.
        /// </summary>
        public void StationScreen(string title, string line, string glyph, Color tint)
        {
            if (modal == null) return;
            UncapContent();
            var hint = modal.Find(PanelHintName);
            if (hint != null) hint.gameObject.SetActive(false);
            if (modalScroll != null)
            {
                var scroll = (RectTransform)modalScroll.transform;
                scroll.offsetMax = new Vector2(scroll.offsetMax.x, -StationScreenTop);
            }
            if (bandTitle != null) bandTitle.text = Localisation.Text(title);
            if (bandLine != null) { bandLine.text = Localisation.Text(line); bandLine.color = UiTheme.Muted; }
            var sprite = UiTheme.Icon(glyph);
            if (bandGlyph != null && sprite != null) { bandGlyph.sprite = sprite; bandGlyph.color = tint; }
            if (bandStroke != null) bandStroke.color = tint;
        }

        /// <summary>
        /// The final case's head: the case's state large - what the jury will remember, or that the
        /// argument is locked - with the line under it and a chip that is not a door, at the right of
        /// the headline's own line where both fit and on a row of its own where they do not. The
        /// brand's line that stood in a quote frame beside it is gone (the owner, 2026-11-21: no slogan
        /// on the season's screens), so the head takes the page's whole width at every text size.
        /// </summary>
        public void FinalCaseHead(string headline, string line, string chip, string chipGlyph)
        {
            if (content == null) return;
            float s = FontScale, width = ContentWidth();
            var head = new GameObject(FinalCaseHeadName, typeof(RectTransform)).GetComponent<RectTransform>();
            head.SetParent(content, false);
            var layout = head.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f * s; layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
            float words = width;
            var column = Column("Final case headline", head, words, 0f);
            column.GetComponent<VerticalLayoutGroup>().spacing = 4f * s;
            PushContent(column, words - 4f);
            var big = FlowText(headline, 26, UiTheme.Glow);
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            if (semibold != null) big.font = semibold;
            big.characterSpacing = 3f;
            big.name = "Headline";
            if (!string.IsNullOrEmpty(line)) FlowText(line, 14, UiTheme.Muted);
            float chipWidth = string.IsNullOrEmpty(chip) ? 0f : GlyphChipWidth(chip);
            bool besideHeadline = chipWidth > 0f && Mathf.Ceil(big.GetPreferredValues(big.text).x) + 24f * s + chipWidth <= words - 4f;
            if (chipWidth > 0f && !besideHeadline) GlyphChip(FinalCaseChipName, chip, chipGlyph, UiTheme.Gold);
            PopContent();
            if (!besideHeadline) return;
            var seat = new GameObject(FinalCaseChipName, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            seat.SetParent(head, false);
            seat.GetComponent<LayoutElement>().ignoreLayout = true;
            // Level with the headline, whose line is its type and the flow's eight.
            Anchor(seat, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-2f, -(26f * s + 8f - CaseChipHeight * s) * .5f), new Vector2(chipWidth, CaseChipHeight * s));
            GlyphChipIn(seat, chip, chipGlyph, UiTheme.Gold, chipWidth);
        }

        /// <summary>A glyph chip's height at the resting text size.</summary>
        private const float CaseChipHeight = 24f;

        /// <summary>How wide a glyph chip is for its words, the glyph's room before them included.</summary>
        private float GlyphChipWidth(string words) => (words.Length * 7.5f + 18f + 28f) * FontScale;

        /// <summary>A chip with a glyph in it, on a row of its own in the current column. Words, never a control.</summary>
        private void GlyphChip(string name, string words, string glyph, Color tint)
        {
            var row = new GameObject(name, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            row.SetParent(content, false);
            var element = row.GetComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = CaseChipHeight * FontScale;
            GlyphChipIn(row, words, glyph, tint, Mathf.Min(ContentWidth(), GlyphChipWidth(words)));
        }

        /// <summary>The chip itself, <paramref name="width"/> wide at the left of <paramref name="seat"/>.</summary>
        private void GlyphChipIn(RectTransform seat, string words, string glyph, Color tint, float width)
        {
            float s = FontScale, height = CaseChipHeight * s, mark = 14f * s, lead = 8f * s + mark + 6f * s;
            var chip = HudPrimitives.Chip("Chip", seat, words, tint, width, height);
            Anchor(chip, new Vector2(0f, .5f), new Vector2(0f, .5f), Vector2.zero, chip.sizeDelta);
            if (chip.Find("Word") is RectTransform label) label.offsetMin = new Vector2(lead, 0f);
            HudPrimitives.Glyph("Chip mark", chip, glyph, tint, new Vector2(8f * s, -(height - mark) * .5f), mark);
        }

        // ------------------------------------------------------------ the columns

        private readonly List<(RectTransform column, float width)> caseColumns = new List<(RectTransform, float)>();
        private int caseColumn;

        /// <summary>Whether this render's columns stand side by side.</summary>
        private bool caseBeside;

        /// <summary>The height a column may take where they do, so the page holds in its frame; no limit where they stand one under another.</summary>
        private float columnRoom = float.PositiveInfinity;

        /// <summary>
        /// Opens the screen's columns at <paramref name="shares"/> of the width, side by side at the
        /// resting text on a wide stage and one under another otherwise; the rows go to the first
        /// until <see cref="NextCaseColumn"/>. Side by side they have the page's room, less what it
        /// already holds and <paramref name="foot"/>, the height of what the screen puts under them at
        /// the resting text.
        /// </summary>
        public void BeginCaseColumns(float foot, params float[] shares)
        {
            caseColumns.Clear();
            caseBeside = false;
            columnRoom = float.PositiveInfinity;
            if (content == null || shares == null || shares.Length == 0) return;
            float s = FontScale, width = ContentWidth(), gap = 18f * s;
            bool beside = width >= 900f && s <= 1.05f;
            caseBeside = beside;
            if (beside) columnRoom = Mathf.Max(0f, FinalChoiceRoom() - foot * s - RowSpacing());
            var row = new GameObject(FinalCaseColumnsName, typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(content, false);
            HorizontalOrVerticalLayoutGroup layout = beside
                ? (HorizontalOrVerticalLayoutGroup)row.gameObject.AddComponent<HorizontalLayoutGroup>()
                : row.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = beside ? gap : 16f * s; layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
            float room = beside ? width - gap * (shares.Length - 1) : width;
            for (int i = 0; i < shares.Length; i++)
            {
                float each = beside ? room * shares[i] : width;
                var column = Column("Case column " + (i + 1), row, each, 0f);
                // At its width from the start: a column is measured before the row lays it (ColumnRoomLeft).
                column.sizeDelta = new Vector2(each, 0f);
                caseColumns.Add((column, each - 4f));
            }
            caseColumn = 0;
            PushContent(caseColumns[0].column, caseColumns[0].width);
        }

        /// <summary>
        /// The rows go to the next column from here. The row of columns is as tall as its tallest, so
        /// the next ones have at least the height this one takes: where something stands over the case
        /// (a story beat, at three) the page scrolls whatever they hold, and cutting them shorter than
        /// this column would gain nothing.
        /// </summary>
        public void NextCaseColumn()
        {
            if (caseColumn + 1 >= caseColumns.Count) return;
            if (!float.IsPositiveInfinity(columnRoom))
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                columnRoom = Mathf.Max(columnRoom, LayoutUtility.GetPreferredHeight(content));
            }
            PopContent();
            caseColumn++;
            PushContent(caseColumns[caseColumn].column, caseColumns[caseColumn].width);
        }

        /// <summary>Back to the panel's own column, under all of them.</summary>
        public void EndCaseColumns()
        {
            if (caseColumns.Count == 0) return;
            PopContent();
            caseColumns.Clear();
            columnRoom = float.PositiveInfinity;
        }

        /// <summary>The gap the current column leaves between two rows.</summary>
        private float RowSpacing()
        {
            var column = content != null ? content.GetComponent<VerticalLayoutGroup>() : null;
            return column != null ? column.spacing : 0f;
        }

        /// <summary>
        /// What is left of the page's height in the column being laid, for one more row under the ones
        /// it already holds; no limit where the columns stand one under another, as the panel scrolls.
        /// </summary>
        private float ColumnRoomLeft()
        {
            if (content == null || float.IsPositiveInfinity(columnRoom)) return float.PositiveInfinity;
            if (content.childCount == 0) return columnRoom;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            return Mathf.Max(0f, columnRoom - LayoutUtility.GetPreferredHeight(content) - RowSpacing());
        }

        /// <summary>A label nobody sees, to measure copy on before it is laid; hand it back to <see cref="DropProbe"/>.</summary>
        private TMP_Text CopyProbe() => NewText(content, "", 12, Paper);

        private static void DropProbe(TMP_Text probe)
        {
            probe.gameObject.SetActive(false);
            Destroy(probe.gameObject);
        }

        /// <summary>The height a flow row of these words takes: the row's floor, or what they wrap to when that is more.</summary>
        private float FlowHeight(TMP_Text probe, string words, int size, float width, TMP_FontAsset weight = null, FontStyles style = FontStyles.Normal) =>
            Mathf.Max(size * FontScale + 8f, BoardMeasure(probe, words, size, width, weight, style));

        // ------------------------------------------------------------ chosen things

        /// <summary>
        /// The chosen card's edge: Pack 1's selected panel under its words, drawn out past the card
        /// by its baked glow so its frame lands on the card's own edge, and the card's edge lit.
        /// Where the pack is missing, the lit edge and the house's glow.
        /// </summary>
        private static void SelectedEdge(RectTransform card)
        {
            HudEmphasis.Promote(card, UiTheme.Emphasis.Active);
            var sprite = UiTheme.Pack(PackArt.PanelSelected);
            if (sprite == null) { UiTheme.AddGlow(card, UiTheme.GlassRadius); return; }
            var art = new GameObject("Selected edge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = art.rectTransform;
            rect.SetParent(card, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            art.raycastTarget = false;
            UiTheme.PackSliced(art, PackArt.PanelSelected, SelectedEdgeBorder);
            float overhang = SelectedGlowPixels * SelectedEdgeBorder / Mathf.Max(1f, sprite.border.x);
            rect.offsetMin = new Vector2(-overhang, -overhang);
            rect.offsetMax = new Vector2(overhang, overhang);
            // A little of the card's own ground shows through, so a hover or the keyboard's focus
            // still lights the chosen card as it lights the rest.
            art.color = new Color(1f, 1f, 1f, .85f);
        }

        /// <summary>A radio: Pack 1's selection ring, dim until chosen, and filled with the accent once it is.</summary>
        private static void RadioRing(RectTransform card, bool chosen, float side, Vector2 anchor, Vector2 position)
        {
            var ring = new GameObject("Choice ring", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            ring.rectTransform.SetParent(card, false);
            Anchor(ring.rectTransform, anchor, anchor, position, new Vector2(side, side));
            var sprite = UiTheme.Pack(PackArt.SelectionRing);
            ring.sprite = sprite != null ? sprite : UiTheme.Ring();
            ring.color = sprite != null ? new Color(1f, 1f, 1f, chosen ? 1f : .45f) : chosen ? Accent : UiTheme.Muted;
            ring.preserveAspect = true;
            ring.raycastTarget = false;
            if (!chosen) return;
            var dot = HudPrimitives.Disc("Chosen mark", ring.rectTransform, Accent);
            dot.anchorMin = dot.anchorMax = dot.pivot = new Vector2(.5f, .5f);
            dot.anchoredPosition = Vector2.zero;
            dot.sizeDelta = new Vector2(side * .46f, side * .46f);
        }

        /// <summary>
        /// A choice already made, as the row that made it looks - its glyph, its caption, its line,
        /// its filled ring and its corner's word - but not a control: a locked narrative read back.
        /// </summary>
        public void ChosenTile(string name, MoveTile tile)
        {
            if (content == null) return;
            var rect = Chrome(name, content, UiTheme.Emphasis.Resting);
            rect.GetComponent<Image>().raycastTarget = false;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = 78f * FontScale;
            tile.Selected = true;
            RowTile(rect, tile, ContentWidth());
        }

        // ------------------------------------------------------------ the moments

        /// <summary>
        /// One moment as a card: the face it is about, its week, a title in a few words, the moment's
        /// own words - the control's caption, which is how a test and a screen reader find it - the
        /// narrative it backs, and a radio. Without <see cref="Choose"/>, a card to read, not a control.
        /// </summary>
        public struct MomentCard
        {
            public string Caption, SubjectId, Title, Backs, Glyph;
            public int Week;
            public bool? Selected;
            public Action Choose;
        }

        /// <summary>A moment's card at the resting text: the gap between two, its pad, its photo, and the gap from the photo to the words under it.</summary>
        private const float MomentGap = 8f, MomentPad = 8f, MomentPhotoWide = 48f, MomentPhotoHigh = 60f, MomentWordsGap = 6f;

        /// <summary>The height of the moments' pager pills at the resting text.</summary>
        private const float MomentPagerPill = 26f;

        /// <summary>How many rows of moments a page holds where the columns stand one under another.</summary>
        private const int StackedMomentRows = 3;

        /// <summary>How many moments stand to a row, two where two fit and one otherwise, and how wide each is.</summary>
        private (int perRow, float width) MomentRow(float width)
        {
            float s = FontScale, half = (width - MomentGap * s) * .5f;
            return half >= 200f * s ? (2, half) : (1, width);
        }

        /// <summary>
        /// The moments a page at a time (UI-UX-PASS-PLAN E1), in the order they are given, and under
        /// them, where a page does not hold them all, the pager that turns them: "Previous moments" and
        /// "Next moments", each only where there is somewhere to go, and where the player is - "1 of 3".
        /// Side by side with the other columns a page is as many rows as the tallest card leaves room
        /// for, never fewer than four cards; one under another it is three rows. The pager stands under
        /// the cards because a turn scrolls the panel only as far as the pager: over them, it would
        /// leave the ones it turned to past the fold wherever the panel scrolls. Every page stands as
        /// tall as the rest, so nothing under the cards moves as they turn. A turn asks
        /// <paramref name="turn"/> for its page and keeps the keyboard on the pager; the moments chosen
        /// are the director's, and stay chosen on every page.
        /// </summary>
        public void MomentPages(string gridName, IList<MomentCard> cards, int page, Action<int> turn)
        {
            if (content == null || cards == null || cards.Count == 0) return;
            float s = FontScale, width = ContentWidth(), gap = MomentGap * s, room = ColumnRoomLeft();
            var (perRow, cardWidth) = MomentRow(width);
            var probe = CopyProbe();
            float tallest = 0f;
            foreach (var card in cards) tallest = Mathf.Max(tallest, MomentHeight(probe, card.Caption, cardWidth));
            int rows = (cards.Count + perRow - 1) / perRow;
            int shown = MomentRowsShown(rows, perRow, tallest, room);
            int pages = (rows + shown - 1) / shown;
            page = Mathf.Clamp(page, 0, pages - 1);
            var grid = MomentCards(gridName, cards.Skip(page * shown * perRow).Take(shown * perRow).ToList());
            if (pages > 1)
            {
                grid.gameObject.AddComponent<LayoutElement>().minHeight = shown * tallest + (shown - 1) * gap;
                MomentPager(probe, width, page, pages, turn);
            }
            DropProbe(probe);
        }

        /// <summary>How many rows of cards a page holds: all of them where they fit the room, else as many as fit with a pager.</summary>
        private int MomentRowsShown(int rows, int perRow, float tallest, float room)
        {
            float s = FontScale, gap = MomentGap * s;
            if (float.IsPositiveInfinity(room)) return Mathf.Min(rows, StackedMomentRows);
            int Fit(float height) => Mathf.FloorToInt((height + gap) / (tallest + gap));
            if (rows <= Fit(room)) return rows;
            return Mathf.Max(perRow == 2 ? 2 : 4, Fit(room - MomentPagerPill * s - RowSpacing()));
        }

        /// <summary>The moments' pager, on the HUD's one pager row.</summary>
        private void MomentPager(TMP_Text probe, float width, int page, int pages, Action<int> turn)
        {
            float s = FontScale, height = MomentPagerPill * s;
            var row = new GameObject(FinalCaseMomentPagerName, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            row.SetParent(content, false);
            var element = row.GetComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;
            // The count keeps to the room the pills leave it on a narrow column (FilterPill's width, PagerRow's gap).
            float Pill(string caption) => Mathf.Max(96f * s, BoardWidthOf(probe, caption, 15, UiTheme.Font(UiTheme.Weight.Medium)) + 40f * s) + 8f * s;
            float pills = (page > 0 ? Pill(PreviousMomentsCaption) : 0f) + (page < pages - 1 ? Pill(NextMomentsCaption) : 0f);
            PagerRow(row, width, height, Mathf.Clamp(width - pills, 26f * s, 60f * s), PreviousMomentsCaption, NextMomentsCaption,
                FinalCaseMomentCountName, (page + 1) + " of " + pages, page, pages, to =>
                {
                    largestTurned = true;
                    turn?.Invoke(to);
                });
            KeepOnThePager(PreviousMomentsCaption, NextMomentsCaption, page, pages);
        }

        /// <summary>A moment's card <paramref name="width"/> wide: its photo with the words beside it, and its own words under them.</summary>
        private float MomentHeight(TMP_Text probe, string caption, float width)
        {
            float s = FontScale, pad = MomentPad * s;
            return pad + MomentPhotoHigh * s + MomentWordsGap * s + MomentWordsHeight(probe, caption, width - 2f * pad) + pad;
        }

        private float MomentWordsHeight(TMP_Text label, string caption, float width) =>
            Mathf.Max(BoardMeasure(label, caption, 13, width), BoardLine(13));

        /// <summary>
        /// The moments as cards in a grid named <paramref name="gridName"/>: two to a row where two
        /// fit, one otherwise, each row as tall as its taller card. Every card given is drawn, in the
        /// page's own flow.
        /// </summary>
        public RectTransform MomentCards(string gridName, IList<MomentCard> cards)
        {
            if (content == null || cards == null || cards.Count == 0) return null;
            float s = FontScale, gap = MomentGap * s;
            var (perRow, cardWidth) = MomentRow(ContentWidth());
            var grid = new GameObject(gridName, typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            grid.SetParent(content, false);
            var stack = grid.GetComponent<VerticalLayoutGroup>();
            stack.spacing = gap;
            stack.childControlWidth = true; stack.childControlHeight = true;
            stack.childForceExpandWidth = true; stack.childForceExpandHeight = false;
            RectTransform row = null;
            for (int i = 0; i < cards.Count; i++)
            {
                if (i % perRow == 0)
                {
                    row = new GameObject("Moment row", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
                    row.SetParent(grid, false);
                    var line = row.GetComponent<HorizontalLayoutGroup>();
                    line.spacing = gap; line.childAlignment = TextAnchor.UpperLeft;
                    line.childControlWidth = true; line.childControlHeight = true;
                    line.childForceExpandWidth = false; line.childForceExpandHeight = true;
                }
                MomentCardIn(row, cards[i], cardWidth);
            }
            return grid;
        }

        private void MomentCardIn(RectTransform row, MomentCard card, float width)
        {
            float s = FontScale, pad = MomentPad * s, ring = RadioSide * .9f * s;
            var photo = new Vector2(MomentPhotoWide, MomentPhotoHigh) * s;
            bool control = card.Choose != null;
            var rect = Chrome(card.Caption, row, control ? UiTheme.Emphasis.Interactive : UiTheme.Emphasis.Resting);
            if (control)
            {
                HudEmphasis.Promote(rect, UiTheme.Emphasis.Interactive);
                var button = Pressable(rect, card.Choose);
                var colours = button.colors;
                colours.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
                colours.selectedColor = colours.highlightedColor;
                button.colors = colours;
            }
            // A card to read takes no pointer, so it never lights under one as a control would.
            else rect.GetComponent<Image>().raycastTarget = false;
            if (card.Selected == true) SelectedEdge(rect);

            // The face the moment is about; its glyph where the row it came from is gone.
            var state = director != null ? director.Snapshot : null;
            var actor = state?.Find(card.SubjectId);
            RectTransform face;
            if (actor != null) face = HudPrimitives.RectPortrait(rect, "Moment photo", Portrait(card.SubjectId), actor, photo, 6);
            else
            {
                face = Panel("Moment photo", rect, UiTheme.SurfaceRaised, 6);
                face.GetComponent<Image>().raycastTarget = false;
                HudPrimitives.Glyph("Moment mark", face, card.Glyph ?? "journal", Accent, new Vector2((photo.x - 26f * s) * .5f, -(photo.y - 26f * s) * .5f), 26f * s);
            }
            Anchor(face, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(pad, -pad), photo);
            // The word that is not a colour, on the face's foot as the house's cards carry a role.
            if (card.Selected == true)
            {
                var pill = Panel("Chosen pill", face, UiTheme.Allied, 4);
                pill.GetComponent<Image>().raycastTarget = false;
                Anchor(pill, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 3f * s), new Vector2(photo.x - 6f * s, 16f * s));
                var word = FixedText(pill, ChosenWord, 10, UiTheme.Ink, Vector2.zero, pill.sizeDelta);
                word.alignment = TextAlignmentOptions.Center;
                word.name = "Chosen word";
            }

            // Beside the face, top to bottom: the week, the title, and the narrative it backs.
            float x = pad + photo.x + 8f * s, beside = width - x - pad;
            float right = card.Selected.HasValue ? ring + 6f * s : 0f;
            if (card.Selected.HasValue) RadioRing(rect, card.Selected.Value, ring, new Vector2(1f, 1f), new Vector2(-pad, -pad));
            string when = card.Week > 0 ? "Week " + card.Week : "Season";
            float chip = Mathf.Min((when.Length * 7f + 18f) * s, Mathf.Max(44f * s, beside - right - 4f * s));
            var week = HudPrimitives.Chip("Moment week", rect, when, UiTheme.Heading, chip, 18f * s);
            Anchor(week, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -pad), week.sizeDelta);
            var title = FixedText(rect, card.Title ?? "", 14, Paper, new Vector2(x, -(pad + 21f * s)), new Vector2(beside, 20f * s));
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            if (semibold != null) title.font = semibold;
            AutoSize(title, 10);
            title.name = "Moment title";
            if (!string.IsNullOrEmpty(card.Backs))
            {
                var backs = FixedText(rect, card.Backs, 11, UiTheme.Allied, new Vector2(x, -(pad + 43f * s)), new Vector2(beside, 17f * s));
                AutoSize(backs, 10);
                backs.name = "Moment backs";
            }

            // The moment's own words under the face, as tall as they need: the control's caption.
            float top = pad + photo.y + MomentWordsGap * s, inner = width - 2f * pad;
            var words = NewText(rect, card.Caption, 13, Paper);
            float height = MomentWordsHeight(words, card.Caption, inner);
            Anchor(words.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(pad, -top), new Vector2(inner, height));
            top += height;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width; element.flexibleWidth = 0f;
            element.minHeight = element.preferredHeight = top + pad;
        }

        // ------------------------------------------------------------ the résumé

        /// <summary>The résumé's card: whose it is, how far they got, a quote of theirs once there is one, and the season's read.</summary>
        public struct ResumeCard
        {
            public ContestantState Actor;
            public string Standing, QuoteLabel, Quote;
            public FinalCaseResume Read;
        }

        /// <summary>
        /// How much of the résumé its card shows: the photo's size at the resting text, whether the key
        /// weeks are listed, and how many lines each of the other lists keeps.
        /// </summary>
        private readonly struct ResumeTier
        {
            public readonly Vector2 Photo;
            public readonly bool KeyWeeks;
            public readonly int Lines;
            public ResumeTier(float wide, float high, bool keyWeeks, int lines) { Photo = new Vector2(wide, high); KeyWeeks = keyWeeks; Lines = lines; }
        }

        /// <summary>
        /// The résumé, most of it first (UI-UX-PASS-PLAN E1): the photo gives way before a word does;
        /// then the key weeks, which until the lock are moments the cards beside them name, but for the
        /// last, which the head says (after it only the locked ones stand there, and the page no longer
        /// names the rest of those weeks);
        /// then the lists keep two lines each, and then one - the most telling moves, the longest
        /// alliances, the latest betrayals. The four numbers, the count of broken words and how many
        /// alliances there were stay at every tier.
        /// </summary>
        private static readonly ResumeTier[] ResumeTiers =
        {
            new ResumeTier(120f, 150f, true, int.MaxValue),
            new ResumeTier(72f, 90f, true, int.MaxValue),
            new ResumeTier(72f, 90f, false, int.MaxValue),
            new ResumeTier(72f, 90f, false, 2),
            new ResumeTier(72f, 90f, false, 1),
        };

        /// <summary>The résumé's rows: the gap between two at the resting text.</summary>
        private const float ResumeGap = 6f;

        /// <summary>
        /// The season's résumé as a card named <see cref="FinalCaseResumeName"/>: the player's photo
        /// with their name and how far they got beside it, and after the lock the speech's opening; four
        /// of Season Complete's stat cards; and the moves, the alliances, the broken word and the weeks,
        /// each a short list. Beside the other columns it shows the most of itself its room holds
        /// (<see cref="ResumeTiers"/>); under them, all of it.
        /// </summary>
        public void FinalCaseResumeCard(ResumeCard card)
        {
            if (content == null || card.Read == null) return;
            float s = FontScale, room = ColumnRoomLeft();
            var root = HudPrimitives.KitCard(FinalCaseResumeName, content, false, 12f);
            // The kit card's own edge stays stretched over it: the group lays out only the rows.
            foreach (Transform decoration in root) decoration.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
            int pad = Mathf.RoundToInt(14f * s);
            layout.padding = new RectOffset(pad, pad, pad, pad);
            layout.spacing = ResumeGap * s;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            float inner = ContentWidth() - 2f * pad;
            var probe = CopyProbe();
            var tier = ResumeTiers[ResumeTiers.Length - 1];
            foreach (var next in ResumeTiers)
                if (ResumeHeight(probe, card, inner, next) + 2f * pad <= room) { tier = next; break; }
            DropProbe(probe);
            PushContent(root, inner);
            ResumeHead(card, tier);
            ResumeStats(card.Read);
            foreach (var (title, lines, empty) in ResumeLists(card.Read, tier)) ResumeSection(title, lines, empty);
            PopContent();
        }

        /// <summary>The résumé's lists as the card prints them at a tier: each an eyebrow, its lines, and what it says when it has none.</summary>
        private static List<(string title, List<string> lines, string empty)> ResumeLists(FinalCaseResume read, ResumeTier tier)
        {
            var pacts = read.alliances.Take(tier.Lines).ToList();
            int more = read.moreAlliances + read.alliances.Count - pacts.Count;
            if (more > 0) pacts.Add("and " + more + " more");
            var broken = new List<string> { read.brokenByYou + " by you · " + read.brokenAgainstYou + " against you" };
            broken.AddRange(read.betrayals.Take(tier.Lines));
            var lists = new List<(string, List<string>, string)>
            {
                ("MAJOR MOVES", read.MostTellingMoves(tier.Lines).Select(line => "Week " + line.week + " · " + line.text).ToList(), "No move of yours on the record yet."),
                ("KEY ALLIANCES", pacts, "None."),
                ("BETRAYALS", broken, null),
            };
            if (tier.KeyWeeks) lists.Add(("KEY WEEKS", read.keyWeeks.Select(line => "Week " + line.week + " – " + line.text).ToList(), null));
            return lists;
        }

        /// <summary>The résumé's rows at a tier, <paramref name="width"/> wide and without the card's pad: the head, the stat cards and the lists, as they are drawn below.</summary>
        private float ResumeHeight(TMP_Text probe, ResumeCard card, float width, ResumeTier tier)
        {
            float gap = ResumeGap * FontScale, height = ResumeHeadHeight(probe, card, width, tier) + gap + ResumeStatsHeight(width);
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            foreach (var (title, lines, empty) in ResumeLists(card.Read, tier))
            {
                height += gap + FlowHeight(probe, title, 11, width, semibold);
                foreach (var line in lines) height += gap + FlowHeight(probe, line, 13, width);
                if (lines.Count == 0 && !string.IsNullOrEmpty(empty)) height += gap + FlowHeight(probe, empty, 13, width);
            }
            return height;
        }

        private float ResumeHeadHeight(TMP_Text probe, ResumeCard card, float width, ResumeTier tier)
        {
            float s = FontScale, gap = 4f * s;
            var photo = tier.Photo * s;
            bool beside = ResumePhotoBeside(width, photo.x);
            float words = (beside ? width - photo.x - 12f * s : width) - 4f;
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            float height = FlowHeight(probe, card.Actor != null ? card.Actor.name : "You", 20, words, semibold);
            if (!string.IsNullOrEmpty(card.Standing)) height += gap + FlowHeight(probe, card.Standing.ToUpperInvariant(), 13, words, semibold);
            if (!string.IsNullOrEmpty(card.Quote))
                height += gap + FlowHeight(probe, card.QuoteLabel, 11, words, semibold) + gap + FlowHeight(probe, card.Quote, 14, words, null, FontStyles.Italic);
            return beside ? Mathf.Max(photo.y, height) : photo.y + 12f * s + height;
        }

        private bool ResumePhotoBeside(float width, float photo) => width - photo - 12f * FontScale >= 150f * FontScale;

        private void ResumeHead(ResumeCard card, ResumeTier tier)
        {
            float s = FontScale, width = ContentWidth(), gap = 12f * s;
            var photo = tier.Photo * s;
            bool beside = ResumePhotoBeside(width, photo.x);
            var row = new GameObject("Résumé head", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(content, false);
            HorizontalOrVerticalLayoutGroup layout = beside
                ? (HorizontalOrVerticalLayoutGroup)row.gameObject.AddComponent<HorizontalLayoutGroup>()
                : row.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = gap; layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
            var holder = new GameObject("Résumé photo", typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
            holder.SetParent(row, false);
            var element = holder.GetComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = photo.x;
            element.minHeight = element.preferredHeight = photo.y;
            if (card.Actor != null)
            {
                var picture = HudPrimitives.RectPortrait(holder, "Photo", CharacterPortraits.Get(card.Actor), card.Actor, photo, 10);
                Anchor(picture, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, photo);
            }
            float words = beside ? width - photo.x - gap : width;
            var column = Column("Résumé words", row, words, beside ? 1f : 0f);
            column.GetComponent<VerticalLayoutGroup>().spacing = 4f * s;
            PushContent(column, words - 4f);
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            var name = FlowText(card.Actor != null ? card.Actor.name : "You", 20, Paper);
            if (semibold != null) name.font = semibold;
            name.name = "Résumé name";
            if (!string.IsNullOrEmpty(card.Standing))
            {
                var standing = FlowText(card.Standing.ToUpperInvariant(), 13, UiTheme.Gold);
                if (semibold != null) standing.font = semibold;
                standing.characterSpacing = 3f;
            }
            if (!string.IsNullOrEmpty(card.Quote))
            {
                var label = FlowText(card.QuoteLabel, 11, UiTheme.Heading);
                if (semibold != null) label.font = semibold;
                label.characterSpacing = 3f;
                // The speech's own opening (decision 44): the player's words, never a line put in
                // anybody's mouth.
                var quote = FlowText(card.Quote, 14, Paper);
                quote.fontStyle = FontStyles.Italic;
                quote.name = "Résumé quote";
            }
            PopContent();
        }

        /// <summary>The stat cards' gap and height at the resting text, and the least a card may be wide for four to stand on one row with their captions at their own size.</summary>
        private const float ResumeStatGap = 6f, ResumeStatHigh = 66f, ResumeStatLeast = 89f;

        private int ResumeStatsPerRow(float width) => (width - 3f * ResumeStatGap * FontScale) * .25f >= ResumeStatLeast * FontScale ? 4 : 2;

        private float ResumeStatsHeight(float width) =>
            ResumeStatsPerRow(width) == 4 ? ResumeStatHigh * FontScale : (2f * ResumeStatHigh + ResumeStatGap) * FontScale;

        /// <summary>Four of Season Complete's stat cards, on one row where four fit and two to a row otherwise.</summary>
        private void ResumeStats(FinalCaseResume read)
        {
            float s = FontScale, width = ContentWidth(), gap = ResumeStatGap * s;
            var tiles = new[]
            {
                ("COMPETITION WINS", read.wins, UiTheme.Gold, PackArt.SeasonStatCompetitions, "trophy"),
                ("NOMINATIONS SURVIVED", read.nominationsSurvived, UiTheme.Danger, PackArt.SeasonStatNeutral, "target"),
                ("WEEKS IN THE HOUSE", read.weeks, Accent, PackArt.SeasonStatNeutral, "house"),
                ("WEEKS IN POWER", read.weeksInPower, UiTheme.Gold, PackArt.SeasonStatCompetitions, "crown"),
            };
            int perRow = ResumeStatsPerRow(width);
            float cell = (width - gap * (perRow - 1)) / perRow, height = ResumeStatHigh * s, pad = 6f * s, mark = 16f * s;
            var grid = new GameObject(FinalCaseStatsName, typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement)).GetComponent<RectTransform>();
            grid.SetParent(content, false);
            var layout = grid.GetComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(cell, height);
            layout.spacing = new Vector2(gap, gap);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = perRow;
            var size = grid.GetComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = ResumeStatsHeight(width);
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            foreach (var (caption, value, tint, frame, glyph) in tiles)
            {
                var tile = new GameObject(caption, typeof(RectTransform)).GetComponent<RectTransform>();
                tile.SetParent(grid, false);
                EndScreenKit.Frame(tile, frame, 12f, new Color(UiTheme.Surface.r, UiTheme.Surface.g, UiTheme.Surface.b, .92f),
                    new Color(tint.r, tint.g, tint.b, .55f));
                HudPrimitives.Glyph("Stat mark", tile, glyph, tint, new Vector2(cell - pad - mark, -pad), mark);
                var number = FixedText(tile, value.ToString(), 22, tint, new Vector2(pad, -6f * s), new Vector2(cell - 2f * pad - mark - 4f * s, 30f * s));
                if (semibold != null) number.font = semibold;
                AutoSize(number, 14);
                number.name = "Stat value";
                var words = FixedText(tile, caption, 10, UiTheme.Muted, new Vector2(pad, -36f * s), new Vector2(cell - 2f * pad, 26f * s));
                if (semibold != null) words.font = semibold;
                words.characterSpacing = 1f;
                AutoSize(words, 8);
                words.name = "Stat caption";
            }
        }

        /// <summary>A short list under an eyebrow; <paramref name="empty"/> in the muted grey when there is nothing to list.</summary>
        private void ResumeSection(string title, IEnumerable<string> lines, string empty)
        {
            var eyebrow = FlowText(title, 11, UiTheme.Heading);
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            if (semibold != null) eyebrow.font = semibold;
            eyebrow.characterSpacing = 3f;
            eyebrow.name = "Résumé section";
            bool any = false;
            foreach (var line in lines) { FlowText(line, 13, Paper); any = true; }
            if (!any && !string.IsNullOrEmpty(empty)) FlowText(empty, 13, UiTheme.Muted);
        }

        // ------------------------------------------------------------ the tray and the lock

        /// <summary>One of the tray's slots: the chosen moment's face, week and title, or an empty slot when <see cref="Title"/> is null.</summary>
        public struct TraySlot
        {
            public string SubjectId, Title;
            public int Week;
        }

        /// <summary>
        /// What stands under the columns until the case is locked: the moments chosen, and the lock or,
        /// where it is not open yet, the line that says when it opens.
        /// </summary>
        public struct CaseFoot
        {
            /// <summary>The section's head, where the foot is a section of its own under the columns.</summary>
            public string Title, Line;
            /// <summary>The tray's heading, how many are chosen, and a slot for each moment to choose; no tray without slots.</summary>
            public string TrayHeading, Count;
            public IList<TraySlot> Slots;
            /// <summary>The lock: its caption, what it does and whether the choice is whole.</summary>
            public string Caption;
            public Action Lock;
            public bool Ready;
            /// <summary>What comes after the lock, what the choice still wants, and the line in the lock's place when there is no <see cref="Lock"/>.</summary>
            public string Next, Wanting, Later;
        }

        /// <summary>The widest the lock grows beside the tray or its own notes, at the resting text.</summary>
        private const float CaseLockWidth = 420f;

        /// <summary>
        /// The screen's foot. Under columns that stand side by side it is one row
        /// <see cref="FinalCaseFootHeight"/> high (UI-UX-PASS-PLAN E1): the tray, and right of it the
        /// lock with the one line that matters under it - what the choice still wants, or what comes
        /// next. Under columns that stand one under another it is a section of its own, as it always
        /// was: its head, the tray, the lock's row.
        /// </summary>
        public void FinalCaseFoot(CaseFoot foot)
        {
            if (content == null) return;
            bool slots = foot.Slots != null && foot.Slots.Count > 0;
            float s = FontScale, width = ContentWidth(), gap = 18f * s;
            if (!caseBeside)
            {
                SectionHead("key", foot.Title, foot.Line);
                if (slots) CaseTray(content, width, false, foot);
                if (foot.Lock == null) CardLine(foot.Later, 15, UiTheme.Gold);
                else CaseLock(foot.Caption, foot.Lock, foot.Ready, foot.Next, foot.Ready ? null : foot.Wanting);
                return;
            }
            var row = new GameObject(FinalCaseFootName, typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            row.SetParent(content, false);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = gap; layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
            float lockWidth = Mathf.Min(CaseLockWidth * s, width * .45f);
            if (slots) CaseTray(row, width - lockWidth - gap, true, foot);
            var column = Column(FinalCaseLockRowName, row, lockWidth, 0f);
            column.GetComponent<VerticalLayoutGroup>().spacing = 3f * s;
            PushContent(column, lockWidth - 4f);
            if (foot.Lock == null) CardLine(foot.Later, 15, UiTheme.Gold);
            else
            {
                GoldAction(column, foot.Caption, foot.Lock, lockWidth - 4f).interactable = foot.Ready;
                FlowText(foot.Ready ? foot.Next : foot.Wanting, 13, foot.Ready ? Paper : UiTheme.Muted).name = "Lock note";
            }
            PopContent();
        }

        /// <summary>
        /// The tray: the moments chosen so far, in the order they were chosen, with the count, and a
        /// dimmed slot for each still to choose. A slot shows the face, the week and the title - never
        /// the moment's own words, which are its card's caption - and nothing on it is a control.
        /// <paramref name="thin"/>, beside the lock, it is one row: the count left of the slots, which
        /// name themselves, and no heading over them.
        /// </summary>
        private void CaseTray(RectTransform parent, float width, bool thin, CaseFoot foot)
        {
            var slots = foot.Slots;
            float s = FontScale, pad = (thin ? 8f : 14f) * s, gap = 10f * s, left = pad, top = pad;
            var tray = HudPrimitives.KitCard(FinalCaseTrayName, parent, false, 12f);
            var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
            var tally = FixedText(tray, foot.Count, 13, Paper, Vector2.zero, new Vector2(thin ? 92f * s : width * .3f, 20f * s));
            tally.name = "Tray count";
            if (thin)
            {
                Anchor(tally.rectTransform, new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(14f * s, 0f), tally.rectTransform.sizeDelta);
                left = (14f + 92f + 6f) * s;
            }
            else
            {
                var title = FixedText(tray, foot.TrayHeading, 13, UiTheme.Heading, new Vector2(pad, -pad), new Vector2(width * .6f, 20f * s));
                if (semibold != null) title.font = semibold;
                title.characterSpacing = 3f;
                Anchor(tally.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-pad, -pad), tally.rectTransform.sizeDelta);
                tally.alignment = TextAlignmentOptions.Right;
                top = pad + 28f * s;
            }
            float across = width - left - pad;
            int perRow = thin ? slots.Count : Mathf.Clamp(Mathf.FloorToInt((across + gap) / (180f * s + gap)), 1, slots.Count);
            float slotWidth = (across - gap * (perRow - 1)) / perRow, slotHeight = 66f * s;
            var state = director != null ? director.Snapshot : null;
            for (int i = 0; i < slots.Count; i++)
            {
                int column = i % perRow, band = i / perRow;
                var slot = slots[i];
                bool filled = !string.IsNullOrEmpty(slot.Title);
                var ground = filled ? UiTheme.SurfaceRaised : new Color(UiTheme.SurfaceRaised.r, UiTheme.SurfaceRaised.g, UiTheme.SurfaceRaised.b, .35f);
                var rect = Panel(FinalCaseSlotPrefix + (i + 1), tray, ground, 10);
                rect.GetComponent<Image>().raycastTarget = false;
                Anchor(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(left + column * (slotWidth + gap), -(top + band * (slotHeight + gap))),
                    new Vector2(slotWidth, slotHeight));
                UiTheme.AddBorder(rect, 10, filled ? new Color(UiTheme.Hairline.r, UiTheme.Hairline.g, UiTheme.Hairline.b, .5f)
                    : new Color(UiTheme.Outline.r, UiTheme.Outline.g, UiTheme.Outline.b, .5f));
                if (!filled)
                {
                    var empty = FixedText(rect, "Moment " + (i + 1), 13, new Color(UiTheme.Muted.r, UiTheme.Muted.g, UiTheme.Muted.b, .6f),
                        new Vector2(12f * s, -(slotHeight - 20f * s) * .5f), new Vector2(slotWidth - 24f * s, 20f * s));
                    empty.alignment = TextAlignmentOptions.Center;
                    continue;
                }
                float x = 12f * s;
                var actor = state?.Find(slot.SubjectId);
                if (actor != null)
                {
                    var face = HudPrimitives.RectPortrait(rect, "Slot photo", Portrait(slot.SubjectId), actor, new Vector2(40f, 50f) * s, 6);
                    Anchor(face, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f * s, -8f * s), face.sizeDelta);
                    x = 58f * s;
                }
                var when = FixedText(rect, slot.Week > 0 ? "WEEK " + slot.Week : "SEASON", 11, UiTheme.Heading, new Vector2(x, -10f * s),
                    new Vector2(slotWidth - x - 10f * s, 16f * s));
                when.characterSpacing = 3f;
                // Room for a second line, which the longest titles take in a narrow slot.
                var name = FixedText(rect, slot.Title, 14, Paper, new Vector2(x, -27f * s), new Vector2(slotWidth - x - 10f * s, 36f * s));
                if (semibold != null) name.font = semibold;
                AutoSize(name, 10);
            }
            int rows = (slots.Count + perRow - 1) / perRow;
            var element = tray.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.minHeight = element.preferredHeight = top + rows * slotHeight + (rows - 1) * gap + pad;
        }

        /// <summary>
        /// The lock's row where the foot is a section of its own: the gold control, and beside it what
        /// comes next and, until the choice is whole, what it still wants. The control keeps its
        /// caption word for word; the capitals are the font style's.
        /// </summary>
        private void CaseLock(string caption, Action action, bool ready, string next, string wanting)
        {
            float s = FontScale, width = ContentWidth(), gap = 18f * s;
            bool beside = width >= 760f && s <= 1.05f;
            var row = new GameObject(FinalCaseLockRowName, typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(content, false);
            HorizontalOrVerticalLayoutGroup layout = beside
                ? (HorizontalOrVerticalLayoutGroup)row.gameObject.AddComponent<HorizontalLayoutGroup>()
                : row.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = beside ? gap : 8f * s; layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
            float buttonWidth = beside ? Mathf.Min(CaseLockWidth * s, width * .45f) : width;
            GoldAction(row, caption, action, buttonWidth).interactable = ready;
            float notes = beside ? width - buttonWidth - gap : width;
            var column = Column("Lock notes", row, notes, beside ? 1f : 0f);
            column.GetComponent<VerticalLayoutGroup>().spacing = 2f * s;
            PushContent(column, notes - 4f);
            FlowText(next, 15, Paper);
            if (!string.IsNullOrEmpty(wanting)) Footnote(wanting);
            PopContent();
        }

        /// <summary>A row in the gold the final is played for, with a crown before its caption and the chevron after it.</summary>
        private Button GoldAction(RectTransform parent, string caption, Action action, float width)
        {
            float s = FontScale, crown = 22f * s, mark = 18f * s;
            var rect = Chrome(caption, parent, UiTheme.Emphasis.Interactive);
            HudEmphasis.Promote(rect, UiTheme.Emphasis.Interactive);
            rect.GetComponent<Image>().color = UiTheme.Gold;
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = 57f * s;
            element.preferredWidth = width;
            var ink = UiTheme.OnColor(UiTheme.Gold);
            var button = FinishButton(rect, caption, action, 16f + crown + 10f, 16f + mark + 10f);
            var label = rect.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(text => text.text == Localisation.Text(caption));
            if (label != null)
            {
                label.color = ink;
                label.fontStyle = FontStyles.UpperCase;
                var semibold = UiTheme.Font(UiTheme.Weight.SemiBold);
                if (semibold != null) label.font = semibold;
                label.characterSpacing = 1f;
            }
            var glyph = HudPrimitives.Glyph("Lock crown", rect, "crown", ink, Vector2.zero, crown);
            if (glyph != null)
            {
                var place = glyph.rectTransform;
                place.anchorMin = place.anchorMax = place.pivot = new Vector2(0f, .5f);
                place.anchoredPosition = new Vector2(16f, 0f);
            }
            HudPrimitives.Chevron(rect, ink, mark).anchoredPosition = new Vector2(-16f, 0f);
            return button;
        }
    }
}
