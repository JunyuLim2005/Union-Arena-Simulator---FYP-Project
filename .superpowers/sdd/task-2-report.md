# Task 2 Report: Card Content catalog runtime ownership

## Status

Implemented and verified in `33374435e331648d08230a20eff29fd06ef9c818`
(`fix: keep activated card catalog after bootstrap scene`). The commit contains
only the two files permitted by the Task 2 brief; this report remains
uncommitted as required.

## Implementation

- `CardContentBootstrapper.CreateRuntimeCoordinator()` now borrows
  `CardContentRuntimeOwner.GetOrCreate().Coordinator`.
- Runtime Bootstrapper destruction no longer disposes the owner-owned
  Addressables backend.
- `ConfigureForTests` now accepts `ownedBackendForTests` and records it as
  `ownedBackend`; `OnDestroy` disposes that explicit test-owned backend once,
  then clears the reference.
- Added a PlayMode behavior test that proves the Bootstrapper receives the
  owner coordinator, destroying the Bootstrapper leaves the backend alive,
  and destroying the owner disposes it exactly once.

No UI component, view, presenter, scene, scene meta, ProjectSettings,
Addressables group, or `D:\\FYP\\Cards` content was changed or staged.

## TDD evidence (Unity 6000.3.9f1)

### RED

The new `Destroying_bootstrapper_keeps_runtime_owner_backend_alive` PlayMode
test was added before production code. It failed at the expected identity
assertion: Bootstrapper's old runtime factory returned a different
`CardContentCoordinator` than the owner. The result is recorded in
`TestResults-BootstrapOwnership-Red.xml`.

Because that expected assertion occurs before its teardown, the failed test
temporarily left its owner singleton alive; the fixture's two subsequent owner
tests then also observed that singleton and failed. This is a consequence of
the deliberate RED failure, not a production failure. After the minimal
implementation, all three fixture tests passed.

### GREEN / regression

All commands used `-batchmode -nographics` and intentionally omitted `-quit`.

| Suite | Result |
| --- | --- |
| `FYP.CardContent.Tests.PlayMode.CardContentRuntimeOwnerTests` | 3/3 passed (`TestResults-BootstrapOwnership-Green.xml`) |
| `FYP.CardContent.Tests.EditMode.CardContentCoordinatorTests` | 32/32 passed |
| `FYP.CardContent.Tests.EditMode.CardContentBootstrapperTests` | 5/5 passed, including the overlap assertion that the injected backend is disposed exactly once |
| Owner suite after Bootstrapper regression | 3/3 passed (`TestResults-CatalogOwner-AfterBootstrap.xml`) |

## Self-review

- `git diff --check` passed for both implementation files.
- The runtime factory creates no backend, paths, storage, stores, or coordinator;
  ownership resides exclusively in `CardContentRuntimeOwner`.
- The only destruction path for the Bootstrapper-owned backend is the explicit
  test injection seam, which clears the field after disposal to preserve
  exactly-once behavior when Unity invokes `OnDestroy` more than once.

## Concerns

Only the focused owner, coordinator, and Bootstrapper suites were run; the
full project test matrix was not requested or run. The Unity test-result XML
and log artifacts are intentionally left uncommitted.

## Independent review

A read-only review of `5f4180c2..33374435` found no Critical, Important, or
Minor findings. It confirmed that the diff scope is exactly the two Task 2
files and that the factory/explicit-test-ownership destruction paths match the
brief.
