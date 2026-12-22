# 🎨 BlazorThemes
### Professional Theme Management for Blazor Applications

---

BlazorThemes is a comprehensive theme management solution for Blazor applications that provides theme scheduling, custom themes, and system integration.

## ✨ Features

### 🌓 **Theme Management**
- **Multiple Theme Support**: Light, dark, and auto (system) themes out of the box
- **Custom Themes**: Create and manage your own themes with custom CSS properties
- **System Integration**: Respects OS-level theme preferences
- **Cross-tab Synchronization**: Theme changes sync across browser tabs

### ⏰ **Smart Scheduling**
- **Time-based Scheduling**: Automatically switch themes based on time of day
- **Custom Time Ranges**: Configure your own light/dark schedule
- **Forced Themes**: Override user preferences when needed

### 🔧 **Developer Experience**
- **CSS Variable Support**: Apply custom properties for each theme
- **Event System**: Notifications for theme changes and system updates
- **TypeScript Support**: Full type safety and IntelliSense
- **Optional Tailwind CSS v4 Integration**: Semantic utilities and resolved-theme dark mode

---

## 📦 Installation

> Upgrading from 1.x? See the [1.x-to-2.0 migration guide](docs/migrations/1.x-to-2.0.md).

### 1. Install the NuGet Package
```bash
dotnet add package BlazorThemes
```

### 2. Configure Services
Add the service to your `Program.cs`:

```csharp
builder.Services.AddBlazorThemes(options => {
    options.Themes = new[] { "light", "dark", "auto" };
    options.EnableSystem = true;
});
```

### 3. Add Theme Provider
Add the theme provider to your root component:

```razor
<BlazorThemesProvider>
    <Router AppAssembly="@typeof(App).Assembly">
        <!-- Your app content -->
    </Router>
</BlazorThemesProvider>
```

Use a single `BlazorThemesProvider` per page. The browser-side theme engine is a singleton, so initializing another provider can replace the existing engine's subscriptions.
Unforced `SetThemeAsync` calls apply immediately and persist the selected theme even when it matches the OS preference. Use the service's `DebouncedSetTheme` method when a delayed selection is desired.

The provider uses explicit parameter overrides, then its `Options` parameter, then DI-configured `IOptions<ThemeOptions>`, then library defaults. `Options` is copied before overrides are applied. Set `RenderChildrenBeforeInitialized="true"` to render children with default theme state before JavaScript initialization; otherwise the loading content remains visible until initialization succeeds. If initialization fails, the provider logs the error and releases the loading screen with default state. DI owns disposal of the scoped service.

---

## 🚀 Basic Usage

### Setting Themes
```razor
<div class="theme-controls">
    <button @onclick='() => ThemesService.SetThemeAsync("light")' 
            class="btn btn-light">
        ☀️ Light
    </button>
    
    <button @onclick='() => ThemesService.SetThemeAsync("dark")' 
            class="btn btn-dark">
        🌙 Dark
    </button>
    
    <button @onclick='() => ThemesService.SetThemeAsync("auto")' 
            class="btn btn-auto">
        🔄 Auto
    </button>
</div>
```

### Quick Theme Toggle
```razor
<button @onclick="ThemesService.ToggleThemeAsync" 
        class="btn btn-toggle">
    🔄 Toggle Theme
</button>
```

### Accessing Theme State
```razor
@if (currentState?.ResolvedTheme == "dark") 
{
    <div class="dark-mode-content">
        <h3>🌙 Dark Mode Active</h3>
        <p>This content is optimized for dark theme.</p>
    </div>
}
else 
{
    <div class="light-mode-content">
        <h3>☀️ Light Mode Active</h3>
        <p>This content is optimized for light theme.</p>
    </div>
}
```

---

## Optional Tailwind CSS v4

BlazorThemes supports semantic Tailwind utilities and resolved-theme `dark:` styling without adding Tailwind to the core package. Follow the [Tailwind CSS v4 integration guide](BlazorThemes/Tailwind/README.md).

## 🔥 Advanced Features

### 🎨 Custom Themes
Create your own unique themes with custom CSS properties:

