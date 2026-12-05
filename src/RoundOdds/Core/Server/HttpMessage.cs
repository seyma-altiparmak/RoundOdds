using System.Text;

namespace RoundOdds.Server;

/// <summary>The parts of an HTTP/1.1 request this app needs.</summary>
public sealed record HttpRequest(string Method, string Path, string Query, byte[] Body)
{
    public const int MaxHeaderBytes = 64 * 1024;
    public const int MaxBodyBytes = 4 * 1024 * 1024;

    /// <summary>Reads one request. Returns null for anything malformed or too large.</summary>
    public static async Task<HttpRequest?> ReadAsync(Stream s, CancellationToken ct)
    {
        var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int headerEnd;
        while ((headerEnd = buffer.GetBuffer().AsSpan(0, (int)buffer.Length).IndexOf("\r\n\r\n"u8)) < 0)
        {
            int n = await s.ReadAsync(chunk, ct);
            if (n == 0 || buffer.Length + n > MaxHeaderBytes) return null;
            buffer.Write(chunk, 0, n);
        }

        byte[] all = buffer.ToArray();
        var lines = Encoding.ASCII.GetString(all, 0, headerEnd).Split("\r\n");
        var requestLine = lines[0].Split(' ');
        if (requestLine.Length < 3 || !requestLine[2].StartsWith("HTTP/")) return null;

        int length = 0;
        foreach (var line in lines.Skip(1))
        {
            int colon = line.IndexOf(':');
            if (colon <= 0 || !line[..colon].Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) continue;
            if (!int.TryParse(line[(colon + 1)..].Trim(), out length) || length < 0 || length > MaxBodyBytes) return null;
        }

        var body = new byte[length];
        int have = Math.Min(length, all.Length - headerEnd - 4);
        Array.Copy(all, headerEnd + 4, body, 0, have);
        while (have < length)
        {
            int n = await s.ReadAsync(body.AsMemory(have), ct);
            if (n == 0) return null;
            have += n;
        }

        string target = requestLine[1];
        int q = target.IndexOf('?');
        string path = (q < 0 ? target : target[..q]).TrimEnd('/');
        return new HttpRequest(requestLine[0], path, q < 0 ? "" : target[(q + 1)..], body);
    }
}

public static class HttpResponse
{
    public static async Task WriteAsync(Stream s, int status, string contentType, byte[] body, CancellationToken ct)
    {
        string head = $"HTTP/1.1 {status} {Reason(status)}\r\nContent-Type: {contentType}\r\n" +
                      $"Content-Length: {body.Length}\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n";
        await s.WriteAsync(Encoding.ASCII.GetBytes(head), ct);
        await s.WriteAsync(body, ct);
        await s.FlushAsync(ct);
    }

    public static Task TextAsync(Stream s, int status, string text, CancellationToken ct) =>
        WriteAsync(s, status, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(text), ct);

    private static string Reason(int status) => status switch
    {
        200 => "OK", 400 => "Bad Request", 401 => "Unauthorized", 404 => "Not Found", _ => "Error",
    };
}
