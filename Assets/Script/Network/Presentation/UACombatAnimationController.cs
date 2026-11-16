using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using FYP.CardContent;
using FYP.UA.MatchCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal enum UACombatAnimationCueType
{
    Attack,
    Block,
    LifeDamage,
    Draw,
    Entry,
    Retirement,
    ReturnToDeck,
    EventPlay,
    TriggerActivation
}

internal sealed class UAReturnToDeckAnimationItem
{
    internal UAReturnToDeckAnimationItem(string sourceKey,
        UAReturnToDeckSourceKind sourceKind,
        UAReturnToDeckDestination destination, int finalOrder,
        int sourceSlot, bool isRaidStack)
    {
        SourceKey = sourceKey;
        SourceKind = sourceKind;
        Destination = destination;
        FinalOrder = finalOrder;
        SourceSlot = sourceSlot;
        IsRaidStack = isRaidStack;
    }

    internal string SourceKey { get; }

    internal UAReturnToDeckSourceKind SourceKind { get; }

    internal UAReturnToDeckDestination Destination { get; }

    internal int FinalOrder { get; }

    internal int SourceSlot { get; }

    internal bool IsRaidStack { get; }
}
internal sealed class UACombatAnimationCue
{
    internal UACombatAnimationCue(
        UACombatAnimationCueType type,
        PlayerId attackingPlayer,
        PlayerId defendingPlayer,
        IEnumerable<string> sourceKeys,
        string defeatedKey = null,
        string destinationKey = null,
        bool revealDestinationFace = false,
        CardZone? entrySourceZone = null,
        CardZone? retirementSourceZone = null,
        int retirementSourceSlot = -1,
        IEnumerable<UAReturnToDeckAnimationItem> returnToDeckItems = null,
        string presentedDefinitionId = null)
    {
        Type = type;
        AttackingPlayer = attackingPlayer;
        DefendingPlayer = defendingPlayer;
        SourceKeys = new ReadOnlyCollection<string>((sourceKeys ??
            Enumerable.Empty<string>()).Where(key =>
                !string.IsNullOrWhiteSpace(key)).Distinct(
                StringComparer.Ordinal).ToArray());
        DefeatedKey = defeatedKey;
        DestinationKey = destinationKey;
        RevealDestinationFace = revealDestinationFace;
        EntrySourceZone = entrySourceZone;
        RetirementSourceZone = retirementSourceZone;
        RetirementSourceSlot = retirementSourceSlot;
        PresentedDefinitionId = presentedDefinitionId;
        ReturnToDeckItems = new ReadOnlyCollection<
            UAReturnToDeckAnimationItem>((returnToDeckItems ??
                Enumerable.Empty<UAReturnToDeckAnimationItem>()).ToArray());
    }

    internal UACombatAnimationCueType Type { get; }

    internal PlayerId AttackingPlayer { get; }

    internal PlayerId DefendingPlayer { get; }

    internal IReadOnlyList<string> SourceKeys { get; }

    internal string DefeatedKey { get; }

    internal string DestinationKey { get; }

    internal bool RevealDestinationFace { get; }

    internal CardZone? EntrySourceZone { get; }

    internal CardZone? RetirementSourceZone { get; }

    internal int RetirementSourceSlot { get; }
    internal string PresentedDefinitionId { get; }

    internal IReadOnlyList<UAReturnToDeckAnimationItem> ReturnToDeckItems
    {
        get;
    }
}

internal static class UACombatAnimationPlanner
{
    internal static IReadOnlyList<UACombatAnimationCue> Build(
        PlayerSnapshot previous,
        PlayerSnapshot current,
        string declaredBlockerId = null)
    {
        var cues = new List<UACombatAnimationCue>();
        if (previous == null || current == null ||
            !string.Equals(previous.MatchId, current.MatchId,
                StringComparison.Ordinal) ||
            current.Revision <= previous.Revision)
        {
            return cues;
        }

        PendingAttackSnapshot previousAttack = previous.PendingAttack;
        PendingAttackSnapshot currentAttack = current.PendingAttack;
        PendingAttackSnapshot attack = previousAttack ?? currentAttack;
        TriggerCheckSnapshot trigger = current.PendingTriggerCheck;
        if (attack == null && trigger == null)
            return cues;

        PlayerId attackingPlayer = attack != null
            ? attack.AttackingPlayer
            : trigger.DamageSourcePlayer;
        PlayerId defendingPlayer = attack != null
            ? attack.DefendingPlayer
            : trigger.DamagedPlayer;

        string blockerId = attack == null
            ? null
            : ResolveNewBlocker(previous, current, attack, declaredBlockerId);
        if (blockerId != null)
        {
            string blockerKey = InstanceKey(blockerId);
            PlayerStateSnapshot currentDefender = FindPlayer(
                current, attack.DefendingPlayer);
            bool defeated = currentDefender?.Outside.Cards.Any(card =>
                string.Equals(card.InstanceId, blockerId,
                    StringComparison.Ordinal)) == true;
            cues.Add(new UACombatAnimationCue(
                UACombatAnimationCueType.Block,
                attack.AttackingPlayer,
                attack.DefendingPlayer,
                new[]
                {
                    InstanceKey(attack.AttackerInstanceId), blockerKey
                },
                defeated ? blockerKey : null));
        }

        PlayerStateSnapshot previousDefender = FindPlayer(
            previous, defendingPlayer);
        PlayerStateSnapshot nextDefender = FindPlayer(
            current, defendingPlayer);
        if (previousDefender == null || nextDefender == null)
            return cues;

        var remainingLife = new HashSet<string>(nextDefender.Life.Cards
            .Select(CardKey).Where(key => key != null),
            StringComparer.Ordinal);
        string[] removedLife = previousDefender.Life.Cards
            .Select(CardKey)
            .Where(key => key != null && !remainingLife.Contains(key))
            .ToArray();
        bool blocked = blockerId != null ||
            !string.IsNullOrWhiteSpace(attack?.BlockerInstanceId) ||
            !string.IsNullOrWhiteSpace(currentAttack?.BlockerInstanceId);
        if (removedLife.Length > 0 && !blocked)
        {
            cues.Add(new UACombatAnimationCue(
                UACombatAnimationCueType.Attack,
                attackingPlayer,
                defendingPlayer,
                attack == null
                    ? Array.Empty<string>()
                    : new[] { InstanceKey(attack.AttackerInstanceId) }));
        }
        if (removedLife.Length > 0)
        {
            cues.Add(new UACombatAnimationCue(
                UACombatAnimationCueType.LifeDamage,
                attackingPlayer,
                defendingPlayer,
                removedLife));
        }

        return cues;
    }

    private static string ResolveNewBlocker(
        PlayerSnapshot previous,
        PlayerSnapshot current,
        PendingAttackSnapshot attack,
        string declaredBlockerId)
    {
        if (previous.AttackStep != AttackStep.AwaitingBlockDecision &&
            previous.AttackStep != AttackStep.SelectingBlocker)
        {
            return null;
        }

        PlayerStateSnapshot oldDefender = FindPlayer(
            previous, attack.DefendingPlayer);
        if (!string.IsNullOrWhiteSpace(declaredBlockerId) &&
            oldDefender?.FrontLine.Cards.Any(card => string.Equals(
                card.InstanceId, declaredBlockerId, StringComparison.Ordinal)) == true)
        {
            return declaredBlockerId;
        }

        string explicitBlocker = current.PendingAttack?.BlockerInstanceId;
        if (!string.IsNullOrWhiteSpace(explicitBlocker) &&
            !string.Equals(previous.PendingAttack?.BlockerInstanceId,
                explicitBlocker, StringComparison.Ordinal))
        {
            return explicitBlocker;
        }

        PlayerStateSnapshot newDefender = FindPlayer(
            current, attack.DefendingPlayer);
        if (oldDefender == null || newDefender == null)
            return null;

        foreach (CardSnapshot candidate in oldDefender.FrontLine.Cards.Where(
            card => card.Orientation == CardOrientation.Active &&
                !string.IsNullOrWhiteSpace(card.InstanceId)))
        {
            CardSnapshot fieldCard = newDefender.FrontLine.Cards
                .FirstOrDefault(card => string.Equals(card.InstanceId,
                    candidate.InstanceId, StringComparison.Ordinal));
            bool movedOutside = newDefender.Outside.Cards.Any(card =>
                string.Equals(card.InstanceId, candidate.InstanceId,
                    StringComparison.Ordinal));
            if (fieldCard?.Orientation == CardOrientation.Rested ||
                movedOutside)
            {
                return candidate.InstanceId;
            }
        }

        return null;
    }

    private static PlayerStateSnapshot FindPlayer(
        PlayerSnapshot snapshot,
        PlayerId id)
    {
        return snapshot?.Players.FirstOrDefault(player =>
            player.Id.Value == id.Value);
    }

