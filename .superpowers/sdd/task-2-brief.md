### Task 2: Wire the six real visible zone components

**Files:**
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity`

**Interfaces:**
- Consumes: Task 1 presenter fields.
- Produces: exact references from presenter fields to all six visible tile RectTransforms.

- [ ] **Step 1: Add failing exact-reference assertions**

In `BattleZoneTilesMatchReferenceUiAtAuthoredPlayerPositions`, assert:

```csharp
Assert.That(presenterState.FindProperty("playerDeck").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(player, "deckCountText")));
Assert.That(presenterState.FindProperty("playerOutside").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(player, "graveyardButton")));
Assert.That(presenterState.FindProperty("playerRemoved").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(player, "removeAreaButton")));
Assert.That(presenterState.FindProperty("opponentDeck").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(opponent, "deckCountText")));
Assert.That(presenterState.FindProperty("opponentOutside").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(opponent, "graveyardButton")));
Assert.That(presenterState.FindProperty("opponentRemoved").objectReferenceValue,
    Is.EqualTo(GetZoneTileRect(opponent, "removeAreaButton")));
```

Extend build-verifier required presenter fields with `playerDeck` and `opponentDeck`.

- [ ] **Step 2: Run focused builder test and verify RED**

Record SHA-256 for all four enabled Scenes and `EditorBuildSettings.asset`. Run the focused builder test to `TestResults-ZoneComponentWiring-Red.xml`. Expected: stale opponent Outside/Removed roots and unwired Deck roots. Restore test-generated state to the recorded baseline before implementation.

- [ ] **Step 3: Bind existing tile variables, not positions**

At the end of `EnsureAuthoritativeZonePanels`, add:

```csharp
SetSerializedReference(presenter, "playerDeck", localDeckRect);
SetSerializedReference(presenter, "playerOutside", localGraveyardRect);
SetSerializedReference(presenter, "playerRemoved", localRemovedRect);
SetSerializedReference(presenter, "opponentDeck", opponentDeckRect);
SetSerializedReference(presenter, "opponentOutside", opponentGraveyardRect);
SetSerializedReference(presenter, "opponentRemoved", opponentRemovedRect);
```

Run `EnsureBattlePassBlockButton` once against the worktree to serialize only these references. Do not invoke Card Content Scene builders. Reject positional, font, or unrelated Scene YAML changes.

- [ ] **Step 4: Verify idempotency and exact wiring**

Run the builder a second time and confirm no additional diff. Run the focused scene-builder test and all `UANetworkBuildVerifierTests` to `TestResults-ZoneComponentWiring-Green.xml`. Expected: pass; other Scene and Build Settings hashes remain unchanged.

- [ ] **Step 5: Commit Task 2**

```powershell
git add -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' `
  'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' `
  'Assets/Script/Editor/UANetworkBuildVerifier.cs' `
  'Assets/Scenes/UA/UA Battle Zone.unity'
git commit -m 'fix: wire card previews to visible zone tiles'
```

---

