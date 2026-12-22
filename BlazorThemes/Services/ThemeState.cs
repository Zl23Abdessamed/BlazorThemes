namespace BlazorThemes.Services
{
    public class ThemeState
    {
        public string Theme { get; set; } = ThemeNames.Light;
        public string ResolvedTheme { get; set; } = ThemeNames.Light;
        public string SystemTheme { get; set; } = ThemeNames.Light;
        public string[] Themes { get; set; } = Array.Empty<string>();
        public string? ForcedTheme { get; set; }
        public bool EnableSystem { get; set; } = true;
        public string[] CustomThemes { get; set; } = Array.Empty<string>();
        public bool SchedulingEnabled { get; set; }
        public ThemeScheduleConfig ScheduleConfig { get; set; } = new();
    }
}