    private static string CardKey(CardSnapshot card)
    {
        if (card == null)
            return null;
        return !string.IsNullOrWhiteSpace(card.InstanceId)
            ? InstanceKey(card.InstanceId)
            : string.IsNullOrWhiteSpace(card.BackToken)
                ? null
                : "back:" + card.BackToken;
    }

    private static string InstanceKey(string instanceId)
    {
        return string.IsNullOrWhiteSpace(instanceId)
            ? null
            : "instance:" + instanceId;
    }
}

internal sealed class UACombatPreparedSequence
{
    internal UACombatPreparedSequence(
        IEnumerable<UACombatPreparedCue> cues)
    {
        Cues = cues.ToArray();
    }

    internal IReadOnlyList<UACombatPreparedCue> Cues { get; }

    internal Action Completion { get; set; }

    internal Action Cancellation { get; set; }

    internal Action<UACombatAnimationCue> CueCompletion { get; set; }

    internal Action<UACombatAnimationCue> CueStarted { get; set; }

    internal bool Contains(UACombatAnimationCueType type) =>
        Cues.Any(item => item.Cue.Type == type);

    internal Action TakeCompletion()
    {
        Action completion = Completion;
        Completion = null;
        Cancellation = null;
        CueCompletion = null;
        CueStarted = null;
        return completion;
    }

    internal Action TakeCancellation()
    {
        Action cancellation = Cancellation;
        Cancellation = null;
        Completion = null;
        CueCompletion = null;
        CueStarted = null;
        return cancellation;
    }
}

internal sealed class UACombatPreparedCue
{
    internal UACombatPreparedCue(
        UACombatAnimationCue cue,
        IEnumerable<UACombatVisualProxy> proxies)
    {
        Cue = cue;
        Proxies = proxies.ToArray();
    }

    internal UACombatAnimationCue Cue { get; }

    internal IReadOnlyList<UACombatVisualProxy> Proxies { get; }
}

internal sealed class UACombatVisualProxy
{
    internal UACombatVisualProxy(string key, RectTransform rect,
        Image image, CanvasGroup group, RectTransform sourceRect, Image sourceImage,
        IReadOnlyList<(Image Source, Image Clone)> stackImages = null)
    {
        Key = key;
        Rect = rect;
        Image = image;
        Group = group;
        SourceRect = sourceRect;
        SourceImage = sourceImage;
        StackImages = stackImages ?? Array.Empty<(Image Source, Image Clone)>();
    }

    internal string Key { get; }

    internal RectTransform Rect { get; }

    internal Image Image { get; }

    internal CanvasGroup Group { get; }

    internal RectTransform SourceRect { get; }

    internal Image SourceImage { get; }

    internal IReadOnlyList<(Image Source, Image Clone)> StackImages { get; }
}

public sealed class UACombatAnimationController : MonoBehaviour
{
    private const float AttackDuration = 1.2f;
    private const float BlockChargeDuration = 0.7f;
    private const float BlockInterceptDuration = 0.7f;
    private const float BlockImpactDuration = 0.7f;
    private const float BlockResultDuration = 0.6f;
    private const float BlockReturnDuration = 0.3f;
    private const float BlockTotalDuration = BlockChargeDuration +
        BlockInterceptDuration + BlockImpactDuration + BlockResultDuration +
        BlockReturnDuration;
    private const float LifeFlipDuration = 0.6f;
    private const float LifeMoveDuration = 1.2f;
    private const float DrawLiftDuration = 0.35f;
    private const float DrawFlightDuration = 0.60f;
    private const float DrawSettleDuration = 0.55f;
    private const float DrawTotalDuration = DrawLiftDuration +
        DrawFlightDuration + DrawSettleDuration;
    private const float EntryFlightDuration = 0.72f;
    private const float EntrySettleDuration = 0.33f;
    private const float EntryHoldDuration = 0.15f;
    private const float EntryTotalDuration = 1.20f;
    private const float RetirementLiftDuration = 0.25f;
    private const float RetirementFlashDuration = 0.25f;
    private const float RetirementFlightDuration = 0.70f;
    private const float RetirementTotalDuration = RetirementLiftDuration +
        RetirementFlashDuration + RetirementFlightDuration;
    private const float ReturnArrangementDuration = 0.72f;
    private const float ReturnFlipDuration = 0.28f;
    private const float ReturnFlightDuration = 0.72f;
    private const float ReturnCardGapDuration = 0.08f;
    private const float ReturnDeckLiftDuration = 0.28f;
    private const float ReturnArtWaitDuration = 0.35f;

    private readonly Queue<UACombatPreparedSequence> queue = new();
    private readonly HashSet<GameObject> liveProxies = new();
    private readonly HashSet<GameObject> transients = new();
    private RectTransform overlay;
    private bool overlayUsesFallback;
    private Coroutine runner;
    private UACombatPreparedSequence current;
    private int localPlayerSeat;
    private Transform playerRevealedLife;
    private Transform opponentRevealedLife;
    private Transform playerHand;
    private Transform opponentHand;
    private Transform playerOutside;
    private Transform opponentOutside;
    private Transform playerRemoved;
    private Transform opponentRemoved;
    private Transform playerDeck;
    private Transform opponentDeck;
    private Transform playerFront;
    private Transform opponentFront;
    private Transform playerEnergy;
    private Transform opponentEnergy;
    private Transform returnEffectSelectionRoot;
    private Func<string, string> cardArtResolver;

    internal void ConfigureCardArt(Func<string, string> resolveArt) => cardArtResolver = resolveArt;

    internal bool IsPlaying => runner != null;

    internal int LiveProxyCount => liveProxies.Count;

    internal void Configure(int seat, Transform playerRevealed,
        Transform opponentRevealed)
    {
        localPlayerSeat = seat;
        playerRevealedLife = playerRevealed;
        opponentRevealedLife = opponentRevealed;
    }

    internal void ConfigureEntryAnchors(
        Transform localHand, Transform remoteHand,
        Transform localOutside, Transform remoteOutside,
        Transform localRemoved, Transform remoteRemoved)
    {
        playerHand = localHand;
        opponentHand = remoteHand;
        playerOutside = localOutside;
        opponentOutside = remoteOutside;
        playerRemoved = localRemoved;
        opponentRemoved = remoteRemoved;
    }

    internal void ConfigureReturnToDeckAnchors(
        Transform localDeck, Transform remoteDeck,
        Transform localHand, Transform remoteHand,
        Transform localFront, Transform remoteFront,
        Transform localEnergy, Transform remoteEnergy,
        Transform localOutside, Transform remoteOutside,
        Transform localRemoved, Transform remoteRemoved,
        Transform effectSelectionRoot)
    {
        playerDeck = localDeck;
        opponentDeck = remoteDeck;
        playerHand = localHand;
        opponentHand = remoteHand;
        playerFront = localFront;
        opponentFront = remoteFront;
        playerEnergy = localEnergy;
        opponentEnergy = remoteEnergy;
        playerOutside = localOutside;
        opponentOutside = remoteOutside;
        playerRemoved = localRemoved;
        opponentRemoved = remoteRemoved;
        returnEffectSelectionRoot = effectSelectionRoot;
    }

    internal UACombatPreparedSequence Prepare(
        IEnumerable<UACombatAnimationCue> cues,
        Func<string, GameObject> resolveVisual)
    {
        if (cues == null || resolveVisual == null)
            return null;

        var prepared = new List<UACombatPreparedCue>();
        foreach (UACombatAnimationCue cue in cues)
        {
            if (cue == null)
                continue;
            if (cue.Type == UACombatAnimationCueType.EventPlay || cue.Type == UACombatAnimationCueType.TriggerActivation)
            {
                EnsureOverlay();
                UACombatVisualProxy proxy = CreateReturnFallbackProxy(cue.SourceKeys.Single(),
                    cue.AttackingPlayer.Value == localPlayerSeat ? playerHand : opponentHand, null);
                proxy.Rect.sizeDelta = new Vector2(240f, 336f);
                proxy.Rect.localScale = Vector3.one;
                proxy.Group.alpha = 0f;
                proxy.Image.color = Color.white;
                proxy.Image.preserveAspect = true;
                proxy.Rect.gameObject.SetActive(true);
                proxy.Image.gameObject.AddComponent<CardArtBinder>()
                    .Bind(proxy.Image, cardArtResolver?.Invoke(cue.PresentedDefinitionId));
                prepared.Add(new UACombatPreparedCue(cue, new[] { proxy }));
                continue;
            }
            if (cue.Type == UACombatAnimationCueType.ReturnToDeck)
            {
                UACombatPreparedCue returnCue = PrepareReturnToDeck(
                    cue, resolveVisual);
                if (returnCue != null)
                    prepared.Add(returnCue);
                continue;
            }
            var proxies = new List<UACombatVisualProxy>();
            foreach (string key in cue.SourceKeys)
            {
                GameObject visual = resolveVisual(key);
                EnsureOverlay(visual);
                if (visual == null)
                {
                    Debug.LogWarning($"[UACombatAnimation] Missing visual " +
                        $"for {cue.Type} key '{key}'.");
                }
                UACombatVisualProxy proxy = cue.Type == UACombatAnimationCueType.Retirement ||
                    cue.Type == UACombatAnimationCueType.Block &&
                    string.Equals(key, cue.DefeatedKey, StringComparison.Ordinal)
                    ? CreateStackProxy(key, visual) : CreateProxy(key, visual);
                if (proxy != null)
                    proxies.Add(proxy);
                else if (visual != null)
                {
                    Debug.LogWarning($"[UACombatAnimation] Could not create " +
                        $"proxy for {cue.Type} key '{key}'.");
                }
            }

            if (proxies.Count > 0 ||
                cue.Type == UACombatAnimationCueType.Attack ||
                cue.Type == UACombatAnimationCueType.Block ||
                cue.Type == UACombatAnimationCueType.LifeDamage ||
                cue.Type == UACombatAnimationCueType.Draw ||
                cue.Type == UACombatAnimationCueType.Entry ||
                cue.Type == UACombatAnimationCueType.Retirement)
            {
                prepared.Add(new UACombatPreparedCue(cue, proxies));
            }
        }

        EnsureOverlay();
        return prepared.Count == 0
            ? null
            : new UACombatPreparedSequence(prepared);
    }

