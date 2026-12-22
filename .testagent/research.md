# Phase 4 High-Risk Regression Test Research

## Scope and acceptance checklist

The approved Phase 4 work spans the browser theme engine/resolver and the Blazor provider/service lifecycle. No .NET test project currently exists; the library is an SDK-style .NET 10 Razor class library.

- Persist explicit same-as-OS choices across initialization and OS preference changes.
- Apply explicit JavaScript/C# selections immediately; preserve only the C# `DebouncedSetTheme` delay.
- Keep selected and resolved state separate; synchronize storage/system changes and ensure schedules override system changes until scheduling is disabled.
- Restore persisted runtime custom themes after registration; allow declared custom-theme token updates; reject built-in updates.
- Deduplicate callbacks only when the complete externally visible state is unchanged.
- Keep bootstrap/runtime theme markers aligned, preserve application-owned classes, and apply native `color-scheme` values for built-in and custom themes.
- Resolve effective options in component > provider options > DI options > library defaults order without mutating caller-owned objects.
- Keep browser initialization in first interactive render; support opt-in pre-initialization child rendering.
- Recover from initialization failure with logged, non-blocking rendering; do not invoke the success callback on failure.
- Detach provider handlers without disposing the DI-owned scoped service.
- Keep A7, A13, and D4 deferred.

## Relevant files and existing conventions

- `BlazorThemes/wwwroot/BlazorThemesJsService.js`: ES-module theme manager; Node regression coverage is in `tests/tailwind/BlazorThemesTailwind.test.mjs` using a fake DOM and fake local storage.
- `BlazorThemes/wwwroot/BlazorThemesThemeResolver.js`: shared bootstrap/runtime resolver.
- `BlazorThemes/Services/BlazorThemesService.cs`: scoped service and JS interop; options/state are ordinary mutable C# classes.
- `BlazorThemes/Services/ThemeOptions.cs`: option defaults; arrays and `ScheduleConfig` need deep copies for provider configuration.
- `BlazorThemes/Components/BlazorThemesProvider.razor`: current first-render initialization, loading gate, event subscriptions, and provider disposal.
- `BlazorThemes/BlazorThemes.csproj`: SDK-style `net10.0` library.
- `BlazorThemes.sln`: currently includes only the library.
- Existing .NET test project: none found.

## Test approach

Extend the existing Node suite for browser-engine behavior. Add a focused .NET 10 xUnit/bUnit project with a fake `IJSRuntime`/module for provider configuration, rendering, failure, service interop, and disposal assertions. Run the existing Tailwind tests, focused .NET tests, and library build.
