# Windows Overlay-Safe Fullscreen Design

## Goal

Prevent the Windows Player from crashing when a system overlay such as
`Win+Shift+S` appears, while preserving the existing 1920 x 1080 fullscreen
presentation.

## Evidence

The affected build runs Direct3D 12 in exclusive fullscreen. Its crash log
records `swapchain present failed (887a0001)` followed by
`Unrecoverable D3D12 device error` when the screenshot overlay opens. Windows
records `FYP.exe` failing in `UnityPlayer.dll`, and the project currently
forces `FullScreenMode.ExclusiveFullScreen` at runtime and in Player Settings.

## Chosen approach

Use `FullScreenMode.FullScreenWindow` on Windows Player. This is borderless
fullscreen: it retains the full-display appearance and 1920 x 1080 request,
but lets Desktop Window Manager composite system overlays without an exclusive
swapchain transition.

Keep Direct3D 12 unchanged. Do not add device-loss recovery, graphics-API
fallback logic, overlay detection, or changes to gameplay/UI layout.

## Alternatives not chosen

- Force Direct3D 11: potentially avoids the D3D12 failure, but changes the
  rendering backend globally and is broader than the demonstrated cause.
- Keep exclusive fullscreen and require overlays to be disabled: leaves the
  application fragile and transfers responsibility to the user.
- Catch the crash at runtime: Unity reports an unrecoverable native graphics
  device failure, so managed gameplay code cannot reliably recover it.

## Changes

- Change `WindowsPlayerResolution.Mode` to
  `FullScreenMode.FullScreenWindow`.
- Change the Windows Player default `fullscreenMode` to the matching value.
- Update the existing editor tests to require borderless fullscreen while
  continuing to require 1920 x 1080 and no Editor/Android behavior change.
- Preserve all Union Arena rules, network state, scenes, prefabs, card data,
  remote-card-art behavior, and unrelated UI.

## Verification

Automated verification must prove that the runtime policy and Player Settings
both select `FullScreenWindow`, keep 1920 x 1080, and remain Windows-only.

A fresh Windows Player build must then be launched from `D:\FYP`. During a
running match, open and cancel `Win+Shift+S` at least three times and use
`Alt+Tab` once. Success means the Player remains alive and its Player log has
no new `swapchain present failed`, `Device failed`, or `Unrecoverable D3D12
device error` entries.

## Scope boundary

This change fixes only Windows overlay compatibility. The existing missing
EVA-1-084C Addressables test baseline and any unrelated NVIDIA/Unity issues
remain outside scope.