    private UACombatPreparedCue PrepareReturnToDeck(
        UACombatAnimationCue cue, Func<string, GameObject> resolveVisual)
    {
        if (cue.ReturnToDeckItems.Count == 0)
            return null;

        string deckKey = "deck-back:" + cue.AttackingPlayer.Value;
        GameObject deckVisual = resolveVisual(deckKey);
        GameObject firstVisual = cue.ReturnToDeckItems.Select(item =>
                resolveVisual(item.SourceKey))
            .FirstOrDefault(visual => visual != null);
        EnsureOverlay(deckVisual ?? firstVisual);
        Sprite deckBack = deckVisual == null
            ? null : (ResolveSourceGraphic(deckVisual) as Image)?.sprite;
        var proxies = new List<UACombatVisualProxy>();
        foreach (UAReturnToDeckAnimationItem item in cue.ReturnToDeckItems)
        {
            GameObject visual = resolveVisual(item.SourceKey);
            UACombatVisualProxy proxy = item.IsRaidStack
                ? CreateStackProxy(item.SourceKey, visual)
                : CreateProxy(item.SourceKey, visual);
            proxy ??= CreateReturnFallbackProxy(item.SourceKey,
                ReturnSourceAnchor(cue.AttackingPlayer, item.SourceKind),
                deckBack);
            if (proxy != null)
                proxies.Add(proxy);
        }

        UACombatVisualProxy deck = CreateProxy(deckKey, deckVisual) ??
            CreateReturnFallbackProxy(deckKey,
                ReturnDeckAnchor(cue.AttackingPlayer), deckBack);
        if (deck != null)
            proxies.Add(deck);
        return proxies.Count == 0 ? null : new UACombatPreparedCue(cue, proxies);
    }

    internal void Enqueue(UACombatPreparedSequence sequence,
        Action onCompleted = null, Action onCancelled = null,
        Action<UACombatAnimationCue> onCueCompleted = null,
        Action<UACombatAnimationCue> onCueStarted = null)
    {
        if (runner != null)
            overlay?.SetAsLastSibling();
        if (sequence == null || sequence.Cues.Count == 0)
        {
            Debug.LogWarning("[UACombatAnimation] Enqueue skipped: no " +
                "prepared cues.");
            onCompleted?.Invoke();
            return;
        }
        if (!isActiveAndEnabled)
        {
            Debug.LogWarning("[UACombatAnimation] Enqueue cancelled: " +
                "controller is inactive.");
            DestroySequence(sequence);
            onCancelled?.Invoke();
            return;
        }
        sequence.Completion = onCompleted;
        sequence.Cancellation = onCancelled;
        sequence.CueCompletion = onCueCompleted;
        sequence.CueStarted = onCueStarted;
        overlay?.SetAsLastSibling();
        queue.Enqueue(sequence);
        Debug.Log($"[UACombatAnimation] Enqueued {sequence.Cues.Count} " +
            $"cue(s); running={runner != null}.");
        if (runner == null)
            runner = StartCoroutine(PlayQueue());
    }

    internal void CancelAll()
    {
        StopAllCoroutines();
        runner = null;
        if (current != null)
        {
            Action cancellation = current.TakeCancellation();
            DestroySequence(current);
            cancellation?.Invoke();
        }
        current = null;
        while (queue.Count > 0)
        {
            UACombatPreparedSequence sequence = queue.Dequeue();
            Action cancellation = sequence.TakeCancellation();
            DestroySequence(sequence);
            cancellation?.Invoke();
        }
        foreach (GameObject transient in transients.ToArray())
            DestroyOwned(transient);
        transients.Clear();
    }

    private void OnDisable()
    {
        CancelAll();
    }

    private void OnDestroy()
    {
        CancelAll();
        if (overlay == null)
            return;
        GameObject ownedOverlay = overlay.gameObject;
        overlay = null;
        DestroyOwned(ownedOverlay);
    }

    private IEnumerator PlayQueue()
    {
        while (queue.Count > 0)
        {
            current = queue.Dequeue();
            foreach (UACombatPreparedCue cue in current.Cues)
            {
                Debug.Log($"[UACombatAnimation] Playing {cue.Cue.Type} " +
                    $"with {cue.Proxies.Count} proxy/proxies.");
                current.CueStarted?.Invoke(cue.Cue);
                switch (cue.Cue.Type)
                {
                    case UACombatAnimationCueType.Attack:
                        yield return PlayAttack(cue);
                        break;
                    case UACombatAnimationCueType.Block:
                        yield return PlayBlock(cue);
                        break;
                    case UACombatAnimationCueType.LifeDamage:
                        yield return PlayLifeDamage(cue);
                        break;
                    case UACombatAnimationCueType.Draw:
                        yield return PlayDraw(cue);
                        break;
                    case UACombatAnimationCueType.Entry:
                        yield return PlayEntry(cue);
                        break;
                    case UACombatAnimationCueType.EventPlay:
                    case UACombatAnimationCueType.TriggerActivation:
                        yield return PlayCardPresentation(cue);
                        break;
                    case UACombatAnimationCueType.Retirement:
                        yield return PlayRetirement(cue);
                        break;
                    case UACombatAnimationCueType.ReturnToDeck:
                        yield return PlayReturnToDeck(cue);
                        break;
                }
                current.CueCompletion?.Invoke(cue.Cue);
            }

            Action completion = current.TakeCompletion();
            DestroySequence(current);
            current = null;
            Debug.Log("[UACombatAnimation] Sequence completed.");
            completion?.Invoke();
        }

        runner = null;
    }

    private IEnumerator PlayRetirement(UACombatPreparedCue prepared)
    {
        UACombatVisualProxy proxy = prepared.Proxies.FirstOrDefault();
        Vector2 outside = OutsidePosition(prepared.Cue.AttackingPlayer);
        var color = new Color(0.82f, 0.38f, 1f, 1f);
        if (proxy?.Rect == null)
        {
            StartCoroutine(Flash(outside, color));
            StartCoroutine(Popup("RETIRE!", outside, color, RetirementTotalDuration));
            yield return Animate(RetirementTotalDuration, _ => { });
            yield break;
        }

        yield return WaitAndSyncPublicArt(proxy);

        if (proxy.Image != null)
            proxy.Image.enabled = true;

        Vector2 start = proxy.Rect.anchoredPosition;
        Vector3 scale = proxy.Rect.localScale;
        float direction = prepared.Cue.AttackingPlayer.Value == localPlayerSeat ? 1f : -1f;
        Vector2 lifted = start + Vector2.up * (24f * direction);
        proxy.Rect.gameObject.SetActive(true);
        yield return Animate(RetirementLiftDuration, t =>
        {
            float shake = Mathf.Sin(t * Mathf.PI * 8f) * (1f - t) * 6f;
            proxy.Rect.anchoredPosition = Vector2.LerpUnclamped(start, lifted, EaseOut(t)) +
                Vector2.right * shake;
            proxy.Rect.localScale = Vector3.LerpUnclamped(scale, scale * 1.08f, t);
        });
        StartCoroutine(Flash(lifted, color));
        StartCoroutine(Popup("RETIRE!", lifted, color));
        yield return Animate(RetirementFlashDuration, _ =>
            proxy.Rect.anchoredPosition = lifted);
        yield return Animate(RetirementFlightDuration, t =>
        {
            Vector2 linear = Vector2.LerpUnclamped(lifted, outside, EaseOut(t));
            proxy.Rect.anchoredPosition = linear + Vector2.up *
                (Mathf.Sin(t * Mathf.PI) * 70f);
            proxy.Rect.localScale = Vector3.LerpUnclamped(scale * 1.08f, scale * 0.42f, t);
            proxy.Group.alpha = 1f - Mathf.Clamp01((t - 0.55f) / 0.45f);
        });
        proxy.Rect.gameObject.SetActive(false);
    }

