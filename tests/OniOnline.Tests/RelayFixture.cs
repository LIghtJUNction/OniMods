using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using OniOnline.Network;
using OniOnline.Runtime;
using OniOnline.Sdk;

// A process-local protocol fixture. One real ONI endpoint, in either role. Use
// the game's exported, loader-checked mod requirements, never a fabricated
// Steam identity or a claim that it implements native game services.
internal static class RelayFixture
{
    internal static int Run(string[] args)
    {
        bool nativeHost = args[0] == "--relay-guest";
        bool cut = args.Length == 6 && args[5] == "--cut";
        if (args.Length != 2 && args.Length != 5 && !cut)
            throw new ArgumentException("--relay-host|--relay-guest <probe-directory> [delay-ms jitter-ms bytes-per-second [--cut]]");
        var directory = Path.GetFullPath(args[1]);
        int delay = Setting(args, 2, 140, 3000);
        int jitter = Setting(args, 3, 65, 3000);
        int rate = Setting(args, 4, 4096, 10000000);
        string status = Path.Combine(directory, "online-status.json");
        int pid, port = 0;
        string address = null;
        using (var initial = JsonDocument.Parse(File.ReadAllBytes(status)))
        {
            var menu = initial.RootElement;
            pid = menu.GetProperty("pid").GetInt32();
            if (menu.GetProperty("loaded").GetBoolean() || menu.GetProperty("joined").GetBoolean() != nativeHost ||
                menu.GetProperty("relayHost").GetBoolean() != nativeHost ||
                !menu.GetProperty("mainMenuButton").GetBoolean())
                throw new InvalidOperationException("Check the main-menu probe and its role.");
            if (nativeHost)
            {
                address = menu.GetProperty("roomCode").GetString();
                const string prefix = "oni://127.0.0.1:";
                if (address == null || !address.StartsWith(prefix, StringComparison.Ordinal) ||
                    !int.TryParse(address.Substring(prefix.Length), out port) || port < 1 || port > 65535)
                    throw new InvalidOperationException("Expected a loopback room.");
            }
        }
        var fixture = new FileInfo(Path.Combine(directory, "relay-manifest.bin"));
        if (fixture.Length > ModManifestCodec.MaximumEncodedBytes) throw new InvalidDataException("manifest too large");
        var manifest = ModManifestCodec.Decode(File.ReadAllBytes(fixture.FullName));
        if (!manifest.Entries.Any(entry => entry.Enabled)) throw new InvalidDataException("empty mod fixture");
        var profile = GameplayFramework.CreateNativeProfile("Relay fixture", "dotnet-fixture", "", false);
        using var listener = nativeHost ? null : TcpRoomTransport.Host(IPAddress.Loopback, 0);
        using var proxy = new TcpFaultProxy(listener?.Port ?? port, 763796) {
            DelayMilliseconds = delay, JitterMilliseconds = jitter, BytesPerSecond = rate
        };
        using var client = nativeHost ? TcpRoomTransport.Join("127.0.0.1", proxy.Port) : null;
        using var room = new RoomSession(listener ?? client, profile, "", "Oxygen Relay");
        using var sync = new ModSyncSession(room, manifest);
        using var sdk = new GameplaySession(room, () => null, () => null, sync.IsReady, sync.AdmissionGenerationFor);
        sync.Changed += sdk.Notify;
        using var relay = new OxygenRelay(room, sdk, sync.IsReady);
        address ??= "oni://127.0.0.1:" + proxy.Port;
        Console.WriteLine($"READY {args[0]} {address} delay={delay}ms jitter={jitter}ms rate={rate}B/s");
        Console.Out.Flush();
        var watch = Stopwatch.StartNew();
        int cleared = 0;
        double disconnected = 0, joined = -1;
        double nextAction = 0, nextCheck = 0;
        bool started = false;
        while (watch.Elapsed.TotalSeconds < 180)
        {
            double now = watch.Elapsed.TotalSeconds;
            sync.Pump(now);
            sdk.Pump(now);
            room.Pump(now);
            sync.Pump(now);
            relay.Pump(now);
            if (room.Closed) throw new IOException("relay room closed: " + room.LastError);
            if (joined < 0 && proxy.AcceptedConnections > 0) joined = now;
            if (disconnected > 0 && proxy.AcceptedConnections > 1 && !relay.Paused && relay.Playing && relay.Participant && sdk.Ready)
            {
                Console.WriteLine($"RESUMED in {now - disconnected:F2}s after fresh mod admission");
                disconnected = -1;
            }
            if (relay.Cleared != cleared)
            {
                cleared = relay.Cleared;
                if (cut && cleared == 1)
                {
                    disconnected = now;
                    proxy.DisconnectAll();
                    Console.WriteLine("CUT after first chamber");
                }
                Console.WriteLine($"PROGRESS time={now:F2}s cleared={cleared} lives={relay.Lives}");
            }
            if (relay.Lost) throw new InvalidOperationException("Lost the relay.");
            if (relay.Won && now >= nextCheck && (!cut || disconnected < 0))
            {
                nextCheck = now + 0.2;
                using var final = JsonDocument.Parse(File.ReadAllBytes(status));
                var game = final.RootElement;
                if (game.GetProperty("pid").GetInt32() != pid || game.GetProperty("loaded").GetBoolean())
                    throw new InvalidOperationException("Game process or scene changed.");
                if (game.GetProperty("roomCode").GetString() == address &&
                    game.GetProperty("relayWon").GetBoolean() && game.GetProperty("relayCleared").GetInt32() == cleared &&
                    game.GetProperty("relayClicks").GetInt32() >= OxygenRelay.Goal + 1 && !game.GetProperty("relayPending").GetBoolean() &&
                    !game.GetProperty("relayAuto").GetBoolean() && relay.Lives == 3 &&
                    game.GetProperty("relayReady").GetBoolean() && game.GetProperty("commandError").ValueKind == JsonValueKind.Null)
                {
                    Console.WriteLine($"frames={game.GetProperty("relayFrames")} median={game.GetProperty("relayMedianMs")} p95={game.GetProperty("relayP95Ms")} max={game.GetProperty("relayMaxMs")} update95={game.GetProperty("relayPumpP95Ms")} updateMax={game.GetProperty("relayPumpMaxMs")} clicks={game.GetProperty("relayClicks")}");
                    Console.WriteLine($"PASS ONI + .NET {args[0]}, cleared={cleared} lives={relay.Lives} bytes={proxy.ForwardedBytes} connections={proxy.AcceptedConnections}");
                    return 0;
                }
            }
            if (!relay.Won && !relay.Pending && now >= nextAction)
            {
                nextAction = now + 0.2;
                if (nativeHost && relay.CanAccept)
                {
                    if (relay.Accept()) started = true;
                }
                else if (!started && relay.CanStart && room.Players.Length == 2 && room.Players.All(p => p.Connected && sync.IsReady(p.Id)))
                {
                    started = relay.Start();
                    if (started) Console.WriteLine($"INVITED after mod admission {now - joined:F2}s bytes={proxy.ForwardedBytes}");
                }
                else if (relay.CanShare)
                {
                    if (relay.Share()) Console.WriteLine("Shared choices");
                }
                else if (relay.Playing && relay.MyTurn)
                {
                    var partner = relay.PartnerChoices;
                    if (relay.FirstPick != 0 || partner != null)
                    {
                        int index = Array.FindIndex(relay.Choices, value => relay.FirstPick != 0 ?
                            value + relay.FirstPick == relay.Target : partner.Contains(relay.Target - value));
                        if (index < 0) throw new InvalidOperationException("Fixture received an unsolvable puzzle.");
                        if (relay.Pick(index)) Console.WriteLine($"Fixture chose valve {index}");
                    }
                }
            }
            Thread.Sleep(5);
        }
        throw new TimeoutException($"relay timeout, started={started}, cleared={cleared}, players={room.Players.Length}");
    }

    private static int Setting(string[] args, int index, int fallback, int maximum)
    {
        if (index >= args.Length) return fallback;
        if (!int.TryParse(args[index], out int value) || value < 0 || value > maximum)
            throw new ArgumentOutOfRangeException(nameof(args));
        return value;
    }
}
