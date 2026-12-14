using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Selytrix.Desktop.Services;

/// <summary>One discovered SELYTRIX Core instance.</summary>
public record DiscoveredCore(string Host, int Port, string? Version);

/// <summary>
/// DNS-SD discovery client for <c>_selytrix._tcp.local</c> (onboarding step 2).
/// Sends a PTR query to the mDNS multicast group and parses SRV/TXT answers.
/// </summary>
public static class MdnsDiscovery
{
    private const string ServiceName = "_selytrix._tcp.local";
    private static readonly IPAddress MulticastAddress = IPAddress.Parse("224.0.0.251");
    private const int MdnsPort = 5353;

    /// <summary>Waits up to <c>timeout</c> for Core announcements on the local network.</summary>
    public static async Task<IReadOnlyList<DiscoveredCore>> DiscoverAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        var results = new Dictionary<string, DiscoveredCore>();
        using var udp = new UdpClient();
        udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
        try
        {
            udp.JoinMulticastGroup(MulticastAddress);
        }
        catch (SocketException)
        {
            // No multicast on this interface – discovery unavailable, manual entry applies.
            return results.Values.ToList();
        }

        var query = BuildPtrQuery();
        await udp.SendAsync(query, query.Length, new IPEndPoint(MulticastAddress, MdnsPort)).ConfigureAwait(false);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline && !cts.Token.IsCancellationRequested)
        {
            try
            {
                var receive = udp.ReceiveAsync(cts.Token).AsTask();
                var completed = await Task.WhenAny(receive, Task.Delay(500, cts.Token)).ConfigureAwait(false);
                if (completed != receive) continue;
                var result = await receive.ConfigureAwait(false);
                var discovered = ParseResponse(result.Buffer);
                if (discovered is { } core)
                {
                    var host = result.RemoteEndPoint.Address.ToString();
                    results.TryAdd(host + ":" + core.Port, new DiscoveredCore(host, core.Port, core.Version));
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
            }
        }
        return results.Values.ToList();
    }

    private static byte[] BuildPtrQuery()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        // Header: ID, flags (standard query), QD=1
        w.Write((byte)0); w.Write((byte)1); w.Write((byte)0x84); w.Write((byte)0);
        w.Write((byte)0); w.Write((byte)1); w.Write((byte)0); w.Write((byte)0);
        w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0);
        WriteName(w, ServiceName);
        w.Write((byte)0); w.Write((byte)12); // PTR
        w.Write((byte)0); w.Write((byte)1); // IN
        w.Flush();
        return ms.ToArray();
    }

    private static DiscoveredCore? ParseResponse(byte[] buffer)
    {
        try
        {
            var index = 0;
            SkipHeader(buffer, ref index);
            var answers = ReadUInt16(buffer, 6);

            for (var i = 0; i < answers; i++)
            {
                SkipName(buffer, ref index);
                var type = ReadUInt16(buffer, ref index);
                index += 6; // class + ttl
                var length = ReadUInt16(buffer, ref index);
                var data = index;
                index += length;
                if (type == 33) // SRV
                {
                    var port = (buffer[data + 4] << 8) | buffer[data + 5];
                    string? version = null;
                    // TXT records usually follow; look for version= in the remaining buffer.
                    var versionIndex = FindAscii(buffer, "version=");
                    if (versionIndex >= 0)
                    {
                        var end = versionIndex;
                        while (end < buffer.Length && buffer[end] >= 0x20 && buffer[end] < 0x7F) end++;
                        version = Encoding.ASCII.GetString(buffer, versionIndex + 8, Math.Min(end - versionIndex - 8, 32));
                    }
                    return new DiscoveredCore(string.Empty, port, version);
                }
            }
        }
        catch (IndexOutOfRangeException)
        {
        }
        return null;
    }

    private static int FindAscii(byte[] buffer, string needle)
    {
        var needleBytes = Encoding.ASCII.GetBytes(needle);
        for (var i = 0; i <= buffer.Length - needleBytes.Length; i++)
        {
            var match = true;
            for (var j = 0; j < needleBytes.Length; j++)
            {
                if (buffer[i + j] != needleBytes[j]) { match = false; break; }
            }
            if (match) return i;
        }
        return -1;
    }

    private static void SkipHeader(byte[] b, ref int i) => i += 12;

    private static ushort ReadUInt16(byte[] b, ref int i)
    {
        var v = (ushort)((b[i] << 8) | b[i + 1]);
        i += 2;
        return v;
    }

    private static ushort ReadUInt16(byte[] b, int i) => (ushort)((b[i] << 8) | b[i + 1]);

    private static void SkipName(byte[] b, ref int i)
    {
        while (i < b.Length && b[i] != 0)
        {
            if ((b[i] & 0xC0) == 0xC0) { i += 2; return; }
            i += b[i] + 1;
        }
        i++;
    }

    private static void WriteName(BinaryWriter w, string name)
    {
        foreach (var label in name.Split('.'))
        {
            if (label.Length == 0) continue;
            w.Write((byte)label.Length);
            w.Write(Encoding.ASCII.GetBytes(label));
        }
        w.Write((byte)0);
    }
}