    private IEnumerator PlayReturnToDeck(UACombatPreparedCue prepared)
    {
        UAReturnToDeckAnimationItem[] items = prepared.Cue.ReturnToDeckItems
            .ToArray();
        var proxies = prepared.Proxies
            .Where(proxy => items.Any(item => string.Equals(item.SourceKey,
                proxy.Key, StringComparison.Ordinal)))
            .ToDictionary(proxy => proxy.Key, StringComparer.Ordinal);
        UACombatVisualProxy deck = prepared.Proxies.FirstOrDefault(proxy =>
            string.Equals(proxy.Key,
                "deck-back:" + prepared.Cue.AttackingPlayer.Value,
                StringComparison.Ordinal));
        if (proxies.Count != items.Length || deck?.Rect == null)
        {
            yield return Animate(ReturnArrangementDuration + ReturnFlipDuration +
                ReturnFlightDuration, _ => { });
            yield break;
        }

        foreach (UAReturnToDeckAnimationItem item in items)
        {
            UACombatVisualProxy proxy = proxies[item.SourceKey];
            yield return WaitAndSyncPublicArt(proxy, ReturnArtWaitDuration);
        }

        Sprite deckBack = deck.Image?.sprite;
        Color deckColor = deck.Image != null
            ? deck.Image.color : new Color(0.08f, 0.18f, 0.42f, 1f);
        Vector2[] starts = items.Select(item =>
            proxies[item.SourceKey].Rect.anchoredPosition).ToArray();
        Vector3[] scales = items.Select(item =>
            proxies[item.SourceKey].Rect.localScale).ToArray();
        Quaternion[] rotations = items.Select(item =>
            proxies[item.SourceKey].Rect.localRotation).ToArray();
        Vector2[] arranged = ReturnArrangementPositions(items.Length);
        for (int index = 0; index < items.Length; index++)
        {
            UACombatVisualProxy proxy = proxies[items[index].SourceKey];
            if (proxy.Image != null && proxy.Image.sprite == null)
                ApplyReturnDeckBack(proxy, deckBack, deckColor);
            proxy.Group.alpha = 1f;
            proxy.Rect.gameObject.SetActive(true);
        }
        deck.Rect.gameObject.SetActive(false);

        yield return Animate(ReturnArrangementDuration, t =>
        {
            float eased = EaseOut(t);
            for (int index = 0; index < items.Length; index++)
            {
                UACombatVisualProxy proxy = proxies[items[index].SourceKey];
                Vector2 linear = Vector2.LerpUnclamped(starts[index],
                    arranged[index], eased);
                proxy.Rect.anchoredPosition = linear + Vector2.up *
                    (Mathf.Sin(t * Mathf.PI) * 42f);
                proxy.Rect.localScale = Vector3.LerpUnclamped(
                    scales[index], scales[index] * 1.04f,
                    Mathf.Sin(t * Mathf.PI));
                proxy.Rect.localRotation = Quaternion.SlerpUnclamped(
                    rotations[index], Quaternion.identity, eased);
            }
        });

        UAReturnToDeckAnimationItem[] top = items
            .Where(item => item.Destination == UAReturnToDeckDestination.Top)
            .OrderByDescending(item => item.FinalOrder)
            .ToArray();
        foreach (UAReturnToDeckAnimationItem item in top)
        {
            yield return FlipAndReturn(proxies[item.SourceKey], deck,
                deckBack, deckColor, true);
        }

        UAReturnToDeckAnimationItem[] bottom = items
            .Where(item => item.Destination == UAReturnToDeckDestination.Bottom)
            .OrderBy(item => item.FinalOrder)
            .ToArray();
        if (bottom.Length == 0)
            yield break;

        RefreshProxyTransform(deck);
        Vector2 deckRest = deck.Rect.anchoredPosition;
        Vector3 deckScale = deck.Rect.localScale;
        float direction = prepared.Cue.AttackingPlayer.Value == localPlayerSeat
            ? 1f : -1f;
        Vector2 deckLifted = deckRest + Vector2.up * (30f * direction);
        deck.Group.alpha = 1f;
        deck.Rect.gameObject.SetActive(true);
        deck.Rect.SetAsLastSibling();
        yield return Animate(ReturnDeckLiftDuration, t =>
        {
            float eased = EaseOut(t);
            deck.Rect.anchoredPosition = Vector2.LerpUnclamped(
                deckRest, deckLifted, eased);
            deck.Rect.localScale = Vector3.LerpUnclamped(
                deckScale, deckScale * 1.05f, Mathf.Sin(t * Mathf.PI));
        });
        foreach (UAReturnToDeckAnimationItem item in bottom)
        {
            yield return FlipAndReturn(proxies[item.SourceKey], deck,
                deckBack, deckColor, false);
        }
        yield return Animate(ReturnDeckLiftDuration, t =>
        {
            deck.Rect.anchoredPosition = Vector2.LerpUnclamped(
                deckLifted, deckRest, EaseOut(t));
            deck.Rect.localScale = Vector3.LerpUnclamped(
                deckScale * 1.02f, deckScale, t);
        });
        deck.Rect.gameObject.SetActive(false);
    }

    private IEnumerator FlipAndReturn(UACombatVisualProxy card,
        UACombatVisualProxy deck, Sprite deckBack, Color deckColor,
        bool top)
    {
        card.Rect.gameObject.SetActive(true);
        card.Group.alpha = 1f;
        card.Rect.SetAsLastSibling();
        Vector2 start = card.Rect.anchoredPosition;
        Vector3 cardScale = card.Rect.localScale;
        bool backApplied = false;
        yield return Animate(ReturnFlipDuration, t =>
        {
            if (!backApplied && t >= 0.5f)
            {
                ApplyReturnDeckBack(card, deckBack, deckColor);
                backApplied = true;
            }
            float width = Mathf.Max(0.05f, Mathf.Abs(1f - 2f * t));
            card.Rect.localScale = new Vector3(
                cardScale.x * width, cardScale.y, cardScale.z);
            card.Rect.anchoredPosition = start;
        });
        if (!backApplied)
            ApplyReturnDeckBack(card, deckBack, deckColor);

        if (top)
            RefreshProxyTransform(deck);
        Vector2 target = deck.Rect.anchoredPosition;
        Vector3 targetScale = deck.Rect.localScale;
        if (!top)
            deck.Rect.SetAsLastSibling();
        yield return Animate(ReturnFlightDuration, t =>
        {
            Vector2 linear = Vector2.LerpUnclamped(start, target, EaseOut(t));
            float arc = Mathf.Sin(t * Mathf.PI) * 105f * (top ? 1f : -1f);
            card.Rect.anchoredPosition = linear + Vector2.up * arc;
            card.Rect.localScale = Vector3.LerpUnclamped(
                cardScale, targetScale * 0.9f, t);
            card.Group.alpha = 1f - Mathf.Max(0f, (t - 0.82f) / 0.18f);
        });
        card.Rect.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(ReturnCardGapDuration);
    }

    private Vector2[] ReturnArrangementPositions(int count)
    {
        float available = Mathf.Max(480f, overlay.rect.width * 0.68f);
        float spacing = count <= 1 ? 0f : Mathf.Min(145f,
            available / Mathf.Max(1, count - 1));
        float left = -spacing * (count - 1) * 0.5f;
        return Enumerable.Range(0, count)
            .Select(index => new Vector2(left + spacing * index, 0f))
            .ToArray();
    }

    private static void ApplyReturnDeckBack(UACombatVisualProxy proxy,
        Sprite deckBack, Color deckColor)
    {
        if (proxy?.Rect == null || proxy.Image == null)
            return;
        foreach (Image image in proxy.Rect.GetComponentsInChildren<Image>(true))
            image.enabled = image == proxy.Image;
        proxy.Image.enabled = true;
        proxy.Image.sprite = deckBack;
        proxy.Image.color = deckBack != null
            ? deckColor : new Color(0.08f, 0.18f, 0.42f, 1f);
    }

    private void RefreshProxyTransform(UACombatVisualProxy proxy)
    {
        if (proxy?.Rect == null || proxy.SourceRect == null)
            return;
        proxy.Rect.anchoredPosition = overlay.InverseTransformPoint(
            proxy.SourceRect.TransformPoint(proxy.SourceRect.rect.center));
        proxy.Rect.localScale = DivideScale(proxy.SourceRect.lossyScale,
            overlay.lossyScale);
    }

