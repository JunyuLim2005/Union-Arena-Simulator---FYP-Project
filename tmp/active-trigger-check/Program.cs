using System;
using FYP.UA.MatchCore.Tests;

int failures = 0;
foreach (string cardId in new[] { "UA44BT/EVA-1-074U", "UA44ST/EVA-1-102R" })
{
    try
    {
        new EvaRules069To085Tests()
            .EvaActiveTriggerUsesOpaqueFriendlyTargetAndExpiresEndOfTurn(cardId);
        Console.WriteLine("PASS " + cardId + ": selection, activation, +3000 BP, end-of-turn expiry");
    }
    catch (Exception exception)
    {
        failures++;
        Console.WriteLine("FAIL " + cardId + ": " + exception.Message);
    }
}
return failures == 0 ? 0 : 1;
