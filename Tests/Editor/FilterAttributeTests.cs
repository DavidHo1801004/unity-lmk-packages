using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using NUnit.Framework;
using UnityEngine.UIElements;

using LMK.Runtime.GameplayTags;

namespace LMK.Editor.GameplayTags.Tests
{
    /// <summary>
    /// <see cref="GameplayTagFilterAttribute"/>: which tags the picker's tree offers, and what the field warns about.
    /// </summary>
    public sealed class FilterAttributeTests : OperationTestBase
    {
        private sealed class Fields
        {
#pragma warning disable 0649 // only read by reflection
            public GameplayTag plain;

            [GameplayTagFilter]
            public GameplayTag noPaths;

            [GameplayTagFilter("Status", "Ability.Cooldown")]
            public List<GameplayTag> filtered;
#pragma warning restore 0649
        }

        [SetUp]
        public void CreateTags()
        {
            foreach (string path in new[] { "Ability.Cooldown.Dash", "Ability.Fire", "Status.Stun", "StatusEffect" })
                Add(path);
        }



        [Test]
        public void Of_ReadsTheFieldsAttribute()
        {
            Assert.IsNull(GameplayTagScope.Of(null));
            Assert.IsNull(GameplayTagScope.Of(Field(nameof(Fields.plain))));
            Assert.IsNull(GameplayTagScope.Of(Field(nameof(Fields.noPaths))));

            var scope = GameplayTagScope.Of(Field(nameof(Fields.filtered)));
            Assert.IsTrue(scope.Contains("Status"));
            Assert.IsTrue(scope.Contains("Ability.Cooldown.Dash"));
            Assert.IsFalse(scope.Contains("StatusEffect"), "whole segments only");
            Assert.IsFalse(scope.Contains("Ability"));
        }

        [Test]
        public void Tree_ShowsTheScopeUnderItsParents_WhichCantBeSelected()
        {
            var panel = CreatePanel("Ability.Cooldown", "Status");

            CollectionAssert.AreEquivalent(
                new[] { "Ability", "Ability.Cooldown", "Ability.Cooldown.Dash", "Status", "Status.Stun" }, Shown(panel));
            CollectionAssert.AreEquivalent(
                new[] { "Ability.Cooldown", "Ability.Cooldown.Dash", "Status", "Status.Stun" }, Selectable(panel));
        }

        [Test]
        public void Search_StaysWithinTheScope()
        {
            var panel = CreatePanel("Ability.Cooldown", "Status");

            panel.SetFilter("status");
            CollectionAssert.AreEquivalent(new[] { "Status", "Status.Stun" }, Shown(panel));

            panel.SetFilter("fire");
            CollectionAssert.IsEmpty(Shown(panel));

            panel.SetFilter("-cooldown");
            CollectionAssert.AreEquivalent(new[] { "Status", "Status.Stun" }, Shown(panel), "no parent without its tags");

            panel.SetFilter(string.Empty);
            Assert.AreEqual(5, Shown(panel).Count, "clearing the search keeps the scope");
        }

        [Test]
        public void UnknownPaths_AreIgnored_AndWithoutAnyKnownPathEveryTagIsShown()
        {
            CollectionAssert.AreEquivalent(new[] { "Status", "Status.Stun" }, Shown(CreatePanel("Status", "Typo")));
            Assert.AreEqual(7, Shown(CreatePanel("Typo")).Count);
        }

        [Test]
        public void Warning_NamesTagsOutsideTheScope_AndUnknownPaths()
        {
            var root = TagRegistryService.Snapshot.Root;
            var status = GameplayTagScope.Create(new[] { "Status" });

            Assert.IsNull(status.GetWarning(root, new[] { Ref("Status.Stun"), GameplayTag.None }));
            StringAssert.Contains("Ability.Fire", status.GetWarning(root, new[] { Ref("Ability.Fire"), Ref("Status") }));

            string partly = GameplayTagScope.Create(new[] { "Status", "Typo" }).GetWarning(root, new[] { Ref("Status") });
            StringAssert.Contains("Typo", partly);
            StringAssert.DoesNotContain("every tag", partly);

            string unknown = GameplayTagScope.Create(new[] { "Typo" }).GetWarning(root, new[] { Ref("Status") });
            StringAssert.Contains("every tag", unknown);
            StringAssert.DoesNotContain("Outside", unknown);
        }



        private static FieldInfo Field(string _Name) => typeof(Fields).GetField(_Name);

        private static GameplayTagControlPanel CreatePanel(params string[] _Paths)
        {
            var panel = new GameplayTagControlPanel { Scope = GameplayTagScope.Create(_Paths) };
            panel.RegisterTagSelectBoxCallback((_, _) => { });
            return panel;
        }

        private static List<string> Shown(GameplayTagControlPanel _Panel) => Tags(_Panel).Select(e => e.TagNode.FullTag).ToList();

        private static List<string> Selectable(GameplayTagControlPanel _Panel)
            => Tags(_Panel)
                .Where(e => e.ShowsSelectBox)
                .Select(e => e.TagNode.FullTag)
                .ToList();

        // The main registry's displayed tags.
        private static IEnumerable<GameplayTagNodeElement> Tags(GameplayTagControlPanel _Panel)
            => _Panel.TagTree.TagElements
                .Where(e => e.TagNode.RegistryId.Equals(Main.Id) && IsDisplayed(e))
                .SelectMany(Descendants);

        private static IEnumerable<GameplayTagNodeElement> Descendants(GameplayTagNodeElement _Element)
            => _Element.ChildTagElements.Where(IsDisplayed).SelectMany(e => Descendants(e).Prepend(e));

        private static bool IsDisplayed(VisualElement _Element) => _Element.style.display.value != DisplayStyle.None;
    }
}