    private static IEnumerator WaitAndSyncPublicArt(UACombatVisualProxy proxy,
        float timeout = -1f)
    {
        Image[] sources = proxy.StackImages.Select(pair => pair.Source)
            .Concat(new[] { proxy.SourceImage })
            .Where(source => source != null)
            .Distinct()
            .ToArray();
        float deadline = Time.realtimeSinceStartup + timeout;
        foreach (Image source in sources)
        {
            CardArtBinder art = source == null
                ? null : source.GetComponent<CardArtBinder>();
            while (source != null && source.gameObject.activeInHierarchy &&
                   art != null && art.IsLoading &&
                   (timeout < 0f || Time.realtimeSinceStartup < deadline))
                yield return null;
        }
        foreach ((Image source, Image clone) in proxy.StackImages)
        {
            if (source != null && clone != null && source.sprite != null)
                clone.sprite = source.sprite;
        }
        if (proxy.SourceImage != null && proxy.Image != null &&
            proxy.SourceImage.sprite != null)
            proxy.Image.sprite = proxy.SourceImage.sprite;
    }

    private Vector2 OutsidePosition(PlayerId owner)
    {
        bool local = owner.Value == localPlayerSeat;
        Transform anchor = local ? playerOutside : opponentOutside;
        if (anchor is RectTransform rect)
            return overlay.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
        if (anchor != null)
            return overlay.InverseTransformPoint(anchor.position);
        return new Vector2(overlay.rect.xMin * 0.72f,
            (local ? overlay.rect.yMin : overlay.rect.yMax) * 0.72f);
    }

    private IEnumerator PlayCardPresentation(UACombatPreparedCue prepared)
    {
        UACombatVisualProxy proxy = prepared.Proxies.Single();
        CardArtBinder binder = proxy.Image.GetComponent<CardArtBinder>();
        float artDeadline = Time.unscaledTime + 5f;
        while (binder != null && binder.IsLoading && Time.unscaledTime < artDeadline)
            yield return null;
        bool trigger = prepared.Cue.Type == UACombatAnimationCueType.TriggerActivation;
        Vector2 start = trigger ? RevealedLifePosition(prepared.Cue.AttackingPlayer) : EntrySourcePosition(prepared.Cue);
        var color = trigger ? new Color(1f, .74f, .12f, 1f) : new Color(.35f, .86f, 1f, 1f);
        string title = prepared.Cue.AttackingPlayer.Value == localPlayerSeat ? "YOUR EVENT" : "OPPONENT'S EVENT";
        if (trigger) title = "OPPONENT'S TRIGGER";
        StartCoroutine(Popup(title, new Vector2(0, 205), color, 2.1f));
        if (proxy.Image.sprite == null)
            StartCoroutine(Popup(prepared.Cue.PresentedDefinitionId, Vector2.zero, color, 2.1f));
        yield return Animate(.3f, t =>
        {
            proxy.Rect.anchoredPosition = Vector2.Lerp(start, Vector2.zero, EaseOut(t));
            proxy.Group.alpha = t;
        });
        yield return Animate(1.5f, _ => { });
        Vector2 destination = trigger ? Vector2.zero : OutsidePosition(prepared.Cue.AttackingPlayer);
        yield return Animate(.3f, t =>
        {
            proxy.Rect.anchoredPosition = Vector2.Lerp(Vector2.zero, destination, EaseOut(t));
            proxy.Group.alpha = 1f - t;
        });
        proxy.Rect.gameObject.SetActive(false);
    }

    private IEnumerator PlayEntry(UACombatPreparedCue prepared)
    {
        Vector2 start = EntrySourcePosition(prepared.Cue);
        UACombatVisualProxy proxy = prepared.Proxies.FirstOrDefault(item =>
            string.Equals(item.Key, prepared.Cue.DestinationKey,
                StringComparison.Ordinal));
        var color = new Color(0.35f, 0.86f, 1f, 1f);
        if (proxy?.Rect == null)
        {
            StartCoroutine(Popup("PLAY!", start, color, EntryTotalDuration));
            yield return Animate(EntryTotalDuration, _ => { });
            yield break;
        }

        proxy.Group.alpha = 0f;
        CardArtBinder art = proxy.SourceImage == null
            ? null : proxy.SourceImage.GetComponent<CardArtBinder>();
        while (art != null && art.IsLoading)
            yield return null;
        if (proxy.SourceImage != null)
            proxy.Image.sprite = proxy.SourceImage.sprite;

        Vector2 destination = proxy.Rect.anchoredPosition;
        Vector3 scale = proxy.Rect.localScale;
        // A queued card may have moved when the layout rebuilt after Prepare.
        if (proxy.SourceRect != null)
        {
            destination = overlay.InverseTransformPoint(
                proxy.SourceRect.TransformPoint(proxy.SourceRect.rect.center));
            scale = DivideScale(proxy.SourceRect.lossyScale, overlay.lossyScale);
        }
        proxy.Rect.anchoredPosition = start;
        proxy.Rect.localScale = scale * 0.84f;
        proxy.Group.alpha = 0f;
        proxy.Rect.gameObject.SetActive(true);
        yield return Animate(EntryFlightDuration, t =>
        {
            float eased = EaseOut(t);
            proxy.Rect.anchoredPosition = Vector2.LerpUnclamped(start,
                destination, eased);
            proxy.Rect.localScale = Vector3.LerpUnclamped(scale * 0.84f,
                scale * 1.08f, eased);
            proxy.Group.alpha = t;
        });
        StartCoroutine(Flash(destination, color));
        yield return Animate(EntrySettleDuration, t =>
            proxy.Rect.localScale = Vector3.LerpUnclamped(scale * 1.08f,
                scale, t));
        yield return Animate(EntryHoldDuration, _ => { });
        proxy.Rect.gameObject.SetActive(false);
    }

    private Vector2 EntrySourcePosition(UACombatAnimationCue cue)
    {
        bool local = cue.AttackingPlayer.Value == localPlayerSeat;
        Transform anchor = cue.EntrySourceZone switch
        {
            CardZone.Hand => local ? playerHand : opponentHand,
            CardZone.Outside => local ? playerOutside : opponentOutside,
            CardZone.Removed => local ? playerRemoved : opponentRemoved,
            _ => null
        };
        if (anchor is RectTransform rect)
            return overlay.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
        if (anchor != null)
            return overlay.InverseTransformPoint(anchor.position);
        return new Vector2(0f, local ? overlay.rect.yMin : overlay.rect.yMax);
    }

    private IEnumerator PlayDraw(UACombatPreparedCue prepared)
    {
        UACombatVisualProxy deck = prepared.Proxies.FirstOrDefault(proxy =>
            proxy.Key == "deck-back:" + prepared.Cue.AttackingPlayer.Value);
        UACombatVisualProxy target = prepared.Proxies.FirstOrDefault(proxy =>
            string.Equals(proxy.Key, prepared.Cue.DestinationKey,
                StringComparison.Ordinal));
        var color = new Color(0.35f, 0.86f, 1f, 1f);
        if (deck?.Rect == null || target?.Rect == null)
        {
            StartCoroutine(Flash(Vector2.zero, color));
            StartCoroutine(Popup("DRAW!", Vector2.zero, color,
                DrawTotalDuration));
            yield return Animate(DrawTotalDuration, _ => { });
            yield break;
        }

        deck.Rect.gameObject.SetActive(true);
        target.Rect.gameObject.SetActive(false);
        Vector2 start = deck.Rect.anchoredPosition;
        Vector2 destination = target.Rect.anchoredPosition;
        Vector3 startScale = deck.Rect.localScale;
        Vector3 destinationScale = target.Rect.localScale;
        Sprite back = deck.Image.sprite;
        float direction = prepared.Cue.AttackingPlayer.Value == localPlayerSeat
            ? 1f : -1f;
        Vector2 lifted = start + Vector2.up * (55f * direction);

        yield return Animate(DrawLiftDuration, t =>
        {
            deck.Rect.anchoredPosition = Vector2.LerpUnclamped(
                start, lifted, EaseOut(t));
            deck.Rect.localScale = Vector3.LerpUnclamped(
                startScale, startScale * 1.12f, EaseOut(t));
        });

        // Layout can rebuild after Prepare, including while this cue is queued.
        if (target.SourceRect != null)
        {
            destination = overlay.InverseTransformPoint(
                target.SourceRect.TransformPoint(target.SourceRect.rect.center));
            destinationScale = DivideScale(target.SourceRect.lossyScale,
                overlay.lossyScale);
        }

        bool faceApplied = false;
        yield return Animate(DrawFlightDuration, t =>
        {
            Vector2 linear = Vector2.LerpUnclamped(lifted, destination,
                EaseOut(t));
            deck.Rect.anchoredPosition = linear + Vector2.up *
                (direction * Mathf.Sin(t * Mathf.PI) * 105f);
            if (prepared.Cue.RevealDestinationFace)
            {
                if (!faceApplied && t >= 0.5f)
                {
                    deck.Image.sprite = target.SourceImage != null
                        ? target.SourceImage.sprite : target.Image.sprite;
                    faceApplied = true;
                }
                float width = Mathf.Max(0.05f, Mathf.Abs(1f - 2f * t));
                deck.Rect.localScale = new Vector3(
                    startScale.x * 1.12f * width,
                    startScale.y * 1.12f,
                    startScale.z);
            }
            else
            {
                deck.Image.sprite = back;
            }
        });

        yield return Animate(DrawSettleDuration, t =>
        {
            deck.Rect.anchoredPosition = Vector2.LerpUnclamped(
                deck.Rect.anchoredPosition, destination, EaseOut(t));
            deck.Rect.localScale = Vector3.LerpUnclamped(
                startScale * 1.06f, destinationScale, EaseOut(t));
            deck.Group.alpha = 1f - Mathf.Max(0f, (t - 0.72f) / 0.28f);
        });
        deck.Rect.gameObject.SetActive(false);
    }

