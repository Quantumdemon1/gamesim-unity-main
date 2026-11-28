using System;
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
using Object = UnityEngine.Object;

namespace Gamesim.Uma.Tests
{
    public sealed class FittedEyewearPlayModeTests
    {
        private const string Design = "gs-fitted-test-markers";
        private readonly List<Object> owned = new List<Object>();
        private UmaBodyProvider provider;
        private GameObject actor;

        private T Own<T>(T value) where T : Object
        {
            owned.Add(value);
            return value;
        }

        [TearDown]
        public void TearDown()
        {
            CharacterBodySource.Unregister(provider);
            if (actor != null) Object.Destroy(actor);
            foreach (var asset in owned)
                if (asset != null) Object.Destroy(asset);
            owned.Clear();
        }

        [Test]
        public void AlignmentPlacesBothMarkersForAnOffAxisBake()
        {
            var fit = Own(ScriptableObject.CreateInstance<FittedEyewear>());
            fit.leftEye = new Vector3(.02f, .01f, -.03f);
            fit.rightEye = new Vector3(-.02f, .04f, .02f);
            var left = new Vector3(.03f, -.02f, .04f);
            var right = new Vector3(.07f, -.07f, .10f);
            Assert.That(fit.TryAlignment(left, right, out var pose, out var scale), Is.True);
            Vector3 Place(Vector3 source) => pose.position + pose.rotation * (source * scale);
            Assert.That(Vector3.Distance(Place(fit.leftEye), left), Is.LessThan(.000001f));
            Assert.That(Vector3.Distance(Place(fit.rightEye), right), Is.LessThan(.000001f));
            Assert.That(fit.TryAlignment(left, left, out _, out _), Is.False);
            fit.rightEye = fit.leftEye;
            Assert.That(fit.TryAlignment(left, right, out _, out _), Is.False);
        }

        private FittedEyewear MakeFit(string race, Vector3 left, Vector3 right)
        {
            var fit = Own(ScriptableObject.CreateInstance<FittedEyewear>());
            fit.name = "Test markers " + race;
            fit.id = Design;
            fit.race = race;
            fit.label = "Test frames";
            fit.leftEye = left;
            fit.rightEye = right;
            fit.mesh = Own(new Mesh());
            fit.mesh.vertices = new[] { left, right, (left + right) * .5f + Vector3.up * .01f };
            fit.mesh.triangles = new[] { 0, 1, 2 };
            fit.materials = new[] { Own(new Material(Shader.Find("Hidden/InternalErrorShader"))) };
            var texture = Own(new Texture2D(2, 2));
            fit.thumbnail = Own(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * .5f));
            return fit;
        }

        [Test]
        public void CatalogReportsEveryRejectedFitOnce()
        {
            var invalid = MakeFit(UmaCastLibrary.MaleRace, Vector3.zero, Vector3.right);
            invalid.id += "/invalid";
            var unpaired = MakeFit(UmaCastLibrary.FemaleRace, Vector3.zero, Vector3.right);
            var catalog = new UmaAppearanceCatalog(eyewear: new[] { invalid, invalid, unpaired });
            Assert.That(catalog.Items.Any(item => item.Id == invalid.id || item.Id == Design), Is.False);
            var messages = catalog.Diagnostics.Where(message => message.StartsWith("Ignoring fitted eyewear ")).ToArray();
            Assert.That(messages.Count(message => message.Contains(invalid.name)), Is.EqualTo(1));
            Assert.That(messages.Count(message => message.Contains(unpaired.name)), Is.EqualTo(1));
        }

        [Test]
        public void CatalogKeepsAnExistingWardrobeAliasWhenAFittedIdClashes()
        {
            var wardrobe = Own(ScriptableObject.CreateInstance<UmaWardrobeCatalog>());
            const string recipe = "reserved-wardrobe-recipe";
            wardrobe.entries.Add(new UmaWardrobeEntry
            {
                id = "reserved-wardrobe-id", recipeName = recipe, aliases = new List<string> { Design }
            });
            var male = MakeFit(UmaCastLibrary.MaleRace, Vector3.zero, Vector3.right);
            var female = MakeFit(UmaCastLibrary.FemaleRace, Vector3.zero, Vector3.right);
            var catalog = new UmaAppearanceCatalog(new[] { wardrobe }, new[] { male, female });
            Assert.That(catalog.ResolveRecipeName(Design), Is.EqualTo(recipe));
            Assert.That(catalog.Items.Any(item => item.Id == Design), Is.False);
            foreach (var fit in new[] { male, female })
                Assert.That(catalog.Diagnostics.Count(message => message.Contains(fit.name)
                    && message.EndsWith("ID already in use", StringComparison.Ordinal)), Is.EqualTo(1));
        }

