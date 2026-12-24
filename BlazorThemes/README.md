# BlazorThemes

Theme management for Blazor on .NET 10: light, dark and system themes, custom themes, scheduling, persistence, cross-tab sync and an optional Tailwind CSS v4 adapter.

> **Upgrading from 1.x?** 2.0 contains breaking changes. Read the [migration guide](https://github.com/Zl23Abdessamed/BlazorThemes/blob/main/docs/migrations/1.x-to-2.0.md) first.

## Contents

- [Requirements](#requirements)
- [Quick start](#quick-start)
- [Render modes and prerendering](#render-modes-and-prerendering)
- [Using themes](#using-themes)
- [Configuration](#configuration)
- [Styling](#styling)
- [Preventing a flash of the wrong theme](#preventing-a-flash-of-the-wrong-theme)
- [Custom themes](#custom-themes)
- [Forced themes](#forced-themes)
- [Scheduling](#scheduling)
- [Tailwind CSS v4](#tailwind-css-v4)
- [API reference](#api-reference)
- [Troubleshooting](#troubleshooting)

## Requirements

- .NET 10
- An interactive Blazor render mode (Server, WebAssembly or Auto) or a standalone Blazor WebAssembly app

Static server-side rendering (SSR) alone cannot switch themes. See [Render modes and prerendering](#render-modes-and-prerendering).

## Quick start

### 1. Install

```bash
dotnet add package BlazorThemes
```

### 2. Register the service

```csharp
using BlazorThemes.Extensions;

builder.Services.AddBlazorThemes();
```

The defaults are the themes `light`, `dark` and `auto`, where `auto` follows the operating system.

With WebAssembly or Auto render modes, register it in **both** the server and the `.Client` project's `Program.cs`. The server needs it for prerendering.

### 3. Add namespaces to `_Imports.razor`

```razor
@using BlazorThemes.Components
@using BlazorThemes.Services
```

### 4. Set a render mode in `App.razor`

```razor
<!DOCTYPE html>
<html lang="en">

<head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <base href="/" />
    <ResourcePreloader />

    <!-- Optional: applies the saved theme before first paint -->
    <script src="@Assets["_content/BlazorThemes/BlazorThemesThemeResolver.js"]"
            data-blazor-themes-bootstrap
            data-themes='["light","dark","auto"]'></script>

    <link rel="stylesheet" href="@Assets["app.css"]" />
    <link rel="stylesheet" href="@Assets["YourApp.styles.css"]" />
    <ImportMap />
    <link rel="icon" type="image/png" href="favicon.png" />
    <link rel="stylesheet" href="@Assets["css/tailwind.css"]" /> <!-- only if you use Tailwind -->
    <HeadOutlet @rendermode="InteractiveServer" />
</head>

<body>
    <Routes @rendermode="InteractiveServer" />
    <ReconnectModal />
    <script src="@Assets["_framework/blazor.web.js"]"></script>
</body>

</html>
```

The important line is `<Routes @rendermode="InteractiveServer" />`. Replace `YourApp` with your assembly name. BlazorThemes does not need a render mode on `HeadOutlet`.

Your server `Program.cs` must also enable that render mode (the standard template already does):

```csharp
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// ...

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
```

### 5. Add the provider in `Routes.razor`

```razor
<BlazorThemesProvider>
    <Router AppAssembly="typeof(Program).Assembly">
        <Found Context="routeData">
            <RouteView RouteData="routeData" DefaultLayout="typeof(Layout.MainLayout)" />
            <FocusOnNavigate RouteData="routeData" Selector="h1" />
        </Found>
    </Router>
</BlazorThemesProvider>
```

Use **one** provider per page. The browser-side theme engine is a singleton.

### 6. Switch themes

```razor
@inject BlazorThemesService Themes

<button @onclick='() => Themes.SetThemeAsync("light")'>Light</button>
<button @onclick='() => Themes.SetThemeAsync("dark")'>Dark</button>
<button @onclick='() => Themes.SetThemeAsync("auto")'>System</button>
```

## Render modes and prerendering

### Where to put the provider

The provider must be **inside an interactive render tree**.

| Your setup | Where the provider goes |
|---|---|
| Global interactivity (`Routes` has `@rendermode`) | Around `Router` in `Routes.razor`, or in `MainLayout.razor` |
| Per-page interactivity | Inside an interactive component (see below) |
| Standalone WebAssembly | Around `Router` in `App.razor` |
| Static SSR only | Theme switching is not available |

Do **not** wrap `<Routes @rendermode="..." />` in `App.razor` with the provider. `App.razor` is static, so the provider would never initialize.

### Per-page interactivity

A static layout cannot host a working provider, and you cannot write `<BlazorThemesProvider @rendermode="...">` around content: Blazor cannot pass child content across a render mode boundary. Put the provider inside your own component instead:

```razor
@* ThemeSwitcher.razor *@
@inject BlazorThemesService Themes

<BlazorThemesProvider>
    <button @onclick="Themes.ToggleThemeAsync">Toggle theme</button>
</BlazorThemesProvider>
```

```razor
@* MainLayout.razor *@
<ThemeSwitcher @rendermode="InteractiveServer" />
```

With per-page interactivity, Blazor's enhanced navigation can reset attributes on `<html>` and drop the applied theme. If you see that, disable enhanced navigation with `<body data-enhance-nav="false">`.

### What happens during prerendering

Prerendering can stay **enabled**. You do not need `prerender: false`.

1. **Prerender (on the server).** There is no browser, so no JavaScript runs. `State` holds placeholders: `Theme` is `light` and `Themes` is empty. The provider renders your content.
2. **First paint.** The optional [resolver script](#preventing-a-flash-of-the-wrong-theme) applies the saved or system theme.
3. **Interactive.** The provider initializes the service after its first interactive render, then re-renders.

Rules that follow from this:

- Theme operations return `false` (or do nothing) until initialization finishes.
- Don't call `InitializeAsync` yourself from `OnInitializedAsync`. The provider handles it.
- Don't branch on `ResolvedTheme` for anything that must be right on first paint. The server does not know the user's theme. Use CSS.
- To run code once themes are ready, use `OnProviderInitialized` or the service's `OnInitialized` event.

If you would rather hide content until the theme is ready:

```razor
<BlazorThemesProvider RenderChildrenBeforeInitialized="false">
    <LoadingContent>
        <p>Loading…</p>
    </LoadingContent>
    <ChildContent>
        <Router AppAssembly="typeof(Program).Assembly">...</Router>
    </ChildContent>
</BlazorThemesProvider>
```

The default is `true`. With `false`, the prerendered HTML contains only the loading content, which hurts perceived speed and SEO. Purely static pages are never gated. If initialization fails, the error is logged and the content is shown anyway.

## Using themes

### Selected and resolved theme

- `Theme` is what the user selected, for example `auto`.
- `ResolvedTheme` is what is actually applied, for example `dark`.

With no saved choice, the selection is `auto` if it is in `Themes`, otherwise the first theme in the list. If `EnableSystem` is `false`, `auto` resolves to `light`.

### Reading state and reacting to changes

The simplest way is the cascading `ThemeState`, which updates automatically:

```razor
<p>Selected: @ThemeState?.Theme, applied: @ThemeState?.ResolvedTheme</p>

@code {
    [CascadingParameter(Name = "ThemeState")]
    public ThemeState? ThemeState { get; set; }
}
```

You can also subscribe to the service. `OnThemeChanged` is not raised for the initial state, so handle `OnInitialized` too:

```razor
@inject BlazorThemesService Themes
@implements IDisposable

<p>@Themes.ResolvedTheme</p>

@code {
    protected override void OnInitialized()
    {
        Themes.OnThemeChanged += HandleChanged;
        Themes.OnInitialized += Refresh;
    }

    private void HandleChanged(ThemeState state) => Refresh();

    private void Refresh() => _ = InvokeAsync(StateHasChanged);

    public void Dispose()
    {
        Themes.OnThemeChanged -= HandleChanged;
        Themes.OnInitialized -= Refresh;
    }
}
```

The provider also offers the callbacks `OnThemeChanged`, `OnSystemThemeChanged` and `OnProviderInitialized`.

### Persistence and cross-tab sync

- A call to `SetThemeAsync` applies immediately and saves the selection in `localStorage` (key `theme` by default), even if it matches the system theme.
- Other open tabs of the same site update automatically.
- If storage is unavailable, switching still works but is not remembered.
- Forced themes, schedule changes and custom theme registrations made at runtime are **not** persisted.

## Configuration

```csharp
builder.Services.AddBlazorThemes(options =>
{
    options.Themes = new[] { "light", "dark", "auto" };
    options.StorageKey = "my-app-theme";
    options.EnableSystem = true;
});
```

| Option | Type | Default | Description |
|---|---|---|---|
| `Themes` | `string[]` | `light`, `dark`, `auto` | Available themes |
| `CustomThemes` | `string[]` | empty | Custom theme names, added to `Themes` |
| `StorageKey` | `string` | `theme` | `localStorage` key |
| `AttributeName` | `string` | `data-theme` | Attribute set on `<html>` |
| `EnableSystem` | `bool` | `true` | Follow the operating system for `auto` |
| `EnableColorScheme` | `bool` | `true` | Set the CSS `color-scheme` and its meta tag |
| `ForcedTheme` | `string?` | `null` | Theme that overrides the user's choice |
| `Nonce` | `string?` | `null` | CSP nonce for custom theme `<style>` elements |
| `DebounceDelay` | `int` | `150` | Milliseconds, for debounced calls and browser events |
| `EnableScheduling` | `bool` | `false` | Time-based switching |
| `ScheduleConfig` | `ThemeScheduleConfig?` | `null` | Start times. `06:00` and `18:00` are used if unset |

### From `appsettings.json`

```csharp
builder.Services.AddBlazorThemes(builder.Configuration); // section "ThemeOptions"
```

```json
{
  "ThemeOptions": {
    "Themes": [ "light", "dark", "auto" ],
    "StorageKey": "my-app-theme"
  }
}
```

For WebAssembly, the client needs its own configuration under `wwwroot`.

### Presets

```csharp
builder.Services.AddBlazorThemes(ThemePreset.Enhanced);
```

| Preset | Result |
|---|---|
| `Basic` | `light` and `dark` only. No `auto`, so first-time visitors get `light` |
| `Enhanced` | `light`, `dark`, `auto` |
| `Scheduled` | `Enhanced` with scheduling on (06:00 and 18:00) |
| `MultiTheme` | Adds `sepia` and `high-contrast`. You must supply their CSS |

`AddBlazorThemes` also accepts a `ThemeOptions` instance, or an options delegate plus a schedule delegate.

### Provider parameters

`Options`, `ChildContent`, `LoadingContent`, `RenderChildrenBeforeInitialized`, `OnThemeChanged`, `OnSystemThemeChanged`, `OnProviderInitialized`, `EnableScheduling`, `LightStartTime`, `DarkStartTime`, `DebounceDelay`.

Explicit parameters such as `EnableScheduling` override `Options`, which replaces the options registered in DI, which replace the library defaults. Options are read once, at initialization.

## Styling

On `<html>`, BlazorThemes sets:

- `data-theme` and `data-theme-resolved`, both with the applied theme name (never `auto`)
- the class `theme-<name>`, plus `dark` when the applied theme is `dark`
- the `--bt-color-*` variables below, and the legacy `--theme-name`

Classes and attributes added by your application are preserved.

| Variable | Light | Dark |
|---|---|---|
| `--bt-color-primary` | `#2563eb` | `#60a5fa` |
| `--bt-color-secondary` | `#7c3aed` | `#a78bfa` |
| `--bt-color-accent` | `#0891b2` | `#22d3ee` |
| `--bt-color-background` | `#ffffff` | `#0f172a` |
| `--bt-color-surface` | `#f8fafc` | `#1e293b` |
| `--bt-color-foreground` | `#0f172a` | `#f8fafc` |
| `--bt-color-muted` | `#64748b` | `#94a3b8` |
| `--bt-color-border` | `#e2e8f0` | `#334155` |

```css
body {
    background: var(--bt-color-background);
    color: var(--bt-color-foreground);
}

[data-theme="dark"] .logo {
    filter: invert(1);
}
```

The built-in `light` and `dark` variables are set inline on `<html>`. To override them from a stylesheet, you need `!important`:

```css
[data-theme="dark"] {
    --bt-color-primary: #f472b6 !important;
}
```

## Preventing a flash of the wrong theme

Without help, the theme is applied only after Blazor becomes interactive. Add the resolver script to `<head>`, **before your stylesheets**:

```razor
<script src="@Assets["_content/BlazorThemes/BlazorThemesThemeResolver.js"]"
        data-blazor-themes-bootstrap
        data-storage-key="theme"
        data-attribute-name="data-theme"
        data-enable-system="true"
        data-enable-color-scheme="true"
        data-themes='["light","dark","auto"]'></script>
```

In standalone WebAssembly, put it in `wwwroot/index.html` with a plain `src="_content/BlazorThemes/BlazorThemesThemeResolver.js"`.

The script cannot read your C# options, so **keep these attributes in sync** with them. Include custom theme names in `data-themes`, and add `data-forced-theme="dark"` if you force a theme.

It does not know about schedules or runtime-registered theme values, so those apply after startup.

## Custom themes

Declare the name so a saved choice survives a reload:

```csharp
builder.Services.AddBlazorThemes(options =>
{
    options.CustomThemes = new[] { "midnight" };
});
```

Then define its values. **Option A, CSS (recommended, works before first paint):**

```css
[data-theme="midnight"] {
    --bt-color-background: #020617;
    --bt-color-foreground: #e2e8f0;
    --bt-color-primary: #a78bfa;
}
```

**Option B, at runtime**, for example from `Routes.razor`:

```razor
@inject BlazorThemesService Themes

<BlazorThemesProvider OnProviderInitialized="RegisterThemes">
    ...
</BlazorThemesProvider>

@code {
    private async Task RegisterThemes()
    {
        await Themes.AddCustomThemeAsync("midnight", new()
        {
            ["bt-color-background"] = "#020617",
            ["bt-color-foreground"] = "#e2e8f0",
            ["bt-color-primary"] = "#a78bfa",
            ["card-radius"] = "12px" // becomes --card-radius
        });
    }
}
```

- Keys become CSS custom properties. Only `bt-color-*` keys feed the built-in tokens and Tailwind utilities.
- Calling it again for a custom theme updates its values. It returns `false` for a built-in theme name.
- Values are inserted into CSS as written, so never pass untrusted input. Use simple names (letters, digits, hyphens).
- Custom themes do not add the `dark` class. Their `color-scheme` is `light dark`.

## Forced themes

A forced theme overrides the user's choice without erasing it.

```csharp
await Themes.ForceThemeAsync("dark");
await Themes.ClearForcedThemeAsync();
```

While a theme is forced, `SetThemeAsync` returns `true` but changes and saves nothing. Disable your theme buttons when `Themes.ForcedTheme` is not null. The theme you force must be in the available list.

## Scheduling

```csharp
await Themes.SetScheduleAsync("07:00", "19:30"); // light start, dark start
await Themes.EnableSchedulingAsync(true);
await Themes.SetThemeAsync("auto");
```

- Applies only while the selected theme is `auto` and no theme is forced.
- Times use `H:mm` or `HH:mm` and are checked every minute. After switching to `auto`, the scheduled theme can take up to a minute to apply.
- The **browser's** local time is used. `Timezone` is stored but not applied.
- `GetScheduledThemeAt` and `GetTimeUntilNextScheduledChange` run in .NET. With Interactive Server, the latter uses the **server's** clock.

## Tailwind CSS v4

The adapter is optional and Tailwind v3 is not supported. BlazorThemes does not install Tailwind or Node.js.

1. Run `dotnet build` once. The package copies the adapter to `obj/BlazorThemes/Tailwind/BlazorThemes.Tailwind.css`. Don't extract or copy anything yourself.
2. Install Tailwind:

   ```bash
   npm install -D tailwindcss @tailwindcss/cli
   ```

3. Create `Styles/tailwind.css`:

   ```css
   @import "tailwindcss";
   @import "../obj/BlazorThemes/Tailwind/BlazorThemes.Tailwind.css";
   @source "../Components";
   ```

4. Compile, and link the output in `App.razor`:

   ```bash
   npx @tailwindcss/cli -i ./Styles/tailwind.css -o ./wwwroot/css/tailwind.css --watch
   ```

You get the colors `primary`, `secondary`, `accent`, `background`, `surface`, `foreground`, `muted` and `border` for utilities such as `bg-surface`, `text-foreground` and `border-border`.

```razor
<article class="border border-border bg-surface text-foreground">
    <h2 class="text-primary">Theme-aware content</h2>
</article>
```

`dark:` follows the applied theme (the `.dark` class), not the OS setting. Add an `@source` line for every other folder with Tailwind classes, including a `.Client` project. Class names must appear complete in source, not built from string pieces.

For a custom theme variant:

```css
@custom-variant theme-midnight (&:where([data-theme="midnight"], [data-theme="midnight"] *));
```

More detail: [Tailwind integration guide](https://github.com/Zl23Abdessamed/BlazorThemes/blob/main/BlazorThemes/Tailwind/README.md).

## API reference

### `BlazorThemesService`

| Method | Description |
|---|---|
| `SetThemeAsync(name)` | Apply and save a theme. Returns `false` if not ready or unknown |
| `SetLightThemeAsync()`, `SetDarkThemeAsync()`, `EnableAutoThemeAsync()` | Shortcuts (extension methods) |
| `SetSystemThemeAsync()` | Select `auto` |
| `ToggleThemeAsync()` | Switch between `light` and `dark` |
| `CycleThemeAsync()` | Next theme, skipping `auto` |
| `DebouncedSetTheme(name, delayMs?)` | Delayed selection; the last call wins |
| `DebouncedToggleTheme(delayMs?)` | Delayed toggle |
| `GetNextTheme()`, `GetPreviousTheme()` | Neighbouring theme names |
| `AddCustomThemeAsync(name, values?)` | Add or update a custom theme |
| `RemoveCustomThemeAsync(name)` | Remove a custom theme |
| `IsThemeAvailable(name)`, `IsCustomTheme(name)` | Checks |
| `ForceThemeAsync(name)`, `ClearForcedThemeAsync()` | Forced theme |
| `EnableSchedulingAsync(enable)` | Turn scheduling on or off |
| `SetScheduleAsync(light, dark, timezone?)` | Set times (also accepts a `ThemeScheduleConfig`) |
| `GetScheduledThemeAt(dateTime)` | Theme the schedule gives at a time |
| `GetTimeUntilNextScheduledChange()` | Time to the next boundary |
| `RefreshStateAsync()` | Re-read state from the browser |
| `InitializeAsync(options?)` | Called by the provider |

**Properties:** `State`, `Options`, `CurrentTheme`, `ResolvedTheme`, `SystemTheme`, `AvailableThemes`, `ForcedTheme`, `IsSystemTheme`, `IsDarkTheme`, `IsLightTheme`, `IsSchedulingEnabled`.

**Events:** `OnInitialized`, `OnThemeChanged`, `OnSystemThemeChanged`.

The service is scoped. Don't dispose it yourself.

### `ThemeState`

`Theme`, `ResolvedTheme`, `SystemTheme`, `Themes`, `CustomThemes`, `ForcedTheme`, `EnableSystem`, `SchedulingEnabled`, `ScheduleConfig`.

## Troubleshooting

| Problem | Likely cause and fix |
|---|---|
| Buttons do nothing | No interactive render mode, or the provider is in a static component. See [Render modes](#render-modes-and-prerendering) |
| `SetThemeAsync` returns `false` | Not initialized yet, or the name is not in `Themes` / `CustomThemes` |
| "JavaScript interop calls cannot be issued" | Your own code calls JavaScript during prerendering. Move it to `OnAfterRenderAsync` |
| "There is no registered service" for `BlazorThemesService` | Register in both server and client `Program.cs` |
| Flash of the wrong theme | Add the resolver script before stylesheets and match its attributes to your options |
| Script or module returns 404 | Check `MapStaticAssets()`, `<base href>`, then clean and rebuild |
| Tailwind cannot find the adapter | Run `dotnet build` first, and check the `@import` path relative to your stylesheet |
| Tailwind classes missing | Add `@source` for the folder and avoid dynamically built class names |
| Custom theme lost after reload | Add its name to `options.CustomThemes` |
| `auto` ignores the schedule | Check scheduling is enabled and no theme is forced; wait up to a minute |
| Theme resets on navigation | See [per-page interactivity](#per-page-interactivity) |
| An error replaces the whole app | The provider wraps its content in an `ErrorBoundary`. Check the logs for the original exception |

## Contributing

Bug reports, ideas and pull requests are welcome.

```bash
git clone https://github.com/Zl23Abdessamed/BlazorThemes
cd BlazorThemes
dotnet build BlazorThemes.sln
dotnet test BlazorThemes.sln
```

## Links and license

- [Live demo](https://zl23abdessamed.github.io/BlazorThemesWebTest/)
- [Issues](https://github.com/Zl23Abdessamed/BlazorThemes/issues)
- Email: a_zalla@estin.dz

Released under the MIT License.
