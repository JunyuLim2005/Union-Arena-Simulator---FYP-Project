using System;
using System.IO;
using System.Linq;
using System.Text;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;
using UnityEngine;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class EvaRedDeckAssetTests
    {
        [Test]
        public void ProductionAssetMatchesExpectedOrderAndCanonicalIdentity()
        {
            string path = Path.GetFullPath(
                "Assets/Decks/UA/Eva Red.json");
            string json = File.ReadAllText(path, Encoding.UTF8);
            var serialized = JsonUtility.FromJson<DeckJson>(json);
            var expected = EvaRedFixture.CreateDeck();

            EvaRedDeckDefinition actual = EvaRedDeckCanonicalizer.Create(
                serialized.CardIds,
                expected.Catalog);

            Assert.That(actual.CardIds, Has.Count.EqualTo(50));
            Assert.That(actual.CardIds.Distinct().Count(), Is.EqualTo(14));
            CollectionAssert.AreEqual(expected.CardIds, actual.CardIds);
            Assert.That(
                actual.Sha256,
                Is.EqualTo(
                    "f513f00ea3d31eabcabfdc97ff857b70dc80ab85832a5032c263b1980f206cb1"));
        }

        [Serializable]
        private sealed class DeckJson
        {
            public string[] CardIds;
        }
    }
}
