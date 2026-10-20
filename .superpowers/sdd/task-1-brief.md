### Task 1: Import and Verify the CC0 Audio Assets

**Files:**
- Create: `Assets/Audio/UA/Battle/Slow Stride Loop.ogg`
- Create: `Assets/Audio/UA/SFX/draw.wav`
- Create: `Assets/Audio/UA/SFX/playcard.wav`
- Create: `Assets/Audio/UA/THIRD_PARTY_AUDIO.md`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`

**Interfaces:**
- Consumes: official files at `https://opengameart.org/sites/default/files/Slow%20Stride%20Loop_0.ogg` and `https://opengameart.org/sites/default/files/Cardsounds.zip`.
- Produces: Unity assets at the three exact paths above for the scene-wiring task.

- [ ] **Step 1: Add a failing editor test for exact audio assets and import modes**

Add this test to `UANetworkSceneBuilderTests`:

```csharp
[Test]
public void BattleAudioAssetsUseRuntimeAppropriateImportModes()
{
    const string bgmPath =
        "Assets/Audio/UA/Battle/Slow Stride Loop.ogg";
    const string drawPath = "Assets/Audio/UA/SFX/draw.wav";
    const string playPath = "Assets/Audio/UA/SFX/playcard.wav";

    Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(bgmPath), Is.Not.Null);
    Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(drawPath), Is.Not.Null);
    Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(playPath), Is.Not.Null);

    var bgmImporter = (AudioImporter)AssetImporter.GetAtPath(bgmPath);
    Assert.That(bgmImporter.defaultSampleSettings.loadType,
        Is.EqualTo(AudioClipLoadType.Streaming));
    foreach (string path in new[] { drawPath, playPath })
    {
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        Assert.That(importer.defaultSampleSettings.loadType,
            Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
    }
}
```

- [ ] **Step 2: Run the EditMode test and verify the red state**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: `BattleAudioAssetsUseRuntimeAppropriateImportModes` fails because the three audio assets are absent.

- [ ] **Step 3: Download and place only the selected files**

Download the OGG from the exact official URL. Download `Cardsounds.zip`, extract only `cockatrice/draw.wav` and `cockatrice/playcard.wav`, and place them at the exact asset paths. Do not import the other eight sounds from the archive.

Create `THIRD_PARTY_AUDIO.md` with this exact content:

```markdown
# Third-party UA audio

Retrieved 2026-10-15.

## Slow Stride Loop

- File: `Battle/Slow Stride Loop.ogg`
- Author: isaiah658
- Source: https://opengameart.org/content/slow-stride
- Direct file: https://opengameart.org/sites/default/files/Slow%20Stride%20Loop_0.ogg
- License: CC0 1.0 — https://creativecommons.org/publicdomain/zero/1.0/

## Card Game sounds

- Files: `SFX/draw.wav`, `SFX/playcard.wav`
- Author: HaelDB
- Source: https://opengameart.org/content/card-game-sounds
- Archive: https://opengameart.org/sites/default/files/Cardsounds.zip
- Original archive paths: `cockatrice/draw.wav`, `cockatrice/playcard.wav`
- License: CC0 1.0 — https://creativecommons.org/publicdomain/zero/1.0/
```

- [ ] **Step 4: Apply deterministic Unity import settings**

In the Unity editor, set `Slow Stride Loop.ogg` to `Load Type = Streaming`. Set both WAV files to `Load Type = Decompress On Load`. Leave compression format and sample rate at Unity defaults; do not normalize, trim, or transcode the source files.

- [ ] **Step 5: Run the editor test and verify green**

Run the same EditMode command. Expected: `BattleAudioAssetsUseRuntimeAppropriateImportModes` passes and no existing editor test regresses.

- [ ] **Step 6: Commit the imported assets and provenance**

```powershell
git add -- 'Assets/Audio/UA' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs'
git commit -m "assets: add UA battle audio"
```

---

