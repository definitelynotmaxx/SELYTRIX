using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Selytrix.Core.Realtime;

/// <summary>
/// Minimal DNS-SD responder announcing <c>_selytrix._tcp.local</c> so the Windows client
/// can discover the Core without manual address entry (spec PART 5.2, PART 15).
/// Only serves SELYTRIX record types; silently ignores everything else.
/// </summary>
public sealed class MdnsAnnouncer : BackgroundService
{
    private const int MdnsPort = 5353;
    private static readonly IPAddress MulticastAddress = IPAddress.Parse("224.0.0.251");
    private const string ServiceType = "_selytrix._tcp.local";
    private const string InstanceName = "SELYTRIX Core";

    private readonly ILogger<MdnsAnnouncer> _logger;
    private readonly int _port;
    private readonly string _version;
    private UdpClient? _udp;

    public MdnsAnnouncer(ILogger<MdnsAnnouncer> logger, int port, string version)
    {
        _logger = logger;
        _port = port;
        _version = version;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (Environment.GetEnvironmentVariable("SELYTRIX_DISABLE_MDNS") == "1")
        {
            _logger.LogInformation("mDNS announcement disabled by configuration.");
            return;
        }

        try
        {
            _udp = new UdpClient(MdnsPort);
            _udp.MulticastLoopback = false;
            _udp.JoinMulticastGroup(MulticastAddress);
        }
        catch (SocketException ex)
        {
            _logger.LogWarning(ex, "mDNS announcement unavailable (port 5353 busy or multicast blocked). Clients can still connect manually.");
            return;
        }

        _logger.LogInformation("Announcing {Service} on port {Port} via mDNS.", ServiceType, _port);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var receive = _udp.ReceiveAsync(stoppingToken).AsTask();
                var timeout = Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
                var completed = await Task.WhenAny(receive, timeout).ConfigureAwait(false);
                if (completed != receive) continue;

                var result = await receive.ConfigureAwait(false);
                if (!IsSelytrixQuery(result.Buffer))
                {
                    continue;
                }

                var response = BuildResponse();
                var remote = new IPEndPoint(result.RemoteEndPoint.Address, result.RemoteEndPoint.Port);
                await _udp.SendAsync(response, response.Length, remote).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException ex)
            {
                _logger.LogDebug(ex, "mDNS receive error (continuing).");
            }
        }
    }

    private static bool IsSelytrixQuery(byte[] buffer)
    {
        // A query for _selytrix._tcp.local contains the service name labels in the question
        // section; searching for the ASCII label is sufficient for our purposes.
        return buffer.AsSpan().IndexOf("_selytrix"u8) >= 0;
    }

    private static int IndexOf(ReadOnlySpan<byte> haystack, ReadOnlySpan<byte> needle)
    {
        for (var i = 0; i <= haystack.Length - needle.Length; i++)
        {
            if (haystack.Slice(i, needle.Length).SequenceEqual(needle)) return i;
        }
        return -1;
    }

    private byte[] BuildResponse()
    {
        var instance = $"{InstanceName}.{ServiceType}";
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);

        // Header: ID=0, flags=standard response, QD=0, AN=3 (PTR, SRV, TXT), NS=0, AR=0.
        WriteUInt16(w, 0);
        WriteUInt16(w, 0x8400);
        WriteUInt16(w, 0); WriteUInt16(w, 3); WriteUInt16(w, 0); WriteUInt16(w, 0);

        // PTR: ServiceType → instance
        WriteName(w, ServiceType);
        WriteUInt16(w, 12); // PTR
        WriteUInt16(w, 0x8001); // class IN, cache-flush
        WriteUInt32(w, 4500);
        WriteName(w, instance);

        // SRV: instance → port
        WriteName(w, instance);
        WriteUInt16(w, 33); // SRV
        WriteUInt16(w, 0x8001);
        WriteUInt32(w, 120);
        WriteUInt16(w, 0); WriteUInt16(w, 0); WriteUInt16(w, (ushort)_port);
        WriteName(w, Environment.MachineName.ToLowerInvariant() + ".local");

        // TXT: version info
        WriteName(w, instance);
        WriteUInt16(w, 16); // TXT
        WriteUInt16(w, 0x8001);
        WriteUInt32(w, 4500);
        var txt = Encoding.ASCII.GetBytes($"version={_version}");
        w.Write((byte)txt.Length);
        w.Write(txt);

        w.Flush();
        return ms.ToArray();
    }

    private static void WriteName(BinaryWriter w, string name)
    {
        foreach (var label in name.Split('.'))
        {
            if (label.Length == 0) continue;
            w.Write((byte)Math.Min(label.Length, 63));
            w.Write(Encoding.ASCII.GetBytes(label));
        }
        w.Write((byte)0);
    }

    private static void WriteUInt16(BinaryWriter w, ushort v)
    {
        w.Write((byte)(v >> 8));
        w.Write((byte)(v & 0xFF));
    }

    private static void WriteUInt32(BinaryWriter w, uint v)
    {
        w.Write((byte)(v >> 24));
        w.Write((byte)((v >> 16) & 0xFF));
        w.Write((byte)((v >> 8) & 0xFF));
        w.Write((byte)(v & 0xFF));
    }

    public override void Dispose()
    {
        _udp?.Dispose();
        base.Dispose();
    }
}
