using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using SoundcoreControl.Models;

namespace SoundcoreControl.Services;

/// <summary>
/// Discovers paired and active Soundcore Bluetooth devices on Windows via native
/// BluetoothAPIs.dll, BTHPORT/BTHENUM registry lookup, and WinMM audio endpoints,
/// and establishes verified RFCOMM SPP control sockets (Ws2_32.dll AF_BTH).
/// </summary>
public sealed partial class WindowsBluetoothService : IDisposable
{
    // Soundcore vendor RFCOMM UUID scheme: 0cf12d31-fac3-4553-bd80-d6832e7<model5hex>
    private static readonly Guid[] KnownSoundcoreServiceUuids =
    [
        new("0cf12d31-fac3-4553-bd80-d6832e7b3035"), // Space One (A3035/B3035)
        new("0cf12d31-fac3-4553-bd80-d6832e7a3035"), // Space One alt
        new("0cf12d31-fac3-4553-bd80-d6832e7a3040"), // Space Q45 (A3040)
        new("0cf12d31-fac3-4553-bd80-d6832e7a3062"), // Space One Pro (A3062)
        new("0cf12d31-fac3-4553-bd80-d6832e7a3028"), // Life Q30 (A3028)
        new("0cf12d31-fac3-4553-bd80-d6832e7a3027"), // Life Q35 (A3027)
        new("0cf12d31-fac3-4553-bd80-d6832e7a3947"), // Liberty 4 NC (A3947)
        new("0cf12d31-fac3-4553-bd80-d6832e7a3936"), // Space A40 (A3936)
        new("011cf5da-fac3-4553-bd80-d6832e7a3035"), // Alternate Space One UUID
        new("011cf5da-0000-1000-8000-00805f9b34fb"), // Soundcore SPP variant
        new("0cf82d6a-0000-1000-8000-00805f9b34fb"), // Soundcore SPP variant
        new("0cf12d31-0000-1000-8000-00805f9b34fb"), // Soundcore SPP variant
        new("00001101-0000-1000-8000-00805f9b34fb")  // Standard Bluetooth SPP
    ];

    private static readonly string[] SoundcoreNameHints =
    [
        "soundcore", "anker", "space one", "space q", "space a", "liberty",
        "life q", "q30", "q35", "q45", "q20", "aerofit", "sport x", "p40i", "p30i", "r50i"
    ];

    private IntPtr _socketHandle = new(-1);
    private CancellationTokenSource? _receiveCts;
    private Task? _ioTask;
    private bool _wsaInitialized;
    private readonly object _socketLock = new();
    private readonly SemaphoreSlim _connectSemaphore = new(1, 1);
    private readonly ConcurrentQueue<(byte[] Packet, TaskCompletionSource<bool> Tcs)> _txQueue = new();

    public bool IsConnected { get; private set; }
    public BluetoothDiscoveredDevice? ConnectedDevice { get; private set; }

    public event Action<ProtocolLogEntry>? PacketLogged;
    public event Action<SoundcoreStateSnapshot>? StateReceived;
    public event Action<string>? ConnectionStatusChanged;

