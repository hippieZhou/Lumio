// 保存为 MulticastSniffer.cs，可直接通过 `dotnet run MulticastSniffer.cs` 运行（.NET 10+）
// 或放入任意 .NET 8+ 控制台项目中替换 Program.cs 编译运行

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace IptvMulticastSniffer;

public static class Program
{
    public static async Task Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.WriteLine("=== IPTV 组播频道自动嗅探器 (单文件版) ===\n");

        // 1. 选择探测模式（推荐优先选模式 2，直接复用你已部署的 iStoreOS rtp2httpd）
        Console.WriteLine("请选择嗅探模式：");
        Console.WriteLine("  [1] 本机网卡直连组播扫描 (UDP IGMP Join)");
        Console.WriteLine("  [2] 通过 iStoreOS rtp2httpd 网关扫描 (推荐，抗干扰且直接验证转单播链路)");
        Console.Write("\n请输入选项 [1/2] (默认 2): ");
        string? modeInput = Console.ReadLine()?.Trim();
        bool useProxyMode = modeInput != "1";

        string proxyBaseUrl = "http://192.168.1.108:5140";
        IPAddress localIp = IPAddress.Any;

        if (useProxyMode)
        {
            Console.Write($"请输入 rtp2httpd 网关地址 (默认 {proxyBaseUrl}): ");
            string? inputProxy = Console.ReadLine()?.Trim();
            if (!string.IsNullOrWhiteSpace(inputProxy))
                proxyBaseUrl = inputProxy.TrimEnd('/');
        }
        else
        {
            localIp = SelectLocalInterface();
        }

        // 2. 输入要扫描的组播网段与端口
        Console.Write("\n请输入要扫描的组播 C 段前缀 (例如 239.253.64 或 239.3.1): ");
        string? prefix = Console.ReadLine()?.Trim();
        if (string.IsNullOrWhiteSpace(prefix))
        {
            Console.WriteLine("错误：组播网段前缀不能为空。");
            return;
        }
        // 自动去掉末尾可能误输入的点号
        prefix = prefix.TrimEnd('.');

        Console.Write("请输入组播端口号 (例如 5140 或 8000): ");
        if (!int.TryParse(Console.ReadLine()?.Trim(), out int port) || port is <= 0 or > 65535)
        {
            Console.WriteLine("错误：端口号无效。");
            return;
        }

        Console.Write("请输入单频道探测超时毫秒数 (默认 900，弱网建议 1200): ");
        int timeoutMs = int.TryParse(Console.ReadLine()?.Trim(), out int parsedTimeout) && parsedTimeout > 100
            ? parsedTimeout
            : 900;

