# Phase 4 High-Risk Regression Test Plan

## Browser-engine cases

Extend `tests/tailwind/BlazorThemesTailwind.test.mjs`:

- `explicit same-as-OS selection persists across reload and system changes`
- `explicit theme selections are applied immediately and system changes do not override them`
- `scheduling overrides auto resolution but restores the system preference when disabled`
- `late custom theme registration restores a persisted selection and updates its tokens`
- `observer notifications are deduplicated but include system preference changes`
- Add focused resolver cases for pre-existing `theme-*` class ownership and native color-scheme values.

Assertions should inspect storage, selected/resolved state, root attributes/classes/styles, observer payloads, and callbacks—not merely method return values.

## .NET provider/service cases

Create `tests/BlazorThemes.Tests` targeting `net10.0`, using xUnit and bUnit. Add a fake JS module that captures `init` options, returns configurable initialization payloads/failures, records `setTheme` arguments, and records disposal.

- Provider options test: component parameters override provider `Options`, provider `Options` replace DI options, DI options are used when provider options are absent, and nested arrays/configuration are copied.
- Provider rendering test: default loading gate remains; `RenderChildrenBeforeInitialized` renders default state before JS completes.
- Initialization failure test: import/init errors are logged, children render with default state, and `OnProviderInitialized` is not invoked; teardown disconnect/cancellation is ignored.
- Provider lifetime test: event handlers detach on provider disposal, the provider leaves the scoped service alive for remount, and the DI scope eventually disposes the module.
- Service timing test: ordinary `SetThemeAsync` sends a single theme argument and returns post-apply state; `DebouncedSetTheme` waits once in C# and sends the same one-argument interop call.

## Validation

Run `npm test --prefix tests/tailwind`, focused `dotnet test` cases, then the complete new test project and `dotnet build BlazorThemes/BlazorThemes.csproj --no-restore`. Record only completed, successful verification in phase tracking files.
