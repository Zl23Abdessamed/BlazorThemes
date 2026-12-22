using Microsoft.JSInterop;


namespace BlazorThemes.Services
{
    public class BlazorThemesService : IAsyncDisposable
    {
        private readonly IJSRuntime _jsRuntime;
        private IJSObjectReference? _jsModule;
        private DotNetObjectReference<BlazorThemesService>? _dotNetRef;
        private IJSObjectReference? _themeSubscription;
        private IJSObjectReference? _systemThemeSubscription;
        private readonly SemaphoreSlim _lifecycleSemaphore = new(1, 1);
        private volatile bool _initialized;
        private volatile bool _disposed;
        private readonly object _debounceLock = new();
        private CancellationTokenSource? _debounceCancellation;

        public ThemeState State { get; private set; } = new();

        /// <summary>
        /// Gets the options supplied during initialization. <see cref="State"/> is the live theme
        /// state and may change independently.
        /// </summary>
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
        public bool IsSystemTheme => CurrentTheme == ThemeNames.Auto || string.IsNullOrEmpty(CurrentTheme);
        public bool IsDarkTheme => ResolvedTheme == ThemeNames.Dark;
        public bool IsLightTheme => ResolvedTheme == ThemeNames.Light;
        public bool IsSchedulingEnabled => State.SchedulingEnabled;

        private bool IsReady => _initialized && _jsModule is not null && !_disposed;

        public BlazorThemesService(IJSRuntime jsRuntime)
        {
            _jsRuntime = jsRuntime;
        }

        public async Task InitializeAsync(ThemeOptions? options = null)
        {
            await _lifecycleSemaphore.WaitAsync();
            var raiseInitialized = false;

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
                    raiseInitialized = true;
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

            if (raiseInitialized)
            {
                try
                {
                    OnInitialized?.Invoke();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Theme service initialization subscriber failed: {ex.Message}");
                }
            }
        }

        public Task<bool> SetThemeAsync(string themeName)
            => SetThemeAsync(themeName, immediate: false);

        private async Task<bool> SetThemeAsync(string themeName, bool immediate)
        {
            if (!IsReady || !IsThemeAvailable(themeName)) return false;

            try
            {
                var newState = await _jsModule!.InvokeAsync<ThemeState?>("setTheme", themeName, immediate);
                if (newState is null) return false;
                State = newState;
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to set theme: {ex.Message}");
                return false;
            }
        }

        public Task<bool> ToggleThemeAsync()
        {
            var newTheme = ResolvedTheme == ThemeNames.Light ? ThemeNames.Dark : ThemeNames.Light;
            return SetThemeAsync(newTheme);
        }

        public Task<bool> SetSystemThemeAsync()
        {
            return SetThemeAsync(ThemeNames.Auto);
        }

