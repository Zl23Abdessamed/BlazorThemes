using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using BlazorThemes.Services;

namespace BlazorThemes.Extensions
{
    
    public static class BlazorThemesExtensions
    {
        
        public static IServiceCollection AddBlazorThemes(this IServiceCollection services)
        {
            services.AddOptions<ThemeOptions>();
            return services.AddScoped<BlazorThemesService>();
        }

        
        public static IServiceCollection AddBlazorThemes(this IServiceCollection services, Action<ThemeOptions> configure)
        {
            services.AddScoped<BlazorThemesService>();
            services.Configure(configure);
            return services;
        }

        
        public static IServiceCollection AddBlazorThemes(this IServiceCollection services, IConfiguration configuration, string sectionName = "ThemeOptions")
        {
            services.AddScoped<BlazorThemesService>();
            services.Configure<ThemeOptions>(opts =>
            {
                var section = configuration.GetSection(sectionName);
                var themesSection = section.GetSection(nameof(ThemeOptions.Themes));
                if (themesSection.Exists())
                {
                    opts.Themes = Array.Empty<string>();
                }

                section.Bind(opts);
                opts.Themes = opts.Themes?.Distinct(StringComparer.Ordinal).ToArray()
                    ?? Array.Empty<string>();
            });
            return services;
        }

       
        public static IServiceCollection AddBlazorThemes(this IServiceCollection services, ThemeOptions options)
        {
            services.AddScoped<BlazorThemesService>();
            services.Configure<ThemeOptions>(opts =>
            {
                opts.Themes = options.Themes;
                opts.CustomThemes = options.CustomThemes;
                opts.StorageKey = options.StorageKey;
                opts.AttributeName = options.AttributeName;
                opts.EnableSystem = options.EnableSystem;
                opts.EnableColorScheme = options.EnableColorScheme;
                opts.ForcedTheme = options.ForcedTheme;
                opts.Nonce = options.Nonce;
                opts.DebounceDelay = options.DebounceDelay;
                opts.EnableScheduling = options.EnableScheduling;
                opts.ScheduleConfig = options.ScheduleConfig;
            });
            return services;
        }

        public static IServiceCollection AddBlazorThemes(
            this IServiceCollection services,
            Action<ThemeOptions> configureOptions,
            Action<ThemeScheduleConfig>? configureScheduling = null)
        {
            services.AddScoped<BlazorThemesService>();
            services.Configure<ThemeOptions>(options =>
            {
                configureOptions(options);

                if (configureScheduling != null)
                {
                    options.ScheduleConfig ??= new ThemeScheduleConfig();
                    configureScheduling(options.ScheduleConfig);
                }
            });
            return services;
        }

        public static IServiceCollection AddBlazorThemes(this IServiceCollection services, ThemePreset preset)
        {
            services.AddScoped<BlazorThemesService>();

            services.Configure<ThemeOptions>(options =>
            {
                switch (preset)
                {
                    case ThemePreset.Basic:
                        ConfigureBasicPreset(options);
                        break;
                    case ThemePreset.Enhanced:
                        ConfigureEnhancedPreset(options);
                        break;
                    case ThemePreset.Scheduled:
                        ConfigureScheduledPreset(options);
                        break;
                    case ThemePreset.MultiTheme:
                        ConfigureMultiThemePreset(options);
                        break;
                    default:
                        ConfigureBasicPreset(options);
                        break;
                }
            });

            return services;
        }

        private static void ConfigureBasicPreset(ThemeOptions options)
        {
            options.Themes = new[] { ThemeNames.Light, ThemeNames.Dark };
            options.EnableSystem = true;
            options.EnableColorScheme = true;
        }

        private static void ConfigureEnhancedPreset(ThemeOptions options)
        {
            options.Themes = new[] { ThemeNames.Light, ThemeNames.Dark, ThemeNames.Auto };
            options.EnableSystem = true;
            options.EnableColorScheme = true;
            options.DebounceDelay = ThemeNames.DefaultDebounceDelay;
        }

        private static void ConfigureScheduledPreset(ThemeOptions options)
        {
            ConfigureEnhancedPreset(options);
            options.EnableScheduling = true;
            options.ScheduleConfig = new ThemeScheduleConfig
            {
                LightStart = ThemeNames.DefaultLightStart,
                DarkStart = ThemeNames.DefaultDarkStart,
                Timezone = ThemeNames.LocalTimezone
            };
        }

        private static void ConfigureMultiThemePreset(ThemeOptions options)
        {
            options.Themes = new[]
            {
                ThemeNames.Light,
                ThemeNames.Dark,
                "sepia",
                "high-contrast",
                ThemeNames.Auto
            };
            options.CustomThemes = new[] { "sepia", "high-contrast" };
            options.EnableSystem = true;
            options.EnableColorScheme = true;
            options.DebounceDelay = 100;
        }
    }

    // Predefined theme configuration presets
    public enum ThemePreset
    {
     
        Basic, 
        Enhanced,
        Scheduled,
        MultiTheme
    }
}