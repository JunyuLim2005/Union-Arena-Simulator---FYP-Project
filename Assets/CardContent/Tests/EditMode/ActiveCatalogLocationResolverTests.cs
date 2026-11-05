using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class ActiveCatalogLocationResolverTests
    {
        [Test]
        public void TryLocate_uses_only_the_currently_activated_locator()
        {
            var firstLocation = Location("first");
            var secondLocation = Location("second");
            var first = new FakeLocator("first", firstLocation);
            var second = new FakeLocator("second", secondLocation);
            var resolver = new ActiveCatalogLocationResolver();

            Assert.That(resolver.TryLocate("images/card", typeof(Sprite),
                out IResourceLocation beforeActivation), Is.False);
            Assert.That(beforeActivation, Is.Null);

            resolver.Activate(first);
            Assert.That(resolver.TryLocate("images/card", typeof(Sprite),
                out IResourceLocation fromFirst), Is.True);
            Assert.That(fromFirst, Is.SameAs(firstLocation));

            resolver.Activate(second);
            Assert.That(resolver.TryLocate("images/card", typeof(Sprite),
                out IResourceLocation fromSecond), Is.True);
            Assert.That(fromSecond, Is.SameAs(secondLocation));
        }

        [Test]
        public void Deactivate_old_locator_does_not_clear_newer_locator()
        {
            var first = new FakeLocator("first", Location("first"));
            var secondLocation = Location("second");
            var second = new FakeLocator("second", secondLocation);
            var resolver = new ActiveCatalogLocationResolver();
            resolver.Activate(first);
            resolver.Activate(second);

            resolver.Deactivate(first);

            Assert.That(resolver.TryLocate("images/card", typeof(Sprite),
                out IResourceLocation active), Is.True);
            Assert.That(active, Is.SameAs(secondLocation));
            resolver.Deactivate(second);
            Assert.That(resolver.TryLocate("images/card", typeof(Sprite),
                out _), Is.False);
        }

        [Test]
        public void Version_changes_only_when_the_active_locator_changes()
        {
            var first = new FakeLocator("first", Location("first"));
            var second = new FakeLocator("second", Location("second"));
            var resolver = new ActiveCatalogLocationResolver();

            Assert.That(resolver.Version, Is.Zero);
            resolver.Activate(first);
            Assert.That(resolver.Version, Is.EqualTo(1));
            resolver.Activate(first);
            Assert.That(resolver.Version, Is.EqualTo(1));
            resolver.Activate(second);
            Assert.That(resolver.Version, Is.EqualTo(2));
            resolver.Deactivate(first);
            Assert.That(resolver.Version, Is.EqualTo(2));
            resolver.Deactivate(second);
            Assert.That(resolver.Version, Is.EqualTo(3));
        }

        private static IResourceLocation Location(string id)
        {
            return new ResourceLocationBase(
                id,
                "https://content.example.test/" + id + ".bundle",
                "provider",
                typeof(Sprite));
        }

        private sealed class FakeLocator : IResourceLocator
        {
            private readonly IResourceLocation location;

            public FakeLocator(string id, IResourceLocation location)
            {
                LocatorId = id;
                this.location = location;
            }

            public string LocatorId { get; }
            public IEnumerable<object> Keys => new object[] { "images/card" };
            public IEnumerable<IResourceLocation> AllLocations =>
                new[] { location };

            public bool Locate(object key, Type type,
                out IList<IResourceLocation> locations)
            {
                if (Equals(key, "images/card") && type == typeof(Sprite))
                {
                    locations = new List<IResourceLocation> { location };
                    return true;
                }

                locations = null;
                return false;
            }
        }
    }
}
