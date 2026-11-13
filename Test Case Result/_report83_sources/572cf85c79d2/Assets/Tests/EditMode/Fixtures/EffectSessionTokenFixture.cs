using System;
using System.Collections.Generic;
using System.Linq;

namespace FYP.UA.MatchCore.Tests.Fixtures
{
    internal static class EffectSessionTokenFixture
    {
        internal static string TokenFor(
            this EffectSessionState session,
            string hostValue)
        {
            int index = session.CandidateInstanceIds
                .ToList()
                .FindIndex(value => string.Equals(
                    value,
                    hostValue,
                    StringComparison.Ordinal));
            if (index < 0)
            {
                throw new InvalidOperationException(
                    "The host value is not a session candidate.");
            }

            return session.CandidateTokens[index];
        }

        internal static string[] TokensFor(
            this EffectSessionState session,
            IEnumerable<string> hostValues)
        {
            return hostValues.Select(session.TokenFor).ToArray();
        }

        internal static string TokenMatching(
            this EffectSessionState session,
            Func<string, bool> predicate)
        {
            int index = session.CandidateInstanceIds
                .ToList()
                .FindIndex(value => predicate(value));
            if (index < 0)
            {
                throw new InvalidOperationException(
                    "No host candidate matches the requested choice.");
            }

            return session.CandidateTokens[index];
        }
    }
}
