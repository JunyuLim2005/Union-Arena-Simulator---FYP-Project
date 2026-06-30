using System;
using System.Text.RegularExpressions;
using UnityEngine;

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

    public string GetBaseCardId() => CardId.Replace("★", "").Trim();

    [NonSerialized] private bool _isParsed = false;
    [NonSerialized] private int _baseEnergyReq;
    [NonSerialized] private string _energyColor;
    [NonSerialized] private int _genEnergyValue;
    [NonSerialized] private string _genColor;

    // 统一的初始化入口
    private void EnsureParsed()
    {
        if (_isParsed) return;

        // 解析 EnergyReq：如果没有前缀数字，默认值为 0 (或者按你项目原本逻辑走)
        var req = ParseString(EnergyReq, 0);
        _baseEnergyReq = req.value;
        _energyColor = req.text;

        // 解析 GeneratedEnergy：如果没有前缀数字，默认值为 1
        var gen = ParseString(GeneratedEnergy, 1);
        _genEnergyValue = gen.value;
        _genColor = gen.text;

        _isParsed = true;
    }

    private (int value, string text) ParseString(string input, int defaultValue)
    {
        if (string.IsNullOrWhiteSpace(input)) return (0, string.Empty);

        //  关键修改：把 ^(\d+) 改成了 ^(\d*)
        // \d* 表示开头的数字是可选的。即使是 "赤1"，它也能匹配成功，且第一组捕获为空。
        Match match = Regex.Match(input, @"^(\d*)(.*)$");

        if (match.Success)
        {
            string numStr = match.Groups[1].Value;

            // 如果提取到的数字部分是空的（比如填了 "赤1"），就使用 defaultValue
            int val = string.IsNullOrEmpty(numStr) ? defaultValue : int.Parse(numStr);
            string txt = match.Groups[2].Value;

            return (val, txt);
        }

        return (0, string.Empty);
    }

    // 属性保持不变
    public int BaseEnergyReq { get { EnsureParsed(); return _baseEnergyReq; } }
    public string EnergyColor { get { EnsureParsed(); return _energyColor; } }
    public int GeneratedEnergyValue { get { EnsureParsed(); return _genEnergyValue; } }
    public string GeneratedEnergyColor { get { EnsureParsed(); return _genColor; } }
}