        public async Task<bool> AddCustomThemeAsync(string themeName, Dictionary<string, string>? themeConfig = null)
        {
            if (!IsReady) return false;

            try
            {
                var result = await _jsModule!.InvokeAsync<bool>("addCustomTheme", themeName, themeConfig ?? new Dictionary<string, string>());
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
            if (!IsReady) return false;

            try
            {
                var result = await _jsModule!.InvokeAsync<bool>("removeCustomTheme", themeName);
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
            if (!IsReady || (theme is not null && !IsThemeAvailable(theme))) return false;

            try
            {
                ThemeState? newState;
                if (string.IsNullOrEmpty(theme))
                {
                    newState = await _jsModule!.InvokeAsync<ThemeState?>("clearForcedTheme");
                }
                else
                {
                    newState = await _jsModule!.InvokeAsync<ThemeState?>("forceTheme", theme);
                }

                if (newState is null) return false;
                State = newState;
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to force theme: {ex.Message}");
                return false;
            }
        }

        public Task ClearForcedThemeAsync()
        {
            return ForceThemeAsync(null);
        }

        public async Task<bool> EnableSchedulingAsync(bool enable = true)
        {
            if (!IsReady) return false;

            try
            {
                var newState = await _jsModule!.InvokeAsync<ThemeState>("enableScheduling", enable);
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
            if (!IsReady) return false;

            if (!ThemeScheduleValidator.IsValid(scheduleConfig))
            {
                Console.WriteLine("Failed to set schedule: schedule times must use H:mm or HH:mm.");
                return false;
            }

            try
            {
                var newState = await _jsModule!.InvokeAsync<ThemeState>("setSchedule", scheduleConfig);
                State = newState;
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to set schedule: {ex.Message}");
                return false;
            }
        }

        public Task<bool> SetScheduleAsync(
            string lightStart,
            string darkStart,
            string timezone = ThemeNames.LocalTimezone)
        {
            var config = new ThemeScheduleConfig
            {
                LightStart = lightStart,
                DarkStart = darkStart,
                Timezone = timezone
            };

            return SetScheduleAsync(config);
        }

        public async Task RefreshStateAsync()
        {
            if (!IsReady) return;

            try
            {
                State = await _jsModule!.InvokeAsync<ThemeState>("getThemeState");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to refresh theme state: {ex.Message}");
            }
        }

        public bool IsThemeAvailable(string theme)
        {
            return !string.IsNullOrWhiteSpace(theme) && AvailableThemes.Contains(theme);
        }

        public bool IsCustomTheme(string theme)
        {
            return State.CustomThemes.Contains(theme);
        }

        public string GetNextTheme()
        {
            var themes = AvailableThemes.Where(t => t != ThemeNames.Auto).ToArray();
            if (themes.Length == 0) return string.Empty;

            var currentIndex = Array.IndexOf(themes, ResolvedTheme);
            if (currentIndex < 0) return themes[0];
            return themes[(currentIndex + 1) % themes.Length];
        }

        public string GetPreviousTheme()
        {
            var themes = AvailableThemes.Where(t => t != ThemeNames.Auto).ToArray();
            if (themes.Length == 0) return string.Empty;

            var currentIndex = Array.IndexOf(themes, ResolvedTheme);
            if (currentIndex < 0) return themes[^1];
            return themes[currentIndex == 0 ? themes.Length - 1 : currentIndex - 1];
        }

        public async Task CycleThemeAsync()
        {
            await SetThemeAsync(GetNextTheme());
        }

        // Debounced theme operations
        public void DebouncedSetTheme(string themeName, int? delayMs = null)
        {
            CancellationTokenSource cancellation;
            lock (_debounceLock)
            {
                if (_disposed) return;

                _debounceCancellation?.Cancel();
                cancellation = new CancellationTokenSource();
                _debounceCancellation = cancellation;
            }

            var effectiveDelay = Math.Max(0, delayMs ?? Options.DebounceDelay);
            _ = ApplyDebouncedThemeAsync(themeName, effectiveDelay, cancellation);
        }

        public void DebouncedToggleTheme(int? delayMs = null)
        {
            var newTheme = ResolvedTheme == ThemeNames.Light ? ThemeNames.Dark : ThemeNames.Light;
            DebouncedSetTheme(newTheme, delayMs);
        }

        private async Task ApplyDebouncedThemeAsync(
            string themeName,
            int delayMs,
            CancellationTokenSource cancellation)
        {
            try
            {
                await Task.Delay(delayMs, cancellation.Token);
                if (!cancellation.IsCancellationRequested && !_disposed)
                {
                    await SetThemeAsync(themeName, immediate: true);
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to apply debounced theme: {ex.Message}");
            }
            finally
            {
                lock (_debounceLock)
                {
                    if (ReferenceEquals(_debounceCancellation, cancellation))
                    {
                        _debounceCancellation = null;
                    }
                }

                cancellation.Dispose();
            }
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
            if (!IsSchedulingEnabled) return ThemeNames.Light;

            var time = dateTime.TimeOfDay;
            var lightStart = ParseTime(State.ScheduleConfig.LightStart);
            var darkStart = ParseTime(State.ScheduleConfig.DarkStart);

            if (lightStart < darkStart)
            {
                return time >= darkStart || time < lightStart ? ThemeNames.Dark : ThemeNames.Light;
            }
            else
            {
                return time >= darkStart && time < lightStart ? ThemeNames.Dark : ThemeNames.Light;
            }
        }

        private static TimeSpan ParseTime(string timeStr)
            => ThemeScheduleValidator.TryParseTime(timeStr, out var time) ? time : TimeSpan.Zero;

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

                lock (_debounceLock)
                {
                    _disposed = true;
                    _debounceCancellation?.Cancel();
                    _debounceCancellation = null;
                }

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

            await SafeJsAsync(
                () => jsModule.InvokeVoidAsync("destroy"),
                "Failed to destroy the theme JavaScript module");
            await SafeJsAsync(
                () => jsModule.DisposeAsync(),
                "Failed to dispose the theme JavaScript module");
        }

        private static async ValueTask DisposeSubscriptionAsync(IJSObjectReference? subscription)
        {
            if (subscription is null) return;

            await SafeJsAsync(
                () => subscription.InvokeVoidAsync("dispose"),
                "Failed to unsubscribe from theme changes");
            await SafeJsAsync(
                () => subscription.DisposeAsync(),
                "Failed to dispose a theme subscription");
        }

        private static async ValueTask SafeJsAsync(Func<ValueTask> action, string failureMessage)
        {
            try
            {
                await action();
            }
            catch (JSDisconnectedException)
            {
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{failureMessage}: {ex.Message}");
            }
        }
    }

    // Extension methods for easier theme management
    public static class BlazorThemesServiceExtensions
    {
        public static Task<bool> SetLightThemeAsync(this BlazorThemesService service)
            => service.SetThemeAsync(ThemeNames.Light);

        public static Task<bool> SetDarkThemeAsync(this BlazorThemesService service)
            => service.SetThemeAsync(ThemeNames.Dark);

        public static Task<bool> EnableAutoThemeAsync(this BlazorThemesService service)
            => service.SetThemeAsync(ThemeNames.Auto);
    }
}