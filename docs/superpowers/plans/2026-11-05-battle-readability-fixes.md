# Battle readability fixes

User-approved corrections on `new-ui` only:

- [x] Keep BP in a fixed, readable overlay within each field slot; increase row and column spacing and give the hand a separate, smaller tray.
- [x] Disable both persistent and completed-retirement Sideline/Remove Area previews for this scene. Keep counts, public definitions, click targets and deck backs intact. Other presenter configurations retain their existing preview behavior.
- [x] Give Recent phases a masked vertical ScrollRect, visible vertical scrollbar, and content that grows to fit retained phase history.
- [x] Verify new layout and presentation checks, then render rested-card/BP and long-history examples at 1920x1080 and 1280x720. Confirm other scenes and main unchanged.

Implementation uses the existing Battle authoring pass, presenter, BP badge and HUD. The screenshot exposes runtime preview and BP paths that earlier illustrative screenshots did not exercise; new checks cover those paths explicitly.

Row spacing is 175 reference pixels with wider horizontal gaps; BP remains inside the slot and is raised above card art on every value update. The hand uses a smaller tray. The Battle camera clears to the existing dark theme color so native play matches the preview.

History retains up to 64 phase transitions with a native vertical scrollbar, transparent input surface, viewport mask and content sizing. Actual PlayMode scrolling verifies overflow, scrollbar movement and absence of battle commands.

Evidence: `readability-red.xml` reproduced both initial layout/configuration failures. `readability-playmode.xml` passed 14/14, including the new count-only and scroll/history checks, BP values/colors, public-zone inspection, retirement behavior and full real Tutorial flow. `readability-verified.xml` passed all 6 final editor checks, including repeat authoring and production build invariants. Final dual-resolution examples are under `tmp/new-ui/battle-blueprint/`; they include rested cards, BP values and overflowing phase history. Preview data remains unsaved sample content.

Follow-up: both summaries now show AP and Energy on the same row directly below Hand/Deck. The original local AP component moved from the footer into the local summary; opponent Energy reads the opponent's public snapshot total. Existing bindings remain intact. `resources-row-editor.xml` passed 7/7 and `resources-row-playmode.xml` passed 3/3, covering layout/bindings, both player perspectives, scene wiring and existing status projection.
