using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Gamesim.Presentation;
using Gamesim.Simulation;
using NUnit.Framework;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;
using UnityEngine.TestTools;

namespace Gamesim.Uma.Tests
{
    public sealed class UmaAppearanceCatalogPlayModeTests
    {
        [UnityTest]
        public IEnumerator RachelsEverydayDressIsWornWithoutTheGreyTights()
        {
            var cast = new GameObject("Rachel wardrobe provider", typeof(GamesimUmaCast));
            var parent = new GameObject("Rachel wardrobe checks");
            try
            {
                yield return null;
                var provider = (IModularCharacterBodyProvider)CharacterBodySource.Provider;
                var catalog = (UmaAppearanceCatalog)provider.Catalog;
                // This stock look assumes no catalog piece tagged worn-by:rachel-reilly overrides Chest or Legs.
                var fresh = catalog.Materialize(CharacterAppearance.Preset("rachel-reilly"));
                Assert.That(AppearanceEditing.Outfit(fresh).wardrobe.Any(item => item.slot == "Legs"), Is.False);
                var greyTights = AppearanceEditing.Find(catalog, "tights_gray_Recipe").Id;
                var purpleTights = AppearanceEditing.Find(catalog, "tights_purple_Recipe").Id;
                var legacy = fresh.Clone();
                AppearanceEditing.Outfit(legacy).wardrobe.Add(new AppearanceWardrobe { slot = "Legs", itemId = greyTights });
                var custom = legacy.Clone();
                AppearanceEditing.Outfit(custom).wardrobe.First(item => item.slot == "Legs").itemId = purpleTights;
                var alternate = legacy.Clone();
                var formal = AppearanceEditing.Outfit(alternate).Clone();
                formal.id = CharacterOutfits.Formal;
                alternate.outfits.Add(formal);
                alternate = CharacterOutfits.Resolve(alternate, CharacterOutfits.Formal);
                var competition = legacy.Clone();
                var compSet = AppearanceEditing.Outfit(competition).Clone();
                compSet.id = CharacterOutfits.Competition;
                competition.outfits.Add(compSet);
                competition = CharacterOutfits.Resolve(competition, CharacterOutfits.Competition);
                var renamed = legacy.Clone();
                foreach (var worn in AppearanceEditing.Outfit(renamed).wardrobe)
                    worn.itemId = catalog.ResolveRecipeName(worn.itemId);
                var changedShoes = legacy.Clone();
                AppearanceEditing.Outfit(changedShoes).wardrobe.First(item => item.slot == "Feet").itemId =
                    AppearanceEditing.Find(catalog, "shoes_tall_white_Recipe").Id;
                var fallback = legacy.Clone();
                fallback.presetId = "imported-look";
                fallback.fallbackId = "rachel-reilly";
                var other = legacy.Clone();
                other.presetId = "chelsie-baham";
                var changedTop = legacy.Clone();
                var shirt = catalog.Items.First(item => item.Slot == "Chest" && item.StyleGroup == "top.tshirt" && item.Fits(fresh.bodyId));
                AppearanceEditing.Outfit(changedTop).wardrobe.First(item => item.slot == "Chest").itemId = shirt.Id;
                var dyedTights = legacy.Clone();
                AppearanceEditing.SetFabric(dyedTights, "Legs", Color.red);
                yield return CheckDressBuild(provider, parent, fresh, "dress_tennis_granit_Recipe", null);
                yield return CheckDressBuild(provider, parent, legacy, "dress_tennis_granit_Recipe", null);
                yield return CheckDressBuild(provider, parent, custom, "dress_tennis_granit_Recipe", "tights_purple_Recipe");
                yield return CheckDressBuild(provider, parent, alternate, "dress_tennis_granit_Recipe", null);
                yield return CheckDressBuild(provider, parent, competition, "dress_tennis_granit_Recipe", null);
                yield return CheckDressBuild(provider, parent, renamed, "dress_tennis_granit_Recipe", null);
                yield return CheckDressBuild(provider, parent, changedShoes, "dress_tennis_granit_Recipe", "tights_gray_Recipe", "shoes_tall_white_Recipe");
                yield return CheckDressBuild(provider, parent, fallback, "dress_tennis_granit_Recipe", null);
                yield return CheckDressBuild(provider, parent, other, "dress_tennis_granit_Recipe", "tights_gray_Recipe");
                yield return CheckDressBuild(provider, parent, changedTop, catalog.ResolveRecipeName(shirt.Id), "tights_gray_Recipe");
                yield return CheckDressBuild(provider, parent, dyedTights, "dress_tennis_granit_Recipe", "tights_gray_Recipe");
            }
            finally
            {
                Object.Destroy(parent);
                Object.Destroy(cast);
            }
        }

