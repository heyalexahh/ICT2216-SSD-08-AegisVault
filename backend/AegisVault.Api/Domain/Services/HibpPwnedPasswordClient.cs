using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace AegisVault.Api.Domain.Services;

// Have I Been Pwned "Pwned Passwords" k-anonymity implementation.
//   1. SHA-1 the password (uppercase hex). SHA-1 is what the API is keyed on; this is a
//      breach lookup, not password storage, so the weak hash is acceptable here.
//   2. Send only the first 5 hex chars (the "range" prefix) to the API.
//   3. The API returns every breached-hash SUFFIX sharing that prefix, with breach counts.
//   4. Match our remaining 35 chars locally — the full hash never leaves the process.
public sealed class HibpPwnedPasswordClient : iPwnedPasswordClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<HibpPwnedPasswordClient> _logger;

    public HibpPwnedPasswordClient(HttpClient httpClient, ILogger<HibpPwnedPasswordClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<bool> IsPwnedAsync(string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(password)) return false;

        var sha1 = Sha1Hex(password);
        var prefix = sha1[..5];
        var suffix = sha1[5..];

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"range/{prefix}");
            // Add-Padding pads the response with dummy (count 0) hashes so the response size
            // can't be used to fingerprint which prefix was requested.
            request.Headers.Add("Add-Padding", "true");

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            foreach (var line in body.Split('\n'))
            {
                var sep = line.IndexOf(':');
                if (sep <= 0) continue;

                var candidateSuffix = line.AsSpan(0, sep).Trim();
                if (!candidateSuffix.Equals(suffix, StringComparison.OrdinalIgnoreCase)) continue;

                // Matched. Padding entries carry a count of 0 — only a real breach has count > 0.
                return long.TryParse(line.AsSpan(sep + 1).Trim(), out var count) && count > 0;
            }
            return false;
        }
        catch (Exception ex)
        {
            // Fail-open on availability: an HIBP outage or timeout must not block legitimate
            // sign-ups/resets. Complexity rules + static denylist remain in force.
            _logger.LogWarning(ex, "Pwned Passwords lookup failed; allowing password by fallback.");
            return false;
        }
    }

    private static string Sha1Hex(string value)
    {
        var bytes = SHA1.HashData(Encoding.UTF8.GetBytes(value));
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes) sb.Append(b.ToString("X2"));
        return sb.ToString();
    }
}
