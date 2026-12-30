using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace DMLauncher;

internal enum RoomChatStatus { Unknown, Allowed, Restricted, Unauthorized }

internal static class RoomChatCheck
{
    static readonly HttpClient Client = new(new SocketsHttpHandler {
        AllowAutoRedirect = false, UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    }) { MaxResponseContentBufferSize = 128 * 1024 };

    internal static async Task<RoomChatStatus> Check(string? accessToken, CancellationToken token, HttpClient? client=null)
    {
        token.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(accessToken)) return RoomChatStatus.Unauthorized;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        try {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.minecraftservices.com/player/attributes");
            request.Headers.Authorization = new("Bearer", accessToken);
            using var response = await (client ?? Client).SendAsync(request, timeout.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Unauthorized) return RoomChatStatus.Unauthorized;
            if (!response.IsSuccessStatusCode) return RoomChatStatus.Unknown;
            using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false));
            if (doc.RootElement.TryGetProperty("privileges", out var rights)
                && rights.TryGetProperty("onlineChat", out var chat)
                && chat.TryGetProperty("enabled", out var enabled))
                return enabled.ValueKind switch {
                    JsonValueKind.True => RoomChatStatus.Allowed,
                    JsonValueKind.False => RoomChatStatus.Restricted,
                    _ => RoomChatStatus.Unknown
                };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) {}
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException or FormatException) {}
        return RoomChatStatus.Unknown;
    }
}
