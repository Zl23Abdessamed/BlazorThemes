using Microsoft.JSInterop;


namespace BlazorThemes.Services
{
    public class ThemeState
    {
        public string Theme { get; set; } = "light";
        public string ResolvedTheme { get; set; } = "light";
        public string SystemTheme { get; set; } = "light";
        public string[] Themes { get; set; } = Array.Empty<string>();
        public string? ForcedTheme { get; set; }
        public bool EnableSystem { get; set; } = true;
        public string[] CustomThemes { get; set; } = Array.Empty<string>();
        public bool SchedulingEnabled { get; set; }
        public ThemeScheduleConfig ScheduleConfig { get; set; } = new();
    }

    public class ThemeScheduleConfig
    {
        public string LightStart { get; set; } = "06:00";
        public string DarkStart { get; set; } = "18:00";
        public string Timezone { get; set; } = "local";
    }

    public class ThemeOptions
    {
        public string[] Themes { get; set; } = new[] { "light", "dark", "auto" };
        public string[] CustomThemes { get; set; } = Array.Empty<string>();
        public string StorageKey { get; set; } = "theme";
        public string AttributeName { get; set; } = "data-theme";
        public bool EnableSystem { get; set; } = true;
        public bool EnableColorScheme { get; set; } = true;
        public string? ForcedTheme { get; set; }
        public string? Nonce { get; set; }

        public int DebounceDelay { get; set; } = 150;
        public bool EnableScheduling { get; set; } = false;
        public ThemeScheduleConfig? ScheduleConfig { get; set; }
    }

    public class BlazorThemesService : IAsyncDisposable
    {
        private readonly IJSRuntime _jsRuntime;
        private IJSObjectReference? _jsModule;
        private DotNetObjectReference<BlazorThemesService>? _dotNetRef;
        private IJSObjectReference? _themeSubscription;
        private IJSObjectReference? _systemThemeSubscription;
        private readonly SemaphoreSlim _lifecycleSemaphore = new(1, 1);
        private bool _initialized;
        private bool _disposed;
        private Timer? _debounceTimer;

        public ThemeState State { get; private set; } = new();
        public ThemeOptions Options { get; private set; } = new();

        // Events
        public event Action<ThemeState>? OnThemeChanged;
        public event Action<string>? OnSystemThemeChanged;
        public event Action? OnInitialized;

        // Convenience properties
        public string CurrentTheme => State.Theme;
        public string ResolvedTheme => State.ResolvedTheme;
        public string SystemTheme => State.SystemTheme;
        public IEnumerable<string> AvailableThemes => State.Themes;
        public string? ForcedTheme => State.ForcedTheme;
        public bool IsSystemTheme => CurrentTheme == "auto" || string.IsNullOrEmpty(CurrentTheme);
        public bool IsDarkTheme => ResolvedTheme == "dark";
        public bool IsLightTheme => ResolvedTheme == "light";
        public bool IsSchedulingEnabled => State.SchedulingEnabled;

        public BlazorThemesService(IJSRuntime jsRuntime)
        {
            _jsRuntime = jsRuntime;
        }

        public async Task InitializeAsync(ThemeOptions? options = null)
        {
            await _lifecycleSemaphore.WaitAsync();

            try
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_initialized) return;

                Options = options ?? new ThemeOptions();

