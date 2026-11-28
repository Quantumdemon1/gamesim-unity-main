using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Gamesim.Presentation;
using Gamesim.Simulation;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

namespace Gamesim.Uma
{
    /// <summary>Capabilities come from the installed assets; saved selections remain plain IDs.</summary>
    public sealed class UmaAppearanceCatalog : ICharacterAppearanceCatalog
    {
        private readonly List<AppearanceBodyOption> bodies = new List<AppearanceBodyOption>();
        private readonly List<AppearanceItem> items = new List<AppearanceItem>();
        private readonly List<AppearanceControl> controls = new List<AppearanceControl>();
        private readonly Dictionary<string, string> recipeNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string[]> dnaByBody = new Dictionary<string, string[]>(StringComparer.Ordinal);
        private readonly List<string> diagnostics = new List<string>();
        private readonly List<LookPieces.Piece> tagged = new List<LookPieces.Piece>();
        private static readonly HashSet<EntityId> reportedFits = new HashSet<EntityId>();
        private readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<(string, string), FittedEyewear> glasses = new Dictionary<(string, string), FittedEyewear>();
        internal FittedEyewear Glasses(string id, string race) => glasses.TryGetValue((id, race), out var fit) ? fit : null;
        public IReadOnlyList<string> Diagnostics => diagnostics;
        public IReadOnlyList<AppearanceBodyOption> Bodies => bodies;
        public IReadOnlyList<AppearanceItem> Items => items;
        public IReadOnlyList<AppearanceControl> Controls => controls;

        /// <summary>
        /// Every control the creator offers, by the DNA name it drives, fresh each call. A name a body
        /// does not have is dropped for that body, silently - which is how a misspelt jaw control went
        /// missing - so a test holds every entry here to the DNA of at least one body.
        /// </summary>
        public static AppearanceControl[] DeclaredControls() => new[]
        {
            new AppearanceControl("height", "Height", "Body", .08f, .34f),
            new AppearanceControl("headSize", "Head size", "Body", .5f, .8f),
            new AppearanceControl("upperWeight", "Upper body fullness", "Body"),
            new AppearanceControl("lowerWeight", "Lower body fullness", "Body"),
            new AppearanceControl("upperMuscle", "Upper body definition", "Body"),
            new AppearanceControl("lowerMuscle", "Lower body definition", "Body"),
            new AppearanceControl("waist", "Waist", "Body"),
            new AppearanceControl("armWidth", "Arm width", "Body"),
            new AppearanceControl("legsSize", "Leg width", "Body"),
            new AppearanceControl("neckThickness", "Neck", "Body"),
            new AppearanceControl("headWidth", "Face width", "Face"),
            new AppearanceControl("foreheadSize", "Forehead height", "Face"),
            new AppearanceControl("foreheadPosition", "Forehead slope", "Face"),
            new AppearanceControl("jawsSize", "Jaw width", "Face"),
            new AppearanceControl("jawsPosition", "Jaw position", "Face"),
            new AppearanceControl("mandibleSize", "Jawline", "Face"),
            new AppearanceControl("chinSize", "Chin", "Face"),
            new AppearanceControl("chinPronounced", "Chin depth", "Face"),
            new AppearanceControl("chinPosition", "Chin height", "Face"),
            new AppearanceControl("cheekSize", "Cheeks", "Face"),
            new AppearanceControl("cheekPosition", "Cheek height", "Face"),
            new AppearanceControl("cheekPronounced", "Cheekbones", "Face"),
            new AppearanceControl("lowCheekPronounced", "Cheek fullness", "Face"),
            new AppearanceControl("eyeSize", "Eye size", "Face"),
            new AppearanceControl("eyeSpacing", "Eye spacing", "Face"),
            new AppearanceControl("eyeRotation", "Eye tilt", "Face"),
            new AppearanceControl("EyePosition", "Eye height", "Face"),
            new AppearanceControl("BrowPosition", "Brow height", "Face"),
            new AppearanceControl("noseSize", "Nose size", "Face"),
            new AppearanceControl("noseWidth", "Nose width", "Face"),
            new AppearanceControl("noseCurve", "Nose profile", "Face"),
            new AppearanceControl("noseFlatten", "Nose bridge", "Face"),
            new AppearanceControl("nosePronounced", "Nose projection", "Face"),
            new AppearanceControl("nosePosition", "Nose height", "Face"),
            new AppearanceControl("noseInclination", "Nose tip", "Face"),
            new AppearanceControl("mouthSize", "Mouth width", "Face"),
            new AppearanceControl("lipsSize", "Lip fullness", "Face"),
            new AppearanceControl("earsSize", "Ear size", "Face"),
            new AppearanceControl("earsRotation", "Ear angle", "Face"),
        };

