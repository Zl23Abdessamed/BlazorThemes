# Tailwind CSS v4 integration

BlazorThemes updates the document root; Tailwind generates utilities at build time. The integration does not add Tailwind, Node.js, npm, or a build tool to the BlazorThemes package.
This adapter targets Tailwind CSS v4; Tailwind v3 is not supported by this integration.

## Install the adapter

Reference the BlazorThemes NuGet package as usual. On a normal `dotnet build`, its `buildTransitive` target stages the adapter at `obj/BlazorThemes/Tailwind/BlazorThemes.Tailwind.css`. You do not need to extract or copy files from the `.nupkg`.

## Configure Tailwind

Install and run Tailwind using the build tooling already chosen by your application. For the official CLI:

```bash
npm install -D tailwindcss @tailwindcss/cli
npx @tailwindcss/cli -i ./Styles/tailwind.css -o ./wwwroot/css/app.min.css --watch
```

In the Tailwind input stylesheet, import Tailwind first and then the staged adapter. For an input file at `Styles/tailwind.css`, the following relative path resolves to the generated `obj` file. Explicitly register the directories containing your Razor files; these paths are relative to the stylesheet:

```css
@import "tailwindcss";
@import "../obj/BlazorThemes/Tailwind/BlazorThemes.Tailwind.css";
@source "../Components";
```

Run a normal `dotnet build` after package restore and before starting the Tailwind CLI or watcher so the adapter is staged. Subsequent builds refresh it if the package asset changes. If your Tailwind input stylesheet is in another directory, adjust the relative `@import` path accordingly.

For applications with pages or components outside `Components`, add an `@source` directive for each directory. Tailwind scans source text at build time, so utility class names must be statically detectable; dynamically assembled class strings are not generated automatically.

The adapter exposes these utilities:

| Runtime variable | Tailwind utilities |
|---|---|
| `--bt-color-primary` | `bg-primary`, `text-primary`, `border-primary` |
| `--bt-color-secondary` | `bg-secondary`, `text-secondary`, `border-secondary` |
| `--bt-color-accent` | `bg-accent`, `text-accent`, `border-accent` |
| `--bt-color-background` | `bg-background`, `text-background` |
| `--bt-color-surface` | `bg-surface`, `text-surface` |
| `--bt-color-foreground` | `text-foreground`, `bg-foreground` |
| `--bt-color-muted` | `text-muted`, `bg-muted` |
| `--bt-color-border` | `border-border`, `text-border` |

Use the utilities in Razor markup as ordinary Tailwind classes:

```razor
<article class="border border-border bg-surface text-foreground">
    <h2 class="text-primary">Theme-aware content</h2>
    <p class="text-muted">These colors update when the theme changes.</p>
</article>
```

## Apply the theme before the stylesheet

Place the resolver script in the host document's `<head>` before the generated Tailwind stylesheet. It reads the saved theme, resolves `auto` against the operating-system preference, applies the root class and tokens, and uses the same resolver as the normal BlazorThemes engine:

```html
<script src="_content/BlazorThemes/BlazorThemesThemeResolver.js"
        data-blazor-themes-bootstrap
        data-storage-key="theme"
        data-attribute-name="data-theme"
        data-enable-system="true"
        data-enable-color-scheme="true"
        data-themes='["light","dark","auto"]'></script>
<link href="css/app.min.css" rel="stylesheet">
```

For a forced theme, add `data-forced-theme="dark"` (or another configured theme) to the script. Keep the script's storage key, attribute name, system setting, forced theme, and theme list aligned with the `ThemeOptions` passed to BlazorThemes:

```csharp
builder.Services.AddBlazorThemes(options =>
{
    options.Themes = new[] { "light", "dark", "auto" };
    options.StorageKey = "theme";
    options.AttributeName = "data-theme";
    options.EnableSystem = true;
});
```

`data-enable-color-scheme` defaults to enabled; set it to `false` when `ThemeOptions.EnableColorScheme` is false. Built-in resolved themes set a single native `color-scheme` value (`light` or `dark`); custom themes use `light dark`.