    private IEnumerator PlayAttack(UACombatPreparedCue prepared)
    {
        UACombatVisualProxy proxy = prepared.Proxies.FirstOrDefault();
        if (proxy?.Rect == null)
        {
            Vector2 fallbackPosition = Vector2.zero;
            StartCoroutine(Flash(fallbackPosition,
                new Color(1f, 0.82f, 0.32f, 1f)));
            StartCoroutine(Popup("ATTACK!", fallbackPosition,
                new Color(1f, 0.82f, 0.32f, 1f), AttackDuration));
            yield return Animate(AttackDuration, _ => { });
            yield break;
        }

        proxy.Rect.gameObject.SetActive(true);
        Vector2 start = proxy.Rect.anchoredPosition;
        Vector3 scale = proxy.Rect.localScale;
        Color color = proxy.Image.color;
        float direction = prepared.Cue.AttackingPlayer.Value ==
            localPlayerSeat ? 1f : -1f;
        float distance = Mathf.Clamp(overlay.rect.height * 0.15f, 90f, 190f);
        Vector2 strike = start + Vector2.up * (distance * direction);

        yield return Animate(AttackDuration * 0.58f, t =>
        {
            float eased = EaseOut(t);
            proxy.Rect.anchoredPosition = Vector2.LerpUnclamped(
                start, strike, eased);
            proxy.Rect.localScale = Vector3.LerpUnclamped(
                scale, scale * 1.08f, Mathf.Sin(t * Mathf.PI));
            proxy.Image.color = Color.Lerp(color, Color.white,
                Mathf.Sin(t * Mathf.PI) * 0.45f);
        });
        StartCoroutine(Flash(strike, new Color(1f, 0.82f, 0.32f, 1f)));
        yield return Animate(AttackDuration * 0.42f, t =>
        {
            proxy.Rect.anchoredPosition = Vector2.LerpUnclamped(
                strike, start, EaseOut(t));
            proxy.Rect.localScale = Vector3.LerpUnclamped(
                scale * 1.04f, scale, t);
            proxy.Image.color = Color.Lerp(Color.white, color, t);
        });
        proxy.Rect.gameObject.SetActive(false);
    }

    private IEnumerator PlayBlock(UACombatPreparedCue prepared)
    {
        var shieldColor = new Color(0.24f, 0.78f, 1f, 1f);
        if (prepared.Proxies.Count < 2)
        {
            Vector2 fallbackPosition = prepared.Cue.DefeatedKey != null &&
                prepared.Cue.SourceKeys.Contains(prepared.Cue.DefeatedKey)
                    ? OutsidePosition(prepared.Cue.DefeatedKey == prepared.Cue.SourceKeys[0]
                        ? prepared.Cue.AttackingPlayer : prepared.Cue.DefendingPlayer)
                    : Vector2.zero;
            StartCoroutine(Flash(fallbackPosition, shieldColor));
            StartCoroutine(Popup("BLOCK!", fallbackPosition, shieldColor,
                BlockTotalDuration));
            yield return Animate(BlockTotalDuration, _ => { });
            yield break;
        }

        UACombatVisualProxy attacker = prepared.Proxies[0];
        UACombatVisualProxy blocker = prepared.Proxies[1];
        attacker.Rect.gameObject.SetActive(true);
        blocker.Rect.gameObject.SetActive(true);
        Vector2 attackerStart = attacker.Rect.anchoredPosition;
        Vector2 blockerStart = blocker.Rect.anchoredPosition;
        Vector3 attackerScale = attacker.Rect.localScale;
        Vector3 blockerScale = blocker.Rect.localScale;
        Quaternion blockerStartRotation = blocker.Rect.rotation;
        Quaternion blockerRestedRotation = blockerStartRotation *
            Quaternion.Euler(0f, 0f, 90f);
        Color attackerColor = attacker.Image.color;
        Vector2 midpoint = (attackerStart + blockerStart) * 0.5f;
        Vector2 attackerReady = Vector2.Lerp(attackerStart, midpoint, 0.62f);
        Vector2 attackerHit = Vector2.Lerp(midpoint, attackerStart, 0.08f);
        Vector2 blockerHit = Vector2.Lerp(midpoint, blockerStart, 0.08f);

        yield return Animate(BlockChargeDuration, t =>
        {
            float eased = EaseOut(t);
            attacker.Rect.anchoredPosition = Vector2.LerpUnclamped(
                attackerStart, attackerReady, eased);
            attacker.Rect.localScale = attackerScale *
                (1f + Mathf.Sin(t * Mathf.PI) * 0.08f);
            attacker.Image.color = Color.Lerp(attackerColor, Color.white,
                Mathf.Sin(t * Mathf.PI) * 0.35f);
        });

        yield return Animate(BlockInterceptDuration, t =>
        {
            float eased = EaseOut(t);
            attacker.Rect.anchoredPosition = Vector2.LerpUnclamped(
                attackerReady, attackerHit, eased);
            blocker.Rect.anchoredPosition = Vector2.LerpUnclamped(
                blockerStart, blockerHit, eased);
            blocker.Rect.rotation = Quaternion.SlerpUnclamped(
                blockerStartRotation, blockerRestedRotation, eased);
            blocker.Rect.localScale = blockerScale *
                (1f + Mathf.Sin(t * Mathf.PI) * 0.1f);
        });

        StartCoroutine(Flash(midpoint, shieldColor));
        StartCoroutine(Popup("BLOCK!", midpoint, shieldColor,
            BlockImpactDuration + BlockResultDuration));
        yield return Animate(BlockImpactDuration, t =>
        {
            float shake = Mathf.Sin(t * Mathf.PI * 12f) * (1f - t) * 10f;
            attacker.Rect.anchoredPosition = attackerHit + Vector2.right * shake;
            blocker.Rect.anchoredPosition = blockerHit - Vector2.right * shake;
            blocker.Rect.rotation = blockerRestedRotation;
            float punch = 1f + Mathf.Sin(t * Mathf.PI) * 0.1f;
            attacker.Rect.localScale = attackerScale * punch;
            blocker.Rect.localScale = blockerScale * punch;
        });

        UACombatVisualProxy defeated = prepared.Proxies.FirstOrDefault(
            proxy => string.Equals(proxy.Key, prepared.Cue.DefeatedKey,
                StringComparison.Ordinal));
        if (defeated != null)
        {
            yield return WaitAndSyncPublicArt(defeated);
            Vector2 defeatedStart = defeated.Rect.anchoredPosition;
            float horizontal = defeatedStart.x >= midpoint.x ? 1f : -1f;
            PlayerId defeatedOwner = defeated == attacker
                ? prepared.Cue.AttackingPlayer : prepared.Cue.DefendingPlayer;
            Vector2 exit = OutsidePosition(defeatedOwner);
            Vector3 defeatedScale = defeated == attacker ? attackerScale : blockerScale;
            StartCoroutine(Flash(defeatedStart, new Color(0.82f, 0.38f, 1f, 1f)));
            yield return Animate(BlockResultDuration, t =>
            {
                float eased = EaseOut(t);
                defeated.Rect.anchoredPosition = Vector2.LerpUnclamped(
                    defeatedStart, exit, eased) + Vector2.up *
                    (Mathf.Sin(t * Mathf.PI) * 70f);
                defeated.Rect.localScale = Vector3.LerpUnclamped(
                    defeatedScale, defeatedScale * 0.42f, t);
                blocker.Rect.rotation = blockerRestedRotation;
                if (defeated != blocker)
                    defeated.Rect.localRotation = Quaternion.Euler(
                        0f, 0f, horizontal * -28f * eased);
                defeated.Group.alpha = 1f - t;
            });
        }
        else
        {
            yield return Animate(BlockResultDuration, t =>
            {
                float recoil = Mathf.Sin(t * Mathf.PI) * 24f;
                attacker.Rect.anchoredPosition = Vector2.MoveTowards(
                    attackerHit, attackerStart, recoil);
                blocker.Rect.anchoredPosition = Vector2.MoveTowards(
                    blockerHit, blockerStart, recoil);
                blocker.Rect.rotation = blockerRestedRotation;
            });
        }

        Vector2 attackerReturn = attacker.Rect.anchoredPosition;
        Vector2 blockerReturn = blocker.Rect.anchoredPosition;
        Quaternion blockerFinalRotation = blocker.SourceRect != null
            ? blocker.SourceRect.rotation : blockerRestedRotation;
        yield return Animate(BlockReturnDuration, t =>
        {
            float eased = EaseOut(t);
            if (defeated != attacker)
            {
                attacker.Rect.anchoredPosition = Vector2.LerpUnclamped(
                    attackerReturn, attackerStart, eased);
                attacker.Rect.localScale = Vector3.LerpUnclamped(
                    attacker.Rect.localScale, attackerScale, t);
            }
            if (defeated != blocker)
            {
                blocker.Rect.anchoredPosition = Vector2.LerpUnclamped(
                    blockerReturn, blockerStart, eased);
                blocker.Rect.rotation = Quaternion.SlerpUnclamped(
                    blockerRestedRotation, blockerFinalRotation, eased);
                blocker.Rect.localScale = Vector3.LerpUnclamped(
                    blocker.Rect.localScale, blockerScale, t);
            }
        });
        attacker.Rect.gameObject.SetActive(false);
        blocker.Rect.gameObject.SetActive(false);
    }

