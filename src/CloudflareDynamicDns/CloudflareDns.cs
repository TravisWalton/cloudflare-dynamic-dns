using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using CloudflareDynamicDns.Models;

namespace CloudflareDynamicDns
{
    internal class CloudflareDns
    {
        private const string ApiBase = "https://api.cloudflare.com/client/v4";

        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private static readonly HttpClient Http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        private readonly Config _config;

        private string? _lastConfirmedIp;

        public CloudflareDns(Config config)
        {
            _config = config;
        }

        public async Task<bool> VerifyTokenAsync(CancellationToken cancellationToken = default)
        {
            var (status, parsed) = await SendAsync<VerifyResponse>(HttpMethod.Get, $"{ApiBase}/user/tokens/verify", null, cancellationToken);

            if (!Succeeded(status, parsed))
            {
                Log.Error($"Token verification failed ({Describe(status, parsed)}).");
                return false;
            }

            Log.Info($"Token is valid (status: {parsed!.Result?.Status ?? "unknown"}).");
            return true;
        }

        public async Task<bool> DynamicallyUpdateDnsRecordAsync(CancellationToken cancellationToken = default)
        {
            var currentIpAddress = await GetPublicIpAddressAsync(cancellationToken);

            if (currentIpAddress == null)
            {
                Log.Error("Skipping DNS update because the public IP address could not be determined.");
                return false;
            }

            if (currentIpAddress == _lastConfirmedIp)
            {
                return true;
            }

            var selectedDnsRecord = await GetDnsRecordAsync(cancellationToken);

            if (selectedDnsRecord == null)
            {
                return false;
            }

            if (selectedDnsRecord.Content == currentIpAddress)
            {
                Log.Info($"DNS record {selectedDnsRecord.Name} already points to {currentIpAddress}; no update needed.");
                _lastConfirmedIp = currentIpAddress;
                return true;
            }

            var request = new UpdateDnsRecordRequest
            {
                Content = currentIpAddress,
                Comment = $"Updated by Cloudflare Dynamic DNS on {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC"
            };

            if (!await UpdateDnsRecordAsync(request, selectedDnsRecord.Id, cancellationToken))
            {
                return false;
            }

            Log.Info($"Updated DNS record {selectedDnsRecord.Name} from {selectedDnsRecord.Content} to {currentIpAddress}.");
            _lastConfirmedIp = currentIpAddress;
            return true;
        }

        public async Task<DnsResults?> GetDnsRecordAsync(CancellationToken cancellationToken = default)
        {
            var url = $"{ApiBase}/zones/{_config.ZoneId}/dns_records?type=A&name={Uri.EscapeDataString(_config.RecordName)}";

            var (status, parsed) = await SendAsync<DnsRecordsResponse>(HttpMethod.Get, url, null, cancellationToken);

            if (!Succeeded(status, parsed))
            {
                Log.Error($"Cloudflare rejected the DNS record lookup ({Describe(status, parsed)}).");
                return null;
            }

            var record = parsed!.Result?.Find(x =>
                string.Equals(x.Name, _config.RecordName, StringComparison.OrdinalIgnoreCase) && x.Type == "A");

            if (record == null)
            {
                Log.Error($"No \"A\" record named {_config.RecordName} exists in zone {_config.ZoneId}. Create it in Cloudflare first.");
            }

            return record;
        }

        public async Task<bool> UpdateDnsRecordAsync(UpdateDnsRecordRequest request, string id, CancellationToken cancellationToken = default)
        {
            var (status, parsed) = await SendAsync<CloudflareResponse<DnsResults>>(
                HttpMethod.Patch, $"{ApiBase}/zones/{_config.ZoneId}/dns_records/{id}", JsonContent.Create(request), cancellationToken);

            if (!Succeeded(status, parsed))
            {
                Log.Error($"Cloudflare rejected the DNS record update ({Describe(status, parsed)}).");
                return false;
            }

            return true;
        }

        public async Task<string?> GetPublicIpAddressAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                var ip = (await Http.GetStringAsync("https://api.ipify.org", cancellationToken)).Trim();

                if (!IPAddress.TryParse(ip, out var address) || address.AddressFamily != AddressFamily.InterNetwork)
                {
                    throw new InvalidOperationException($"Expected an IPv4 address but got '{ip}'.");
                }

                return address.ToString();
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Log.Error($"Error getting public IP address: {ex.Message}");
                return null;
            }
        }

        // The token is added per request so it is never sent to ipify.
        private async Task<(HttpStatusCode Status, T? Parsed)> SendAsync<T>(
            HttpMethod method, string url, HttpContent? content, CancellationToken cancellationToken) where T : class
        {
            using var request = new HttpRequestMessage(method, url) { Content = content };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config.ApiToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await Http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            try
            {
                return (response.StatusCode, JsonSerializer.Deserialize<T>(body, JsonOptions));
            }
            catch (JsonException)
            {
                return (response.StatusCode, null);
            }
        }

        private static bool Succeeded<T>(HttpStatusCode status, CloudflareResponse<T>? parsed) =>
            (int)status is >= 200 and < 300 && parsed is { Success: true };

        private static string Describe<T>(HttpStatusCode status, CloudflareResponse<T>? parsed) =>
            $"{(int)status} {status}: {parsed?.ErrorText ?? "response was not valid JSON"}";
    }
}
