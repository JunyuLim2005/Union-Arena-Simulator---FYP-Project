# Task 4 report: Send and authorize different Host and Client decks

## Scope

- Deck room messages carry protocol version, deck summary, and exactly 50 full CardIds through the existing bounded channel.
- Strict parsing rejects wrong counts, blank/null/overlong IDs, non-string arrays, non-array values, wrong Deck direction/version, extra/missing members, invalid JSON syntax, and oversized payloads.
- Host accepts the Client deck through an injected validation factory, checks the returned deck against the submitted IDs and summary, and keeps rejected decks out of Ready.
- Host state is assigned once only after both decks are accepted and both players are Ready, before Start delivery or scene loading. Each player uses their own deck.
- Pre-initialization disconnect clears remote acceptance/Ready and releases the Client seat. Existing token-based gameplay recovery remains covered.
- Room/coordinator status literals use English sentence case.
- The public two-argument room constructor remains compatible and fails closed for remote validation. The new public factory overload is the Task 5 integration seam.

## RED evidence

All controller runs used the exact escalated command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

1. `Logs\UnityTests-PlayMode-20260921T160601097Z.log`: compilation failed for the expected missing Task 4 APIs plus two unintended test-only Newtonsoft reference errors. The test helper was corrected without changing production code.
2. `Logs\UnityTests-PlayMode-20260921T160820885Z.log`: clean expected RED. Only missing three-argument Deck, CardIds, five-argument UANetworkRoomSession, and InitializeHostState APIs remained. Production implementation began only after controller confirmation of this run.

The executable tests cover full-ID round trips, 49/51 counts, blank/null/129-character IDs (128 accepted), malformed arrays, version/direction rejection, distinct deck state construction and timing, null/throwing validators, disconnect/reset/fresh-client behavior, and assign-once/pre-initialization gameplay rejection. Existing exact-shape and payload-limit cases remain active.

## Integration debugging evidence

`Logs\UnityTests-PlayMode-20260921T161333380Z.log`: 381 total, 377 passed, 4 failed. All four failures were full-match LAN acceptance tests at the Client queued-message assertion in `FlushConcurrentJoinMessages`.

Root cause: their scripted gameplay fixtures intentionally contain 30 cards. Sending those full IDs now correctly fails the 50-card codec check; the production service catches the serialization rejection, so no Client Deck message is queued. The fake-room tests already used 50 cards and passed.

With controller approval, only the full-match handshake fixture was padded to a canonical 50-ID deck using existing catalog IDs. Its prebuilt 30-card gameplay state, seed-dependent indices, and gameplay assertions were preserved through the existing injected state factory. No production validation was weakened.

## GREEN evidence

`Logs\UnityTests-PlayMode-20260921T161651104Z.log`: exact escalated Networking PlayMode command succeeded with `Unity PlayMode tests passed: 381`.

`TestResults-PlayMode.xml`: 381 total, 381 passed, 0 failed, 0 skipped; start `2026-09-21 16:17:24Z`, end `2026-09-21 16:17:39Z`.

`git diff --check` passed for all six Task 4 production/test files.

## Files committed

Commit: `b2becae48a43f49ac5e6923065cef07b3f050fc0` — `feat: authorize separate LAN decks`.

- `Assets/Script/Network/Transport/UANetworkRoomSession.cs`
- `Assets/Script/Network/Transport/UANetworkCoordinator.cs`
- `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
- `Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs`
- `Assets/Tests/PlayMode/UAReconnectTests.cs`
- `Assets/Tests/PlayMode/UALanFullMatchAcceptanceTests.cs`

The last two files were mechanically migrated for the new constructor/protocol/English statuses with controller authorization. This report and unrelated dirty/generated files remain unstaged.

## Self-review and concerns

- Retained strict message shapes and reconnect authorization; the shared lexical reader accepts string arrays, while per-message shape checks still reject arrays on other message kinds.
- Factory exceptions, null output, summary mismatch, and changed IDs reject remote acceptance without shutting down the room.
- Start delivery/scene retries reuse the assigned state and cannot replace decks after state initialization.
- Task 5 must inject the real database/restriction validator; the compatibility constructor intentionally cannot authorize a remote deck.
- If a peer disconnects after state initialization but before a successful Start/scene transition, recreating the room is required: state assignment is permanent, decks are locked, and gameplay recovery remains token-based. Normal pre-initialization lobby replacement and established gameplay recovery are covered and passing.
