# Task 1 report: official card usage restriction policy

## Status

Implemented the normalized, offline card-number restriction policy and integrated
it with `DeckValidator` while preserving the existing four-copy validation and
two-argument callers.

The current official fixture covers the six restrictions recorded in
`docs/research/2026-09-16-union-arena-card-usage-restrictions.md`:

- `UA44BT/EVA-1-051`: 1
- `UA44BT/EVA-1-063`: 1
- `UA44BT/EVA-1-004`: 1
- `UA44BT/EVA-1-041`: 2
- `UA01BT/CGH-1-083`: 1
- `UA34BT/CGD-1-070`: 1

`EX08BT/SAO-2-029` is intentionally absent and therefore has the default cap
of 4 after its official restriction was lifted.

## TDD evidence

### RED

Exact required command:

```powershell
& '.\\Tools\\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Result: exit code 1 as expected. Unity compiled the new tests and failed with
the missing production API:

```text
Assets\\Tests\\EditMode\\CardUsageRestrictionPolicyTests.cs(20,23): error CS0246:
The type or namespace name 'CardUsageRestrictionPolicy' could not be found
```

The remaining missing `DeckValidator` members were hidden by the first compile
error, as expected for this test-first checkpoint.

### GREEN

Exact required command:

```powershell
& '.\\Tools\\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Result:

```text
Unity EditMode tests passed: 394
```

The generated `TestResults-EditMode.xml` reports total 394, passed 394,
failed 0, skipped 0. `git diff --check` passed for all Task 1 source/test
changes.

## Files changed

- `Assets/Script/Network/Domain/Decks/CardUsageRestrictionPolicy.cs`
  - Adds `CardUsageRestrictionPolicy` with normalized keys, default maximum 4,
    explicit bounds 0..4, duplicate-normalized-key rejection, and a defensive
    read-only copy.
  - Adds immutable `DeckRestrictionViolation`.
- `Assets/Script/Network/Domain/Decks/DeckValidator.cs`
  - Adds the optional policy parameter, restriction error and violation list.
  - Groups normalized card numbers once, retains the ordinary four-copy error,
    and records every effective-cap violation deterministically.
- `Assets/Tests/EditMode/CardUsageRestrictionPolicyTests.cs`
  - Covers the current 041 cap and the restored default 029 cap.
- `Assets/Tests/EditMode/EvaRedDeckValidationTests.cs`
  - Covers parallel printings sharing the explicit 051 restriction cap.
- Unity-generated `.meta` files for the two new scripts are included with the
  corresponding Task 1 assets.

## Self-review

- `CardNumber.Normalize` is the sole card-number normalization path, so base and
  starred parallel printings share both ordinary and official caps.
- Null policy construction at the validator boundary uses an empty policy,
  whose unmatched/default cap is 4; existing two-argument calls remain valid.
- Explicit policy values 0, 1, 2, 3, and 4 are accepted; negative and values
  above 4 are rejected, as are blank and normalized-duplicate keys.
- `RestrictionViolations` is exposed as a read-only list and the policy stores a
  defensive read-only dictionary copy.
- The production files use only BCL and MatchCore types; no Unity dependency or
  new package was introduced.
- Only Task 1 source/test assets are intended for the commit. Existing dirty
  `.plastic`, card-catalog JSON, font, Recovery, `.superpowers`, `tmp`, and
  audit files remain unstaged.

## Concerns

- The repository runner has no test-filter parameter, so the exact required
  command was used for both RED and GREEN and ran the complete MatchCore
  EditMode assembly.
- Unity also regenerated unrelated `FYP.slnx` and `TestResults-EditMode.xml`
  workspace files; they remain unstaged and are not part of this task commit.
