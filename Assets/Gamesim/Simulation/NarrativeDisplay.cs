using System;
using System.Globalization;

namespace Gamesim.Simulation
{
    /// <summary>Repairs recognised historical prose for display; saved text remains authoritative.</summary>
    public static class NarrativeDisplay
    {
        private static readonly string[] IntelReadings = { "is solid with", "does not trust", "is still working out" };

        /// <summary>The three opinions a game talk that lands is told (EpisodeEngine.OpenGameOpinions), each written after "they".</summary>
        private static readonly string[] OpenedUpReadings = { "feels solid with", "does not trust", "is still weighing up" };
        private const string OpenedUp = " opened up about the game: ";

        private static readonly PromiseKind[] PromiseKinds = (PromiseKind[])Enum.GetValues(typeof(PromiseKind));

        /// <summary>
        /// Returns an exact intel template with chosen pronouns and agreement, a promise or a deal in words
        /// (<see cref="Wording"/>), or the original line.
        /// </summary>
        public static string Render(EpisodeState state, string line)
        {
            if (string.IsNullOrEmpty(line) || state?.contestants == null) return line;
            // A memory the player passes on is the same line behind its opening.
            if (line.StartsWith(InformationShareChoice.ReceiptPrefix, StringComparison.Ordinal))
                return InformationShareChoice.ReceiptPrefix + Render(state, line.Substring(InformationShareChoice.ReceiptPrefix.Length));
            if (line.IndexOf(OpenedUp, StringComparison.Ordinal) > 0) return Opinion(state, line);
            bool question = line.StartsWith("You asked ", StringComparison.Ordinal);
            if (!question && line.IndexOf(" told me in week ", StringComparison.Ordinal) < 0) return Wording(line);

            string rendered = null;
            foreach (var teller in state.contestants)
            {
                if (teller == null || string.IsNullOrEmpty(teller.name)) continue;
                string questionStart = "You asked " + teller.name;
                string memoryStart = teller.name + " told me in week ";
                int week = 0;
                if (question)
                {
                    if (!line.StartsWith(questionStart + " what ", StringComparison.Ordinal)) continue;
                    if (line == questionStart + " what they had been hearing.")
                    {
                        if (rendered != null) return line; // Names must identify one speaker, including old custom casts.
                        rendered = questionStart + " what " + EnglishReference.For(teller).Subject + " had been hearing.";
                        continue;
                    }
                }
                else
                {
                    if (!line.StartsWith(memoryStart, StringComparison.Ordinal)) continue;
                    int end = line.IndexOf(" that they ", memoryStart.Length, StringComparison.Ordinal);
                    if (end < 0 || !int.TryParse(line.Substring(memoryStart.Length, end - memoryStart.Length),
                        NumberStyles.None, CultureInfo.InvariantCulture, out week) || week < 1) continue;
                }

                foreach (var subject in state.contestants)
                {
                    if (subject == null || ReferenceEquals(teller, subject) || string.IsNullOrEmpty(subject.name)) continue;
                    foreach (string reading in IntelReadings)
                    {
                        string oldAnswer = reading + " " + subject.name + ".";
                        bool aimed = question && line == questionStart + " what they think of " + subject.name + ". They " + oldAnswer;
                        bool generic = question && line == questionStart + " what they had been hearing. They " + oldAnswer;
                        bool memory = !question && line == memoryStart + week.ToString(CultureInfo.InvariantCulture) + " that they " + oldAnswer;
                        if (!aimed && !generic && !memory) continue;
                        if (rendered != null) return line;
                        var reference = EnglishReference.For(teller);
                        string answer = Answer(reference, reading, subject.name);
                        rendered = memory
                            ? memoryStart + week.ToString(CultureInfo.InvariantCulture) + " that " + reference.Subject + " " + answer
                            : questionStart + (aimed
                                ? " what " + reference.Subject + " " + reference.Present("thinks", "think") + " of " + subject.name + ". "
                                : " what " + reference.Subject + " had been hearing. ") + reference.SentenceSubject + " " + answer;
                    }
                }
            }
            return rendered ?? line;
        }

        /// <summary>
        /// "Alex Chen opened up about the game: they is still weighing up Quinn Martinez.", in the speaker's own pronouns
        /// and agreeing with them. The exact template and no other, both names in the cast, as the lines above.
        /// </summary>
        private static string Opinion(EpisodeState state, string line)
        {
            string rendered = null;
            foreach (var teller in state.contestants)
            {
                if (teller == null || string.IsNullOrEmpty(teller.name)) continue;
                string start = teller.name + OpenedUp;
                if (!line.StartsWith(start + "they ", StringComparison.Ordinal)) continue;
                foreach (var subject in state.contestants)
                {
                    if (subject == null || ReferenceEquals(teller, subject) || string.IsNullOrEmpty(subject.name)) continue;
                    foreach (string reading in OpenedUpReadings)
                    {
                        if (line != start + "they " + reading + " " + subject.name + ".") continue;
                        if (rendered != null) return line; // Names must identify one speaker and one subject.
                        var reference = EnglishReference.For(teller);
                        string said = reading == "feels solid with" ? reference.Present("feels", "feel") + " solid with"
                            : reading == "does not trust" ? reference.Present("does", "do") + " not trust"
                            : reference.Present("is", "are") + " still weighing up";
                        rendered = start + reference.Subject + " " + said + " " + subject.name + ".";
                    }
                }
            }
            return rendered ?? line;
        }

