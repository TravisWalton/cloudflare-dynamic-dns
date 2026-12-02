using System.Text.Json.Serialization;

namespace CloudflareDynamicDns.Models
{
    internal class Config
    {
        public string ApiToken { get; set; } = "";
        public string ZoneId { get; set; } = "";
        public string RecordName { get; set; } = "";
        [JsonConverter(typeof(IntervalJsonConverter))]
        public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(5);
    }
}