        public UmaAppearanceCatalog(IEnumerable<UmaWardrobeCatalog> content = null, IEnumerable<FittedEyewear> eyewear = null)
        {
            var index = UMAAssetIndexer.Instance;
            if (index == null) return;
            // Pieces kept out of source control are on UMA's index before any recipe is read (PrivatePieceShelf).
            PrivatePieceShelf.Ensure(index);
            AddBody(index, UmaCastLibrary.FemaleRace, "Body A");
            AddBody(index, UmaCastLibrary.MaleRace, "Body B");
            foreach (var body in bodies) dnaByBody[body.Id] = index.GetRace(body.Id).GetDNANames().Distinct().ToArray();
            foreach (var control in DeclaredControls())
            {
                control.CompatibleBodies = bodies.Where(body => dnaByBody[body.Id].Contains(control.Id)).Select(body => body.Id).ToArray();
                if (control.CompatibleBodies.Length > 0) controls.Add(control);
            }

            var metadata = new Dictionary<string, UmaWardrobeEntry>(StringComparer.Ordinal);
            var knownKeys = new HashSet<string>(StringComparer.Ordinal);
            var catalogs = (content ?? Resources.LoadAll<UmaWardrobeCatalog>("Gamesim/CharacterCatalog")).Where(value => value != null).ToArray();
            foreach (var asset in catalogs.OrderBy(value => value.name, StringComparer.Ordinal))
            {
                if (asset.version != 1) { diagnostics.Add("Unsupported wardrobe catalog version: " + asset.name); continue; }
                foreach (var entry in asset.entries)
                {
                    if (entry == null || !ValidId(entry.id) || string.IsNullOrWhiteSpace(entry.recipeName))
                    { diagnostics.Add("Invalid wardrobe entry in " + asset.name); continue; }
                    var keys = new[] { entry.id, entry.recipeName }.Concat(entry.aliases ?? new List<string>()).Distinct().ToArray();
                    if (keys.Any(key => !ValidId(key) || knownKeys.Contains(key)) || metadata.ContainsKey(entry.recipeName))
                    { diagnostics.Add("Duplicate wardrobe ID or alias: " + entry.id); continue; }
                    foreach (string key in keys) { knownKeys.Add(key); recipeNames[key] = entry.recipeName; }
                    metadata.Add(entry.recipeName, entry);
                }
            }

            var slots = new HashSet<string>(WardrobeSlots.Uma, StringComparer.Ordinal);
            foreach (var recipe in index.GetAllAssets<UMAWardrobeRecipe>().Where(recipe => recipe != null).OrderBy(recipe => recipe.name, StringComparer.Ordinal))
            {
                if (!slots.Contains(recipe.wardrobeSlot)) continue;
                metadata.TryGetValue(recipe.name, out var entry);
                // Authored catalogs are an allowlist. Optional UMA installations with no catalog retain discovery.
                if (catalogs.Length > 0 && (entry == null || !entry.available)) continue;
                var compatible = bodies.Where(body => recipe.compatibleRaces.Contains(body.Id)).Select(body => body.Id).ToArray();
                if (compatible.Length == 0) continue;
                // Fantasy/creature pieces are not part of the human house wardrobe.
                string name = recipe.name.ToLowerInvariant();
                if (entry == null && new[] { "orc", "elf", "horn", "armor", "armour", "robot", "zombie" }.Any(name.Contains)) continue;
                var packed = recipe.PackedLoad();
                var dyes = packed.fColors != null
                    ? packed.fColors.Take(packed.sharedColorCount).Select(color => color.name)
                    : (packed.colors ?? Array.Empty<UMAPackedRecipeBase.PackedOverlayColorDataV2>()).Take(packed.sharedColorCount).Select(color => color.name);
                items.Add(new AppearanceItem
                {
                    Id = entry?.id ?? recipe.name, Slot = recipe.wardrobeSlot,
                    Aliases = new[] { recipe.name }.Concat(entry?.aliases ?? new List<string>()).Distinct().ToArray(),
                    StyleGroup = entry?.styleGroup,
                    Tags = entry?.tags?.ToArray() ?? Array.Empty<string>(),
                    FallbackPriority = entry?.fallbackPriority ?? 100,
                    PickerHidden = entry?.pickerHidden ?? false,
                    Label = !string.IsNullOrWhiteSpace(entry?.label) ? entry.label
                        : string.IsNullOrWhiteSpace(recipe.DisplayValue) ? Label(recipe.name) : recipe.DisplayValue,
                    CompatibleBodies = compatible,
                    SuppressedSlots = recipe.suppressWardrobeSlots.ToArray(),
                    Conflicts = recipe.IncompatibleRecipes.Where(other => other != null).Select(other => other.name).ToArray(),
                    ColorChannels = dyes.Where(channel => !string.IsNullOrEmpty(channel)).Distinct().ToArray(),
                    Thumbnail = recipe.GetWardrobeRecipeThumbFor(compatible[0]),
                });
            }

            // The items a catalog tag names a library look for (LookPieces): only an item can be worn.
            foreach (var item in items)
                if (item.Tags.Any(tag => tag.StartsWith(LookPieces.WornBy, StringComparison.Ordinal)))
                    tagged.Add(new LookPieces.Piece { Id = item.Id, Slot = item.Slot, Tags = item.Tags, Races = item.CompatibleBodies });

            // Hair and accessories built in code are ordinary picker choices. Authored eyewear
            // follows them, available by explicit outfit selection when its race fits are installed.
            if (bodies.Count == 0) return;
            var everyone = bodies.Select(body => body.Id).ToArray();
            foreach (var style in ProceduralHair.Styles)
                items.Add(new AppearanceItem
                {
                    Id = style.Id, Slot = "Hair", Label = style.Label, StyleGroup = "textured",
                    Tags = new[] { "textured", style.Kind == ProceduralHair.Kind.Strands ? "long" : "short" },
                    FallbackPriority = 200, CompatibleBodies = everyone, ColorChannels = new[] { "Hair" },
                    Thumbnail = GrownThumbnails.For(style.Id),
                });
            foreach (var accessory in ProceduralAccessories.Items)
                items.Add(new AppearanceItem
                {
                    Id = accessory.Id, Slot = accessory.Slot, Label = accessory.Label,
                    FallbackPriority = 200, CompatibleBodies = everyone,
                    Thumbnail = GrownThumbnails.For(accessory.Id),
                });
            AddEyewear(eyewear ?? Resources.LoadAll<FittedEyewear>(PrivatePieceShelf.Folder), everyone, knownKeys);
        }

