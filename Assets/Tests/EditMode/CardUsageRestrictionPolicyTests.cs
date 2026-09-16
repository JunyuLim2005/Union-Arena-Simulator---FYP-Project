using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class CardUsageRestrictionPolicyTests
    {
        [TestCase("UA44BT/EVA-1-041", 2)]
        [TestCase("EX08BT/SAO-2-029", 4)]
        public void PolicyReturnsCurrentOfficialCap(
            string cardNumber, int expected)
        {
            var policy = CurrentRestrictionFixture.Create();

            Assert.That(policy.GetMaxCopies(cardNumber), Is.EqualTo(expected));
        }
    }

    internal static class CurrentRestrictionFixture
    {
        public static CardUsageRestrictionPolicy Create()
        {
            return new CardUsageRestrictionPolicy(
                new System.Collections.Generic.Dictionary<string, int>
                {
                    ["UA44BT/EVA-1-051"] = 1,
                    ["UA44BT/EVA-1-063"] = 1,
                    ["UA44BT/EVA-1-004"] = 1,
                    ["UA44BT/EVA-1-041"] = 2,
                    ["UA01BT/CGH-1-083"] = 1,
                    ["UA34BT/CGD-1-070"] = 1
                });
        }
    }
}
