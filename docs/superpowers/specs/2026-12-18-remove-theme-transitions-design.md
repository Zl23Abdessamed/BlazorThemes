# Remove Theme Transition Effects

## Goal

Remove the library's visual transition feature as a complete vertical slice for the planned 2.0 release. Theme management remains, but visual presentation belongs to the consuming application.

## Scope

- Remove transition-only C# types, methods, extension methods, events, state, options, provider parameters/callbacks, and the animated preset.
- Keep ordinary theme selection, toggling, cycling, scheduling, forced themes, system updates, and cross-tab synchronization. Apply each theme directly while retaining existing debounce and persistence behavior.
- Remove JavaScript transition overlays, transition-specific CSS, global transition suppression, click-position handling, transition-only timers/state, exports, and cleanup.
- Remove transition claims and examples from both READMEs, the project package description, and `Summary.md`. Keep the checklist's removal requirements as historical tracking.
- Update the checklist as work is verified. Mark Phase 0 and Phase 1 complete only after their remaining inspection and .NET 10 consumer checks are completed; mark Phase 2 only after removal and its acceptance checks pass.

## Implementation boundaries

Do not alter unrelated theme behavior or create/update the separately maintained showcase website. Do not introduce a replacement animation mechanism or new dependencies. Existing configuration presets remain except for transition-specific behavior and the animated preset.

## Verification

- Restore and build the .NET 10 library and verify the generated package.
- Verify that the remaining C# interop calls match the JavaScript exports and that ordinary theme updates still route directly to theme application.
- Verify disposal no longer references transition resources.
- Search source, assets, examples, and user-facing documentation for stale transition feature references; checklist and this design record may describe the removed feature as historical context.
- Complete the outstanding Phase 0 and Phase 1 checks, including a minimal .NET 10 consumer reference, before marking those phases complete.
