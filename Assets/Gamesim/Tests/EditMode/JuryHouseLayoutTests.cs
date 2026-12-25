using System;
using Gamesim.Presentation;
using NUnit.Framework;

namespace Gamesim.Tests.EditMode
{
    /// <summary>
    /// The jury house's two views hold in their pages (UI-UX-PASS-PLAN E1), by the arithmetic the
    /// screen lays itself with (<see cref="JuryHouseLayout"/>): every juror on one row of cards and
    /// one callout, and the lounge no taller than its page for every jury a season can seat. The
    /// largest house a player can start is twelve, whose jury is ten; a season of sixteen saved by an
    /// older version seats fourteen, and its lounge may scroll.
    /// </summary>
    public sealed class JuryHouseLayoutTests
    {
        private const int LargestJury = 10, OldestLargestJury = 14;

        /// <summary>
        /// The lounge's column and the height its page leaves it, at the resting text: the frame's
        /// width less the side cards' 320, the gap between them and the column's own edges; its
        /// scroll less the head, the pills and the gaps between. 16:9 is the frame the page is
        /// designed on, and 4:3 the one the suites run on; the rest are windows a player can have.
        /// </summary>
        private static readonly (string name, float width, float room)[] Frames =
        {
            ("5:4", 685.6f, 726.3f), ("4:3", 729.6f, 692f), ("3:2", 813.7f, 632.8f), ("16:10", 861.9f, 601.6f),
            ("16:9", 944f, 553f), ("21:9", 1444f, 553f),
        };

        /// <summary>The widths the views are laid across, resting and larger, side by side and one under the other.</summary>
        private static readonly (float width, float scale)[] Columns =
        {
            (944f, 1f), (729.6f, 1f), (1282f, 1.2f), (1067.6f, 1.2f), (1282f, 1.4f), (1067.6f, 1.4f),
        };

        [Test]
        public void TheLoungeHoldsInItsPageForEveryJuryASeasonCanSeat()
        {
            foreach (var frame in Frames)
                for (int jurors = 1; jurors <= LargestJury; jurors++)
                {
                    var lounge = JuryHouseLayout.LoungeFor(jurors, frame.width, frame.room, 1f);
                    string where = jurors + " jurors on " + frame.name;
                    Assert.That(lounge.Height, Is.LessThanOrEqualTo(frame.room), where + " stand in the page,");
                    Assert.That(JuryHouseLayout.RoomFor(jurors, frame.width, frame.room, 1f), Is.EqualTo(frame.room), where + " are laid to its room,");
                    Assert.That(lounge.CalloutHeight, Is.GreaterThanOrEqualTo(JuryHouseLayout.CalloutShortest), where + " in callouts tall enough for their words.");
                }
        }

        [Test]
        public void ACalloutIsAsTallAsTheRoomAllowsAndNoTallerThanItNeeds()
        {
            for (int jurors = 1; jurors <= OldestLargestJury; jurors++)
                foreach (var (width, scale) in Columns)
                {
                    var free = JuryHouseLayout.LoungeFor(jurors, width, float.PositiveInfinity, scale);
                    Assert.That(free.CalloutHeight, Is.EqualTo(JuryHouseLayout.CalloutTallest * scale).Within(.01f), "A page that scrolls shortens none.");
                    var tight = JuryHouseLayout.LoungeFor(jurors, width, 0f, scale);
                    Assert.That(tight.CalloutHeight, Is.EqualTo(JuryHouseLayout.CalloutShortest * scale).Within(.01f), "With no room at all they stop at the least,");
                    Assert.That((tight.Left, tight.Base, tight.Right, tight.CalloutWidth), Is.EqualTo((free.Left, free.Base, free.Right, free.CalloutWidth)), "standing where they stood.");
                    var fitted = JuryHouseLayout.LoungeFor(jurors, width, free.Height, scale);
                    Assert.That(fitted.CalloutHeight, Is.EqualTo(free.CalloutHeight), "Room enough is enough.");
                    Assert.That(JuryHouseLayout.RoomFor(jurors, width, tight.Height, scale), Is.EqualTo(tight.Height), "A room the shortest hold in is kept to,");
                    Assert.That(JuryHouseLayout.RoomFor(jurors, width, tight.Height - 1f, scale), Is.EqualTo(float.PositiveInfinity),
                        "and one they do not is no limit: the page scrolls, and nothing is cut for it.");
                }
        }

