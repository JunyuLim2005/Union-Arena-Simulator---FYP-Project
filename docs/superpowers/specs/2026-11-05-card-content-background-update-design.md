# Card Content Background Update Design

## Goal

Allow card-content checking, downloading, validation, and activation to keep
running while the Windows player is not focused, without making normal menus
or matches continue running in the background.

## Root Cause

The project has `runInBackground` disabled. Unity therefore pauses its player
loop after the window loses focus, and the card-content UnityWebRequest and
Addressables work cannot advance.

## Design

`CardContentBootstrapper` will temporarily enable
`Application.runInBackground` around each `EnsureReadyAsync` operation. It
will capture the previous value before starting and restore that value in a
`finally` block after success, failure, cancellation, or replacement by a
retry.

The scope includes manifest checking, bundle download, integrity validation,
and catalog activation. It ends when that operation returns. Waiting for
mobile-data consent and post-update gameplay do not keep background execution
enabled.

No project-wide Player setting changes are required.

## Concurrency and Failure Handling

The bootstrapper already serializes generations: a retry cancels and awaits
the prior operation before starting another. Consequently, temporary setting
ownership cannot overlap. Restoring in `finally` preserves a pre-existing
`true` value and covers exceptions and cancellation.

## Verification

Add a PlayMode regression test that holds a card-content operation open and
asserts that background execution is enabled while it is active. Complete the
operation and assert that the original value is restored. Existing card
content PlayMode tests must continue to pass.
