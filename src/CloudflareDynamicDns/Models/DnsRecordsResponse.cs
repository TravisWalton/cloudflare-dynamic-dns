using System.Text.Json.Serialization;

namespace CloudflareDynamicDns.Models
{
    internal class CloudflareResponse<T>
    {
        public T? Result { get; set; }
        public bool Success { get; set; }
        public List<Message> Errors { get; set; } = [];

        public string ErrorText =>
            Errors.Count == 0 ? "no error details" : string.Join("; ", Errors.Select(e => $"{e.Code}: {e.MessageText}"));
    }

    internal class DnsRecordsResponse : CloudflareResponse<List<DnsResults>>;

    internal class DnsResults
    {
        public required string Id { get; set; }
        [JsonPropertyName("zone_id")]
        public string? ZoneId { get; set; }
        [JsonPropertyName("zone_name")]
        public string? ZoneName { get; set; }
        public required string Name { get; set; }
        public required string Type { get; set; }
        public string? Content { get; set; }
        public bool Proxiable { get; set; }
        public bool Proxied { get; set; }
        public string? Comment { get; set; }
        [JsonPropertyName("created_on")]
        public string? CreatedOn { get; set; }
        [JsonPropertyName("modified_on")]
        public string? ModifiedOn { get; set; }
    }
}
