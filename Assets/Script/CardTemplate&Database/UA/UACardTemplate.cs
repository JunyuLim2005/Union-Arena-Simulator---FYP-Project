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
    public string TriggerEffect;

    public string GetBaseCardId() => CardId.Replace("бя", "").Trim();
}