```csharp
var customThemeConfig = new Dictionary<string, string>
{
    ["primary-color"] = "#ff6b6b",
    ["secondary-color"] = "#4ecdc4", 
    ["background-color"] = "#f8f9fa",
    ["text-color"] = "#2d3748",
    ["border-radius"] = "8px",
    ["shadow-color"] = "rgba(0, 0, 0, 0.1)"
};

await ThemesService.AddCustomThemeAsync("midnight", customThemeConfig);
```

### ⏰ Theme Scheduling
Automatically switch themes based on time of day:

```csharp
// Enable automatic scheduling
await ThemesService.EnableSchedulingAsync(true);

// Set custom schedule (light theme starts at 6 AM, dark at 6 PM)
await ThemesService.SetScheduleAsync("06:00", "18:00");

// Advanced scheduling with different weekday/weekend times
await ThemesService.SetAdvancedScheduleAsync(
    weekdayLight: "07:00", 
    weekdayDark: "19:00",
    weekendLight: "08:00", 
    weekendDark: "20:00"
);
```

### 🔒 Forced Themes
Override user preferences for specific scenarios:

```csharp
// Force dark theme (useful for presentations, demos)
await ThemesService.ForceThemeAsync("dark");

// Force custom theme for special events
await ThemesService.ForceThemeAsync("midnight");

// Clear forced theme and return to user preference
await ThemesService.ClearForcedThemeAsync();
```

---

## 🧩 Component Structure

### Theme Provider Configuration
```razor
<BlazorThemesProvider 
    Options="@themeOptions"
    OnThemeChanged="HandleThemeChanged"
    EnableScheduling="true"
    LightStartTime="06:00"
    DarkStartTime="18:00"
    RenderChildrenBeforeInitialized="true">
    
    <!-- Your application content -->
    <Router AppAssembly="@typeof(App).Assembly">
        <RouteView RouteData="@routeData" DefaultLayout="@typeof(MainLayout)" />
    </Router>
    
</BlazorThemesProvider>
```

With `RenderChildrenBeforeInitialized="true"`, children initially receive the default theme state (`Theme = "light"` with an empty theme list); service theme operations can return `false` until initialization finishes.

### Cascading Values
Access theme services throughout your component tree:

```razor
<CascadingValue Value="BlazorThemesService" Name="BlazorThemesService">
    <CascadingValue Value="@BlazorThemesService.State" Name="ThemeState">
        <CascadingValue Value="@BlazorThemesService.Config" Name="ThemeConfig">
            <!-- Your app content with full theme context -->
            @Body
        </CascadingValue>
    </CascadingValue>
</CascadingValue>
```

---

## 📚 API Reference

### 🔧 BlazorThemesService Methods

| Method | Parameters | Description |
|--------|------------|-------------|
| `SetThemeAsync` | `theme` | Immediately select and persist a theme |
| `ToggleThemeAsync` | - | Toggle between light/dark themes |
| `AddCustomThemeAsync` | `name`, `config` | Add a custom theme or update its tokens |
| `RemoveCustomThemeAsync` | `name` | Remove a custom theme |
| `CycleThemeAsync` | - | Cycle through available themes |
| `EnableSchedulingAsync` | `enable` | Enable/disable time-based scheduling |
| `SetScheduleAsync` | `lightStart`, `darkStart` | Configure schedule times |
| `ForceThemeAsync` | `theme` | Force a specific theme |
| `ClearForcedThemeAsync` | - | Clear forced theme |
| `RefreshSystemThemeAsync` | - | Refresh system theme detection |
| `GetThemeVariablesAsync` | `theme` | Get CSS variables for a theme |

### 📊 ThemeState Properties

| Property | Type | Description |
|----------|------|-------------|
| `Theme` | `string` | Currently selected theme |
| `ResolvedTheme` | `string` | Actual applied theme (resolves 'auto') |
| `SystemTheme` | `string` | Current operating system theme |
| `Themes` | `string[]` | Available built-in themes |
| `CustomThemes` | `string[]` | Available custom theme names |
| `ForcedTheme` | `string?` | Currently forced theme |
| `SchedulingEnabled` | `bool` | Whether scheduling is active |
| `ScheduleConfig` | `ScheduleConfig` | Current scheduling configuration |
| `LastChanged` | `DateTime` | When theme was last changed |

### ⚙️ Configuration Options

