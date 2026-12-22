using Bunit;
using BlazorThemes.Components;
using BlazorThemes.Extensions;
using BlazorThemes.Services;
using BlazorThemes.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace BlazorThemes.Tests;

public sealed class ProviderOptionsTests
{
    [Fact]
    public async Task Component_parameters_override_provider_options_without_mutating_sources()
    {
        var diOptions = new ThemeOptions
        {
            StorageKey = "di-key",
            DebounceDelay = 100,
            EnableScheduling = true,
            Themes = ["light", "dark", "auto", "di-theme"]
        };
        var context = CreateContext(
            new FakeJsRuntime(),
            services => services.Configure<ThemeOptions>(options => CopyInto(options, diOptions)));

        var providerOptions = new ThemeOptions
        {
            StorageKey = "provider-key",
            DebounceDelay = 200,
            EnableScheduling = true,
            Themes = ["light", "dark", "sepia"],
            CustomThemes = ["sepia"],
            ScheduleConfig = new ThemeScheduleConfig
            {
                LightStart = "07:00",
                DarkStart = "19:00",
                Timezone = "local"
            }
        };

        context.Render<BlazorThemesProvider>(parameters => parameters
            .Add(component => component.Options, providerOptions)
            .Add(component => component.DebounceDelay, 300)
            .Add(component => component.EnableScheduling, false)
            .Add(component => component.LightStartTime, "08:00")
            .AddChildContent("ready"));

        var received = GetInitializedOptions((FakeJsRuntime)context.Services.GetRequiredService<IJSRuntime>());
        Assert.Equal("provider-key", received.StorageKey);
        Assert.Equal(300, received.DebounceDelay);
        Assert.False(received.EnableScheduling);
        Assert.Equal(["light", "dark", "sepia"], received.Themes);
        Assert.Equal(["sepia"], received.CustomThemes);
        Assert.NotSame(providerOptions, received);
        Assert.NotSame(providerOptions.Themes, received.Themes);
        Assert.NotSame(providerOptions.CustomThemes, received.CustomThemes);
        Assert.NotSame(providerOptions.ScheduleConfig, received.ScheduleConfig);
        Assert.Equal("08:00", received.ScheduleConfig!.LightStart);
        Assert.Equal("07:00", providerOptions.ScheduleConfig.LightStart);
        Assert.Equal(200, providerOptions.DebounceDelay);
        Assert.True(providerOptions.EnableScheduling);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Di_options_are_used_when_provider_options_are_omitted()
    {
        var diThemes = new[] { "light", "dark", "auto", "sepia" };
        var diCustomThemes = new[] { "sepia" };
        var diSchedule = new ThemeScheduleConfig
        {
            LightStart = "07:00",
            DarkStart = "19:00"
        };
        var context = CreateContext(
            new FakeJsRuntime(),
            services => services.Configure<ThemeOptions>(options =>
            {
                options.StorageKey = "di-key";
                options.Themes = diThemes;
                options.CustomThemes = diCustomThemes;
                options.ScheduleConfig = diSchedule;
            }));

        context.Render<BlazorThemesProvider>(parameters => parameters
            .AddChildContent("ready"));

        var received = GetInitializedOptions((FakeJsRuntime)context.Services.GetRequiredService<IJSRuntime>());
        Assert.Equal("di-key", received.StorageKey);
        Assert.Equal(["light", "dark", "auto", "sepia"], received.Themes);
        Assert.Equal(["sepia"], received.CustomThemes);
        Assert.NotSame(diThemes, received.Themes);
        Assert.NotSame(diCustomThemes, received.CustomThemes);
        Assert.NotSame(diSchedule, received.ScheduleConfig);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Unconfigured_di_options_keep_library_defaults()
    {
        var runtime = new FakeJsRuntime();
        var context = new BunitContext();
        context.Services.AddLogging();
        context.Services.AddSingleton<IJSRuntime>(runtime);
        context.Services.AddBlazorThemes();
        context.SetRendererInfo(new RendererInfo("Server", true));
        context.Render<BlazorThemesProvider>(parameters => parameters.AddChildContent("ready"));

        var received = GetInitializedOptions(runtime);
        Assert.Equal("theme", received.StorageKey);
        Assert.Equal(["light", "dark", "auto"], received.Themes);
        await context.DisposeAsync();
    }

    private static BunitContext CreateContext(
        FakeJsRuntime runtime,
        Action<IServiceCollection>? configureServices = null)
    {
        var context = new BunitContext();
        context.Services.AddLogging();
        context.Services.AddOptions<ThemeOptions>();
        configureServices?.Invoke(context.Services);
        context.Services.AddSingleton<IJSRuntime>(runtime);
        context.Services.AddScoped<BlazorThemesService>();
        context.SetRendererInfo(new RendererInfo("Server", true));
        return context;
    }

    private static ThemeOptions GetInitializedOptions(FakeJsRuntime runtime)
        => Assert.IsType<ThemeOptions>(
            runtime.Module.Invocations.Single(call => call.Identifier == "init").Arguments[0]);

    private static void CopyInto(ThemeOptions target, ThemeOptions source)
    {
        target.StorageKey = source.StorageKey;
        target.DebounceDelay = source.DebounceDelay;
        target.EnableScheduling = source.EnableScheduling;
        target.Themes = source.Themes.ToArray();
    }
}
