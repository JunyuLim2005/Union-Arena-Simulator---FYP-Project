using System;
using System.Text.RegularExpressions;

[Serializable]
public class UACardTemplate : CardTemplate
{
    public string Series;
    public string Traits;
    public string Body;
    public int BP;
    public int APConsumption;
    public string EnergyReq;
    public string GeneratedEnergy;

    public string EffectText1;
    public string EffectText2;
    public string EffectText3;
    public string EffectText4;
    public string EffectText5;
    public string EffectText6;
    public string EffectText7;
    public string EffectText8;
    public string EffectText9;
    public string EffectText10;

    public string TriggerEffect;

    [NonSerialized] private bool _isParsed;
    [NonSerialized] private int _baseEnergyReq;
    [NonSerialized] private string _energyColor;
    [NonSerialized] private int _genEnergyValue;
    [NonSerialized] private string _genColor;

    public string GetBaseCardId()
    {
        return string.IsNullOrEmpty(CardId)
            ? string.Empty
            : CardId.Replace("★", "").Trim();
    }

    private void EnsureParsed()
    {
        if (_isParsed)
            return;

        var required = ParseRequiredEnergy(EnergyReq);
        _baseEnergyReq = required.value;
        _energyColor = required.colorText;

        var generated = ParseGeneratedEnergy(GeneratedEnergy);
        _genEnergyValue = generated.value;
        _genColor = generated.colorText;

        _isParsed = true;
    }

    /// <summary>
    /// Parses required-energy formats.
    ///
    /// "3青1"     => total 3, colorText "青1"
    /// "4赤1青1"  => total 4, colorText "赤1青1"
    /// "赤1"      => total 1, colorText "赤1" (legacy fallback)
    /// "0"        => total 0
    /// </summary>
    private static (int value, string colorText) ParseRequiredEnergy(
        string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return (0, string.Empty);

        string normalized = input.Trim();

        if (normalized == "0")
            return (0, string.Empty);

        Match leadingNumber = Regex.Match(normalized, @"^(\d+)");

        if (leadingNumber.Success)
        {
            int.TryParse(leadingNumber.Groups[1].Value, out int total);

            string colorText =
                normalized.Substring(leadingNumber.Length);

            return (total, colorText);
        }

        // Backward compatibility:
        // old data may contain "赤1" instead of "1赤1".
        int inferredTotal = SumGeneratedColorValues(normalized);

        return (inferredTotal, normalized);
    }

    /// <summary>
    /// Parses generated-energy formats.
    ///
    /// "青"       => total 1
    /// "青1"      => total 1
    /// "青2"      => total 2
    /// "青青青"    => total 3
    /// "赤1青1"   => total 2
    /// "0"        => total 0
    ///
    /// Also supports legacy leading-total formats such as "2青1".
    /// </summary>
    private static (int value, string colorText) ParseGeneratedEnergy(
        string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return (0, string.Empty);

        string normalized = input.Trim();

        if (normalized == "0")
            return (0, string.Empty);

        // Backward compatibility for the previous C# format.
        // "2青1" means total generated energy is 2.
        Match leadingNumber = Regex.Match(normalized, @"^(\d+)");

        if (leadingNumber.Success)
        {
            int.TryParse(leadingNumber.Groups[1].Value, out int total);

            string colorText =
                normalized.Substring(leadingNumber.Length);

            return (total, colorText);
        }

        int generatedTotal = SumGeneratedColorValues(normalized);

        return (generatedTotal, normalized);
    }

    /// <summary>
    /// Adds every color/count pair in an energy string.
    ///
    /// "青"       => 1
    /// "青2"      => 2
    /// "赤1青1"   => 2
    /// "青青青"    => 3
    /// </summary>
    private static int SumGeneratedColorValues(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return 0;

        MatchCollection matches = Regex.Matches(
            input,
            @"([赤青緑紫黄無白黒])(\d*)"
        );

        int total = 0;

        foreach (Match match in matches)
        {
            string amountText = match.Groups[2].Value;

            if (string.IsNullOrEmpty(amountText))
            {
                total += 1;
            }
            else if (int.TryParse(amountText, out int amount))
            {
                total += amount;
            }
        }

        return total;
    }

    public int BaseEnergyReq
    {
        get
        {
            EnsureParsed();
            return _baseEnergyReq;
        }
    }

    public string EnergyColor
    {
        get
        {
            EnsureParsed();
            return _energyColor;
        }
    }

    public int GeneratedEnergyValue
    {
        get
        {
            EnsureParsed();
            return _genEnergyValue;
        }
    }

    public string GeneratedEnergyColor
    {
        get
        {
            EnsureParsed();
            return _genColor;
        }
    }
}