    private IEnumerator PlayLifeDamage(UACombatPreparedCue prepared)
    {
        Vector2 destination = RevealedLifePosition(
            prepared.Cue.DefendingPlayer);
        StartCoroutine(Vignette());
        StartCoroutine(Popup($"-{prepared.Cue.SourceKeys.Count} LIFE",
            destination + Vector2.up * 80f,
            new Color(1f, 0.26f, 0.32f, 1f),
            prepared.Proxies.Count == 0
                ? LifeFlipDuration + LifeMoveDuration
                : 0.42f));
        if (prepared.Proxies.Count == 0)
        {
            yield return Animate(LifeFlipDuration + LifeMoveDuration,
                _ => { });
            yield break;
        }
        for (int index = 0; index < prepared.Proxies.Count; index++)
        {
            UACombatVisualProxy proxy = prepared.Proxies[index];
            proxy.Rect.gameObject.SetActive(true);
            Vector2 start = proxy.Rect.anchoredPosition;
            Vector3 scale = proxy.Rect.localScale;
            Color color = proxy.Image.color;
            yield return Animate(LifeFlipDuration * 0.5f, t =>
            {
                proxy.Rect.anchoredPosition = Vector2.LerpUnclamped(start,
                    start + Vector2.up * 24f, EaseOut(t));
                proxy.Rect.localScale = new Vector3(
                    Mathf.Lerp(scale.x, scale.x * 0.05f, t),
                    scale.y * (1f + 0.08f * t), scale.z);
                proxy.Image.color = Color.Lerp(color, Color.white, t * 0.7f);
            });
            yield return Animate(LifeFlipDuration * 0.5f, t =>
            {
                proxy.Rect.localScale = new Vector3(
                    Mathf.Lerp(scale.x * 0.05f, scale.x, t),
                    scale.y * 1.08f, scale.z);
                proxy.Image.color = Color.Lerp(Color.white, color, t);
            });
            Vector2 target = destination + Vector2.right * (index * 14f);
            Vector2 lifted = proxy.Rect.anchoredPosition;
            yield return Animate(LifeMoveDuration, t =>
            {
                proxy.Rect.anchoredPosition = Vector2.LerpUnclamped(
                    lifted, target, EaseOut(t));
                proxy.Group.alpha = 1f - Mathf.Max(0f, (t - 0.72f) / 0.28f);
            });
            proxy.Rect.gameObject.SetActive(false);
            if (index + 1 < prepared.Proxies.Count)
                yield return new WaitForSecondsRealtime(0.08f);
        }
    }

    private static Graphic ResolveSourceGraphic(GameObject visual)
    {
        foreach (string name in new[] { "Front", "Image", "Back", "CardBack" })
        {
            Transform face = visual.transform.Find(name);
            Graphic graphic = face == null ? null : face.GetComponent<Graphic>();
            if (graphic != null && graphic.gameObject.activeInHierarchy)
                return graphic;
        }

        return visual.GetComponentsInChildren<Graphic>(true)
            .Where(graphic => graphic != null &&
                graphic.gameObject.activeInHierarchy)
            .OrderByDescending(graphic =>
                graphic is Image image && image.sprite != null)
            .FirstOrDefault();
    }

    private static Image ResolveRetirementTopImage(GameObject visual)
    {
        foreach (string name in new[] { "Front", "Image", "Back", "CardBack" })
        {
            Transform face = visual.transform.Find(name);
            Image image = face == null ? null : face.GetComponent<Image>();
            if (image != null && image.gameObject.activeInHierarchy)
                return image;
        }

        Image rootImage = visual.GetComponent<Image>();
        if (rootImage != null)
            return rootImage;
        Transform raidLayers = visual.transform.Find("RaidLayers");
        return visual.GetComponentsInChildren<Image>(true).FirstOrDefault(image =>
            image.gameObject.activeInHierarchy &&
            (raidLayers == null || !image.transform.IsChildOf(raidLayers)));
    }

    private UACombatVisualProxy CreateStackProxy(string key, GameObject visual)
    {
        if (visual == null || visual.transform is not RectTransform sourceRect)
            return null;
        Image sourceImage = ResolveRetirementTopImage(visual);
        var wrapper = new GameObject("Combat Proxy " + key,
            typeof(RectTransform), typeof(CanvasGroup));
        wrapper.transform.SetParent(overlay, false);
        RectTransform rect = wrapper.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = sourceRect.pivot;
        rect.sizeDelta = sourceRect.rect.size;
        rect.position = sourceRect.position;
        rect.rotation = sourceRect.rotation;
        rect.localScale = DivideScale(sourceRect.lossyScale, overlay.lossyScale);
        GameObject clone = Instantiate(visual, rect, false);
        clone.name = "Retirement Stack";
        Transform raidLayers = visual.transform.Find("RaidLayers");
        IReadOnlyList<(Image Source, Image Clone)> stackImages = visual
            .GetComponentsInChildren<Image>(true)
            .Zip(clone.GetComponentsInChildren<Image>(true),
                (source, copy) => (Source: source, Clone: copy))
            .Where(pair => pair.Source.gameObject.activeInHierarchy &&
                (pair.Source == sourceImage || raidLayers != null &&
                 pair.Source.transform.IsChildOf(raidLayers)))
            .ToArray();
        var cloneRect = (RectTransform)clone.transform;
        cloneRect.anchorMin = cloneRect.anchorMax = sourceRect.pivot;
        cloneRect.sizeDelta = sourceRect.rect.size;
        cloneRect.anchoredPosition3D = Vector3.zero;
        cloneRect.localRotation = Quaternion.identity;
        cloneRect.localScale = Vector3.one;
        foreach (MonoBehaviour behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
        {
            // Graphics must keep rendering; only runtime/interaction behaviour is disabled.
            if (behaviour is not Graphic)
                behaviour.enabled = false;
        }
        foreach (Graphic graphic in clone.GetComponentsInChildren<Graphic>(true))
        {
            graphic.raycastTarget = false;
            if (graphic.name == "ActionableOutline")
                graphic.enabled = false;
        }
        foreach (CanvasGroup canvasGroup in wrapper.GetComponentsInChildren<CanvasGroup>(true))
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }
        Image image = ResolveRetirementTopImage(clone);
        CanvasGroup group = wrapper.GetComponent<CanvasGroup>();
        wrapper.SetActive(false);
        liveProxies.Add(wrapper);
        return new UACombatVisualProxy(key, rect, image, group, sourceRect,
            sourceImage, stackImages);
    }

