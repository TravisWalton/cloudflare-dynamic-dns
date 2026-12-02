using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using CloudflareDynamicDns.Models;

namespace CloudflareDynamicDns
{
    internal static class ConfigLoader
    {
        private static readonly TimeSpan MinimumInterval = TimeSpan.FromSeconds(30);

        public static TimeSpan ParseInterval(string value)
        {
            value = value.Trim().ToLowerInvariant();

            if (int.TryParse(value, out var seconds))
            {
                return TimeSpan.FromSeconds(seconds);
            }

            if (value.Length > 1 && int.TryParse(value[..^1], out var amount))
            {
                switch (value[^1])
                {
                    case 's': return TimeSpan.FromSeconds(amount);
                    case 'm': return TimeSpan.FromMinutes(amount);
                    case 'h': return TimeSpan.FromHours(amount);
                }
            }

            if (TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out var timeSpan))
            {
                return timeSpan;
            }

            throw new InvalidOperationException(
                $"CHECK_INTERVAL '{value}' is not valid. Use seconds (300), a suffix (30s, 5m, 1h), or hh:mm:ss.");
        }

        public static Config Load()
        {
            var config = LoadFile() ?? new Config();

            config.ApiToken = FromEnvironment("API_TOKEN") ?? config.ApiToken;
            config.ZoneId = FromEnvironment("ZONE_ID") ?? config.ZoneId;
            config.RecordName = FromEnvironment("RECORD_NAME") ?? config.RecordName;

            var interval = FromEnvironment("CHECK_INTERVAL");
            if (interval != null)
            {
                config.CheckInterval = ParseInterval(interval);
            }

            if (config.CheckInterval < MinimumInterval)
            {
                throw new InvalidOperationException(
                    $"CHECK_INTERVAL must be at least {MinimumInterval.TotalSeconds:0} seconds (got {config.CheckInterval}).");
            }

            var missing = new List<string>();
            if (string.IsNullOrWhiteSpace(config.ApiToken)) missing.Add("API_TOKEN");
            if (string.IsNullOrWhiteSpace(config.ZoneId)) missing.Add("ZONE_ID");
            if (string.IsNullOrWhiteSpace(config.RecordName)) missing.Add("RECORD_NAME");

            if (missing.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Missing required config: {string.Join(", ", missing)}. " +
                    "Set them as environment variables or in config.json.");
            }

            return config;
        }

        private static Config? LoadFile()
        {
            var path = Environment.GetEnvironmentVariable("CONFIG_PATH");
            var explicitPath = !string.IsNullOrWhiteSpace(path);
            path = explicitPath ? path! : Path.Combine(AppContext.BaseDirectory, "config.json");

            if (!File.Exists(path))
            {
                // A missing default file is fine (env-only setup); a missing explicit one is a mistake.
                return explicitPath ? throw new FileNotFoundException($"CONFIG_PATH file not found: {path}") : null;
            }

            return JsonSerializer.Deserialize<Config>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                   ?? throw new InvalidOperationException($"Config file is invalid: {path}");
        }

        private static string? FromEnvironment(string name)
        {
            var filePath = Environment.GetEnvironmentVariable($"{name}_FILE");
            if (!string.IsNullOrWhiteSpace(filePath))
            {
                return File.ReadAllText(filePath).Trim();
            }

            var value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }

    internal class IntervalJsonConverter : JsonConverter<TimeSpan>
    {
        public override TimeSpan Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.Number
                ? TimeSpan.FromSeconds(reader.GetInt32())
                : ConfigLoader.ParseInterval(reader.GetString() ?? "");

        public override void Write(Utf8JsonWriter writer, TimeSpan value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}