The root `dark` class follows the **resolved** color scheme: explicit `light` removes a library-owned `dark` class, explicit `dark` adds it, and `auto` follows the OS preference. The normal engine uses the same resolver and updates the class and tokens on manual changes, system changes, forced themes, scheduling, persistence restoration, and cross-tab updates. Root updates preserve unrelated and pre-existing application classes and attributes. Both bootstrap and runtime apply the `theme-<name>` root class. Tailwind's `dark:` variant is configured by the adapter to follow `.dark`, not `prefers-color-scheme`.

BlazorThemes writes the applied theme identity to `data-theme` and `data-theme-resolved` on `<html>` (`light` or `dark` for built-in themes, or the custom theme name). It also preserves `--theme-name` for compatibility; this unprefixed property is a legacy marker. The adapter uses only the `.dark` class for `dark:` utilities; it does not offer a configurable attribute-based dark selector.

Unforced `SetThemeAsync` calls apply explicit selections immediately and store the selection even when it matches the current OS preference. Use `DebouncedSetTheme` when the caller wants a delayed selection. Scheduling applies after interactive initialization when the selected preference is `auto`; disabling it restores the normal system-preferred result.

The default semantic tokens are also available to non-Tailwind consumers after the theme engine initializes.

## Blazor prerendering

The provider defers JavaScript-dependent initialization until its first interactive render, so a normal Blazor Web App can keep prerendering enabled. During static prerendering, the default provider behavior renders its loading content; the early resolver independently applies the saved or system-resolved theme before the stylesheet. When the interactive runtime attaches, the provider initializes the service and theme controls become available. A static-SSR-only page has no interactive runtime and therefore cannot provide interactive theme switching.

Use one `BlazorThemesProvider` per page. The browser-side theme engine is a singleton, and initializing another provider replaces its existing subscriptions.

Options are resolved from explicitly supplied provider parameters, provider `Options`, DI-configured `IOptions<ThemeOptions>`, then library defaults. Supplying provider `Options` replaces the DI options source, and the provider copies all arrays and schedule configuration before applying explicit parameter overrides. `RenderChildrenBeforeInitialized="true"` opts into rendering children earlier with the default state (`Theme = "light"` and an empty theme list); theme service calls can return `false` until initialization completes. Initialization failures are logged and release the loading screen so children can render with the default state. The provider detaches its event handlers on disposal but leaves the scoped service for DI to dispose.

## Custom themes

Custom themes can provide token values through the existing custom-theme dictionary:

```csharp
await ThemesService.AddCustomThemeAsync("midnight", new Dictionary<string, string>
{
    ["bt-color-primary"] = "#a78bfa",
    ["bt-color-secondary"] = "#60a5fa",
    ["bt-color-accent"] = "#22d3ee",
    ["bt-color-background"] = "#111827",
    ["bt-color-surface"] = "#1f2937",
    ["bt-color-foreground"] = "#f9fafb",
    ["bt-color-muted"] = "#9ca3af",
    ["bt-color-border"] = "#374151"
});

await ThemesService.SetThemeAsync("midnight");
```

Declared custom themes can have their token configuration updated through `AddCustomThemeAsync`; runtime-registered themes should be registered on each initialization. If a runtime theme was persisted, it is restored when its name is registered again. Custom themes update the semantic tokens but do not activate `dark:`; their color scheme is not inferred from the theme name. For styling specific to a custom theme, define a named variant in the application's Tailwind stylesheet:

```css
@custom-variant theme-midnight (&:where([data-theme="midnight"], [data-theme="midnight"] *));
```

Then use statically detectable classes such as `theme-midnight:bg-surface`. If a custom theme must be correct before first paint, define its token values in application CSS under `[data-theme="midnight"]`; values registered dynamically through `AddCustomThemeAsync` become available when the BlazorThemes engine initializes.

The resolver script is an optional static web asset for the early head setup. Applications that do not use Tailwind do not need the adapter stylesheet, npm, or a Tailwind build step.
