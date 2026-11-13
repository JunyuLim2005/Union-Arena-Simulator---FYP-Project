using System;

public interface IEffectHandler
{
    void Execute(GameState state, EffectContext effect);
}

public class DrawEffectHandler : IEffectHandler
{
    public void Execute(GameState state, EffectContext effect)
    {
        var player = state.Players[effect.SourcePlayerId];
        var zone = state.Zones["DECK_" + player.PlayerId];
        var hand = state.Zones["HAND_" + player.PlayerId];

        if (zone.CardIds.Count == 0) return;

        var cardId = zone.CardIds[0];
        zone.CardIds.RemoveAt(0);
        hand.CardIds.Add(cardId);

        var evt = new EventContext("card_drawn", player.PlayerId, effect.SourceEntityId);
        evt.Payload["card_id"] = cardId;
        state.EventQueue.Enqueue(evt);
    }
}

public class DamageEffectHandler : IEffectHandler
{
    public void Execute(GameState state, EffectContext effect)
    {
        foreach (var targetId in effect.TargetEntityIds)
        {
            var target = state.GetEntity(targetId);
            if (target == null) continue;

            int dmg = effect.Params.ContainsKey("amount") ? (int)effect.Params["amount"] : 0;
            if (!target.Stats.ContainsKey("hp")) target.Stats["hp"] = 0;

            target.Stats["hp"] -= dmg;

            var evt = new EventContext("damage_dealt", effect.SourcePlayerId, effect.SourceEntityId);
            evt.NumericData["amount"] = dmg;
            state.EventQueue.Enqueue(evt);
        }
    }
}

public class DestroyEffectHandler : IEffectHandler
{
    public void Execute(GameState state, EffectContext effect)
    {
        foreach (var id in effect.TargetEntityIds)
        {
            var entity = state.GetEntity(id);
            if (entity == null) continue;

            if (entity.RuntimeData.TryGetValue("CurrentZoneId", out var zoneIdObj))
            {
                string currentZoneId = zoneIdObj.ToString();
                var zone = state.Zones[currentZoneId];
                zone.CardIds.Remove(id);

                var grave = state.Zones["GRAVE_" + entity.OwnerPlayerId];
                grave.CardIds.Add(id);

                var evt = new EventContext("card_destroyed", entity.OwnerPlayerId, id);
                state.EventQueue.Enqueue(evt);
            }
        }
    }
}