        /// <summary>Every juror has one callout, the arms are even or one apart, and nothing runs into anything else or out of the card.</summary>
        [Test]
        public void EveryJurorHasOnePlaceInTheLounge()
        {
            for (int jurors = 1; jurors <= OldestLargestJury; jurors++)
                foreach (var (width, scale) in Columns)
                {
                    var lounge = JuryHouseLayout.LoungeFor(jurors, width, float.PositiveInfinity, scale);
                    string where = jurors + " jurors across " + width + " at " + scale;
                    float pad = JuryHouseLayout.Pad * scale, gap = JuryHouseLayout.Gap * scale;
                    Assert.That(lounge.Left + lounge.Base + lounge.Right, Is.EqualTo(jurors), where);
                    Assert.That(lounge.Base, Is.GreaterThan(0), where + " have a base.");
                    Assert.That(lounge.Left - lounge.Right, Is.InRange(0, 1), where + " stand evenly.");
                    Assert.That(lounge.Base * lounge.CalloutWidth + (lounge.Base - 1) * gap, Is.LessThanOrEqualTo(width - 2f * pad + .01f), where + ": the base holds its callouts.");
                    if (lounge.Left > 0)
                        Assert.That(width - 2f * (pad + lounge.CalloutWidth + 2f * gap), Is.GreaterThanOrEqualTo(80f * scale - .01f), where + ": a lounge between the arms.");
                    Assert.That(lounge.CouchBase, Is.GreaterThan(lounge.ArmTop + lounge.Left * (lounge.CalloutHeight + gap) - .01f), where + ": the couch is under the arms' last callouts,");
                    Assert.That(lounge.BaseTop, Is.GreaterThan(lounge.CouchBase), "and over the base's.");
                    Assert.That(lounge.Height, Is.EqualTo(lounge.BaseTop + lounge.CalloutHeight + pad).Within(.01f), where + ": the card ends a pad under them.");
                }
        }

        /// <summary>Under the photo a callout keeps three lines of its words at the least type the screen draws, ten, at any height it is given.</summary>
        [Test]
        public void ACalloutKeepsThreeLinesOfWords()
        {
            const float pad = 8f, line = 1.21f * 10f;
            for (float height = JuryHouseLayout.CalloutShortest; height <= JuryHouseLayout.CalloutTallest; height++)
            {
                var (photo, gap) = JuryHouseLayout.CalloutPhoto(height, 1f);
                Assert.That(height - pad - photo - gap - pad, Is.GreaterThanOrEqualTo(3f * line), "At " + height + ".");
                Assert.That(photo, Is.GreaterThanOrEqualTo(40f), "The photo stands beside the name and the band.");
            }
        }

        [Test]
        public void EveryJurorIsOnOneRowOfCards()
        {
            foreach (float width in new[] { 1286f, 1071.6f, 911.6f })
                foreach (float scale in new[] { 1f, 1.2f, 1.4f })
                    for (int jurors = 1; jurors <= OldestLargestJury; jurors++)
                    {
                        var (rows, perRow) = JuryHouseLayout.CardRows(jurors, width, scale);
                        string where = jurors + " jurors across " + width + " at " + scale;
                        Assert.That(perRow, Is.InRange(1, JuryHouseLayout.CardsPerRow), where);
                        Assert.That(rows * perRow, Is.GreaterThanOrEqualTo(jurors), where + " all have a card,");
                        Assert.That((rows - 1) * perRow, Is.LessThan(jurors), "and no row is empty.");
                        float card = JuryHouseLayout.CardWidth(perRow, width, scale);
                        Assert.That(perRow * card + (perRow - 1) * JuryHouseLayout.CardGap * scale, Is.LessThanOrEqualTo(width), where + ": a row holds its cards,");
                        Assert.That(card, Is.InRange((float)Math.Floor(JuryHouseLayout.CardNarrowest * scale) - 1f, JuryHouseLayout.CardWidest * scale), "each a compact card's width.");
                    }
            Assert.That(JuryHouseLayout.CardRows(7, 1286f, 1f), Is.EqualTo((1, 7)), "Seven stand on one row at the resting text,");
            Assert.That(JuryHouseLayout.CardRows(8, 1286f, 1f), Is.EqualTo((2, 4)), "and eight on two even ones.");
            Assert.That(JuryHouseLayout.CardRows(0, 1286f, 1f), Is.EqualTo((0, 0)));
        }
    }
}