        private void AddEyewear(IEnumerable<FittedEyewear> source, string[] races, HashSet<string> catalogKeys)
        {
            var candidates = new List<FittedEyewear>();
            foreach (var fit in source.Distinct())
            {
                if (fit == null || !ValidId(fit.id) || !fit.Complete || !races.Contains(fit.race))
                    DropFit(fit, "invalid ID, incomplete fit or unavailable race");
                else candidates.Add(fit);
            }

            foreach (var design in candidates.GroupBy(fit => fit.id).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                var fits = design.OrderBy(fit => fit.race, StringComparer.Ordinal).ToArray();
                string reason = null;
                if (catalogKeys.Contains(design.Key) || items.Any(item => item.Matches(design.Key)))
                    reason = "ID already in use";
                else if (races.Any(race => fits.Count(fit => fit.race == race) != 1))
                    reason = "requires one fit per playable race";
                if (reason != null)
                {
                    foreach (var fit in fits) DropFit(fit, reason);
                    continue;
                }
                foreach (var fit in fits) glasses.Add((fit.id, fit.race), fit);
                items.Add(new AppearanceItem
                {
                    Id = design.Key, Slot = "Eyewear", Label = fits[0].label, PickerHidden = true,
                    ShowInManualPicker = fits.All(fit => fit.offerInCreator),
                    CompatibleBodies = races, FallbackPriority = 200, Thumbnail = fits[0].thumbnail,
                });
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFitWarnings() => reportedFits.Clear();

        private void DropFit(FittedEyewear fit, string reason)
        {
            string source = fit == null ? "(missing asset)" : fit.name + " [" + fit.id + ", " + fit.race + "]";
            string message = "Ignoring fitted eyewear " + source + ": " + reason;
            diagnostics.Add(message);
            if (reportedFits.Add(fit == null ? default : fit.GetEntityId())) Debug.LogWarning("[Gamesim.Uma] " + message, fit);
        }

        private void AddBody(UMAAssetIndexer index, string id, string label)
        { if (index.GetRace(id) != null) bodies.Add(new AppearanceBodyOption(id, label)); }

        private static string Label(string name) => Regex.Replace(name.Replace("_Recipe", "").Replace("_", " "), "([a-z])([A-Z])", "$1 $2");
        private static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 128
            && id.IndexOfAny(new[] { '/', '\\', ':' }) < 0 && !id.Any(char.IsControl);

        public string ResolveRecipeName(string id) => id != null && recipeNames.TryGetValue(id, out var recipe) ? recipe : id;

        /// <summary>A wardrobe ID fitted after the UMA build: procedural hair, an accessory or authored eyewear.</summary>
        public static bool IsGrown(string id) => ProceduralHair.IsProcedural(id) || ProceduralAccessories.IsProcedural(id)
            || (id != null && id.StartsWith(FittedEyewear.Prefix, StringComparison.Ordinal));

        /// <summary>
        /// Whether <paramref name="itemId"/> (an item's id or alias) is a piece a catalog tag names the library look
        /// <paramref name="lookId"/> for (<see cref="LookPieces.WornBy"/>). Such a piece is made in its own colours,
        /// so the look's garment dye, chosen for the house garment it replaces, is not laid on it.
        /// </summary>
        public bool IsLookPiece(string lookId, string itemId)
        {
            if (lookId == null || itemId == null || tagged.Count == 0) return false;
            string id = AppearanceEditing.Find(this, itemId)?.Id ?? itemId;
            string tag = LookPieces.WornBy + lookId;
            return tagged.Any(piece => piece.Id == id && Array.IndexOf(piece.Tags, tag) >= 0);
        }

        /// <summary>
        /// The library look <paramref name="lookId"/> resolved by, as it is worn: its wardrobe with the pieces a
        /// catalog tag names it for (<see cref="LookPieces.Apply"/>); its own array when none is. Warns once per catalog.
        /// </summary>
        public string[] LookWardrobe(string lookId, string race, string[] wardrobe)
        {
            if (lookId == null || tagged.Count == 0) return wardrobe;
            var warnings = new List<string>();
            var worn = LookPieces.Apply(lookId, race, wardrobe, tagged,
                id => AppearanceEditing.Find(this, id)?.Slot ?? UMAAssetIndexer.Instance?.GetAsset<UMAWardrobeRecipe>(ResolveRecipeName(id))?.wardrobeSlot,
                id => AppearanceEditing.Find(this, id)?.Id ?? id, warnings);
            foreach (string warning in warnings)
                if (warned.Add(warning)) Debug.LogWarning("[Gamesim.Uma] " + warning);
            return worn;
        }

        public AppearanceItem FindEquivalent(string itemId, string slot, string bodyId)
        {
            var original = AppearanceEditing.Find(this, itemId);
            // ShowInManualPicker permits an explicit creator choice. Picker-hidden items stay out of substitution.
            return items.Where(item => item.Slot == slot && item.Fits(bodyId) && !item.PickerHidden)
                .OrderByDescending(item => original != null && !string.IsNullOrEmpty(original.StyleGroup) && item.StyleGroup == original.StyleGroup)
                .ThenByDescending(item => original == null ? 0 : item.Tags.Intersect(original.Tags).Count())
                .ThenBy(item => item.FallbackPriority).ThenBy(item => item.Id, StringComparer.Ordinal).FirstOrDefault();
        }

        public CharacterAppearance Materialize(CharacterAppearance source)
        {
            var appearance = source?.Clone() ?? new CharacterAppearance();
            if (!string.IsNullOrEmpty(appearance.bodyId)) return appearance;
            var template = CastTemplates.Find(appearance.presetId);
            if (template != null)
                appearance.fallbackId = CharacterPresentation.AppearanceId(CastTemplates.ToContestant(template, false), template.Id);
            if (!UmaCastLibrary.Resolve(appearance.presetId, appearance.fallbackId, out var look))
                UmaCastLibrary.TryGet(ContentCatalog.PlayerId, out look);
            appearance.provider = "uma";
            appearance.bodyId = look.Race;
            // Persist every control on this base, not only the differences from today's preset.
            var index = UMAAssetIndexer.Instance;
            var race = index?.GetRace(look.Race);
            var names = race?.GetDNANames() ?? new List<string>();
            foreach (string id in names)
                if (!appearance.dna.Any(value => value.id == id))
                    AppearanceEditing.SetValue(appearance, id, look.Dna.TryGetValue(id, out var value) ? value
                        : UmaCastLibrary.HouseProportions.TryGetValue(id, out var house) ? house
                        : race != null && race.useNewDNA && race.DNACollection.dnaDictionary.TryGetValue(id, out var dna)
                            ? dna.defaultValue : .5f);
            if (!appearance.colors.Any(value => value.id == "Skin")) AppearanceEditing.SetColor(appearance, "Skin", look.Skin);
            if (!appearance.colors.Any(value => value.id == "Hair")) AppearanceEditing.SetColor(appearance, "Hair", look.Hair);
            if (!appearance.colors.Any(value => value.id == "Brows")) AppearanceEditing.SetColor(appearance, "Brows", look.Brows);
            if (!appearance.colors.Any(value => value.id == "Eyes")) AppearanceEditing.SetColor(appearance, "Eyes", look.Eyes);
            var outfit = AppearanceEditing.Outfit(appearance);
            string lookId = UmaCastLibrary.ResolveId(appearance.presetId, appearance.fallbackId);
            if (outfit.wardrobe.Count == 0)
                foreach (string id in LookWardrobe(lookId, look.Race, look.Wardrobe))
                {
                    var grown = IsGrown(id) ? AppearanceEditing.Find(this, id) : null;
                    if (grown != null) { outfit.wardrobe.Add(new AppearanceWardrobe { slot = grown.Slot, itemId = grown.Id }); continue; }
                    // A look may name a catalog id or an alias: the index is keyed by the recipe's own name.
                    var recipe = index?.GetAsset<UMAWardrobeRecipe>(ResolveRecipeName(id));
                    if (recipe != null) outfit.wardrobe.Add(new AppearanceWardrobe { slot = recipe.wardrobeSlot, itemId = AppearanceEditing.Find(this, id)?.Id ?? id });
                    // Missing selections retain their ID too; installing the content later restores them.
                    else outfit.wardrobe.Add(new AppearanceWardrobe { slot = "Missing-" + outfit.wardrobe.Count, itemId = id });
                }
            // The look's garment colours, saved with the outfit as any dye is; never on a piece made for the look.
            if (outfit.colors.Count == 0 && look.Fabric != null)
                foreach (var tint in look.Fabric)
                    if (outfit.wardrobe.Any(worn => worn.slot == tint.Key && !IsLookPiece(lookId, worn.itemId)))
                        AppearanceEditing.SetFabric(appearance, tint.Key, tint.Value);
            return appearance;
        }

        public CharacterAppearance ChangeBody(CharacterAppearance source, string bodyId)
        {
            var appearance = Materialize(source);
            if (!bodies.Any(body => body.Id == bodyId)) return appearance;
            appearance.bodyId = bodyId;
            var race = UMAAssetIndexer.Instance.GetRace(bodyId);
            foreach (string id in dnaByBody[bodyId])
                if (!appearance.dna.Any(value => value.id == id))
                    AppearanceEditing.SetValue(appearance, id, race.useNewDNA && race.DNACollection.dnaDictionary.TryGetValue(id, out var dna) ? dna.defaultValue : .5f);
            foreach (var outfit in appearance.outfits)
                for (int i = 0; i < outfit.wardrobe.Count; i++)
                {
                    var worn = outfit.wardrobe[i];
                    var item = AppearanceEditing.Find(this, worn.itemId);
                    if (item == null || item.Fits(bodyId)) continue;
                    var substitute = FindEquivalent(worn.itemId, worn.slot, bodyId);
                    if (substitute != null) worn.itemId = substitute.Id;
                    else { outfit.wardrobe.RemoveAt(i); i--; }
                }
            return appearance;
        }
    }
}
