using System;

namespace Gamesim.Presentation
{
    /// <summary>
    /// How the jury house's two views stand a jury of any size (UI-UX-PASS-PLAN E1): how many of the
    /// jurors' cards go to a row, one row showing at a time, and the lounge's U of callouts inside
    /// the height its page has. Arithmetic alone, with nothing of Unity's in it, so the test suite
    /// that runs without the editor checks both views at every size a season can seat.
    ///
    /// <para>Lengths are the canvas's at the resting text size; <c>scale</c> is the text's.</para>
    /// </summary>
    public static class JuryHouseLayout
    {
        /// <summary>The most cards a row holds, the narrowest and the widest a card is drawn, and the gap between two.</summary>
        public const int CardsPerRow = 7;
        public const float CardNarrowest = 140f, CardWidest = 240f, CardGap = 12f;

        /// <summary>How many rows of cards <paramref name="jurors"/> take across <paramref name="width"/>, as even as they go, and how many stand to a row.</summary>
        public static (int rows, int perRow) CardRows(int jurors, float width, float scale)
        {
            if (jurors <= 0) return (0, 0);
            float gap = CardGap * scale;
            int most = Math.Min(CardsPerRow, Math.Max(1, Floor((width + gap) / (CardNarrowest * scale + gap))));
            int rows = (jurors + most - 1) / most;
            return (rows, (jurors + rows - 1) / rows);
        }

        /// <summary>A card's width with <paramref name="perRow"/> to a row: never wider than a compact card needs, so a small jury is a short row and not three cards stretched across the stage.</summary>
        public static float CardWidth(int perRow, float width, float scale) =>
            perRow <= 0 ? 0f : Floor(Math.Min((width - CardGap * scale * (perRow - 1)) / perRow, CardWidest * scale));

        /// <summary>A callout's height where the room allows it, and the least it is drawn at: three lines of words under the photo at either.</summary>
        public const float CalloutTallest = 116f, CalloutShortest = 98f;

        /// <summary>The widest a callout runs, and the narrowest one is made: for an arm across a narrow column, or so that the base can hold its share.</summary>
        public const float CalloutWidest = 250f, CalloutNarrow = 180f;

        /// <summary>The lounge's own measures: its pad, the gap between two callouts, the line over them, the couch's thickness, and the base's drop from the couch.</summary>
        public const float Pad = 16f, Gap = 12f, Head = 26f, Couch = 16f, Drop = 24f;

        /// <summary>The lounge laid: a callout's size, how many stand down each arm and along the base, and where each part starts, from the card's top.</summary>
        public struct Lounge
        {
            public float CalloutWidth, CalloutHeight;
            public int Left, Base, Right;
            public float ArmTop, CouchBase, BaseTop, Height;
        }

        /// <summary>
        /// The lounge for <paramref name="jurors"/> across <paramref name="width"/>: a third of the
        /// jury down each arm and the rest along the base, as many as the base holds, with the arms
        /// taking what it does not. The callouts are made narrower where that lets the base hold its
        /// share, which saves a row of the arms; and shorter, down to <see cref="CalloutShortest"/>,
        /// where the whole would stand taller than <paramref name="room"/>, which is without limit
        /// where the page scrolls.
        /// </summary>
        public static Lounge LoungeFor(int jurors, float width, float room, float scale)
        {
            var lounge = new Lounge();
            if (jurors <= 0) return lounge;
            float pad = Pad * scale, gap = Gap * scale, couch = Couch * scale;
            // Two arms of callouts and, between them, a lounge at least as wide as a photo row.
            float wide = Math.Min(Clamp(width * .26f, CalloutNarrow * scale, CalloutWidest * scale), (width - 2f * pad - 4f * gap - 80f * scale) * .5f);
            wide = Math.Max(120f * scale, wide);
            int share = jurors - 2 * (jurors / 3);
            int Holds(float callout) => Math.Max(1, Floor((width - 2f * pad + gap) / (callout + gap)));
            if (Holds(wide) < share)
            {
                float narrower = Floor((width - 2f * pad + gap) / share - gap);
                if (narrower >= CalloutNarrow * scale) wide = narrower;
            }
            int along = Math.Min(Holds(wide), share);
            // The arms stay even where the numbers allow.
            if ((jurors - along) % 2 == 1 && along > 1) along--;
            int arms = jurors - along, armRows = (arms + 1) / 2;
            lounge.CalloutWidth = wide;
            lounge.Base = along; lounge.Left = armRows; lounge.Right = arms / 2;
            lounge.ArmTop = pad + Head * scale;

            float CouchAt(float tall) => armRows > 0
                ? lounge.ArmTop + armRows * (tall + gap) + couch * .5f
                : lounge.ArmTop + couch * .5f + 6f * scale;
            float Tall(float tall) => CouchAt(tall) + couch * .5f + Drop * scale + tall + pad;
            float high = CalloutTallest * scale;
            if (Tall(high) > room) high = Math.Max(CalloutShortest * scale, Floor(high - (Tall(high) - room) / (armRows + 1)));
            lounge.CalloutHeight = high;
            lounge.CouchBase = CouchAt(high);
            lounge.BaseTop = lounge.CouchBase + couch * .5f + Drop * scale;
            lounge.Height = Tall(high);
            return lounge;
        }

        /// <summary>
        /// The height the lounge and the cards beside it are laid to hold in: <paramref name="room"/>,
        /// or no limit where the lounge does not hold in it at its shortest. Something stands over it
        /// then (a story beat, at three), or the jury is an old season of sixteen's, and the page
        /// scrolls whatever is cut, so nothing is.
        /// </summary>
        public static float RoomFor(int jurors, float width, float room, float scale) =>
            LoungeFor(jurors, width, 0f, scale).Height <= room ? room : float.PositiveInfinity;

        /// <summary>A callout's photo and the gap under it, before its words: smaller in a callout shortened for the room, whose words keep their three lines.</summary>
        public static (float photo, float gap) CalloutPhoto(float height, float scale) =>
            height < 110f * scale ? (40f * scale, 4f * scale) : (44f * scale, 6f * scale);

        private static int Floor(float value) => (int)Math.Floor(value);

        private static float Clamp(float value, float least, float most) => value < least ? least : value > most ? most : value;
    }
}
