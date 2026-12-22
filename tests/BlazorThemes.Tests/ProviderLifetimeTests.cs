using Bunit;
using BlazorThemes.Components;
using BlazorThemes.Services;
using BlazorThemes.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace BlazorThemes.Tests;

public sealed class ProviderLifetimeTests
{
    [Fact]
    public async Task Provider_remount_keeps_scoped_service_alive_until_scope_disposal()
    {
        var runtime = new FakeJsRuntime();
        var context = CreateContext(runtime);
        var service = context.Services.GetRequiredService<BlazorThemesService>();
        var themeChangedCount = 0;

        var firstProvider = context.Render<BlazorThemesProvider>(parameters => parameters
            .Add(component => component.OnThemeChanged,
                EventCallback.Factory.Create<ThemeState>(context, _ => themeChangedCount++))
            .AddChildContent("first"));
        firstProvider.WaitForAssertion(() => Assert.Contains("first", firstProvider.Markup));
        await service.OnThemeChangedCallback(new ThemeState
        {
            Theme = "dark",
            Themes = ["light", "dark", "auto"]
        });
        Assert.Equal(1, themeChangedCount);
        await firstProvider.Instance.DisposeAsync();

        Assert.Equal(0, runtime.Module.DestroyCount);
        await service.OnThemeChangedCallback(new ThemeState
        {
            Theme = "light",
            Themes = ["light", "dark", "auto"]
        });
        Assert.Equal(1, themeChangedCount);
        Assert.True(await service.SetThemeAsync("dark"));
        Assert.Equal("dark", service.CurrentTheme);

        var secondProvider = context.Render<BlazorThemesProvider>(parameters =>
            parameters.AddChildContent("second"));
        secondProvider.WaitForAssertion(() => Assert.Contains("second", secondProvider.Markup));
        Assert.Equal(0, runtime.Module.DestroyCount);

        await context.DisposeAsync();
        Assert.Equal(1, runtime.Module.DestroyCount);
        Assert.Equal(1, runtime.Module.DisposeCount);
    }

    private static BunitContext CreateContext(FakeJsRuntime runtime)
    {
        var context = new BunitContext();
        context.Services.AddLogging();
        context.Services.AddOptions<ThemeOptions>();
        context.Services.AddSingleton<IJSRuntime>(runtime);
        context.Services.AddScoped<BlazorThemesService>();
        context.SetRendererInfo(new RendererInfo("Server", true));
        return context;
    }
}