    private UACombatVisualProxy CreateProxy(string key, GameObject visual)
    {
        if (visual == null)
            return null;
        Graphic sourceGraphic = ResolveSourceGraphic(visual);
        RectTransform sourceRect = sourceGraphic?.rectTransform ??
            visual.transform as RectTransform;
        if (sourceRect == null)
            return null;

        var proxyObject = new GameObject("Combat Proxy " + key,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(CanvasGroup));
        proxyObject.transform.SetParent(overlay, false);
        RectTransform rect = proxyObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = sourceRect.pivot;
        rect.sizeDelta = sourceRect.rect.size;
        rect.position = sourceRect.TransformPoint(sourceRect.rect.center);
        rect.rotation = sourceRect.rotation;
        rect.localScale = DivideScale(sourceRect.lossyScale,
            overlay.lossyScale);
        Image imageProxy = proxyObject.GetComponent<Image>();
        if (sourceGraphic is Image sourceImage)
        {
            imageProxy.sprite = sourceImage.sprite;
            imageProxy.material = sourceImage.material;
            imageProxy.type = sourceImage.type;
            imageProxy.preserveAspect = sourceImage.preserveAspect;
            imageProxy.fillCenter = sourceImage.fillCenter;
            imageProxy.fillMethod = sourceImage.fillMethod;
            imageProxy.fillAmount = sourceImage.fillAmount;
            imageProxy.color = sourceImage.color;
        }
        else
        {
            imageProxy.color = sourceGraphic != null
                ? sourceGraphic.color
                : new Color(0.2f, 0.72f, 1f, 1f);
        }
        imageProxy.raycastTarget = false;
        CanvasGroup group = proxyObject.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        proxyObject.SetActive(false);
        liveProxies.Add(proxyObject);
        return new UACombatVisualProxy(key, rect, imageProxy, group,
            sourceRect, sourceGraphic as Image);
    }

    private UACombatVisualProxy CreateReturnFallbackProxy(string key,
        Transform anchor, Sprite deckBack)
    {
        EnsureOverlay(anchor?.gameObject);
        var proxyObject = new GameObject("Combat Proxy " + key,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(CanvasGroup));
        proxyObject.transform.SetParent(overlay, false);
        RectTransform rect = proxyObject.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(100f, 140f);
        if (anchor is RectTransform anchorRect)
        {
            rect.anchoredPosition = overlay.InverseTransformPoint(
                anchorRect.TransformPoint(anchorRect.rect.center));
            rect.localScale = DivideScale(anchorRect.lossyScale,
                overlay.lossyScale);
        }
        else if (anchor != null)
        {
            rect.anchoredPosition = overlay.InverseTransformPoint(
                anchor.position);
        }
        Image image = proxyObject.GetComponent<Image>();
        image.sprite = deckBack;
        image.color = deckBack != null
            ? Color.white : new Color(0.08f, 0.18f, 0.42f, 1f);
        image.raycastTarget = false;
        CanvasGroup group = proxyObject.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        proxyObject.SetActive(false);
        liveProxies.Add(proxyObject);
        return new UACombatVisualProxy(key, rect, image, group, null, null);
    }

    private Transform ReturnDeckAnchor(PlayerId owner) =>
        owner.Value == localPlayerSeat ? playerDeck : opponentDeck;

    private Transform ReturnSourceAnchor(PlayerId owner,
        UAReturnToDeckSourceKind sourceKind)
    {
        bool local = owner.Value == localPlayerSeat;
        return sourceKind switch
        {
            UAReturnToDeckSourceKind.Hand => local ? playerHand : opponentHand,
            UAReturnToDeckSourceKind.FrontLine => local
                ? playerFront : opponentFront,
            UAReturnToDeckSourceKind.EnergyLine => local
                ? playerEnergy : opponentEnergy,
            UAReturnToDeckSourceKind.Outside => local
                ? playerOutside : opponentOutside,
            UAReturnToDeckSourceKind.Removed => local
                ? playerRemoved : opponentRemoved,
            UAReturnToDeckSourceKind.EffectSelection =>
                returnEffectSelectionRoot,
            _ => null
        };
    }

    private void EnsureOverlay(GameObject sourceVisual = null)
    {
        if (overlay != null && !overlayUsesFallback)
            return;
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null && sourceVisual != null)
            canvas = sourceVisual.GetComponentInParent<Canvas>();
        if (canvas == null && playerRevealedLife != null)
            canvas = playerRevealedLife.GetComponentInParent<Canvas>();
        if (canvas == null && opponentRevealedLife != null)
            canvas = opponentRevealedLife.GetComponentInParent<Canvas>();
        if (overlay != null)
        {
            if (canvas != null && !IsPlaying && liveProxies.Count == 0 &&
                transients.Count == 0)
            {
                overlay.SetParent(canvas.transform, false);
                overlay.SetAsLastSibling();
                overlayUsesFallback = false;
            }
            return;
        }
        overlayUsesFallback = canvas == null;
        if (canvas == null)
        {
            canvas = FindObjectsByType<Canvas>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None)
                .Where(candidate => candidate.isRootCanvas)
                .OrderByDescending(candidate =>
                    candidate.renderMode == RenderMode.ScreenSpaceOverlay)
                .ThenByDescending(candidate => candidate.sortingOrder)
                .FirstOrDefault();
        }
        Transform parent = canvas != null ? canvas.transform : transform;
        var layer = new GameObject("Combat Animation Overlay",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        layer.transform.SetParent(parent, false);
        overlay = layer.GetComponent<RectTransform>();
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = Vector2.zero;
        overlay.offsetMax = Vector2.zero;
        overlay.SetAsLastSibling();
        Canvas overlayCanvas = layer.GetComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = short.MaxValue;
        CanvasGroup group = layer.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    private Vector2 RevealedLifePosition(PlayerId defender)
    {
        bool local = defender.Value == localPlayerSeat;
        Transform target = local ? playerRevealedLife : opponentRevealedLife;
        if (target != null)
            return overlay.InverseTransformPoint(target.position);
        float direction = local ? -1f : 1f;
        return new Vector2(-overlay.rect.width * 0.34f,
            overlay.rect.height * 0.32f * direction);
    }

    private IEnumerator Flash(Vector2 position, Color color)
    {
        GameObject item = CreateTransient("Combat Impact Flash");
        var rect = (RectTransform)item.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(38f, 38f);
        rect.anchoredPosition = position;
        rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image image = item.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        yield return Animate(0.2f, t =>
        {
            rect.localScale = Vector3.one * Mathf.Lerp(0.2f, 2.5f,
                EaseOut(t));
            Color faded = color;
            faded.a = 1f - t;
            image.color = faded;
        });
        DestroyTransient(item);
    }

    private IEnumerator Vignette()
    {
        GameObject item = CreateTransient("Combat Damage Vignette");
        var rect = (RectTransform)item.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = item.AddComponent<Image>();
        image.raycastTarget = false;
        var red = new Color(1f, 0.05f, 0.12f, 0f);
        yield return Animate(0.24f, t =>
        {
            red.a = Mathf.Sin(t * Mathf.PI) * 0.18f;
            image.color = red;
        });
        DestroyTransient(item);
    }

    private IEnumerator Popup(string value, Vector2 position, Color color,
        float duration = 0.42f)
    {
        GameObject item = CreateTransient("Combat Animation Label");
        var rect = (RectTransform)item.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(280f, 64f);
        rect.anchoredPosition = position;
        TextMeshProUGUI label = item.AddComponent<TextMeshProUGUI>();
        label.text = value;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 32f;
        label.fontStyle = FontStyles.Bold;
        label.color = color;
        label.raycastTarget = false;
        CanvasGroup group = item.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        yield return Animate(duration, t =>
        {
            rect.anchoredPosition = position + Vector2.up * (28f * t);
            float alpha = t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 0.8f;
            group.alpha = Mathf.Clamp01(alpha);
        });
        DestroyTransient(item);
    }

    private GameObject CreateTransient(string name)
    {
        EnsureOverlay();
        var item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(overlay, false);
        item.transform.SetAsLastSibling();
        transients.Add(item);
        return item;
    }

    private void DestroyTransient(GameObject item)
    {
        if (item == null)
            return;
        transients.Remove(item);
        DestroyOwned(item);
    }

    private void DestroySequence(UACombatPreparedSequence sequence)
    {
        if (sequence == null)
            return;
        foreach (UACombatVisualProxy proxy in sequence.Cues.SelectMany(
                     cue => cue.Proxies))
        {
            if (proxy?.Rect == null)
                continue;
            GameObject item = proxy.Rect.gameObject;
            liveProxies.Remove(item);
            DestroyOwned(item);
        }
    }

    private static void DestroyOwned(GameObject item)
    {
        if (item == null)
            return;
        if (Application.isPlaying)
            Destroy(item);
        else
            DestroyImmediate(item);
    }

    private static IEnumerator Animate(float duration, Action<float> update)
    {
        float start = Time.unscaledTime;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed = Time.unscaledTime - start;
            update(Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        update(1f);
    }

    private static float EaseOut(float value)
    {
        return 1f - Mathf.Pow(1f - Mathf.Clamp01(value), 3f);
    }

    private static Vector3 DivideScale(Vector3 value, Vector3 divisor)
    {
        return new Vector3(
            Mathf.Approximately(divisor.x, 0f) ? value.x : value.x / divisor.x,
            Mathf.Approximately(divisor.y, 0f) ? value.y : value.y / divisor.y,
            Mathf.Approximately(divisor.z, 0f) ? value.z : value.z / divisor.z);
    }
}
