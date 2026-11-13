using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace FYP.UA.MatchCore
{
    public static class UACardDataParser
    {
        private static readonly Regex EnergyPattern = new Regex(
            @"^(?:(?<leading>\d+)?(?<colors>(?:[赤青緑紫黄]\d*)+)|(?<only>\d+))$",
            RegexOptions.CultureInvariant);

        private static readonly Regex EnergyPartPattern = new Regex(
            @"([赤青緑紫黄])(\d*)",
            RegexOptions.CultureInvariant);

        private static readonly Regex TriggerLabelPattern = new Regex(
            @"^\[(?<label>[^\]]+)\]",
            RegexOptions.CultureInvariant);

        public static TriggerKind ParseTrigger(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim() == "-")
            {
                return TriggerKind.None;
            }

            Match match = TriggerLabelPattern.Match(value.Trim());
            if (!match.Success)
            {
                throw new FormatException(
                    $"Trigger effect has no recognized label: {value}");
            }

            switch (match.Groups["label"].Value)
            {
                case "アクティブ":
                    return TriggerKind.Active;
                case "カラー":
                    return TriggerKind.Color;
                case "ドロー":
                    return TriggerKind.Draw;
                case "ファイナル":
                    return TriggerKind.Final;
                case "ゲット":
                    return TriggerKind.Get;
                case "レイド":
                    return TriggerKind.Raid;
                case "スペシャル":
                    return TriggerKind.Special;
                default:
                    throw new FormatException(
                        $"Unknown trigger label: {match.Groups["label"].Value}");
            }
        }

        public static EnergyRequirement ParseRequiredEnergy(string value)
        {
            return ParseEnergy(value, "required energy");
        }

        public static EnergyRequirement ParseGeneratedEnergy(string value)
        {
            return ParseEnergy(value, "generated energy");
        }

        private static EnergyRequirement ParseEnergy(
            string value,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim() == "0")
            {
                return EnergyRequirement.None;
            }

            string normalized = value.Trim();
            Match match = EnergyPattern.Match(normalized);
            if (!match.Success)
            {
                throw new FormatException(
                    $"Invalid {fieldName} value: {value}");
            }

            var colors = new Dictionary<UAColor, int>();
            MatchCollection parts = EnergyPartPattern.Matches(
                match.Groups["colors"].Value);

            try
            {
                foreach (Match part in parts)
                {
                    UAColor color = ParseColor(part.Groups[1].Value[0]);
                    int amount = string.IsNullOrEmpty(part.Groups[2].Value)
                        ? 1
                        : ParseInteger(part.Groups[2].Value, fieldName);
                    if (amount <= 0)
                    {
                        throw new FormatException(
                            $"Energy color counts must be positive: {value}");
                    }

                    colors[color] = colors.TryGetValue(
                        color,
                        out int current)
                        ? checked(current + amount)
                        : amount;
                }

                int total = match.Groups["leading"].Success
                    ? ParseInteger(match.Groups["leading"].Value, fieldName)
                    : match.Groups["only"].Success
                        ? ParseInteger(match.Groups["only"].Value, fieldName)
                        : SumColors(colors);

                return new EnergyRequirement(total, colors);
            }
            catch (OverflowException exception)
            {
                throw new FormatException(
                    $"Invalid {fieldName} value: {value}",
                    exception);
            }
        }

        private static int SumColors(IReadOnlyDictionary<UAColor, int> colors)
        {
            int total = 0;
            foreach (int amount in colors.Values)
            {
                total = checked(total + amount);
            }

            return total;
        }

        private static int ParseInteger(string value, string fieldName)
        {
            if (!int.TryParse(
                value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out int result))
            {
                throw new FormatException(
                    $"Invalid integer in {fieldName}: {value}");
            }

            return result;
        }

        private static UAColor ParseColor(char value)
        {
            switch (value)
            {
                case '赤':
                    return UAColor.Red;
                case '青':
                    return UAColor.Blue;
                case '緑':
                    return UAColor.Green;
                case '紫':
                    return UAColor.Purple;
                case '黄':
                    return UAColor.Yellow;
                default:
                    throw new FormatException($"Unknown energy color: {value}");
            }
        }
    }
}
