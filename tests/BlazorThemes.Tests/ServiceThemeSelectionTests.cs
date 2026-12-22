using BlazorThemes.Services;
using BlazorThemes.Tests.Fakes;
using Microsoft.JSInterop;

namespace BlazorThemes.Tests;

public sealed class ServiceThemeSelectionTests
{
    [Fact]
    public async Task SetTheme_is_immediate_and_debounced_selection_uses_one_csharp_delay()
    {
        var runtime = new FakeJsRuntime();
        await using var service = new BlazorThemesService(runtime);
        await service.InitializeAsync(new ThemeOptions { DebounceDelay = 25 });

        Assert.True(await service.SetThemeAsync("dark"));
        Assert.Equal("dark", service.CurrentTheme);

        service.DebouncedSetTheme("light");
        Assert.DoesNotContain(runtime.Module.Invocations, call =>
            call.Identifier == "setTheme" && Equals(call.Arguments[0], "light"));

        await WaitUntilAsync(() => runtime.Module.Invocations.Any(call =>
            call.Identifier == "setTheme" && Equals(call.Arguments[0], "light")));

        var setThemeCalls = runtime.Module.Invocations
            .Where(call => call.Identifier == "setTheme")
            .ToArray();
        Assert.Collection(setThemeCalls,
            call => Assert.Equal(["dark"], call.Arguments),
            call => Assert.Equal(["light"], call.Arguments));
        Assert.Equal("light", service.CurrentTheme);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        while (!condition())
        {
            await Task.Delay(5, timeout.Token);
        }
    }
}