        /// <summary>
        /// The engine's sentences about promises and deals, in words. It writes a promise by its kind's code name ("You
        /// promised FinalTwo to Casey Wilson.") and a deal after a fixed "a" ("agreed a information sharing"), and a card's
        /// title before a full stop whatever the title ends in. Those texts are in every save, and other readers rebuild them
        /// letter for letter to find their line (ConversationExchange, KnownBallots, YourWeek), so they are mended here,
        /// where the player reads them, and nowhere else.
        /// </summary>
        private static string Wording(string line)
        {
            foreach (var kind in PromiseKinds)
            {
                string code = kind.ToString();
                if (line.IndexOf(code, StringComparison.Ordinal) < 0) continue;
                string given = HouseguestNotes.PromiseWord(kind), promise = YourWeek.PromiseWords(kind);
                foreach (string maker in new[] { "You promised ", "I promised " })
                    if (line.StartsWith(maker + code + " to ", StringComparison.Ordinal)) return maker + given + line.Substring(maker.Length + code.Length);
                if (line == "Made me a " + code + " promise.") return "Made me a " + promise + ".";
                if (line.EndsWith(" promised you " + code + ".", StringComparison.Ordinal)) return line.Substring(0, line.Length - code.Length - 1) + given + ".";
                foreach (string ending in new[] { " broke a ", " fulfilled a " })
                    if (line.EndsWith(ending + code + " promise.", StringComparison.Ordinal))
                        return line.Substring(0, line.Length - (code + " promise.").Length) + promise + ".";
            }
            string said = line.Replace(" a alliance invitation", " an alliance invitation").Replace(" a information sharing", " an information-sharing deal")
                .Replace("?. ", "? ").Replace("!. ", "! ");
            return said.EndsWith("?.", StringComparison.Ordinal) || said.EndsWith("!.", StringComparison.Ordinal) ? said.Substring(0, said.Length - 1) : said;
        }

        private static string Answer(EnglishReference reference, string reading, string subject)
        {
            if (reading == "is solid with") return reference.Present("is", "are") + " solid with " + subject + ".";
            if (reading == "does not trust") return reference.Present("does", "do") + " not trust " + subject + ".";
            return reference.Present("is", "are") + " still figuring " + subject + " out.";
        }

        /// <summary>Only the known catalogue sentences change; Neutral never calls this display correction.</summary>
        internal static string StoryTemplate(string text, Func<string, ContestantState> resolve)
        {
            string role;
            switch (text)
            {
                case "Let {CONFIDANT} think what {CONFIDANT.they} likes.": role = "CONFIDANT"; break;
                case "Promise {HOH} you will keep {HOH.them} safe next week if {HOH.they} keep you safe now.": role = "HOH"; break;
                case "{HOH} would not commit, and now {HOH.they} know how worried you are.": role = "HOH"; break;
                case "Ask {SUBJECT} what {SUBJECT.they} want out of this game.": role = "SUBJECT"; break;
                case "Help {NOMINEE} through the vote so that {NOMINEE.they} owe you one.": role = "NOMINEE"; break;
                default: return null;
            }
            var who = resolve(role);
            if (who == null) return null;
            var reference = EnglishReference.For(who);
            string name = who.name ?? "this houseguest";
            switch (role)
            {
                case "CONFIDANT": return "Let " + name + " think what " + reference.Subject + " " + reference.Present("likes", "like") + ".";
                case "SUBJECT": return "Ask " + name + " what " + reference.Subject + " " + reference.Present("wants", "want") + " out of this game.";
                case "NOMINEE": return "Help " + name + " through the vote so that " + reference.Subject + " " + reference.Present("owes", "owe") + " you one.";
                default: return text.StartsWith("Promise ", StringComparison.Ordinal)
                    ? "Promise " + name + " you will keep " + reference.Object + " safe next week if " + reference.Subject + " " + reference.Present("keeps", "keep") + " you safe now."
                    : name + " would not commit, and now " + reference.Subject + " " + reference.Present("knows", "know") + " how worried you are.";
            }
        }

        private readonly struct EnglishReference
        {
            public readonly string Subject, Object, SentenceSubject;
            private readonly bool plural;
            private EnglishReference(string subject, string obj, string sentenceSubject, bool plural)
            { Subject = subject; Object = obj; SentenceSubject = sentenceSubject; this.plural = plural; }

            /// <summary>
            /// The pronouns every other line of the season uses (<see cref="StoryPeople.Pronouns"/>: the engine's own sentences,
            /// a story card's tokens through <see cref="StoryText.Fill"/>), so a repaired sentence never names a houseguest the
            /// card beside it calls "they" (the consolidation check's PE-9). Plural agreement goes with "they".
            /// </summary>
            public static EnglishReference For(ContestantState who)
            {
                var forms = StoryPeople.Pronouns(who);
                return new EnglishReference(forms.they, forms.them, char.ToUpperInvariant(forms.they[0]) + forms.they.Substring(1), forms.they == "they");
            }
            public string Present(string singular, string pluralForm) => plural ? pluralForm : singular;
        }
    }
}