                try
                {
                    _jsModule = await _jsRuntime.InvokeAsync<IJSObjectReference>(
                        "import", "./_content/BlazorThemes/BlazorThemesJsService.js");

                    _dotNetRef = DotNetObjectReference.Create(this);

                    var initialState = await _jsModule.InvokeAsync<ThemeState>("init", Options);
                    State = initialState;

                    _themeSubscription = await _jsModule.InvokeAsync<IJSObjectReference>(
                        "subscribe", _dotNetRef, nameof(OnThemeChangedCallback));

                    _systemThemeSubscription = await _jsModule.InvokeAsync<IJSObjectReference>(
                        "subscribeToSystemTheme", _dotNetRef, nameof(OnSystemThemeChangedCallback));

                    _initialized = true;
                    OnInitialized?.Invoke();
                }
                catch (Exception ex)
                {
                    _initialized = false;
                    Console.WriteLine($"Theme service initialization failed: {ex.Message}");
                    await DisposeInteropResourcesAsync();
                    throw;
                }
            }
            finally
            {
                _lifecycleSemaphore.Release();
            }
        }

        public async Task<bool> SetThemeAsync(string themeName)
        {
            if (_jsModule is null || !_initialized) return false;

            try
            {
                var newState = await _jsModule.InvokeAsync<ThemeState>("setTheme", themeName);
                State = newState;
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to set theme: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> ToggleThemeAsync()
        {
            var newTheme = ResolvedTheme == "light" ? "dark" : "light";
            return await SetThemeAsync(newTheme);
        }

        public async Task<bool> SetSystemThemeAsync()
        {
            return await SetThemeAsync("auto");
        }

        public async Task<bool> AddCustomThemeAsync(string themeName, Dictionary<string, string>? themeConfig = null)
        {
            if (_jsModule is null) return false;

            try
            {
                var result = await _jsModule.InvokeAsync<bool>("addCustomTheme", themeName, themeConfig ?? new Dictionary<string, string>());
                if (result)
                {
                    await RefreshStateAsync();
                }
                return result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to add custom theme: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> RemoveCustomThemeAsync(string themeName)
        {
            if (_jsModule is null) return false;

            try
            {
                var result = await _jsModule.InvokeAsync<bool>("removeCustomTheme", themeName);
                if (result)
                {
                    await RefreshStateAsync();
                }
                return result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to remove custom theme: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> ForceThemeAsync(string? theme)
        {
            if (_jsModule is null) return false;

            try
            {
                ThemeState newState;
                if (string.IsNullOrEmpty(theme))
                {
                    newState = await _jsModule.InvokeAsync<ThemeState>("clearForcedTheme");
                }
                else
                {
                    newState = await _jsModule.InvokeAsync<ThemeState>("forceTheme", theme);
                }

                State = newState;
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to force theme: {ex.Message}");
                return false;
            }
        }

        public async Task ClearForcedThemeAsync()
        {
            await ForceThemeAsync(null);
        }

        public async Task<bool> EnableSchedulingAsync(bool enable = true)
        {
            if (_jsModule is null) return false;

            try
            {
                var newState = await _jsModule.InvokeAsync<ThemeState>("enableScheduling", enable);
                State = newState;
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to enable scheduling: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> SetScheduleAsync(ThemeScheduleConfig scheduleConfig)
        {
            if (_jsModule is null) return false;

            try
            {
                var newState = await _jsModule.InvokeAsync<ThemeState>("setSchedule", scheduleConfig);
                State = newState;
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to set schedule: {ex.Message}");
                return false;
            }
        }

        public async Task<bool> SetScheduleAsync(string lightStart, string darkStart, string timezone = "local")
        {
            var config = new ThemeScheduleConfig
            {
                LightStart = lightStart,
                DarkStart = darkStart,
                Timezone = timezone
            };

            return await SetScheduleAsync(config);
        }

        public async Task RefreshStateAsync()
        {
            if (_jsModule is null) return;

            try
            {
                State = await _jsModule.InvokeAsync<ThemeState>("getThemeState");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to refresh theme state: {ex.Message}");
            }
        }

        public bool IsThemeAvailable(string theme)
        {
            return AvailableThemes.Contains(theme);
        }

        public bool IsCustomTheme(string theme)
        {
            return State.CustomThemes.Contains(theme);
        }

        public string GetNextTheme()
        {
            var themes = AvailableThemes.Where(t => t != "auto").ToArray();
            var currentIndex = Array.IndexOf(themes, ResolvedTheme);
            return themes[(currentIndex + 1) % themes.Length];
        }

        public string GetPreviousTheme()
        {
            var themes = AvailableThemes.Where(t => t != "auto").ToArray();
            var currentIndex = Array.IndexOf(themes, ResolvedTheme);
            return themes[currentIndex == 0 ? themes.Length - 1 : currentIndex - 1];
        }

        public async Task CycleThemeAsync()
        {
            await SetThemeAsync(GetNextTheme());
        }

        // Debounced theme operations
        public void DebouncedSetTheme(string themeName, int delayMs = 150)
        {
            _debounceTimer?.Dispose();
            _debounceTimer = new Timer(async _ =>
            {
                await SetThemeAsync(themeName);
                _debounceTimer?.Dispose();
                _debounceTimer = null;
            }, null, delayMs, Timeout.Infinite);
        }

        public void DebouncedToggleTheme(int delayMs = 150)
        {
            var newTheme = ResolvedTheme == "light" ? "dark" : "light";
            DebouncedSetTheme(newTheme, delayMs);
        }

        // Time-based helpers
        public TimeSpan GetTimeUntilNextScheduledChange()
        {
            if (!IsSchedulingEnabled) return TimeSpan.Zero;

            var now = DateTime.Now;
            var lightTime = ParseTime(State.ScheduleConfig.LightStart);
            var darkTime = ParseTime(State.ScheduleConfig.DarkStart);

            var todayLight = now.Date.Add(lightTime);
            var todayDark = now.Date.Add(darkTime);
            var tomorrowLight = todayLight.AddDays(1);
            var tomorrowDark = todayDark.AddDays(1);

            var nextChanges = new[] { todayLight, todayDark, tomorrowLight, tomorrowDark }
                .Where(t => t > now)
                .OrderBy(t => t);

            var nextChange = nextChanges.FirstOrDefault();
            return nextChange == default ? TimeSpan.Zero : nextChange - now;
        }

        public string GetScheduledThemeAt(DateTime dateTime)
        {
            if (!IsSchedulingEnabled) return "light";

            var time = dateTime.TimeOfDay;
            var lightStart = ParseTime(State.ScheduleConfig.LightStart);
            var darkStart = ParseTime(State.ScheduleConfig.DarkStart);

            if (lightStart < darkStart)
            {
                return time >= darkStart || time < lightStart ? "dark" : "light";
            }
            else
            {
                return time >= darkStart && time < lightStart ? "dark" : "light";
            }
        }

        private TimeSpan ParseTime(string timeStr)
        {
            if (TimeSpan.TryParse(timeStr, out var time))
                return time;

            // Fallback parsing for HH:mm format
            var parts = timeStr.Split(':');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], out var hours) &&
                int.TryParse(parts[1], out var minutes))
            {
                return new TimeSpan(hours, minutes, 0);
            }

            return TimeSpan.Zero;
        }

        // JavaScript callback methods
        [JSInvokable]
        public Task OnThemeChangedCallback(ThemeState newState)
        {
            State = newState;
            OnThemeChanged?.Invoke(newState);
            return Task.CompletedTask;
        }

        [JSInvokable]
        public Task OnSystemThemeChangedCallback(string systemTheme)
        {
            State.SystemTheme = systemTheme;
            OnSystemThemeChanged?.Invoke(systemTheme);
            return Task.CompletedTask;
        }

        public async ValueTask DisposeAsync()
        {
            await _lifecycleSemaphore.WaitAsync();

            try
            {
                if (_disposed) return;
                _disposed = true;

                _debounceTimer?.Dispose();
                _debounceTimer = null;
                await DisposeInteropResourcesAsync();
            }
            finally
            {
                _lifecycleSemaphore.Release();
            }
        }

        private async ValueTask DisposeInteropResourcesAsync()
        {
            var themeSubscription = _themeSubscription;
            _themeSubscription = null;
            await DisposeSubscriptionAsync(themeSubscription);

            var systemThemeSubscription = _systemThemeSubscription;
            _systemThemeSubscription = null;
            await DisposeSubscriptionAsync(systemThemeSubscription);

            _dotNetRef?.Dispose();
            _dotNetRef = null;

            var jsModule = _jsModule;
            _jsModule = null;
            if (jsModule is null) return;

            try
            {
                await jsModule.InvokeVoidAsync("destroy");
            }
            catch (JSDisconnectedException)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to destroy the theme JavaScript module: {ex.Message}");
            }

            try
            {
                await jsModule.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to dispose the theme JavaScript module: {ex.Message}");
            }
        }

        private static async ValueTask DisposeSubscriptionAsync(IJSObjectReference? subscription)
        {
            if (subscription is null) return;

            try
            {
                await subscription.InvokeVoidAsync("dispose");
            }
            catch (JSDisconnectedException)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to unsubscribe from theme changes: {ex.Message}");
            }

            try
            {
                await subscription.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to dispose a theme subscription: {ex.Message}");
            }
        }
    }

    // Extension methods for easier theme management
    public static class BlazorThemesServiceExtensions
    {
        public static async Task<bool> SetLightThemeAsync(this BlazorThemesService service)
            => await service.SetThemeAsync("light");

        public static async Task<bool> SetDarkThemeAsync(this BlazorThemesService service)
            => await service.SetThemeAsync("dark");

        public static async Task<bool> EnableAutoThemeAsync(this BlazorThemesService service)
            => await service.SetThemeAsync("auto");
    }
}