        private static IEnumerator CheckDressBuild(IModularCharacterBodyProvider provider, GameObject parent,
            CharacterAppearance appearance, string chest, string legs, string shoes = null)
        {
            string original = JsonUtility.ToJson(appearance);
            Assert.That(provider.TryCreate(new CharacterBodyRequest(appearance.presetId, appearance.fallbackId, appearance),
                parent.transform, Color.white, out var body), Is.True);
            var state = body.Root.GetComponent<CharacterBodyBuildState>();
            for (int frame = 0; frame < 900 && !state.Ready; frame++) yield return null;
            Assert.That(state.Ready, Is.True);
            Assert.That(state.Substitution, Is.Null.Or.Empty);
            var avatar = body.Root.GetComponent<DynamicCharacterAvatar>();
            Assert.That(avatar.GetWardrobeItem("Chest")?.name, Is.EqualTo(chest));
            Assert.That(avatar.GetWardrobeItem("Legs")?.name, Is.EqualTo(legs));
            if (shoes != null) Assert.That(avatar.GetWardrobeItem("Feet")?.name, Is.EqualTo(shoes));
            Assert.That(JsonUtility.ToJson(appearance), Is.EqualTo(original));
            Object.Destroy(body.Root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator MaterializedPresetsAreValidIndependentSnapshotsOfInstalledContent()
        {
            yield return null;
            var catalog = new UmaAppearanceCatalog();
            Assert.That(catalog.Bodies.Count, Is.EqualTo(2));
            Assert.That(catalog.Items.Count, Is.GreaterThan(40));
            int checkedGarments = 0;
            foreach (string id in UmaCastLibrary.AppearanceIds)
            {
                var snapshot = catalog.Materialize(CharacterAppearance.Preset(id));
                Assert.That(snapshot.TryValidate(out var error), Is.True, id + ": " + error);
                Assert.That(snapshot.dna.Count, Is.GreaterThan(15), "Persist actual DNA, not just a seed.");
                Assert.That(snapshot.colors.Count, Is.GreaterThanOrEqualTo(4));
                var outfit = snapshot.outfits.Single();
                Assert.That(outfit.wardrobe.Count, Is.GreaterThan(3));
                Assert.That(UmaCastLibrary.TryGet(id, out var look), Is.True, id);
                Assert.That(snapshot.bodyId, Is.EqualTo(look.Race), id);
                var expectedDyes = new List<string>();
                foreach (var tint in look.Fabric)
                {
                    string slot = tint.Key;
                    string context = id + " " + slot;
                    var expected = ExpectedFabricItem(catalog, id, look, slot);
                    Assert.That(expected, Is.Not.Null, context + " needs an installed garment.");
                    var worn = outfit.wardrobe.Where(entry => entry.slot == slot).ToArray();
                    Assert.That(worn, Has.Length.EqualTo(1), context);
                    Assert.That(worn[0].itemId, Is.EqualTo(expected.Id), context);
                    var recipe = UMAAssetIndexer.Instance.GetAsset<UMAWardrobeRecipe>(catalog.ResolveRecipeName(expected.Id));
                    Assert.That(recipe, Is.Not.Null, context + " " + expected.Id);
                    Assert.That(recipe.wardrobeSlot, Is.EqualTo(slot), context);
                    Assert.That(recipe.compatibleRaces, Does.Contain(look.Race), context);

                    checkedGarments++;
                    bool hasDye = AppearanceEditing.TryFabric(outfit, slot, out var saved);
                    if (expected.Tags.Contains(LookPieces.WornBy + id))
                    {
                        Assert.That(hasDye, Is.False, context + " keeps " + expected.Id + "'s own colours.");
                    }
                    else
                    {
                        expectedDyes.Add(AppearanceEditing.FabricChannel(slot));
                        Assert.That(hasDye, Is.True, context);
                        Assert.That(Mathf.Abs(saved.r - tint.Value.r) + Mathf.Abs(saved.g - tint.Value.g) + Mathf.Abs(saved.b - tint.Value.b),
                            Is.LessThan(.01f), id + "'s " + slot + " keeps its look's colour.");
                    }
                }
                Assert.That(outfit.colors.Where(color => AppearanceEditing.IsFabricChannel(color.id)).Select(color => color.id),
                    Is.EquivalentTo(expectedDyes), id + "'s saved garment dyes.");
                var again = catalog.Materialize(snapshot);
                Assert.That(again.ContentKey(), Is.EqualTo(snapshot.ContentKey()), "Resolving cannot mutate a saved recipe.");
                again.dna[0].value = .991f;
                Assert.That(snapshot.dna[0].value, Is.Not.EqualTo(.991f));
            }
            Assert.That(checkedGarments, Is.GreaterThan(0), "The cast library must exercise its garment dye contract.");
        }

        private static AppearanceItem ExpectedFabricItem(UmaAppearanceCatalog catalog, string id, UmaCastLook look, string slot)
        {
            var tagged = catalog.Items.Where(item => item.Slot == slot && item.Fits(look.Race)
                && item.Tags.Contains(LookPieces.WornBy + id)).ToArray();
            // A conditional layer depends on the rest of the dressed look. Use the wardrobe selector for that case.
            var wardrobe = look.Wardrobe;
            if (tagged.Any(item => item.Tags.Any(tag => tag.StartsWith(LookPieces.Over, System.StringComparison.Ordinal))))
                wardrobe = catalog.LookWardrobe(id, look.Race, wardrobe);
            else if (tagged.Length > 0)
                return tagged.OrderBy(item => item.Id, System.StringComparer.Ordinal).First();

            return wardrobe.Select(line => AppearanceEditing.Find(catalog, line)).SingleOrDefault(item => item?.Slot == slot);
        }

        [UnityTest]
        public IEnumerator BodySwitchChoosesOnlyCompatibleGarmentsWithoutChangingSource()
        {
            yield return null;
            var catalog = new UmaAppearanceCatalog();
            var original = catalog.Materialize(CharacterAppearance.Preset("player"));
            string before = original.ContentKey();
            var changed = catalog.ChangeBody(original, UmaCastLibrary.FemaleRace);
            Assert.That(original.ContentKey(), Is.EqualTo(before));
            foreach (var worn in changed.outfits.Single().wardrobe)
            {
                var recipe = UMAAssetIndexer.Instance.GetAsset<UMAWardrobeRecipe>(catalog.ResolveRecipeName(worn.itemId));
                Assert.That(recipe.compatibleRaces, Does.Contain(UmaCastLibrary.FemaleRace), worn.itemId);
            }
        }

        [UnityTest]
        public IEnumerator AdvertisedControlsMatchEachBasesActualDnaAndIdsAcceptOldSaves()
        {
            yield return null;
            var catalog = new UmaAppearanceCatalog();
            Assert.That(catalog.Diagnostics, Is.Empty);
            Assert.That(catalog.Items.Select(item => item.Id).Distinct().Count(), Is.EqualTo(catalog.Items.Count));
            foreach (var body in catalog.Bodies)
            {
                var supported = UMAAssetIndexer.Instance.GetRace(body.Id).GetDNANames();
                foreach (var control in catalog.Controls)
                    Assert.That(control.Fits(body.Id), Is.EqualTo(supported.Contains(control.Id)), body.Id + " / " + control.Id);
            }
            foreach (var item in catalog.Items)
            {
                if (UmaAppearanceCatalog.IsGrown(item.Id))
                {
                    // Hair and accessories built in code: their own ids, never a recipe's, each with a picture.
                    Assert.That(item.Id, Does.StartWith("gs-"), item.Id);
                    Assert.That(UMAAssetIndexer.Instance.GetAsset<UMAWardrobeRecipe>(item.Id), Is.Null, item.Id + " shadows a recipe.");
                    Assert.That(item.Thumbnail, Is.Not.Null, item.Id + " has a picture in the creator.");
                    Assert.That(item.CompatibleBodies, Is.EquivalentTo(catalog.Bodies.Select(body => body.Id)), item.Id + " fits both bodies.");
                    continue;
                }
                Assert.That(string.IsNullOrWhiteSpace(item.Id), Is.False, "Authored content needs a stable save ID.");
                Assert.That(item.Id.StartsWith("uma-", System.StringComparison.Ordinal)
                    || item.Id.StartsWith("gamesim.", System.StringComparison.Ordinal), Is.True,
                    "Authored IDs use the installed UMA or project-owned Gamesim namespace: " + item.Id);
                string recipe = catalog.ResolveRecipeName(item.Id);
                Assert.That(UMAAssetIndexer.Instance.GetAsset<UMAWardrobeRecipe>(recipe), Is.Not.Null, item.Id);
                Assert.That(AppearanceEditing.Find(catalog, recipe), Is.SameAs(item), "Schema 13 raw recipe names remain aliases.");
            }
            var appearance = catalog.Materialize(CharacterAppearance.Preset("player"));
            foreach (var worn in appearance.outfits.Single().wardrobe) worn.itemId = catalog.ResolveRecipeName(worn.itemId);
            string legacyKey = appearance.ContentKey();
            var resolved = catalog.Materialize(appearance);
            Assert.That(resolved.ContentKey(), Is.EqualTo(legacyKey), "Reading an old saved recipe must not rewrite its identifiers.");
            var selected = AppearanceEditing.Find(catalog, resolved.outfits.Single().wardrobe.First().itemId);
            Assert.That(selected, Is.Not.Null);
            AppearanceEditing.Wear(resolved, selected, catalog);
            Assert.That(resolved.outfits.Single().wardrobe.Single(value => value.slot == selected.Slot).itemId, Is.EqualTo(selected.Id));
            Assert.That(appearance.ContentKey(), Is.EqualTo(legacyKey));
        }

        /// <summary>
        /// A control naming DNA no body has is dropped without a word: the creator's jaw slider named
        /// "jawSize" where UMA's DNA is "jawsSize", and was never shown. Every declared control must
        /// drive DNA at least one body has.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryDeclaredControlDrivesDnaABodyHas()
        {
            yield return null;
            var catalog = new UmaAppearanceCatalog();
            var advertised = catalog.Controls.Select(control => control.Id).ToList();
            foreach (var control in UmaAppearanceCatalog.DeclaredControls())
                Assert.That(advertised, Does.Contain(control.Id),
                    control.Label + " drives DNA '" + control.Id + "', which neither body has: its slider would never appear.");
            Assert.That(catalog.Controls.Count(control => control.Category == "Face"), Is.GreaterThanOrEqualTo(25),
                "The face offers the features faces differ by: jaw, cheekbones, eye tilt, nose bridge.");
        }

        [UnityTest]
        public IEnumerator CuratedEquivalentAndHistoricAliasApplyToAllOutfitsWithoutMutatingSource()
        {
            yield return null;
            var content = ScriptableObject.CreateInstance<UmaWardrobeCatalog>();
            try
            {
                content.entries = new List<UmaWardrobeEntry>
                {
                    new UmaWardrobeEntry { id = "stable-shirt-a", recipeName = "male_tshirt_white_Recipe", aliases = new List<string> { "old-mens-shirt-name" }, styleGroup = "top.tshirt", label = "White T-shirt" },
                    new UmaWardrobeEntry { id = "stable-shirt-b", recipeName = "tshirt_turquoise_Recipe", styleGroup = "top.tshirt", label = "Turquoise T-shirt" },
                    new UmaWardrobeEntry { id = "first-but-not-equivalent", recipeName = "colors_top_Recipe", styleGroup = "top.other", label = "Other top", fallbackPriority = 0 },
                };
                var catalog = new UmaAppearanceCatalog(new[] { content });
                Assert.That(catalog.ResolveRecipeName("old-mens-shirt-name"), Is.EqualTo("male_tshirt_white_Recipe"));
                var original = new CharacterAppearance { provider = "uma", bodyId = UmaCastLibrary.MaleRace };
                foreach (string outfit in new[] { "Everyday", "Formal", "Competition" })
                    original.outfits.Add(new CharacterOutfit { id = outfit, wardrobe = new List<AppearanceWardrobe>
                        { new AppearanceWardrobe { slot = "Chest", itemId = "old-mens-shirt-name" } } });
                string key = original.ContentKey();
                var changed = catalog.ChangeBody(original, UmaCastLibrary.FemaleRace);
                Assert.That(original.ContentKey(), Is.EqualTo(key));
                foreach (var outfit in changed.outfits)
                    Assert.That(outfit.wardrobe.Single().itemId, Is.EqualTo("stable-shirt-b"), outfit.id);
                string notice = AppearanceEditing.DescribeSubstitutions(original, changed, catalog);
                foreach (var outfit in original.outfits) Assert.That(notice, Does.Contain(outfit.id));
                Assert.That(notice, Does.Contain("White T-shirt → Turquoise T-shirt"));
                Assert.That(notice, Does.Contain("Undo restores every outfit"));
            }
            finally { Object.Destroy(content); }
        }

        [UnityTest]
        public IEnumerator DuplicateCatalogAliasesAreReportedInsteadOfResolvingToAnotherGarment()
        {
            yield return null;
            var content = ScriptableObject.CreateInstance<UmaWardrobeCatalog>();
            try
            {
                content.entries = new List<UmaWardrobeEntry>
                {
                    new UmaWardrobeEntry { id = "first-shirt", recipeName = "male_tshirt_white_Recipe", aliases = new List<string> { "shared-old-name" } },
                    new UmaWardrobeEntry { id = "second-shirt", recipeName = "tshirt_turquoise_Recipe", aliases = new List<string> { "shared-old-name" } },
                };
                var catalog = new UmaAppearanceCatalog(new[] { content });
                Assert.That(catalog.Diagnostics, Has.Count.EqualTo(1));
                Assert.That(catalog.ResolveRecipeName("shared-old-name"), Is.EqualTo("male_tshirt_white_Recipe"));
                Assert.That(catalog.Items.Any(item => item.Id == "second-shirt"), Is.False);
            }
            finally { Object.Destroy(content); }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator UnresolvedIndexerRecipesAreIgnoredWhileTheCatalogBuilds()
        {
            yield return null;
            var index = UMAAssetIndexer.Instance;
            var recipes = index.GetAssetDictionary(typeof(UMAWardrobeRecipe));
            var originalRecipes = recipes.ToArray();
            var originalSerialized = index.SerializedItems.ToArray();
            string missingName = "GamesimUnresolved-" + System.Guid.NewGuid().ToString("N");
            var unresolved = new AssetItem(typeof(UMAWardrobeRecipe), missingName, "", null);
            try
            {
                // GetAllAssets enumerates this real index dictionary. Adding only our unresolved
                // row exercises that reader without changing the shared serialized index, GUID
                // table or race/slot recipe lists. RemoveAsset(null) would alter those other lists.
                recipes.Add(missingName, unresolved);
                Assert.That(index.GetAllAssets<UMAWardrobeRecipe>().Any(recipe => recipe == null), Is.True,
                    "The fixture models an index entry whose imported recipe can no longer be resolved.");
                Assert.That(() => new UmaAppearanceCatalog(), Throws.Nothing,
                    "An unresolved optional wardrobe asset must not stop every character body from building.");
            }
            finally
            {
                if (recipes.TryGetValue(missingName, out var owned) && ReferenceEquals(owned, unresolved))
                    recipes.Remove(missingName);
                Assert.That(recipes.Count, Is.EqualTo(originalRecipes.Length), "The temporary index row is the only one removed.");
                foreach (var entry in originalRecipes)
                    Assert.That(recipes.TryGetValue(entry.Key, out var retained) && ReferenceEquals(retained, entry.Value), Is.True,
                        "Original index entry changed: " + entry.Key);
                Assert.That(index.SerializedItems.Count, Is.EqualTo(originalSerialized.Length), "Existing null rows are retained too.");
                for (int i = 0; i < originalSerialized.Length; i++)
                    Assert.That(ReferenceEquals(index.SerializedItems[i], originalSerialized[i]), Is.True,
                        "Original serialized index row changed: " + i);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AdditionalHairAndOutfitAreDiscoverableAndBuildFromCatalogEntriesOnly()
        {
            // Runtime-only asset copies model newly authored content. No AssetDatabase writes or permanent index edits.
            var cast = new GameObject("Content smoke provider", typeof(GamesimUmaCast));
            var actor = new GameObject("Content smoke actor");
            var extension = ScriptableObject.CreateInstance<UmaWardrobeCatalog>();
            extension.name = "Smoke content extension";
            var added = new List<UMAWardrobeRecipe>();
            UMAAssetIndexer index = null;
            int originalItemCount = 0;
            try
            {
                yield return null;
                index = UMAAssetIndexer.Instance;
                originalItemCount = index.SerializedItems.Count;
                var installed = new UmaAppearanceCatalog();
                foreach (string slot in new[] { "Hair", "Chest", "Legs", "Feet" })
                {
                    var source = installed.Items.First(item => item.Slot == slot && item.Fits(UmaCastLibrary.FemaleRace)
                        && (slot != "Chest" || item.StyleGroup == "top.tshirt"));
                    var recipe = Object.Instantiate(index.GetAsset<UMAWardrobeRecipe>(installed.ResolveRecipeName(source.Id)));
                    recipe.name = "GamesimSmoke-" + slot + "-" + System.Guid.NewGuid().ToString("N");
                    recipe.hideFlags = HideFlags.DontSave;
                    added.Add(recipe);
                    Assert.That(index.AddAssetItem(new AssetItem(typeof(UMAWardrobeRecipe), recipe.name, "", recipe), noDirty: true), Is.True);
                    extension.entries.Add(new UmaWardrobeEntry
                    {
                        id = "smoke-content-" + slot, recipeName = recipe.name, label = "Smoke " + slot,
                        styleGroup = source.StyleGroup, aliases = new List<string> { "retired-smoke-" + slot },
                    });
                }
                var catalogs = Resources.LoadAll<UmaWardrobeCatalog>("Gamesim/CharacterCatalog").Concat(new[] { extension });
                var catalog = new UmaAppearanceCatalog(catalogs);
                Assert.That(catalog.Diagnostics, Is.Empty);
                var appearance = catalog.Materialize(CharacterAppearance.Preset("emma-brown"));
                appearance = catalog.ChangeBody(appearance, UmaCastLibrary.FemaleRace);
                foreach (var entry in extension.entries)
                {
                    var choice = catalog.Items.Single(item => item.Id == entry.id);
                    Assert.That(choice.Label, Is.EqualTo(entry.label));
                    Assert.That(choice.Fits(appearance.bodyId), Is.True);
                    AppearanceEditing.Wear(appearance, choice, catalog); // The exact service used by creator wardrobe cards.
                }
                Assert.That(appearance.TryValidate(out var error), Is.True, error);
                var loaded = JsonUtility.FromJson<CharacterAppearance>(JsonUtility.ToJson(appearance));
                Assert.That(loaded.ContentKey(), Is.EqualTo(appearance.ContentKey()));
                var provider = new UmaBodyProvider(catalog);
                Assert.That(provider.TryCreate(new CharacterBodyRequest("custom-smoke", "player", loaded,
                    CharacterBuildPurpose.Studio, 1), actor.transform, Color.white, out var body), Is.True);
                var state = body.Root.GetComponent<CharacterBodyBuildState>();
                double deadline = Time.realtimeSinceStartupAsDouble + 20;
                while (!state.Ready && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.That(state.Ready, Is.True);
                Assert.That(string.IsNullOrEmpty(state.Substitution), Is.True, "New content must render directly, without fallback.");
                var avatar = body.Root.GetComponent<DynamicCharacterAvatar>();
                foreach (var recipe in added)
                    Assert.That(avatar.GetWardrobeItem(recipe.wardrobeSlot)?.name, Is.EqualTo(recipe.name), recipe.wardrobeSlot);
            }
            finally
            {
                Object.Destroy(actor); Object.Destroy(cast);
                if (index != null)
                {
                    foreach (var recipe in added) index.RemoveAsset(typeof(UMAWardrobeRecipe), recipe.name, refresh: false);
                    while (index.SerializedItems.Count > originalItemCount && index.SerializedItems.Last() == null)
                        index.SerializedItems.RemoveAt(index.SerializedItems.Count - 1);
                }
                foreach (var recipe in added) Object.Destroy(recipe);
                Object.Destroy(extension);
            }
            yield return null;
        }
#endif

        [UnityTest]
        public IEnumerator ExplicitDnaSurvivesTheNewDnaBuildAndPaletteDoesNotRepaintClothing()
        {
            var cast = new GameObject("UMA test provider", typeof(GamesimUmaCast));
            var actor = new GameObject("Explicit recipe actor");
            try
            {
                yield return null;
                var provider = (IModularCharacterBodyProvider)CharacterBodySource.Provider;
                var appearance = provider.Catalog.Materialize(CharacterAppearance.Preset("player"));
                AppearanceEditing.SetValue(appearance, "headSize", .61f);
                AppearanceEditing.SetValue(appearance, "height", .23f);
                AppearanceEditing.SetColor(appearance, "Hair", new Color(.8f, .2f, .1f));
                Assert.That(provider.TryCreate(new CharacterBodyRequest("player", "player", appearance,
                    CharacterBuildPurpose.Studio, 4), actor.transform, Color.magenta, out var body), Is.True);
                var state = body.Root.GetComponent<CharacterBodyBuildState>();
                for (int frame = 0; frame < 900 && !state.Ready; frame++) yield return null;
                Assert.That(state.Ready, Is.True, "Ready must follow the post-build DNA pass.");
                Assert.That(state.Revision, Is.EqualTo(4));
                var avatar = body.Root.GetComponent<DynamicCharacterAvatar>();
                Assert.That(avatar.GetDNA()["headSize"].Value, Is.EqualTo(.61f).Within(.001f));
                Assert.That(avatar.GetDNA()["height"].Value, Is.EqualTo(.23f).Within(.001f));
                var hash = appearance.ContentKey();
                provider.SetWardrobeColor(body, Color.green);
                yield return null;
                Assert.That(appearance.ContentKey(), Is.EqualTo(hash));
            }
            finally { Object.Destroy(actor); Object.Destroy(cast); }
            yield return null;
        }

        /// <summary>
        /// UMA's alternate faces are offered as face details: freckles and older faces for both
        /// bodies, and makeup - whose recipes are drawn for the female body only - for that body
        /// alone. An older face changing body becomes the other body's older face, not whichever
        /// face detail happens to sort first.
        /// </summary>
        [UnityTest]
        public IEnumerator FaceDetailsAreOfferedForBothBodiesAndMakeupOnlyForTheFemaleBody()
        {
            yield return null;
            var catalog = new UmaAppearanceCatalog();
            Assert.That(catalog.Diagnostics, Is.Empty);
            // Only what a picker offers: a hidden face piece (an All-Star's own) is worn by its look, never offered.
            var details = catalog.Items.Where(item => item.Slot == "Face" && !item.PickerHidden).ToList();
            Assert.That(details, Has.Count.EqualTo(11), "Every face detail in the house wardrobe is offered.");
            foreach (var detail in details)
            {
                Assert.That(detail.Id, Does.StartWith("uma-"), detail.Label);
                Assert.That(detail.StyleGroup, Does.StartWith("face."), detail.Label);
                Assert.That(AppearanceEditing.IsCharacterSlot(detail.Slot), Is.True, "A face detail is the person's, worn on every outfit.");
            }
            foreach (var body in catalog.Bodies)
            {
                Assert.That(details.Count(item => item.StyleGroup == "face.freckles" && item.Fits(body.Id)), Is.EqualTo(2), body.Label + " can wear freckles.");
                Assert.That(details.Count(item => item.StyleGroup == "face.age" && item.Fits(body.Id)), Is.EqualTo(4), body.Label + " can wear an older face.");
            }
            var makeup = details.Where(item => item.StyleGroup == "face.makeup").ToList();
            Assert.That(makeup, Has.Count.EqualTo(4));
            foreach (var item in makeup)
                Assert.That(item.CompatibleBodies, Is.EqualTo(new[] { UmaCastLibrary.FemaleRace }), item.Label + " is offered to the female body alone.");

            var look = catalog.ChangeBody(catalog.Materialize(CharacterAppearance.Preset("player")), UmaCastLibrary.FemaleRace);
            var mature = details.Single(item => item.Label == "Mature" && item.Fits(UmaCastLibrary.FemaleRace));
            AppearanceEditing.Wear(look, mature, catalog);
            Assert.That(look.TryValidate(out var error), Is.True, error);
            var changed = catalog.ChangeBody(look, UmaCastLibrary.MaleRace);
            var face = AppearanceEditing.Find(catalog, changed.outfits.Single().wardrobe.Single(item => item.slot == "Face").itemId);
            Assert.That(face.Label, Is.EqualTo("Mature"), "The older face finds its match on the other body.");
            Assert.That(face.Fits(UmaCastLibrary.MaleRace), Is.True);
        }
    }
}
