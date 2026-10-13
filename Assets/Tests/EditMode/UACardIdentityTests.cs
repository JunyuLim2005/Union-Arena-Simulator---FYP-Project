using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class UACardIdentityTests
    {
        [TestCaseSource(nameof(ValidCases))]
        public void CanonicalKey_ReturnsSharedExpectedValue(
            string fullCardId,
            string expected)
        {
            Assert.That(
                UACardIdentity.CanonicalKey(fullCardId),
                Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(InvalidCases))]
        public void CanonicalKey_RejectsMalformedFullCardId(string fullCardId)
        {
            Assert.Throws<FormatException>(
                () => UACardIdentity.CanonicalKey(fullCardId));
        }

        private static IEnumerable<TestCaseData> ValidCases()
        {
            foreach (string[] row in ReadVectors())
            {
                if (!string.Equals(row[0], "valid",
                        StringComparison.Ordinal))
                {
                    continue;
                }

                yield return new TestCaseData(row[1], row[2])
                    .SetName("CanonicalKey_" + row[1]);
            }
        }

        private static IEnumerable<TestCaseData> InvalidCases()
        {
            foreach (string[] row in ReadVectors())
            {
                if (!string.Equals(row[0], "invalid",
                        StringComparison.Ordinal))
                {
                    continue;
                }

                string value = string.Equals(row[1], "<EMPTY>",
                    StringComparison.Ordinal)
                    ? string.Empty
                    : row[1];
                value = value.Replace("<LEADING_SPACE>", " ")
                    .Replace("<TRAILING_SPACE>", " ");
                yield return new TestCaseData(value)
                    .SetName("CanonicalKey_Rejects_" +
                        (value.Length == 0 ? "Empty" : value));
            }
        }

        private static IEnumerable<string[]> ReadVectors()
        {
            string path = Path.GetFullPath(Path.Combine(
                Application.dataPath,
                "..",
                "Tests",
                "UAData",
                "card_identity_vectors.tsv"));
            foreach (string line in File.ReadLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) ||
                    line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                yield return line.Split('\t');
            }
        }
    }
}
