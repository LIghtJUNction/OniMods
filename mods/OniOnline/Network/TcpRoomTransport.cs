using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace OniOnline.Network
{
    public sealed class TcpRoomTransport : IRoomTransport, IReconnectableRoomTransport, IRealtimeRoomTransport
    {
        private sealed class RealtimeFrame
        {
            internal byte[] Data;
            internal long Created;
        }

        private sealed class Connection
        {
            internal string Id;
            internal TcpClient Client;
            internal readonly Queue<byte[]> Outbox = new Queue<byte[]>();
            internal readonly Queue<RealtimeFrame> RealtimeOutbox = new Queue<RealtimeFrame>();
            internal readonly SemaphoreSlim OutboxReady = new SemaphoreSlim(0);
            internal readonly CancellationTokenSource ReadStop = new CancellationTokenSource();
            internal bool WritesCompleted;
            internal int Closed;
            internal Task Writer;
        }

        private readonly ConcurrentDictionary<string, Connection> connections = new ConcurrentDictionary<string, Connection>();
        private const int InboxLimit = 256, RealtimeLimit = 192;
        private readonly Queue<TransportEvent> inbox = new Queue<TransportEvent>();
        private readonly SemaphoreSlim inboxSlots = new SemaphoreSlim(InboxLimit, InboxLimit);
        private readonly CancellationTokenSource shutdown = new CancellationTokenSource();
        private readonly TcpListener listener;
        private TcpClient pendingClient;
        private string joinAddress;
        private int joinPort;
        private int disposed;
        public bool IsHost { get; private set; }
        public string HostPeer { get { return "host"; } }
        public int Port { get; private set; }

        private TcpRoomTransport() { }

        public static TcpRoomTransport Host(IPAddress address, int port)
        {
            var transport = new TcpRoomTransport(address, port);
            Task.Run(() => transport.AcceptLoop());
            return transport;
        }

        private TcpRoomTransport(IPAddress address, int port)
        {
            IsHost = true;
            listener = new TcpListener(address, port);
            listener.Start(128);
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        public static TcpRoomTransport Join(string address, int port)
        {
            if (string.IsNullOrWhiteSpace(address) || port < 1 || port > 65535)
                throw new ArgumentException("invalid_address");
            var transport = new TcpRoomTransport { joinAddress = address, joinPort = port };
            Task.Run(() => transport.Connect(address, port));
            return transport;
        }

        private async Task Connect(string address, int port)
        {
            var client = new TcpClient();
            Interlocked.Exchange(ref pendingClient, client);
            try
            {
                if (Volatile.Read(ref disposed) != 0) { client.Close(); return; }
                var connect = client.ConnectAsync(address, port);
                if (await Task.WhenAny(connect, Task.Delay(15000)).ConfigureAwait(false) != connect)
                    throw new TimeoutException();
                await connect.ConfigureAwait(false);
                if (Volatile.Read(ref disposed) != 0) { client.Close(); return; }
                Add(client, HostPeer);
            }
            catch (Exception error)
            {
                client.Close();
                Enqueue(new TransportEvent { Kind = TransportEventKind.Error, Error = ConnectFailure(error) });
            }
            finally { Interlocked.CompareExchange(ref pendingClient, null, client); }
        }

        // Keep actionable failure categories without leaking endpoint addresses or
        // platform-specific exception messages into the UI or gameplay SDK.
        internal static string ConnectFailure(Exception error)
        {
            if (error is TimeoutException) return "connect_timeout";
            var socket = error as SocketException;
            if (socket == null) return "connect_failed";
            switch (socket.SocketErrorCode)
            {
                case SocketError.ConnectionRefused: return "connection_refused";
                case SocketError.HostNotFound:
                case SocketError.NoData:
                case SocketError.TryAgain: return "address_not_found";
                case SocketError.TimedOut: return "connect_timeout";
                case SocketError.NetworkUnreachable:
                case SocketError.HostUnreachable:
                case SocketError.NetworkDown: return "network_unreachable";
                case SocketError.AccessDenied: return "network_blocked";
                default: return "connect_failed";
            }
        }

        private async Task AcceptLoop()
        {
            while (Volatile.Read(ref disposed) == 0)
            {
                try
                {
                    var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    if (Volatile.Read(ref disposed) != 0) { client.Close(); continue; }
                    Add(client, Guid.NewGuid().ToString("N"));
                }
                catch (ObjectDisposedException) { return; }
                catch (SocketException)
                {
                    if (Volatile.Read(ref disposed) == 0)
                        Enqueue(new TransportEvent { Kind = TransportEventKind.Error, Error = "listen_failed" });
                    return;
                }
            }
        }

        private void Add(TcpClient client, string id)
        {
            client.NoDelay = true;
            var connection = new Connection { Id = id, Client = client };
            if (!connections.TryAdd(id, connection)) { client.Close(); return; }
            if (Volatile.Read(ref disposed) != 0) { Close(connection); return; }
            // RoomSession can time out only peers whose Connected event it sees.
            // Reject admission under inbox pressure rather than retain an orphan socket.
            if (!Enqueue(new TransportEvent { Kind = TransportEventKind.Connected, Peer = id }))
            { Close(connection); return; }
            Task.Run(() => ReadLoop(connection));
            connection.Writer = Task.Run(() => WriteLoop(connection));
        }

        // Admission and ephemeral media never wait behind a slow game frame.
        private bool Enqueue(TransportEvent item, CancellationToken stop = default)
        { return inboxSlots.Wait(0) && PublishReserved(item, stop); }

        // Stop reading this socket while Unity catches up. TCP flow control then
        // bounds the backlog without dropping a reliable frame or blocking a worker.
        private async Task<bool> EnqueueReliable(TransportEvent item, CancellationToken stop)
        {
            try { await inboxSlots.WaitAsync(stop).ConfigureAwait(false); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return false; }
            return PublishReserved(item, stop);
        }

        private bool PublishReserved(TransportEvent item, CancellationToken stop)
        {
            lock (inbox)
            {
                if (Volatile.Read(ref disposed) == 0 && !stop.IsCancellationRequested &&
                    (!item.Realtime || inbox.Count < RealtimeLimit))
                {
                    inbox.Enqueue(item);
                    return true;
                }
            }
            inboxSlots.Release();
            return false;
        }

        private async Task ReadLoop(Connection connection)
        {
            try
            {
                var stream = connection.Client.GetStream();
                var header = new byte[4];
                while (Volatile.Read(ref connection.Closed) == 0)
                {
                    await ReadExactly(stream, header).ConfigureAwait(false);
                    bool realtime = (header[0] & 0x80) != 0;
                    int length = ((header[0] & 0x7f) << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
                    if (length <= 0 || length > Protocol.MaxPacketBytes) throw new InvalidDataException();
                    var data = new byte[length];
                    await ReadExactly(stream, data).ConfigureAwait(false);
                    var item = new TransportEvent { Kind = TransportEventKind.Message, Peer = connection.Id, Data = data, Realtime = realtime };
                    if (realtime) Enqueue(item, connection.ReadStop.Token);
                    else if (!await EnqueueReliable(item, connection.ReadStop.Token).ConfigureAwait(false)) break;
                }
            }
            catch (Exception error) when (error is IOException || error is SocketException || error is ObjectDisposedException) { }
            finally
            {
                Close(connection);
                // Only an announced reader owns the terminal event. Keep it behind
                // accepted frames even at full capacity. Room disposal cancels it.
                if (Volatile.Read(ref disposed) == 0)
                    await EnqueueReliable(new TransportEvent { Kind = TransportEventKind.Disconnected, Peer = connection.Id },
                        shutdown.Token).ConfigureAwait(false);
            }
        }

        private static async Task ReadExactly(NetworkStream stream, byte[] buffer)
        {
            int offset = 0;
            while (offset < buffer.Length)
            {
                int count = await stream.ReadAsync(buffer, offset, buffer.Length - offset).ConfigureAwait(false);
                if (count == 0) throw new EndOfStreamException();
                offset += count;
            }
        }

        private async Task WriteLoop(Connection connection)
        {
            try
            {
                var stream = connection.Client.GetStream();
                while (true)
                {
                    // Idle peers must not occupy thread-pool workers. With one blocking
                    // consumer per socket, a larger room starves its own handshakes.
                    await connection.OutboxReady.WaitAsync().ConfigureAwait(false);
                    byte[] data = null;
                    lock (connection.Outbox)
                    {
                        if (Volatile.Read(ref connection.Closed) != 0) return;
                        if (connection.Outbox.Count > 0) data = connection.Outbox.Dequeue();
                        else if (connection.RealtimeOutbox.Count > 0)
                        {
                            var frame = connection.RealtimeOutbox.Dequeue();
                            if (Stopwatch.GetTimestamp() - frame.Created <= Stopwatch.Frequency * 0.3)
                            {
                                data = frame.Data;
                            }
                        }
                        if (data == null && connection.WritesCompleted) return;
                    }
                    if (data == null) continue;
                    await stream.WriteAsync(data, 0, data.Length).ConfigureAwait(false);
                }
            }
            catch (Exception error) when (error is IOException || error is SocketException || error is ObjectDisposedException) { }
            finally { Close(connection); }
        }

        // Own a single contiguous frame in the queue. In particular, a five-byte
        // valve action should not need a second socket write for its length.
        private static byte[] Frame(byte[] payload, bool realtime)
        {
            int length = payload.Length;
            var frame = new byte[length + 4];
            frame[0] = (byte)((length >> 24) | (realtime ? 0x80 : 0));
            frame[1] = (byte)(length >> 16);
            frame[2] = (byte)(length >> 8);
            frame[3] = (byte)length;
            Buffer.BlockCopy(payload, 0, frame, 4, length);
            return frame;
        }

        public bool Send(string peer, byte[] data)
        {
            if (string.IsNullOrEmpty(peer) || data == null || data.Length == 0 || data.Length > Protocol.MaxPacketBytes) return false;
            Connection connection;
            if (!connections.TryGetValue(peer, out connection) || Volatile.Read(ref connection.Closed) != 0) return false;
            lock (connection.Outbox)
            {
                if (Volatile.Read(ref connection.Closed) != 0 || connection.WritesCompleted) return false;
                if (connection.Outbox.Count < 64)
                {
                    connection.Outbox.Enqueue(Frame(data, false));
                    connection.OutboxReady.Release();
                    return true;
                }
            }
            Close(connection);
            return false;
        }

        public bool SendRealtime(string peer, byte[] data)
        {
            if (string.IsNullOrEmpty(peer) || data == null || data.Length == 0 || data.Length > Protocol.MaxPacketBytes) return false;
            Connection connection;
            if (!connections.TryGetValue(peer, out connection) || Volatile.Read(ref connection.Closed) != 0) return false;
            lock (connection.Outbox)
            {
                if (Volatile.Read(ref connection.Closed) != 0 || connection.WritesCompleted) return false;
                bool replaced = connection.RealtimeOutbox.Count >= 3;
                if (replaced) connection.RealtimeOutbox.Dequeue();
                connection.RealtimeOutbox.Enqueue(new RealtimeFrame { Data = Frame(data, true), Created = Stopwatch.GetTimestamp() });
                if (!replaced) connection.OutboxReady.Release();
                return true;
            }
        }

        private void Close(Connection connection)
        {
            if (Interlocked.Exchange(ref connection.Closed, 1) != 0) return;
            connection.ReadStop.Cancel();
            Connection ignored;
            connections.TryRemove(connection.Id, out ignored);
            lock (connection.Outbox)
            {
                connection.WritesCompleted = true;
                connection.Outbox.Clear();
                connection.RealtimeOutbox.Clear();
                connection.OutboxReady.Release();
            }
            connection.Client.Close();
        }

        public bool TryReceive(out TransportEvent item)
        {
            lock (inbox)
            {
                if (inbox.Count == 0) { item = null; return false; }
                item = inbox.Dequeue();
            }
            inboxSlots.Release();
            return true;
        }

        public void Disconnect(string peer)
        {
            Connection connection;
            if (connections.TryGetValue(peer, out connection)) Close(connection);
        }

        public IRoomTransport Reconnect()
        {
            if (IsHost) throw new InvalidOperationException("host_only");
            return Join(joinAddress, joinPort);
        }

        public void Poll() { }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            shutdown.Cancel();
            if (listener != null) listener.Stop();
            // Cancelling a join also closes its pending socket, not just sockets
            // already admitted to the room.
            Interlocked.Exchange(ref pendingClient, null)?.Close();
            var closing = connections.Values.ToArray();
            // No sender can address these sockets after disposal. The drain task
            // owns the snapshot until the queued leave messages finish or expire.
            connections.Clear();
            foreach (var connection in closing)
            {
                lock (connection.Outbox)
                {
                    connection.WritesCompleted = true;
                    connection.RealtimeOutbox.Clear();
                    connection.OutboxReady.Release();
                }
            }
            // The lobby can be closed from Unity's Update. Let already queued
            // Leave frames drain in parallel, without waiting on the render thread.
            if (closing.Length != 0) _ = DrainAndClose(closing);
            TransportEvent ignored;
            while (TryReceive(out ignored)) { }
        }

        private async Task DrainAndClose(Connection[] closing)
        {
            var writers = Task.WhenAll(closing.Select(c => c.Writer).Where(t => t != null));
            try
            {
                await Task.WhenAny(writers, Task.Delay(100)).ConfigureAwait(false);
            }
            finally
            {
                foreach (var connection in closing) Close(connection);
            }
        }
    }
}
