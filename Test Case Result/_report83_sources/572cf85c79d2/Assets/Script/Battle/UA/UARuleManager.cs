using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

public sealed class UAEnergyPool
{
    private const string SupportedColors = "赤青緑紫黄無白黒";
    private readonly Dictionary<char, int> energyByColor = new();

    public int Total { get; private set; }

    public void Clear()
    {
        Total = 0;
        energyByColor.Clear();
    }

    public void SetTotalOnly(int value)
    {
        Clear();
        Total = Math.Max(0, value);
    }

    public void AddCard(UACardTemplate card)
    {
        if (card == null || card.GeneratedEnergyValue <= 0)
            return;

        int generatedValue = card.GeneratedEnergyValue;
        Total += generatedValue;

        List<char> colors = GetDistinctColors(
            card.GeneratedEnergyColor
        );

        if (colors.Count == 1)
        {
            AddColorEnergy(colors[0], generatedValue);
        }
        else if (colors.Count > 1)
        {
            AddExplicitColorValues(card.GeneratedEnergyColor);
        }
    }

    public int GetEnergy(char color)
    {
        return energyByColor.TryGetValue(color, out int value)
            ? value
            : 0;
    }

    public bool CanPay(UACardTemplate card)
    {
        if (card == null)
            return false;

        int requiredValue = card.BaseEnergyReq;

        if (requiredValue <= 0)
            return true;

        List<char> colors = GetDistinctColors(card.EnergyColor);

        if (colors.Count == 1)
            return GetEnergy(colors[0]) >= requiredValue;

        return Total >= requiredValue;
    }

    public string GetSummary()
    {
        return (
            $"Total={Total}, "
            + $"赤={GetEnergy('赤')}, 青={GetEnergy('青')}, "
            + $"緑={GetEnergy('緑')}, 紫={GetEnergy('紫')}, "
            + $"黄={GetEnergy('黄')}, 無={GetEnergy('無')}, "
            + $"白={GetEnergy('白')}, 黒={GetEnergy('黒')}"
        );
    }

    private void AddExplicitColorValues(string colorText)
    {
        MatchCollection matches = Regex.Matches(
            colorText ?? string.Empty,
            @"([赤青緑紫黄無白黒])(\d*)"
        );

        foreach (Match match in matches)
        {
            char color = match.Groups[1].Value[0];
            string amountText = match.Groups[2].Value;
            int amount = 1;

            if (
                !string.IsNullOrEmpty(amountText)
                && int.TryParse(amountText, out int parsedAmount)
            )
            {
                amount = parsedAmount;
            }

            AddColorEnergy(color, amount);
        }
    }

    private void AddColorEnergy(char color, int amount)
    {
        if (amount > 0)
            energyByColor[color] = GetEnergy(color) + amount;
    }

    private static List<char> GetDistinctColors(string colorText)
    {
        List<char> colors = new();

        if (string.IsNullOrWhiteSpace(colorText))
            return colors;

        foreach (char character in colorText)
        {
            if (
                SupportedColors.IndexOf(character) >= 0
                && !colors.Contains(character)
            )
            {
                colors.Add(character);
            }
        }

        return colors;
    }
}

public class UARuleManager : MonoBehaviour
{
    public static UARuleManager Instance;

    [Header("玩家当前资源")]
    public int currentAP = 3;
    public int currentEnergy = 0;

    private readonly UAEnergyPool energyPool = new();

    public Action<UAPhase> OnPhaseChanged;

    [Header("Phase")]
    [SerializeField] private UAPhase currentPhase = UAPhase.Draw;

    public UAPhase CurrentPhase => currentPhase;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            energyPool.SetTotalOnly(currentEnergy);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public bool CanPlayCard(UACardTemplate cardData)
    {
        if (currentPhase != UAPhase.Main)
        {
            Debug.LogWarning(
                "[Rule] Cards can only be played during MAIN PHASE."
            );
            return false;
        }

        if (cardData == null)
            return false;

        if (currentAP < cardData.APConsumption)
        {
            Debug.LogWarning(
                $"[规则拦截] AP不足！需要 {cardData.APConsumption}，"
                + $"当前只有 {currentAP}"
            );
            return false;
        }

        if (!energyPool.CanPay(cardData))
        {
            Debug.LogWarning(
                $"[规则拦截] 能源不满足！卡牌需求 "
                + $"'{cardData.EnergyReq}'；当前 {energyPool.GetSummary()}"
            );
            return false;
        }

        return true;
    }

    public void PayCostForCard(UACardTemplate cardData)
    {
        currentAP -= cardData.APConsumption;
        Debug.Log(
            $"[规则执行] 支付了 {cardData.APConsumption} AP。"
            + $"剩余 AP: {currentAP}"
        );
    }

    public void AddEnergyFromCard(UACardTemplate cardData)
    {
        energyPool.AddCard(cardData);
        currentEnergy = energyPool.Total;
        Debug.Log($"[Energy] Added card. {energyPool.GetSummary()}");
    }

    public void SetCurrentEnergyCards(
        IEnumerable<UACardTemplate> energyCards
    )
    {
        energyPool.Clear();

        if (energyCards != null)
        {
            foreach (UACardTemplate card in energyCards)
                energyPool.AddCard(card);
        }

        currentEnergy = energyPool.Total;
    }

    public int GetCurrentEnergy(char color)
    {
        return energyPool.GetEnergy(color);
    }

    public string GetEnergySummary()
    {
        return energyPool.GetSummary();
    }

    public bool IsMovePhase()
    {
        return currentPhase == UAPhase.Move;
    }

    public bool CanManualMoveFieldCard()
    {
        return currentPhase == UAPhase.Move;
    }

    public bool CanSelectPhase(UAPhase target) =>
        target > currentPhase && target <= UAPhase.End;

    public void NextPhase()
    {
        currentPhase = currentPhase switch
        {
            UAPhase.Draw => UAPhase.Move,
            UAPhase.Move => UAPhase.Main,
            UAPhase.Main => UAPhase.Battle,
            UAPhase.Battle => UAPhase.End,
            UAPhase.End => UAPhase.Draw,
            _ => UAPhase.Draw
        };

        Debug.Log($"[Phase] Current phase: {currentPhase}");
        OnPhaseChanged?.Invoke(currentPhase);
    }

    public string GetPhaseDisplayText()
    {
        return currentPhase switch
        {
            UAPhase.Draw => "Draw phase",
            UAPhase.Move => "Move phase",
            UAPhase.Main => "Main phase",
            UAPhase.Battle => "Battle phase",
            UAPhase.End => "End phase",
            _ => "Draw phase"
        };
    }

    public void SetCurrentEnergy(int value)
    {
        energyPool.SetTotalOnly(value);
        currentEnergy = energyPool.Total;
    }

    public bool CanDrawCard()
    {
        return currentPhase == UAPhase.Draw;
    }

    public bool CanAttack()
    {
        return currentPhase == UAPhase.Battle;
    }

    public bool CanUseMainAction()
    {
        return currentPhase == UAPhase.Main;
    }
}
