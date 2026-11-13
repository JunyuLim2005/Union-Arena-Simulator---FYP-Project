using System;
using System.Globalization;

namespace FYP.UA.MatchCore
{
    internal readonly struct RaidTriggerChoiceToken
    {
        internal RaidTriggerChoiceToken(
            RaidTriggerChoice choice,
            string targetInstanceId,
            string replacementInstanceId)
        {
            Choice = choice;
            TargetInstanceId = targetInstanceId;
            ReplacementInstanceId = replacementInstanceId;
        }

        internal RaidTriggerChoice Choice { get; }

        internal string TargetInstanceId { get; }

        internal string ReplacementInstanceId { get; }
    }

    internal static class RaidTriggerChoiceTokenCodec
    {
        internal static string Encode(
            RaidTriggerChoice choice,
            string targetInstanceId,
            string replacementInstanceId)
        {
            return string.Join(
                "|",
                ((int)choice).ToString(CultureInfo.InvariantCulture),
                EncodeNullable(targetInstanceId),
                EncodeNullable(replacementInstanceId));
        }

        internal static bool TryDecode(
            string token,
            out RaidTriggerChoiceToken decoded)
        {
            decoded = default;
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            int choiceEnd = token.IndexOf('|');
            if (choiceEnd <= 0 ||
                !int.TryParse(
                    token.Substring(0, choiceEnd),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int choiceValue) ||
                !Enum.IsDefined(typeof(RaidTriggerChoice), choiceValue))
            {
                return false;
            }

            int offset = choiceEnd + 1;
            if (!TryReadNullable(token, ref offset, out string target) ||
                offset >= token.Length || token[offset++] != '|' ||
                !TryReadNullable(token, ref offset, out string replacement) ||
                offset != token.Length)
            {
                return false;
            }

            decoded = new RaidTriggerChoiceToken(
                (RaidTriggerChoice)choiceValue,
                target,
                replacement);
            return true;
        }

        private static string EncodeNullable(string value)
        {
            return value == null
                ? "-1:"
                : value.Length.ToString(CultureInfo.InvariantCulture) +
                    ":" + value;
        }

        private static bool TryReadNullable(
            string token,
            ref int offset,
            out string value)
        {
            value = null;
            int colon = token.IndexOf(':', offset);
            if (colon < offset ||
                !int.TryParse(
                    token.Substring(offset, colon - offset),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int length) ||
                length < -1)
            {
                return false;
            }

            offset = colon + 1;
            if (length == -1)
            {
                return true;
            }

            if (length > token.Length - offset)
            {
                return false;
            }

            value = token.Substring(offset, length);
            offset += length;
            return true;
        }
    }
}
