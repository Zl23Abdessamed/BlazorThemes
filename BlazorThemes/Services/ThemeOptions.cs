namespace BlazorThemes.Services
{
    public class ThemeOptions
    {
        public string[] Themes { get; set; } = new[]
        {
            ThemeNames.Light,
            ThemeNames.Dark,
            ThemeNames.Auto
        };
        public string[] CustomThemes { get; set; } = Array.Empty<string>();
        public string StorageKey { get; set; } = "theme";
        public string AttributeName { get; set; } = "data-theme";
        public bool EnableSystem { get; set; } = true;
        public bool EnableColorScheme { get; set; } = true;
        public string? ForcedTheme { get; set; }
        public string? Nonce { get; set; }

        public int DebounceDelay { get; set; } = ThemeNames.DefaultDebounceDelay;
        public bool EnableScheduling { get; set; } = false;
        public ThemeScheduleConfig? ScheduleConfig { get; set; }
    }
}