    public async Task<IReadOnlyList<BluetoothDiscoveredDevice>> DiscoverPairedDevicesAsync()
    {
        return await Task.Run(() =>
        {
            var byAddress = new Dictionary<ulong, BluetoothDiscoveredDevice>();
            var activeAudioNames = GetActiveAudioOutputDeviceNames();

            // 1. Primary Win32 Bluetooth device enumeration (BluetoothAPIs.dll)
            try
            {
                var searchParams = new BLUETOOTH_DEVICE_SEARCH_PARAMS
                {
                    dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_SEARCH_PARAMS>(),
                    fReturnAuthenticated = true,
                    fReturnRemembered = true,
                    fReturnUnknown = true,
                    fReturnConnected = true,
                    fIssueInquiry = false,
                    cTimeoutMultiplier = 2,
                    hRadio = IntPtr.Zero
                };

                var deviceInfo = new BLUETOOTH_DEVICE_INFO
                {
                    dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>()
                };

                IntPtr findHandle = BluetoothFindFirstDevice(ref searchParams, ref deviceInfo);
                if (findHandle != IntPtr.Zero)
                {
                    try
                    {
                        do
                        {
                            string name = string.IsNullOrWhiteSpace(deviceInfo.szName)
                                ? "Unnamed Bluetooth Device"
                                : deviceInfo.szName.Trim();

                            bool audioActive = activeAudioNames.Any(a =>
                                a.Contains(name, StringComparison.OrdinalIgnoreCase));

                            bool isConnected = deviceInfo.fConnected || audioActive;
                            bool isSoundcore = LooksLikeSoundcoreName(name);

                            byAddress[deviceInfo.Address] = new BluetoothDiscoveredDevice
                            {
                                Name = name,
                                Address = deviceInfo.Address,
                                FormattedAddress = FormatBluetoothAddress(deviceInfo.Address),
                                IsConnected = isConnected,
                                IsRemembered = deviceInfo.fRemembered || deviceInfo.fAuthenticated,
                                LooksLikeSoundcore = isSoundcore
                            };
                        }
                        while (BluetoothFindNextDevice(findHandle, ref deviceInfo));
                    }
                    finally
                    {
                        BluetoothFindDeviceClose(findHandle);
                    }
                }
                else
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 0 && err != 259)
                    {
                        Log("SYS", $"Win32 BluetoothFindFirstDevice code {err}", "");
                    }
                }
            }
            catch (Exception ex)
            {
                Log("SYS", $"Bluetooth API scan error: {ex.Message}", "");
            }

            // 2. Fallback: BTHPORT & BTHENUM registry caches (recovers MAC when Win32 scan is incomplete)
            try
            {
                ReadBthportRegistryDevices(byAddress, activeAudioNames);
                ReadBthenumRegistryDevices(byAddress, activeAudioNames);
            }
            catch
            {
                // Ignore if restricted in sandboxed environments.
            }

            // 3. Fallback: Active WinMM audio endpoint name
            var results = byAddress.Values.ToList();
            foreach (string endpoint in activeAudioNames)
            {
                if (!LooksLikeSoundcoreName(endpoint)) continue;
                bool alreadyMatched = results.Any(r =>
                    endpoint.Contains(r.Name, StringComparison.OrdinalIgnoreCase) ||
                    r.Name.Contains(endpoint, StringComparison.OrdinalIgnoreCase));

                if (!alreadyMatched)
                {
                    results.Add(new BluetoothDiscoveredDevice
                    {
                        Name = CleanAudioEndpointName(endpoint),
                        Address = 0,
                        FormattedAddress = "Windows Audio Endpoint (MAC unavailable)",
                        IsConnected = true,
                        IsRemembered = true,
                        LooksLikeSoundcore = true
                    });
                }
            }

            return results
                .OrderByDescending(d => d.LooksLikeSoundcore)
                .ThenByDescending(d => d.IsConnected)
                .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        });
    }

    public async Task<(bool Success, string Message)> ConnectAsync(BluetoothDiscoveredDevice device)
    {
        if (device.Address == 0)
        {
            string msg = $"{device.Name} was detected via Windows Audio only (no Bluetooth MAC address found for RFCOMM).";
            Log("SYS", msg, "");
            return (false, msg);
        }

        await _connectSemaphore.WaitAsync();
        try
        {
            Disconnect();
            return await Task.Run(() =>
            {
                try
                {
                    EnsureWsaInitialized();
                    int lastWsaError = 0;

                    // Put known Soundcore UUIDs first (so b3035 connects before generic 00001101 SPP),
                    // then append any non-SIG vendor UUIDs from SDP.
                    var candidateUuids = new List<Guid>(KnownSoundcoreServiceUuids);
                    foreach (var discoveredGuid in EnumerateDeviceServiceUuids(device.Address))
                    {
                        if (!IsStandardBluetoothSigUuid(discoveredGuid) && !candidateUuids.Contains(discoveredGuid))
                        {
                            candidateUuids.Add(discoveredGuid);
                        }
                    }

                    Log("SYS", $"Probing {candidateUuids.Count} Soundcore RFCOMM UUID(s) on {device.Name} [{device.FormattedAddress}]...", "");

                    foreach (var serviceGuid in candidateUuids)
                    {
                        var (ok, wsaErr) = TryConnectSocket(device, serviceGuid, port: 0, requireHandshake: true);
                        if (ok)
                        {
                            return (true, $"RFCOMM Verified: {device.Name}");
                        }
                        if (wsaErr != 0) lastWsaError = wsaErr;
                    }

                    Log("SYS", $"UUID probes did not answer 09 FF (last WSA={lastWsaError}); probing RFCOMM channels 1..30...", "");
                    for (uint ch = 1; ch <= 30; ch++)
                    {
                        var (ok, wsaErr) = TryConnectSocket(device, Guid.Empty, port: ch, requireHandshake: true);
                        if (ok)
                        {
                            return (true, $"RFCOMM Verified: {device.Name} (Channel {ch})");
                        }
                        if (wsaErr != 0) lastWsaError = wsaErr;
                    }

                    string hint = lastWsaError switch
                    {
                        10061 => "Connection refused (WSA 10061) — close the Soundcore app on your phone/tablet so the headphones release the control channel, then click Connect.",
                        10060 => "Timed out (WSA 10060) — ensure the headphones are powered on and within range.",
                        10049 or 10064 => "RFCOMM service unreachable (WSA 10064) — try unpairing and re-pairing the headphones in Windows Bluetooth Settings.",
                        _ => $"Could not open Soundcore RFCOMM channel (WSA {lastWsaError}). Close the phone Soundcore app if connected via Multipoint, then retry."
                    };

                    Log("SYS", hint, "");
                    return (false, hint);
                }
                catch (Exception ex)
                {
                    Log("SYS", $"RFCOMM connect failed: {ex.Message}", "");
                    return (false, ex.Message);
                }
            });
        }
        finally
        {
            _connectSemaphore.Release();
        }
    }

    private (bool Connected, int WsaError) TryConnectSocket(
        BluetoothDiscoveredDevice device,
        Guid serviceGuid,
        uint port,
        bool requireHandshake)
    {
        IntPtr sock = WSASocket(AF_BTH, SOCK_STREAM, BTHPROTO_RFCOMM, IntPtr.Zero, 0, 0);
        if (sock == new IntPtr(-1))
        {
            return (false, WSAGetLastError());
        }

        var addr = new SOCKADDR_BTH
        {
            addressFamily = AF_BTH,
            btAddr = device.Address,
            serviceClassId = serviceGuid,
            port = port
        };

        string label = port > 0 ? $"Channel {port}" : $"UUID {serviceGuid}";
        int rc = connect(sock, ref addr, Marshal.SizeOf<SOCKADDR_BTH>());
        if (rc != 0)
        {
            int err = WSAGetLastError();
            closesocket(sock);
            return (false, err);
        }

        if (requireHandshake)
        {
            byte[] probe = SoundcoreProtocol.BuildGetStateRequest();
            int sent = send(sock, probe, probe.Length, 0);
            if (sent != probe.Length)
            {
                int sendErr = WSAGetLastError();
                Log("SYS", $"Socket connected on {label} but send failed (WSA {sendErr})", "");
                closesocket(sock);
                return (false, sendErr);
            }

            // Use select() for 1500ms timeout without altering SO_RCVTIMEO on the socket
            if (!WaitReadable(sock, 1500))
            {
                Log("SYS", $"Ignored {label}: handshake timed out (no 09 FF reply)", "");
                closesocket(sock);
                return (false, 0);
            }

            var rxBuf = new byte[512];
            int recvd = recv(sock, rxBuf, rxBuf.Length, 0);
            if (recvd < 5 || rxBuf[0] != 0x09 || rxBuf[1] != 0xFF)
            {
                int rxErr = recvd <= 0 ? WSAGetLastError() : 0;
                string preview = recvd > 0 ? SoundcoreProtocol.ToHex(rxBuf.AsSpan(0, recvd)) : $"no data (WSA {rxErr})";
                Log("SYS", $"Ignored {label}: did not return Soundcore 09 FF handshake", preview);
                closesocket(sock);
                return (false, rxErr);
            }

            string rxHex = SoundcoreProtocol.ToHex(rxBuf.AsSpan(0, recvd));
            if (SoundcoreProtocol.TryParseInboundPacket(rxBuf.AsSpan(0, recvd), out var snap, out var desc))
            {
                Log("RX", $"Handshake OK ({label}): {desc}", rxHex);
                if (snap is not null) StateReceived?.Invoke(snap);
            }
            else
            {
                Log("RX", $"Handshake OK ({label}): {desc}", rxHex);
            }
        }

        lock (_socketLock)
        {
            _socketHandle = sock;
            IsConnected = true;
            ConnectedDevice = device;
        }

        Log("SYS", $"RFCOMM verified on {device.Name} ({label})", "");
        ConnectionStatusChanged?.Invoke($"RFCOMM Verified: {device.Name}");
        StartIoLoop();

        // Delayed follow-up state request to confirm StartIoLoop receives packets cleanly
        _ = Task.Run(async () =>
        {
            await Task.Delay(350);
            if (IsConnected)
            {
                await SendPacketAsync(SoundcoreProtocol.BuildGetStateRequest(), "Sync State (Post-Connect)");
            }
        });
        return (true, 0);
    }

    private static int WaitReadableStatus(IntPtr sock, int timeoutMs)
    {
        var arr = new IntPtr[64];
        arr[0] = sock;
        var readSet = new FD_SET
        {
            fd_count = 1,
            fd_array = arr
        };
        var tv = new TIMEVAL
        {
            tv_sec = timeoutMs / 1000,
            tv_usec = (timeoutMs % 1000) * 1000
        };
        return select(0, ref readSet, IntPtr.Zero, IntPtr.Zero, ref tv);
    }

    private static bool WaitReadable(IntPtr sock, int timeoutMs) =>
        WaitReadableStatus(sock, timeoutMs) > 0;

    public async Task<bool> SendPacketAsync(byte[] packet, string summary)
    {
        Log("TX", summary, SoundcoreProtocol.ToHex(packet));

        lock (_socketLock)
        {
            if (!IsConnected || _socketHandle == new IntPtr(-1))
            {
                return false;
            }
        }

        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _txQueue.Enqueue((packet, tcs));
        return await tcs.Task;
    }

    public void Disconnect()
    {
        _receiveCts?.Cancel();
        try { _ioTask?.Wait(500); } catch { /* ignore shutdown wait */ }
        _receiveCts?.Dispose();
        _receiveCts = null;
        _ioTask = null;

        while (_txQueue.TryDequeue(out var pending))
        {
            pending.Tcs.TrySetResult(false);
        }

        lock (_socketLock)
        {
            if (_socketHandle != new IntPtr(-1))
            {
                closesocket(_socketHandle);
                _socketHandle = new IntPtr(-1);
            }
            if (IsConnected)
            {
                IsConnected = false;
                ConnectedDevice = null;
                Log("SYS", "Disconnected RFCOMM session", "");
                ConnectionStatusChanged?.Invoke("Disconnected");
            }
        }
    }

    private static IReadOnlyList<Guid> EnumerateDeviceServiceUuids(ulong address)
    {
        var list = new List<Guid>();
        try
        {
            var info = new BLUETOOTH_DEVICE_INFO
            {
                dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>(),
                Address = address
            };

            uint count = 32;
            var guids = new Guid[count];
            uint res = BluetoothEnumerateInstalledServices(IntPtr.Zero, ref info, ref count, guids);
            if (res == 0 && count > 0)
            {
                for (int i = 0; i < Math.Min(count, (uint)guids.Length); i++)
                {
                    list.Add(guids[i]);
                }
            }
        }
        catch
        {
            // Ignore enumeration errors.
        }
        return list;
    }

    private static bool IsStandardBluetoothSigUuid(Guid guid)
    {
        // Standard Bluetooth SIG base UUIDs (except 00001101 SPP, which we keep as explicit fallback)
        string str = guid.ToString();
        return str.EndsWith("-0000-1000-8000-00805f9b34fb", StringComparison.OrdinalIgnoreCase) &&
               !str.StartsWith("00001101-", StringComparison.OrdinalIgnoreCase);
    }

    private static void ReadBthportRegistryDevices(
        Dictionary<ulong, BluetoothDiscoveredDevice> byAddress,
        IReadOnlyList<string> activeAudioNames)
    {
        using var devicesKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BTHPORT\Parameters\Devices");
        if (devicesKey is null) return;

        foreach (string subName in devicesKey.GetSubKeyNames())
        {
            if (subName.Length != 12 || !ulong.TryParse(subName, System.Globalization.NumberStyles.HexNumber, null, out ulong addr))
            {
                continue;
            }
            if (byAddress.ContainsKey(addr)) continue;

            using var devKey = devicesKey.OpenSubKey(subName);
            if (devKey is null) continue;

            string? name = null;
            if (devKey.GetValue("Name") is byte[] nameBytes && nameBytes.Length > 0)
            {
                name = System.Text.Encoding.UTF8.GetString(nameBytes).TrimEnd('\0').Trim();
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                name = devKey.GetValue("FriendlyName")?.ToString()?.Trim();
            }
            if (string.IsNullOrWhiteSpace(name)) continue;

            bool audioActive = activeAudioNames.Any(a => a.Contains(name, StringComparison.OrdinalIgnoreCase));
            byAddress[addr] = new BluetoothDiscoveredDevice
            {
                Name = name,
                Address = addr,
                FormattedAddress = FormatBluetoothAddress(addr),
                IsConnected = audioActive,
                IsRemembered = true,
                LooksLikeSoundcore = LooksLikeSoundcoreName(name)
            };
        }
    }

    private static void ReadBthenumRegistryDevices(
        Dictionary<ulong, BluetoothDiscoveredDevice> byAddress,
        IReadOnlyList<string> activeAudioNames)
    {
        using var bthenumKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\BTHENUM");
        if (bthenumKey is null) return;

        foreach (string svcSubKeyName in bthenumKey.GetSubKeyNames())
        {
            using var svcKey = bthenumKey.OpenSubKey(svcSubKeyName);
            if (svcKey is null) continue;

            foreach (string instanceName in svcKey.GetSubKeyNames())
            {
                var macMatch = DevMacRegex().Match(instanceName);
                if (!macMatch.Success) continue;
                if (!ulong.TryParse(macMatch.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out ulong addr))
                    continue;
                if (byAddress.ContainsKey(addr)) continue;

                using var instKey = svcKey.OpenSubKey(instanceName);
                string? friendly = instKey?.GetValue("FriendlyName")?.ToString()?.Trim();
                if (string.IsNullOrWhiteSpace(friendly)) continue;

                string cleaned = CleanAudioEndpointName(friendly);
                if (!LooksLikeSoundcoreName(cleaned)) continue;

                bool audioActive = activeAudioNames.Any(a => a.Contains(cleaned, StringComparison.OrdinalIgnoreCase));
                byAddress[addr] = new BluetoothDiscoveredDevice
                {
                    Name = cleaned,
                    Address = addr,
                    FormattedAddress = FormatBluetoothAddress(addr),
                    IsConnected = audioActive,
                    IsRemembered = true,
                    LooksLikeSoundcore = true
                };
            }
        }
    }

    private static IReadOnlyList<string> GetActiveAudioOutputDeviceNames()
    {
        var names = new List<string>();
        try
        {
            uint count = waveOutGetNumDevs();
            for (uint i = 0; i < count; i++)
            {
                if (waveOutGetDevCapsW(i, out var caps, (uint)Marshal.SizeOf<WAVEOUTCAPSW>()) == 0 &&
                    !string.IsNullOrWhiteSpace(caps.szPname))
                {
                    names.Add(caps.szPname.Trim());
                }
            }
        }
        catch
        {
            // Ignore WinMM lookup errors.
        }
        return names;
    }

    private static string CleanAudioEndpointName(string endpoint)
    {
        int open = endpoint.IndexOf('(');
        int close = endpoint.LastIndexOf(')');
        if (open >= 0 && close > open + 1)
        {
            string inner = endpoint[(open + 1)..close].Trim();
            if (LooksLikeSoundcoreName(inner)) return inner;
        }
        return endpoint.Replace("Hands-Free", "", StringComparison.OrdinalIgnoreCase)
                       .Replace("Stereo", "", StringComparison.OrdinalIgnoreCase)
                       .Trim();
    }

    public static bool LooksLikeSoundcoreName(string name) =>
        SoundcoreNameHints.Any(h => name.Contains(h, StringComparison.OrdinalIgnoreCase));

    private void StartIoLoop()
    {
        _receiveCts = new CancellationTokenSource();
        var token = _receiveCts.Token;

        _ioTask = Task.Run(() =>
        {
            var buffer = new byte[2048];
            while (!token.IsCancellationRequested)
            {
                IntPtr sock;
                lock (_socketLock)
                {
                    if (!IsConnected || _socketHandle == new IntPtr(-1))
                        break;
                    sock = _socketHandle;
                }

                // 1. Flush any queued outbound packets on this same socket thread
                while (_txQueue.TryDequeue(out var item))
                {
                    int sent = send(sock, item.Packet, item.Packet.Length, 0);
                    if (sent == -1)
                    {
                        int err = WSAGetLastError();
                        Log("SYS", $"Socket send failed (WSA {err})", "");
                        item.Tcs.TrySetResult(false);
                    }
                    else
                    {
                        item.Tcs.TrySetResult(sent == item.Packet.Length);
                    }
                }

                // 2. Poll readability via select() (40ms) without holding a concurrent blocking recv()
                int ready = WaitReadableStatus(sock, 40);
                if (ready < 0)
                {
                    int err = WSAGetLastError();
                    Log("SYS", $"Socket select error (WSA {err})", "");
                    if (!token.IsCancellationRequested) _ = Task.Run(Disconnect);
                    break;
                }
                if (ready == 0)
                {
                    continue;
                }

                int received = recv(sock, buffer, buffer.Length, 0);
                if (received <= 0)
                {
                    int err = received < 0 ? WSAGetLastError() : 0;
                    Log("SYS", $"RFCOMM stream closed (recv={received}, WSA {err})", "");
                    if (!token.IsCancellationRequested) _ = Task.Run(Disconnect);
                    break;
                }

                var span = buffer.AsSpan(0, received);
                string hex = SoundcoreProtocol.ToHex(span);

                if (SoundcoreProtocol.TryParseInboundPacket(span, out var snapshot, out var desc))
                {
                    Log("RX", desc, hex);
                    if (snapshot is not null)
                    {
                        StateReceived?.Invoke(snapshot);
                    }
                }
                else
                {
                    Log("RX", desc, hex);
                }
            }
        }, token);
    }

    private void EnsureWsaInitialized()
    {
        if (_wsaInitialized) return;
        int res = WSAStartup(0x0202, out _);
        if (res != 0)
        {
            throw new SocketException(res);
        }
        _wsaInitialized = true;
    }

    private void Log(string direction, string summary, string hex)
    {
        PacketLogged?.Invoke(new ProtocolLogEntry
        {
            Timestamp = DateTime.Now,
            Direction = direction,
            Summary = summary,
            HexPayload = hex
        });
    }

    private static string FormatBluetoothAddress(ulong addr)
    {
        byte[] bytes = BitConverter.GetBytes(addr);
        return $"{bytes[5]:X2}:{bytes[4]:X2}:{bytes[3]:X2}:{bytes[2]:X2}:{bytes[1]:X2}:{bytes[0]:X2}";
    }

    public void Dispose()
    {
        Disconnect();
        if (_wsaInitialized)
        {
            WSACleanup();
            _wsaInitialized = false;
        }
    }

    public static bool SelfTestMarshalSelect()
    {
        try
        {
            var arr = new IntPtr[64];
            var set = new FD_SET { fd_count = 1, fd_array = arr };
            return Marshal.SizeOf(set) > 0;
        }
        catch
        {
            return false;
        }
    }

    [GeneratedRegex(@"DEV_([0-9A-Fa-f]{12})", RegexOptions.IgnoreCase)]
    private static partial Regex DevMacRegex();

    private const ushort AF_BTH = 32;
    private const int SOCK_STREAM = 1;
    private const int BTHPROTO_RFCOMM = 3;
    private const int SOL_SOCKET = 0xFFFF;
    private const int SO_RCVTIMEO = 0x1006;

    [StructLayout(LayoutKind.Sequential)]
    private struct BLUETOOTH_DEVICE_SEARCH_PARAMS
    {
        public int dwSize;
        [MarshalAs(UnmanagedType.Bool)] public bool fReturnAuthenticated;
        [MarshalAs(UnmanagedType.Bool)] public bool fReturnRemembered;
        [MarshalAs(UnmanagedType.Bool)] public bool fReturnUnknown;
        [MarshalAs(UnmanagedType.Bool)] public bool fReturnConnected;
        [MarshalAs(UnmanagedType.Bool)] public bool fIssueInquiry;
        public byte cTimeoutMultiplier;
        public IntPtr hRadio;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BLUETOOTH_DEVICE_INFO
    {
        public int dwSize;
        public ulong Address;
        public uint ulClassofDevice;
        [MarshalAs(UnmanagedType.Bool)] public bool fConnected;
        [MarshalAs(UnmanagedType.Bool)] public bool fRemembered;
        [MarshalAs(UnmanagedType.Bool)] public bool fAuthenticated;
        public SYSTEMTIME stLastSeen;
        public SYSTEMTIME stLastUsed;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
        public string szName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEMTIME
    {
        public ushort wYear, wMonth, wDayOfWeek, wDay, wHour, wMinute, wSecond, wMilliseconds;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct SOCKADDR_BTH
    {
        public ushort addressFamily;
        public ulong btAddr;
        public Guid serviceClassId;
        public uint port;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WSAData
    {
        public short wVersion;
        public short wHighVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)]
        public string szDescription;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)]
        public string szSystemStatus;
        public short iMaxSockets;
        public short iMaxUdpDg;
        public IntPtr lpVendorInfo;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WAVEOUTCAPSW
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szPname;
        public uint dwFormats;
        public ushort wChannels;
        public ushort wReserved1;
        public uint dwSupport;
    }

    [DllImport("BluetoothAPIs.dll", SetLastError = true)]
    private static extern IntPtr BluetoothFindFirstDevice(
        ref BLUETOOTH_DEVICE_SEARCH_PARAMS pbtsp,
        ref BLUETOOTH_DEVICE_INFO pbtdi);

    [DllImport("BluetoothAPIs.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BluetoothFindNextDevice(
        IntPtr hFind,
        ref BLUETOOTH_DEVICE_INFO pbtdi);

    [DllImport("BluetoothAPIs.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BluetoothFindDeviceClose(IntPtr hFind);

    [DllImport("BluetoothAPIs.dll", SetLastError = true)]
    private static extern uint BluetoothEnumerateInstalledServices(
        IntPtr hRadio,
        ref BLUETOOTH_DEVICE_INFO pbtdi,
        ref uint pcServices,
        [Out] Guid[] pGuidServices);

    [DllImport("winmm.dll")]
    private static extern uint waveOutGetNumDevs();

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern uint waveOutGetDevCapsW(uint uDeviceID, out WAVEOUTCAPSW pwoc, uint cbwoc);

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern int WSAStartup(ushort wVersionRequested, out WSAData lpWSAData);

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern int WSACleanup();

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern IntPtr WSASocket(int af, int type, int protocol, IntPtr lpProtocolInfo, uint g, uint dwFlags);

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern int connect(IntPtr s, ref SOCKADDR_BTH name, int namelen);

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern int send(IntPtr s, byte[] buf, int len, int flags);

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern int recv(IntPtr s, byte[] buf, int len, int flags);

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern int closesocket(IntPtr s);

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern int setsockopt(IntPtr s, int level, int optname, ref int optval, int optlen);

    [DllImport("Ws2_32.dll", SetLastError = true)]
    private static extern int select(int nfds, ref FD_SET readfds, IntPtr writefds, IntPtr exceptfds, ref TIMEVAL timeout);

    [StructLayout(LayoutKind.Sequential)]
    private struct FD_SET
    {
        public uint fd_count;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
        public IntPtr[] fd_array;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TIMEVAL
    {
        public int tv_sec;
        public int tv_usec;
    }

    [DllImport("Ws2_32.dll")]
    private static extern int WSAGetLastError();
}
