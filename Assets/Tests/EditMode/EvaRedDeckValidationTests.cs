using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class EvaRedDeckValidationTests
    {
        [Test]
        public void EvaRedContainsExactlyFiftyCardsAndFourteenDefinitions()
        {
            var deck = EvaRedFixture.CreateDeck();

            Assert.That(deck.CardIds, Has.Count.EqualTo(50));
            Assert.That(deck.CardIds.Distinct().Count(), Is.EqualTo(14));
            Assert.That(
                DeckValidator.Validate(deck.CardIds, deck.Catalog).IsValid,
                Is.True);
        }

        [Test]
        public void FifthCopyAndFifthSpecialAreRejected()
        {
            var fixture = EvaRedFixture.CreateDeck();
            var cards = fixture.CardIds.ToList();
            cards[0] = cards[1] = cards[2] = cards[3] = cards[4] =
                "UA44BT/EVA-1-094C";

            var result = DeckValidator.Validate(cards, fixture.Catalog);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.TooManyCopies));
            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.TooManySpecialTriggers));
        }

        [Test]
        public void FortyNineCardDeckIsRejected()
        {
            var fixture = EvaRedFixture.CreateDeck();
            var cards = fixture.CardIds.Take(49).ToList();

            var result = DeckValidator.Validate(cards, fixture.Catalog);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.NotFiftyCards));
        }

        [Test]
        public void UnknownCardIsRejected()
        {
            var fixture = EvaRedFixture.CreateDeck();
            var cards = fixture.CardIds.ToList();
            cards[0] = "UA44BT/EVA-1-999C";

            var result = DeckValidator.Validate(cards, fixture.Catalog);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.UnknownCard));
        }

        [Test]
        public void MixedWorkCodesAreRejected()
        {
            var fixture = EvaRedFixture.CreateDeck();
            var cards = fixture.CardIds.ToList();
            const string otherWorkCardId = "UA44BT/OTHER-1-069C";
            cards[0] = otherWorkCardId;
            var catalog = new Dictionary<string, CardDefinition>(
                fixture.Catalog)
            {
                [otherWorkCardId] = fixture.Catalog["UA44BT/EVA-1-069C"]
            };

            var result = DeckValidator.Validate(cards, catalog);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.WrongWorkCode));
        }

        [TestCase("HUN")]
        [TestCase("SAO")]
        [TestCase("CGH")]
        [TestCase("CGD")]
        [TestCase("KMY")]
        public void SingleNonEvaWorkPassesAllDeckRules(string workCode)
        {
            var deck = CreateWorkDeck(workCode);
            var result = DeckValidator.Validate(deck.CardIds, deck.Catalog,
                new CardUsageRestrictionPolicy(new Dictionary<string, int>()));
            Assert.That(result.Errors, Is.Empty);
            Assert.That(result.IsValid, Is.True);
        }

        [TestCase(0, false)]
        [TestCase(1, true)]
        public void NonEvaCardStillHonorsItsOfficialBanOrRestriction(int cap, bool valid)
        {
            var deck = CreateWorkDeck("CGH");
            string number = CardNumber.Normalize(deck.CardIds[0]);
            var policy = new CardUsageRestrictionPolicy(new Dictionary<string, int> { [number] = cap });
            var result = DeckValidator.Validate(deck.CardIds, deck.Catalog, policy);
            Assert.That(result.IsValid, Is.EqualTo(valid));
            if (!valid)
            {
                Assert.That(result.Errors, Is.EqualTo(new[] { DeckValidationError.RestrictedCardLimitExceeded }));
                Assert.That(result.RestrictionViolations.Single().MaxCopies, Is.Zero);
            }
        }

        [Test]
        public void NonEvaParallelPrintingsShareTheOfficialLimit()
        {
            var deck = CreateWorkDeck("CGH");
            var cards = deck.CardIds.ToList();
            cards[1] = cards[0] + "★";
            var policy = new CardUsageRestrictionPolicy(new Dictionary<string, int>
                { [CardNumber.Normalize(cards[0])] = 1 });
            var result = DeckValidator.Validate(cards, deck.Catalog, policy);
            Assert.That(result.Errors, Is.EqualTo(new[] { DeckValidationError.RestrictedCardLimitExceeded }));
            Assert.That(result.RestrictionViolations.Single().ActualCopies, Is.EqualTo(2));
        }

        [TestCase("not-a-card-number")]
        [TestCase("UA99BT/-1-001C")]
        public void MissingWorkCodeIsRejectedEvenWhenCatalogContainsTheCard(string malformedId)
        {
            var deck = CreateWorkDeck("HUN");
            var cards = deck.CardIds.ToList();
            cards[0] = malformedId;
            var catalog = new Dictionary<string, CardDefinition>(deck.Catalog)
                { [malformedId] = deck.Catalog.Values.First() };
            Assert.That(DeckValidator.Validate(cards, catalog).Errors,
                Does.Contain(DeckValidationError.WrongWorkCode));
        }

        private static EvaRedDeckDefinition CreateWorkDeck(string workCode)
        {
            string[] ids = Enumerable.Range(1, 50).Select(index => $"UA99BT/{workCode}-1-{index:000}C").ToArray();
            var catalog = ids.ToDictionary(id => id, id => new CardDefinition(id, CardType.Character, 1000, 1,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-", TriggerKind.None,
                string.Empty, null, "Validation test"));
            return EvaRedDeckCanonicalizer.Create(ids, catalog);
        }

        [Test]
        public void FifthColorTriggerIsRejected()
        {
            var fixture = EvaRedFixture.CreateDeck();
            var cards = fixture.CardIds.ToList();
            cards[0] = cards[1] = cards[2] = cards[3] = cards[4] =
                "UA44BT/EVA-1-075R";

            var result = DeckValidator.Validate(cards, fixture.Catalog);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.TooManyColorTriggers));
        }

        [Test]
        public void FifthFinalTriggerIsRejected()
        {
            var fixture = EvaRedFixture.CreateDeck();
            var cards = fixture.CardIds.ToList();
            cards[0] = cards[1] = cards[2] = cards[3] = cards[4] =
                "UA44BT/EVA-1-100U";

            var result = DeckValidator.Validate(cards, fixture.Catalog);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.TooManyFinalTriggers));
        }

        [Test]
        public void RarityVariantsShareTheFourCopyLimit()
        {
            var fixture = EvaRedFixture.CreateDeck();
            var cards = fixture.CardIds.ToList();
            const string baseCardId = "UA44BT/EVA-1-080SR";
            cards[0] = cards[2] = cards[4] = baseCardId;
            cards[1] = cards[3] = "UA44BT/EVA-1-080SR★";
            var catalog = new Dictionary<string, CardDefinition>(
                fixture.Catalog)
            {
                [baseCardId] = fixture.Catalog["UA44BT/EVA-1-080SR★"]
            };

            var result = DeckValidator.Validate(cards, catalog);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.TooManyCopies));
        }

        [Test]
        public void ParallelPrintingsShareOfficialRestrictionCap()
        {
            var fixture = EvaRedFixture.CreateDeck();
            var cards = fixture.CardIds.ToList();
            cards[0] = "UA44BT/EVA-1-051";
            cards[1] = "UA44BT/EVA-1-051★";
            var catalog = new Dictionary<string, CardDefinition>(
                fixture.Catalog)
            {
                ["UA44BT/EVA-1-051"] = fixture.Catalog.Values.First(),
                ["UA44BT/EVA-1-051★"] = fixture.Catalog.Values.First()
            };
            var policy = new CardUsageRestrictionPolicy(
                new Dictionary<string, int> { ["UA44BT/EVA-1-051"] = 1 });

            DeckValidationResult result = DeckValidator.Validate(
                cards, catalog, policy);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.RestrictedCardLimitExceeded));
            Assert.That(
                result.RestrictionViolations.Single().CardNumber,
                Is.EqualTo("UA44BT/EVA-1-051"));
            Assert.That(
                result.RestrictionViolations.Single().ActualCopies,
                Is.EqualTo(2));
            Assert.That(
                result.RestrictionViolations.Single().MaxCopies,
                Is.EqualTo(1));
        }

        [Test]
        public void BaseDefinitionClassifiesAStarredPrintingTrigger()
        {
            var fixture = EvaRedFixture.CreateDeck();
            const string starredCardId = "UA44BT/EVA-1-094C★";
            var cards = fixture.CardIds.ToList();
            cards[0] = cards[1] = cards[2] = cards[3] = cards[4] =
                starredCardId;
            var catalog = new Dictionary<string, CardDefinition>(
                fixture.Catalog);

            var result = DeckValidator.Validate(cards, catalog);

            Assert.That(
                result.Errors,
                Does.Contain(DeckValidationError.TooManySpecialTriggers));
        }
    }
}