        Console.WriteLine($"\n开始扫描 {prefix}.1 ~ {prefix}.254 : {port} ...\n");

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            Console.WriteLine("\n正在停止扫描并保存已发现的频道...");
            cts.Cancel();
        };

        var discovered = await ScanRangeAsync(
            prefix,
            port,
            useProxyMode,
            proxyBaseUrl,
            localIp,
            timeoutMs,
            cts.Token);

        // 3. 导出为标准 M3U 文件
        if (discovered.Count == 0)
        {
            Console.WriteLine("\n未探测到活跃组播视频流。请检查组播网段/端口是否正确，或确认防火墙已放行。");
            return;
        }

        string fileName = $"iptv_{prefix.Replace('.', '_')}_{port}_{DateTime.Now:yyyyMMdd_HHmmss}.m3u";
        await ExportM3uAsync(fileName, discovered, useProxyMode ? proxyBaseUrl : null);

        Console.WriteLine($"\n扫描完成！共发现 {discovered.Count} 个有效频道。");
        Console.WriteLine($"已自动生成播放列表：{Path.GetFullPath(fileName)}");
    }

    private static IPAddress SelectLocalInterface()
    {
        var interfaces = NetworkInterface.GetAllNetworkInterfaces()
            .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                         ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(ni => ni.GetIPProperties().UnicastAddresses
                .Where(ua => ua.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(ua => (Name: ni.Name, Description: ni.Description, Ip: ua.Address)))
            .ToList();

        if (interfaces.Count == 0)
            return IPAddress.Any;

        Console.WriteLine("\n检测到以下可用本机网卡：");
        for (int i = 0; i < interfaces.Count; i++)
        {
            Console.WriteLine($"  [{i}] {interfaces[i].Ip,-15} | {interfaces[i].Name} ({interfaces[i].Description})");
        }

        Console.Write($"请选择接收组播的网卡编号 [0-{interfaces.Count - 1}] (默认 0): ");
        if (int.TryParse(Console.ReadLine()?.Trim(), out int idx) && idx >= 0 && idx < interfaces.Count)
            return interfaces[idx].Ip;

        return interfaces[0].Ip;
    }

    private static async Task<List<ChannelProbeResult>> ScanRangeAsync(
        string subnetPrefix,
        int port,
        bool useProxyMode,
        string proxyBaseUrl,
        IPAddress localIp,
        int timeoutMs,
        CancellationToken ct)
    {
        var results = new ConcurrentBag<ChannelProbeResult>();
        // 代理模式下并发控制在 6（不超过 rtp2httpd maxclients）；直连 UDP 模式下可用 16 并发
        int maxConcurrency = useProxyMode ? 6 : 16;
        using var semaphore = new SemaphoreSlim(maxConcurrency);
        using var httpClient = new HttpClient(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromMilliseconds(timeoutMs)
        });

        int completedCount = 0;
        var tasks = Enumerable.Range(1, 254).Select(async hostIndex =>
        {
            if (ct.IsCancellationRequested) return;

            await semaphore.WaitAsync(ct);
            try
            {
                string multicastIp = $"{subnetPrefix}.{hostIndex}";
                ChannelProbeResult? probe = useProxyMode
                    ? await ProbeViaHttpProxyAsync(httpClient, proxyBaseUrl, multicastIp, port, timeoutMs, ct)
                    : await ProbeViaUdpMulticastAsync(multicastIp, port, localIp, timeoutMs, ct);

                if (probe is not null)
                {
                    results.Add(probe);
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"[发现频道] {probe.RawMulticastUrl,-28} | 首包/采样: {probe.SampleBytes} Bytes");
                    Console.ResetColor();
                }
            }
            catch (OperationCanceledException)
            {
                // 用户取消扫描
            }
            finally
            {
                semaphore.Release();
                int done = Interlocked.Increment(ref completedCount);
                Console.Title = $"IPTV 组播嗅探进度: {done}/254 (已发现 {results.Count} 个)";
            }
        });

        try
        {
            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException) { }

        return results.OrderBy(r => r.HostIndex).ToList();
    }

    /// <summary>
    /// 模式 1：本机网卡直接加入组播组探测（过滤掉小于 1300 字节的非视频广播包）
    /// </summary>
    private static async Task<ChannelProbeResult?> ProbeViaUdpMulticastAsync(
        string multicastIpStr,
        int port,
        IPAddress localIp,
        int timeoutMs,
        CancellationToken ct)
    {
        if (!IPAddress.TryParse(multicastIpStr, out var multicastIp))
            return null;

        // 排除 SSDP 广播地址
        if (multicastIpStr == "239.255.255.250")
            return null;

        using var udpClient = new UdpClient(AddressFamily.InterNetwork);
        udpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        udpClient.Client.Bind(new IPEndPoint(localIp, port));

        try
        {
            udpClient.JoinMulticastGroup(multicastIp, localIp);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeoutMs);

            var packet = await udpClient.ReceiveAsync(timeoutCts.Token);
            // 标准 MPEG-TS UDP 载荷为 1316 字节，RTP 封装为 1328 字节
            if (packet.Buffer.Length >= 1300)
            {
                int hostIdx = int.Parse(multicastIpStr.Split('.').Last());
                return new ChannelProbeResult(hostIdx, multicastIpStr, port, packet.Buffer.Length);
            }
        }
        catch
        {
            // 超时或无数据
        }
        finally
        {
            try { udpClient.DropMulticastGroup(multicastIp); } catch { }
        }

        return null;
    }

    /// <summary>
    /// 模式 2：通过 iStoreOS 上的 rtp2httpd HTTP 代理探测拉流
    /// </summary>
    private static async Task<ChannelProbeResult?> ProbeViaHttpProxyAsync(
        HttpClient httpClient,
        string proxyBaseUrl,
        string multicastIpStr,
        int port,
        int timeoutMs,
        CancellationToken ct)
    {
        string testUrl = $"{proxyBaseUrl}/rtp/{multicastIpStr}:{port}";
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeoutMs);

        try
        {
            using var response = await httpClient.GetAsync(
                testUrl,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (!response.IsSuccessStatusCode)
                return null;

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token);
            byte[] buffer = new byte[4096];
            int bytesRead = await stream.ReadAsync(buffer, timeoutCts.Token);

            // 收到足够字节且包含 MPEG-TS 同步字节 0x47，确认是有效电视流
            if (bytesRead >= 188 && ContainsMpegTsSyncByte(buffer, bytesRead))
            {
                int hostIdx = int.Parse(multicastIpStr.Split('.').Last());
                return new ChannelProbeResult(hostIdx, multicastIpStr, port, bytesRead);
            }
        }
        catch
        {
            // 超时无流
        }

        return null;
    }

    private static bool ContainsMpegTsSyncByte(byte[] buffer, int length)
    {
        // MPEG-TS 包固定 188 字节，且包头首字节恒为 0x47 ('G')
        for (int i = 0; i < length; i++)
        {
            if (buffer[i] == 0x47 && (i + 188 >= length || buffer[i + 188] == 0x47))
                return true;
        }
        return false;
    }

    private static async Task ExportM3uAsync(
        string filePath,
        List<ChannelProbeResult> channels,
        string? proxyBaseUrl)
    {
        var sb = new StringBuilder();
        sb.AppendLine("#EXTM3U");

        int index = 1;
        foreach (var ch in channels)
        {
            string channelName = $"组播频道 {index:D3} ({ch.MulticastIp}:{ch.Port})";
            string streamUrl = proxyBaseUrl is not null
                ? $"{proxyBaseUrl}/rtp/{ch.MulticastIp}:{ch.Port}"
                : ch.RawMulticastUrl;

            sb.AppendLine($"#EXTINF:-1 group-title=\"自动嗅探组播\",{channelName}");
            sb.AppendLine(streamUrl);
            index++;
        }

        await File.WriteAllTextAsync(filePath, sb.ToString(), new UTF8Encoding(false));
    }

    private sealed record ChannelProbeResult(
        int HostIndex,
        string MulticastIp,
        int Port,
        int SampleBytes)
    {
        public string RawMulticastUrl => $"rtp://{MulticastIp}:{Port}";
    }
}