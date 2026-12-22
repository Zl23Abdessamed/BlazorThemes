using System.Globalization;

namespace BlazorThemes.Services
{
    public class ThemeScheduleConfig
    {
        public string LightStart { get; set; } = ThemeNames.DefaultLightStart;
        public string DarkStart { get; set; } = ThemeNames.DefaultDarkStart;
        public string Timezone { get; set; } = ThemeNames.LocalTimezone;
    }

    internal static class ThemeScheduleValidator
    {
        private static readonly string[] TimeFormats = ["H:mm", "HH:mm"];

        public static bool IsValid(ThemeScheduleConfig? config)
            => config is not null &&
                IsValidTime(config.LightStart) &&
                IsValidTime(config.DarkStart);

        public static bool IsValidTime(string? value)
            => TimeOnly.TryParseExact(
                value,
                TimeFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _);

        public static bool TryParseTime(string? value, out TimeSpan time)
        {
            if (TimeOnly.TryParseExact(
                    value,
                    TimeFormats,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsed))
            {
                time = parsed.ToTimeSpan();
                return true;
            }

            time = default;
            return false;
        }
    }
}
