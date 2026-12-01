using System.Collections.Generic;

using NUnit.Framework;

using LMK.Runtime.GameplayTags;
using LMK.Runtime.Registry;

using static LMK.Editor.GameplayTags.Tests.TestIds;

namespace LMK.Editor.GameplayTags.Tests
{
    public sealed class ResolutionTests : DatabaseTestBase
    {
        [Test]
        public void LiveTag_ResolvesToItsPath()
        {
            var database = Activate(MainBuilder());
            var tag = Main(3, "Old.Name");

            var resolution = tag.Resolve();

            Assert.AreEqual(TagStatus.Live, resolution.Status);
            Assert.AreEqual("Ability.Fire.Projectile", database.GetPath(resolution.Handle));
            Assert.AreEqual("Ability.Fire.Projectile", tag.Path, "the path comes from the database, not the stored name");
        }

        [Test]
        public void UnknownId_InKnownRegistry_IsDeleted_WithNoNameFallback()
        {
            Activate(MainBuilder());

            // The stored name matches a live tag, but the ID doesn't: still deleted.
            var tag = Main(99, "Ability.Fire");

            Assert.AreEqual(TagStatus.Deleted, tag.Resolve().Status);
            Assert.AreEqual("Ability.Fire", tag.Path);
        }

        [Test]
        public void UnknownRegistry_IsMissingRegistry()
        {
            Activate(MainBuilder());

            var tag = Tag(PackageRegistry, 3, "Pkg.Tag");

            Assert.AreEqual(TagStatus.MissingRegistry, tag.Resolve().Status);
        }

        [Test]
        public void SameGuidInTwoRegistries_IsTwoTags()
        {
            var database = Activate(MainBuilder()
                .AddRegistry(PackageRegistry, "Package", TagRegistryKind.Package, new[] { Row(3, 0, "Vendor") }));

            var mainTag = Main(3, "");
            var packageTag = Tag(PackageRegistry, 3, "");

            Assert.AreEqual("Ability.Fire.Projectile", mainTag.Path);
            Assert.AreEqual("Vendor", packageTag.Path);
            Assert.AreNotEqual(mainTag.Handle, packageTag.Handle);
            Assert.IsFalse(mainTag.Equals(packageTag));
            Assert.IsFalse(mainTag.MatchesTagExact(packageTag));
            Assert.AreEqual(2, database.RegistryCount);
        }

        [Test]
        public void SamePathInTwoRegistries_NeverMatchesAcross()
        {
            Activate(MainBuilder()
                .AddRegistry(PackageRegistry, "Package", TagRegistryKind.Package, new[] { Row(10, 0, "Status"), Row(11, 10, "Stun") }));

            var mainStatus = Main(4, "Status");
            var packageStun = Tag(PackageRegistry, 11, "Status.Stun");
            var packageStatus = Tag(PackageRegistry, 10, "Status");

            Assert.IsFalse(packageStun.MatchesTag(mainStatus));
            Assert.IsTrue(packageStun.MatchesTag(packageStatus));
        }

        [Test]
        public void ZeroGuid_IsNone_NotMissing()
        {
            Activate(MainBuilder());

            var resolution = GameplayTag.None.Resolve();

            Assert.AreEqual(TagStatus.None, resolution.Status);
            Assert.IsFalse(resolution.IsMissing);
            Assert.IsTrue(GameplayTag.None.IsNone);
            Assert.AreEqual("None", GameplayTag.None.ToString());
        }

        [Test]
        public void NoActiveDatabase_AssignedTagIsMissingRegistry_AndGenerationIsZero()
        {
            GameplayTagDatabase.SetActive(null);

            Assert.AreEqual(0, GameplayTagDatabase.Generation);
            Assert.AreEqual(TagStatus.MissingRegistry, Main(3, "Ability.Fire.Projectile").Resolve().Status);
            Assert.AreEqual(TagStatus.None, GameplayTag.None.Resolve().Status);
        }

        [Test]
        public void SetActive_ChangesGeneration()
        {
            Activate(MainBuilder());
            int first = GameplayTagDatabase.Generation;

            Activate(MainBuilder());
            int second = GameplayTagDatabase.Generation;

            Assert.AreNotEqual(0, first);
            Assert.AreNotEqual(0, second);
            Assert.AreNotEqual(first, second);
        }

        [Test]
        public void ActiveChanged_TheParameterlessEventOf10KeepsFiring_NextToPreviousAndCurrent()
        {
            var first = Activate(MainBuilder());
            int parameterless = 0;
            (GameplayTagDatabase previous, GameplayTagDatabase current) seen = default;
            void OnChanged() => parameterless++;
            void OnReplaced(GameplayTagDatabase _Previous, GameplayTagDatabase _Current) => seen = (_Previous, _Current);

            GameplayTagDatabase.ActiveChanged += OnChanged;
            GameplayTagDatabase.ActiveDatabaseChanged += OnReplaced;
            try
            {
                var second = Activate(MainBuilder());

                Assert.AreEqual(1, parameterless);
                Assert.AreSame(first, seen.previous);
                Assert.AreSame(second, seen.current);
            }
            finally
            {
                GameplayTagDatabase.ActiveChanged -= OnChanged;
                GameplayTagDatabase.ActiveDatabaseChanged -= OnReplaced;
            }

            Activate(MainBuilder());
            Assert.AreEqual(1, parameterless, "unsubscribed");
        }

