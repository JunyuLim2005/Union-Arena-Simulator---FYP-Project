using System;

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

    public string GetBaseCardId() => CardId.Replace("бя", "").Trim();
}