| Option | Type | Default | Description |
|--------|------|---------|-------------|
| `Themes` | `string[]` | `["light", "dark", "auto"]` | Available themes |
| `DefaultTheme` | `string` | `"light"` | Default theme on first load |
| `EnableSystem` | `bool` | `true` | Respect OS theme preferences |
| `EnableCrossTabs` | `bool` | `true` | Sync themes across browser tabs |
| `StorageKey` | `string` | `"blazor-themes"` | LocalStorage key |
| `EnableScheduling` | `bool` | `false` | Enable time-based scheduling |
| `ScheduleConfig` | `ScheduleConfig` | - | Scheduling configuration |

---

## 🧪 Example Implementation

Here's a complete example of a theme-aware component:

```razor
@page "/theme-demo"
@inject BlazorThemesService ThemesService

<div class="theme-demo-container">
    <h1>🎨 Theme Demo</h1>
    
    <!-- Theme Controls -->
    <div class="theme-controls">
        <h3>Basic Controls</h3>
        <button @onclick='() => SetTheme("light")' class="btn btn-light">
            ☀️ Light
        </button>
        <button @onclick='() => SetTheme("dark")' class="btn btn-dark">
            🌙 Dark
        </button>
        <button @onclick='() => SetTheme("auto")' class="btn btn-auto">
            🔄 Auto
        </button>
        <button @onclick="ToggleTheme" class="btn btn-toggle">
            ⚡ Toggle
        </button>
    </div>
    
    <!-- Theme Information -->
    <div class="theme-info">
        <h3>Current Theme State</h3>
        <ul>
            <li><strong>Selected:</strong> @currentState?.Theme</li>
            <li><strong>Applied:</strong> @currentState?.ResolvedTheme</li>
            <li><strong>System:</strong> @currentState?.SystemTheme</li>
            <li><strong>Last Changed:</strong> @currentState?.LastChanged.ToString("HH:mm:ss")</li>
        </ul>
    </div>
</div>

@code {
    private ThemeState? currentState;
    
    protected override async Task OnInitializedAsync()
    {
        currentState = ThemesService.State;
        ThemesService.OnThemeChanged += HandleThemeChanged;
    }
    
    private async Task SetTheme(string theme)
    {
        await ThemesService.SetThemeAsync(theme);
    }
    
    private async Task ToggleTheme()
    {
        await ThemesService.ToggleThemeAsync();
    }
    
    private void HandleThemeChanged(ThemeState state)
    {
        currentState = state;
        InvokeAsync(StateHasChanged);
    }
    
    public void Dispose()
    {
        ThemesService.OnThemeChanged -= HandleThemeChanged;
    }
}
```

---
## 🤝 Contributing

We welcome contributions!

Whether it's enhancing current features, squashing bugs, refining documentation, or dreaming up something entirely new—your input is valued. Got a cool feature idea? Feel free to bring it to life here. We love seeing the community shape the future of this project.

Ways you can get involved:
- **Suggest or develop new features** that could benefit others.
- **Report bugs** or unexpected behavior.
- **Improve the docs** to make everything clearer and more helpful.
- **Join the discussion** and share your thoughts—we're always open to fresh perspectives.
- **Spread the word** if you find this useful!

Your contributions help this project grow. Let’s build something great together.


### Development Setup
```bash
# Clone the repository
git clone https://github.com/Zl23Abdessamed/BlazorThemes

# Navigate to project directory
cd BlazorThemes

# Restore dependencies
dotnet restore

```

---

## 📄 License

This project is licensed under the **MIT License** - see the [LICENSE](LICENSE) file for details.

---

## 🆘 Support

- 📖 **Documentation**: [View full docs](https://blazorthemes.dev/docs)
- 🐛 **Issues**: [Report bugs](https://github.com/BlazorThemes/BlazorThemes/issues)
- 💬 **Discussions**: [Join the community](https://github.com/BlazorThemes/BlazorThemes/discussions)
- 📧 **Email**: a_zalla@estin.dz

---

<div align="center">

**Made with ❤️ for the Blazor community**

[⭐ Star us on GitHub](https://github.com/BlazorThemes/BlazorThemes) | [📖 Documentation](https://blazorthemes.dev) | [🚀 Get Started](https://blazorthemes.dev/get-started)

</div>