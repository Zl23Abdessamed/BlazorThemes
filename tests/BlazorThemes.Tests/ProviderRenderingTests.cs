using Bunit;
using BlazorThemes.Components;
using BlazorThemes.Services;
using BlazorThemes.Tests.Fakes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace BlazorThemes.Tests;

public sealed class ProviderRenderingTests
{
    [Fact]
    public async Task Static_prerender_does_not_invoke_javascript()
    {
        var runtime = new FakeJsRuntime();
        var context = CreateContext(runtime, rendererInfo: new RendererInfo("Static", false));

        var cut = context.Render<BlazorThemesProvider>(parameters => parameters.AddChildContent("ready"));

        Assert.Contains("Loading theme...", cut.Markup);
        Assert.Empty(runtime.Module.Invocations);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Default_render_waits_for_interactive_initialization()
    {
        var runtime = new FakeJsRuntime();
        runtime.Module.PauseInitialization = true;
        var context = CreateContext(runtime);
        var initializedCallbackCount = 0;

        var cut = context.Render<BlazorThemesProvider>(parameters => parameters
            .Add(component => component.OnProviderInitialized,
                EventCallback.Factory.Create(context, () => initializedCallbackCount++))
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ThemeStateProbe>(0);
                builder.CloseComponent();
            }));

        Assert.Contains("Loading theme...", cut.Markup);
        Assert.DoesNotContain("light|0", cut.Markup);
        runtime.Module.CompleteInitialization();
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("light|3", cut.Markup);
            Assert.Equal(1, initializedCallbackCount);
        });
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Opt_in_render_exposes_default_state_before_initialization_completes()
    {
        var runtime = new FakeJsRuntime();
        runtime.Module.PauseInitialization = true;
        var context = CreateContext(runtime);

        var cut = context.Render<BlazorThemesProvider>(parameters => parameters
            .Add(component => component.RenderChildrenBeforeInitialized, true)
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ThemeStateProbe>(0);
                builder.CloseComponent();
            }));

        Assert.Contains("light|0", cut.Markup);
        Assert.DoesNotContain("Loading theme...", cut.Markup);
        runtime.Module.CompleteInitialization();
        cut.WaitForAssertion(() => Assert.DoesNotContain("Loading theme...", cut.Markup));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Initialization_failure_is_logged_releases_loading_and_skips_success_callback()
    {
        var runtime = new FakeJsRuntime
        {
            ImportFailure = new InvalidOperationException("module import failed")
        };
        var loggerProvider = new RecordingLoggerProvider();
        var context = CreateContext(runtime, loggerProvider);
        var initializedCallbackCount = 0;

        var cut = context.Render<BlazorThemesProvider>(parameters => parameters
            .Add(component => component.OnProviderInitialized,
                EventCallback.Factory.Create(context, () => initializedCallbackCount++))
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ThemeStateProbe>(0);
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.Contains("light|0", cut.Markup));
        Assert.Equal(0, initializedCallbackCount);
        Assert.Contains(loggerProvider.Entries, entry =>
            entry.Level == LogLevel.Error && entry.Message.Contains("initialization", StringComparison.OrdinalIgnoreCase));
        await context.DisposeAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Teardown_disconnect_or_cancellation_does_not_log_or_invoke_success_callback(
        bool cancelInitialization)
    {
        var runtime = new FakeJsRuntime();
        runtime.PauseImport();
        var loggerProvider = new RecordingLoggerProvider();
        await using var context = CreateContext(runtime, loggerProvider);
        var initializedCallbackCount = 0;

        var cut = context.Render<BlazorThemesProvider>(parameters => parameters
            .Add(component => component.OnProviderInitialized,
                EventCallback.Factory.Create(context, () => initializedCallbackCount++))
            .AddChildContent("ready"));

        await cut.Instance.DisposeAsync();
        runtime.FailImport(cancelInitialization
            ? new OperationCanceledException("renderer disposed")
            : new JSDisconnectedException("renderer disposed"));
        await Task.Delay(10);

        Assert.Equal(0, initializedCallbackCount);
        Assert.DoesNotContain(loggerProvider.Entries, entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Module_initialization_failure_is_logged_and_renders_default_children()
    {
        var runtime = new FakeJsRuntime();
        runtime.Module.InitializationFailure = new InvalidOperationException("init failed");
        var loggerProvider = new RecordingLoggerProvider();
        var context = CreateContext(runtime, loggerProvider);

        var cut = context.Render<BlazorThemesProvider>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<ThemeStateProbe>(0);
                builder.CloseComponent();
            }));

        cut.WaitForAssertion(() => Assert.Contains("light|0", cut.Markup));
        Assert.Contains(loggerProvider.Entries, entry =>
            entry.Level == LogLevel.Error && entry.Exception?.Message == "init failed");
        Assert.Contains(runtime.Module.Invocations, call => call.Identifier == "destroy");
        await context.DisposeAsync();
    }

    private static BunitContext CreateContext(
        FakeJsRuntime runtime,
        ILoggerProvider? loggerProvider = null,
        RendererInfo? rendererInfo = null)
    {
        var context = new BunitContext();
        context.Services.AddLogging(builder =>
        {
            if (loggerProvider is not null)
            {
                builder.AddProvider(loggerProvider);
            }
        });
        context.Services.AddOptions<ThemeOptions>();
        context.Services.AddSingleton<IJSRuntime>(runtime);
        context.Services.AddScoped<BlazorThemesService>();
        context.SetRendererInfo(rendererInfo ?? new RendererInfo("Server", true));
        return context;
    }
}

internal sealed class ThemeStateProbe : ComponentBase
{
    [CascadingParameter(Name = "ThemeState")]
    public ThemeState State { get; set; } = new();

    protected override void BuildRenderTree(RenderTreeBuilder builder)
        => builder.AddContent(0, $"{State.Theme}|{State.Themes.Length}");
}
