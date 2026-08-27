# Card Content Bootstrap Scene Cleanup Design

**Date:** 2026-08-27
**Branch:** `codex/remote-card-art`

## Background

The obsolete scene paths below no longer exist in the working tree:

- `Assets/Scenes/UA/Card Content Bootstrap.unity`
- `Assets/Scenes/UA/Card Content Bootstrap.unity.meta`

However, the old scene path remains in Build Settings, editor build-order code,
tests, and current project handoff documentation. The active replacement scene is:

`Assets/Scenes/UA/Card Content Download Bootstrap.unity`

Leaving the stale references in place makes the documented Build Settings differ
from the real project and allows build tooling or tests to target a missing scene.

## Decision

Use `Assets/Scenes/UA/Card Content Download Bootstrap.unity` as the only Card
Content bootstrap scene. Do not restore, recreate, or move the obsolete scene.

The cleanup will:

1. Remove the disabled obsolete entry from `ProjectSettings/EditorBuildSettings.asset`.
2. Change `CardContentBuildSceneOrder.CardContentBootstrapScenePath` to the active
   Download Bootstrap scene path.
3. Update current scene-builder, build-verifier, EditMode, and PlayMode tests that
   expect the obsolete path.
4. Update `Build.md`, `handoff.md`, and `online_photo.md` so current operational
   documentation identifies the active scene and records the obsolete path as
   removed.
5. Leave historical design specifications and implementation plans unchanged so
   that they remain an accurate record of earlier decisions.

## Build Settings Result

The project will continue to use its existing four enabled scenes. This cleanup
does not create, duplicate, relocate, or add any scene. It only removes the stale
disabled entry and aligns code and documentation with the already-existing active
scene.

## Component Responsibilities

- `EditorBuildSettings.asset` owns the actual ordered list of scenes included in
  Player builds.
- `CardContentBuildSceneOrder` owns the canonical Card Content bootstrap path used
  by editor automation.
- Scene builders and build verifiers consume that canonical path and must not
  carry their own contradictory scene location.
- Tests protect the four-scene build contract and ensure the missing legacy scene
  is not reintroduced.
- Current handoff documents describe the project as it exists after migration;
  historical specs and plans remain immutable audit material.

## Failure Handling

The build verification should fail clearly when the active Download Bootstrap
scene is missing, disabled, duplicated, or ordered incorrectly. It should also
fail if the obsolete Bootstrap scene path returns to Build Settings.

No runtime fallback will recreate or search for the obsolete scene. A missing
active scene is a project configuration error and must be corrected in the
Unity project before building.

## Verification

Implementation verification will cover:

1. A repository search showing no obsolete path in current code, tests, Build
   Settings, `Build.md`, `handoff.md`, or `online_photo.md`.
2. A Build Settings inspection showing exactly the existing four enabled scenes
   and no obsolete disabled Card Content entry.
3. Relevant Card Content scene-order and scene-builder EditMode tests.
4. UA Network scene-builder and build-verifier EditMode tests.
5. The relevant bootstrap PlayMode test, when supported by the available Unity
   test runner environment.

## Out of Scope

- Moving `Assets/Scenes/UA/Card Content Download Bootstrap.unity`.
- Creating an additional scene.
- Rewriting historical files under `docs/superpowers/specs` or
  `docs/superpowers/plans`.
- Changing Zone Tile placement or removing Legacy Zone Components; those are
  separate architecture changes and require their own approved design scope.
