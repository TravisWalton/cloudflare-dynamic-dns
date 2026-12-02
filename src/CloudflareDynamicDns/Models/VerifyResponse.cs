using System.Text.Json.Serialization;

namespace CloudflareDynamicDns.Models
{
    internal class VerifyResponse : CloudflareResponse<TokenStatus>;

    internal class TokenStatus
    {
        public string? Id { get; set; }
        public string? Status { get; set; }
    }

    internal class Message
    {
        public int Code { get; set; }
        [JsonPropertyName("message")]
        public string? MessageText { get; set; }
    }
}