        [Test]
        public void CatalogRejectsAFrameWithMoreMaterialsThanSubmeshes()
        {
            var male = MakeFit(UmaCastLibrary.MaleRace, Vector3.zero, Vector3.right);
            var female = MakeFit(UmaCastLibrary.FemaleRace, Vector3.zero, Vector3.right);
            Assert.That(male.mesh.subMeshCount, Is.EqualTo(1));
            male.materials = new[] { male.materials[0], male.materials[0] };
            var catalog = new UmaAppearanceCatalog(eyewear: new[] { male, female });
            Assert.That(catalog.Items.Any(item => item.Id == Design), Is.False);
            Assert.That(catalog.Diagnostics.Count(message => message.Contains(male.name)
                && message.Contains("incomplete fit")), Is.EqualTo(1));
            Assert.That(catalog.Diagnostics.Count(message => message.Contains(female.name)
                && message.Contains("requires one fit per playable race")), Is.EqualTo(1));
        }

        [TestCase(false, false, false)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, true, true)]
        public void ManualPickerRequiresEveryBodyToOfferTheDesign(bool offerMale, bool offerFemale, bool offered)
        {
            var male = MakeFit(UmaCastLibrary.MaleRace, Vector3.zero, Vector3.right);
            var female = MakeFit(UmaCastLibrary.FemaleRace, Vector3.zero, Vector3.right);
            male.offerInCreator = offerMale;
            female.offerInCreator = offerFemale;
            var catalog = new UmaAppearanceCatalog(eyewear: new[] { male, female });
            var frames = catalog.Items.Single(item => item.Id == Design);
            var slot = new[] { "Eyewear" };
            foreach (var fit in new[] { male, female })
            {
                var manual = AppearanceEditing.Choices(catalog, slot, fit.race, manualSelection: true);
                Assert.That(manual.Count(item => item == frames), Is.EqualTo(offered ? 1 : 0));
                Assert.That(AppearanceEditing.Choices(catalog, slot, fit.race), Has.No.Member(frames));
                Assert.That(AppearanceEditing.Choices(catalog, slot, fit.race, new[] { Design }), Does.Contain(frames));
            }
        }

        private void Use(UmaAppearanceCatalog catalog)
        {
            CharacterBodySource.Unregister(provider);
            provider = new UmaBodyProvider(catalog);
            CharacterBodySource.Register(provider);
        }

        private static IEnumerator Settled(CharacterPresentation presentation, CharacterAppearance expected)
        {
            string key = expected.ContentKey();
            bool Ready()
            {
                if (presentation == null || presentation.IsBodyAssembling || presentation.IsChangingOutfit
                    || presentation.AppearanceKey != key || presentation.VisualRoot == null) return false;
                var avatar = presentation.VisualRoot.GetComponentInChildren<DynamicCharacterAvatar>();
                if (avatar == null) return false;
                var build = avatar.GetComponent<CharacterBodyBuildState>();
                return build != null && build.Ready;
            }
            double deadline = Time.realtimeSinceStartupAsDouble + 45;
            while (!Ready() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(Ready(), Is.True, expected.bodyId + " " + expected.activeOutfit + " did not finish.");
            yield return null;
        }

        private CharacterPresentation Attach(ContestantState player)
        {
            Assert.That(player.appearance.TryValidate(out var error), Is.True, error);
            actor = new GameObject("Eyewear test wearer");
            return CharacterPresentation.Attach(actor, player, Color.white);
        }

        private void Dress(ContestantState player)
        {
            Assert.That(player.appearance.TryValidate(out var error), Is.True, error);
            CharacterPresentation.Dress(actor, player, Color.white);
        }

        private IEnumerator RemoveActor()
        {
            Object.Destroy(actor);
            yield return null;
            yield return null;
            Assert.That(actor == null, Is.True);
        }

        private static Transform Bone(CharacterPresentation presentation, HumanBodyBones bone)
        {
            var animator = presentation.VisualRoot.GetComponentInChildren<Animator>();
            Assert.That(animator != null && animator.isHuman, Is.True);
            var result = animator.GetBoneTransform(bone);
            Assert.That(result != null, Is.True, bone.ToString());
            return result;
        }

        private static string[] WornRecipes(CharacterPresentation presentation) =>
            presentation.VisualRoot.GetComponentInChildren<DynamicCharacterAvatar>().WardrobeRecipes
                .OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value.name).ToArray();

        private static float AssertMarkers(CharacterPresentation presentation, FittedEyewear fit, float spacing)
        {
            var avatar = presentation.VisualRoot.GetComponentInChildren<DynamicCharacterAvatar>();
            Assert.That(avatar.GetDNA()["eyeSpacing"].Value, Is.EqualTo(spacing).Within(.0001f));
            var pieces = presentation.VisualRoot.GetComponentsInChildren<GrownPiece>();
            Assert.That(pieces.Select(piece => piece.ItemId), Is.EqualTo(new[] { Design }));
            var piece = pieces[0];
            Assert.That(piece.transform.parent, Is.SameAs(Bone(presentation, HumanBodyBones.Head)));
            var mesh = piece.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(piece.Mesh, Is.SameAs(fit.mesh));
            Assert.That(mesh, Is.SameAs(fit.mesh));
            var markers = mesh.vertices;
            var left = Bone(presentation, HumanBodyBones.LeftEye).position;
            var right = Bone(presentation, HumanBodyBones.RightEye).position;
            Assert.That(Vector3.Distance(piece.transform.TransformPoint(markers[0]), left), Is.LessThanOrEqualTo(.002f));
            Assert.That(Vector3.Distance(piece.transform.TransformPoint(markers[1]), right), Is.LessThanOrEqualTo(.002f));
            return Vector3.Distance(left, right);
        }

        [UnityTest]
        public IEnumerator SharedFramesFitBothBodiesThroughEyeSpacingAndSwim()
        {
            var player = ContentCatalog.Create(1).contestants.First(person => person.isPlayer);
            Assert.That(UMAAssetIndexer.Instance.Generator != null, Is.True, "UMA has a live scene generator.");
            var empty = new UmaAppearanceCatalog(eyewear: Array.Empty<FittedEyewear>());
            Use(empty);
            const float bake = .5f;
            var fits = new List<FittedEyewear>();
            var looks = new Dictionary<string, CharacterAppearance>();
            string[] playerRecipes = null;
            foreach (string preset in new[] { ContentCatalog.PlayerId, "jamie-roberts" })
            {
                var look = empty.Materialize(CharacterAppearance.Preset(preset));
                AppearanceEditing.SetValue(look, "eyeSpacing", bake);
                looks.Add(look.bodyId, look);
                player.appearance = look;
                var sample = Attach(player);
                yield return Settled(sample, look);
                if (preset == ContentCatalog.PlayerId) playerRecipes = WornRecipes(sample);
                var head = Bone(sample, HumanBodyBones.Head);
                var left = head.InverseTransformPoint(Bone(sample, HumanBodyBones.LeftEye).position);
                var right = head.InverseTransformPoint(Bone(sample, HumanBodyBones.RightEye).position);
                var axis = (right - left).normalized;
                TestContext.WriteLine(look.bodyId + " baked head-local eye axis " + axis.ToString("F6"));
                fits.Add(MakeFit(look.bodyId, left, right));
                yield return RemoveActor();
            }

            var catalog = new UmaAppearanceCatalog(eyewear: fits);
            Use(catalog);
            var item = catalog.Items.Single(entry => entry.Id == Design);
            Assert.That(UmaAppearanceCatalog.IsGrown(item.Id), Is.True);
            Assert.That(item.Slot, Is.EqualTo("Eyewear"));
            Assert.That(item.PickerHidden, Is.True);
            Assert.That(item.CompatibleBodies, Is.EquivalentTo(new[] { UmaCastLibrary.MaleRace, UmaCastLibrary.FemaleRace }));
            Assert.That(catalog.Items.TakeWhile(entry => entry != item).Count(entry => ProceduralAccessories.IsProcedural(entry.Id)),
                Is.EqualTo(ProceduralAccessories.Items.Length));
            Assert.That(catalog.Materialize(CharacterAppearance.Preset(ContentCatalog.PlayerId)).ContentKey(),
                Is.EqualTo(empty.Materialize(CharacterAppearance.Preset(ContentCatalog.PlayerId)).ContentKey()));
            player.appearance = looks[UmaCastLibrary.MaleRace].Clone();
            var plain = Attach(player);
            yield return Settled(plain, player.appearance);
            Assert.That(plain.VisualRoot.GetComponentsInChildren<GrownPiece>(), Is.Empty);
            Assert.That(WornRecipes(plain), Is.EqualTo(playerRecipes));
            yield return RemoveActor();

            foreach (var fit in fits)
            {
                Assert.That(AppearanceEditing.Choices(catalog, new[] { "Eyewear" }, fit.race), Has.No.Member(item));
                var look = looks[fit.race].Clone();
                AppearanceEditing.Wear(look, item, catalog);
                // A saved outfit can retain a formerly unavailable ID in its own Missing-n slot.
                // When that ID becomes available again, it must not add a second pair of glasses.
                var worn = AppearanceEditing.Outfit(look).wardrobe;
                var oldFrames = new AppearanceWardrobe { slot = "Missing-" + worn.Count, itemId = "gs-acc-glasses" };
                if (fit.race == UmaCastLibrary.MaleRace) worn.Insert(0, oldFrames);
                else worn.Add(oldFrames);
                var control = catalog.Controls.Single(value => value.Id == "eyeSpacing" && value.Fits(fit.race));
                float minSpan = 0f, maxSpan = 0f;
                foreach (float spacing in new[] { bake, control.Minimum, control.Maximum })
                {
                    AppearanceEditing.SetValue(look, "eyeSpacing", spacing);
                    player.appearance = look;
                    var presentation = Attach(player);
                    yield return Settled(presentation, look);
                    float span = AssertMarkers(presentation, fit, spacing);
                    if (spacing == control.Minimum) minSpan = span;
                    if (spacing == control.Maximum)
                    {
                        maxSpan = span;
                        var swim = CharacterOutfits.ForContext(player, CharacterOutfits.Swimwear);
                        Assert.That(swim.appearance.activeOutfit, Is.EqualTo(CharacterOutfits.Swimwear));
                        Dress(swim);
                        yield return Settled(presentation, swim.appearance);
                        Assert.That(presentation.VisualRoot.GetComponentsInChildren<GrownPiece>(), Is.Empty);
                        Dress(player);
                        yield return Settled(presentation, look);
                        AssertMarkers(presentation, fit, spacing);
                    }
                    yield return RemoveActor();
                    Assert.That(fit.mesh != null, Is.True, "The mesh survives the body.");
                    Assert.That(fit.mesh.vertexCount, Is.EqualTo(3));
                }
                Assert.That(Mathf.Abs(maxSpan - minSpan), Is.GreaterThan(.0001f), "The slider moved the eyes on " + fit.race);
                var unrelated = new AppearanceWardrobe { slot = "Missing-999", itemId = "unavailable-wardrobe-item" };
                worn.Add(unrelated);
                var place = WardrobeSlots.Place("Eyewear");
                var fittedRow = worn.Single(row => row.itemId == Design);
                if (fit.race == UmaCastLibrary.FemaleRace) fittedRow.slot = "Missing-998";
                var recognized = worn.Where(row => place.Contains(AppearanceEditing.SelectionSlot(row, catalog))).ToList();
                Assert.That(recognized, Is.EquivalentTo(new[] { fittedRow, oldFrames }));
                Assert.That(AppearanceEditing.SelectedAt(recognized, place, catalog), Is.SameAs(fittedRow));
                AppearanceEditing.TakeOff(AppearanceEditing.Outfit(look), place, catalog);
                Assert.That(worn, Has.No.Member(fittedRow));
                Assert.That(worn, Has.No.Member(oldFrames));
                Assert.That(worn, Does.Contain(unrelated));
                worn.Add(oldFrames);
                AppearanceEditing.Wear(look, item, catalog);
                Assert.That(worn.Count(row => place.Contains(AppearanceEditing.SelectionSlot(row, catalog))), Is.EqualTo(1));
                Assert.That(worn.Single(row => row.slot == "Eyewear").itemId, Is.EqualTo(Design));
                Assert.That(worn, Has.No.Member(oldFrames));
                Assert.That(worn, Does.Contain(unrelated));
            }
        }
    }
}