        [Test]
        public void Database_IsTheRegistryDatabaseOfTheTagKind()
        {
            var database = Activate(MainBuilder());
            var fire = database.FindByPath(MainRegistry, "Ability.Fire");

            // A tag is a registry row: its path is the row name, its handle the row index.
            Assert.AreSame(database, RegistryDatabase<GameplayTagDatabase, TagRow>.Active);
            Assert.AreEqual("GameplayTagDatabase", GameplayTagDatabase.ResourceName);
            Assert.AreEqual("Ability.Fire", database.GetRowName(fire.Index));
            Assert.AreEqual(RegistryResolution.Live(fire.Index), ((RegistryDatabase)database).Resolve(MainRegistry, Id(2)));
            Assert.AreEqual(database.FindByPath(MainRegistry, "Ability"), database.GetParent(fire));
            Assert.AreEqual(1, database.GetRowData(fire.Index).Depth);
            Assert.AreEqual(RegistryOrigin.Main, ((RegistryDatabase)database).GetRegistry(0).Origin);
        }

        [Test]
        public void Parent_And_FromName()
        {
            Activate(MainBuilder());

            var projectile = GameplayTag.FromName("Ability.Fire.Projectile");

            Assert.IsTrue(projectile.IsLive);
            Assert.AreEqual(Id(3), projectile.Id);
            Assert.AreEqual(MainRegistry, projectile.RegistryId);
            Assert.AreEqual("Ability.Fire", projectile.Parent.Path);
            Assert.AreEqual(Id(1), projectile.Parent.Parent.Id);
            Assert.IsTrue(projectile.Parent.Parent.Parent.IsNone);
            Assert.IsTrue(GameplayTag.FromName("Ability.Missing").IsNone);
        }

        [Test]
        public void Database_HierarchyQueries()
        {
            var database = Activate(MainBuilder());
            var status = database.FindByPath(MainRegistry, "Status");

            var children = new List<TagHandle>();
            database.GetChildren(status, children);

            Assert.AreEqual(2, children.Count);
            Assert.AreEqual(0, database.GetDepth(status));
            Assert.IsTrue(database.IsImplicit(status));
            Assert.IsFalse(database.IsImplicit(children[0]));
            Assert.AreEqual(1, database.GetDepth(children[0]));
            Assert.AreEqual(MainRegistry, database.MainRegistryId);
        }

        [Test]
        public void GetTags_ReturnsEveryTagOfTheRegistry()
        {
            var database = Activate(MainBuilder()
                .AddRegistry(PackageRegistry, "Package", TagRegistryKind.Package, new[] { Row(1, 0, "Other") }));

            var tags = new List<TagHandle>();
            database.GetTags(MainRegistry, tags);

            Assert.AreEqual(6, tags.Count);
            foreach (var handle in tags)
                Assert.AreEqual(MainRegistry, database.GetRegistryId(handle));
        }

        [Test]
        public void GetTags_WithFilter_ReturnsOnlyMatchingTags()
        {
            var database = Activate(MainBuilder());
            var status = database.FindByPath(MainRegistry, "Status");

            var tags = new List<TagHandle>();
            database.GetTags(MainRegistry, _Handle => !database.IsImplicit(_Handle) && database.IsSameOrDescendantOf(_Handle, status), tags);

            var paths = tags.ConvertAll(database.GetPath);
            CollectionAssert.AreEquivalent(new[] { "Status.Burning", "Status.Stun" }, paths);
        }

        [Test]
        public void GetTags_UnknownRegistry_AddsNothing()
        {
            var database = Activate(MainBuilder());

            var tags = new List<TagHandle>();
            database.GetTags(PackageRegistry, tags);
            database.GetTags(PackageRegistry, _ => true, tags);

            Assert.IsEmpty(tags);
            Assert.IsEmpty(database.GetTags(PackageRegistry));
            Assert.IsEmpty(database.GetTags(PackageRegistry, _ => true));
        }

        [Test]
        public void GetTags_ReturningOverloads_MatchTheFillingOverloads()
        {
            var database = Activate(MainBuilder());
            var status = database.FindByPath(MainRegistry, "Status");
            bool UnderStatus(TagHandle _Handle) => database.IsSameOrDescendantOf(_Handle, status);

            var all = new List<TagHandle>();
            database.GetTags(MainRegistry, all);
            var filtered = new List<TagHandle>();
            database.GetTags(MainRegistry, UnderStatus, filtered);

            CollectionAssert.AreEqual(all, database.GetTags(MainRegistry));
            CollectionAssert.AreEqual(filtered, database.GetTags(MainRegistry, UnderStatus));
            Assert.AreNotSame(database.GetTags(MainRegistry), database.GetTags(MainRegistry), "each call returns a new list");
        }
    }
}
