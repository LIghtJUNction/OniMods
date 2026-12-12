using System;
using System.Linq;
using OniOnline.Network;
using OniOnline.Sdk;

namespace OniOnline.Runtime
{
    // A room activity. Neither the puzzle nor a retry touches a colony or its save.
    internal sealed class OxygenRelay : IDisposable
    {
        internal const int Goal = 5;
        internal const string Channel = "onionline.oxygen.v1";
        private const int Unit = 25;
        private const int SnapshotBytes = 20;
        private enum Phase : byte { Idle, Invitation, Running, Won, Lost }
        private enum Command : byte { Sync, Join, Reveal, Leave, Valve0, Valve1, Valve2 }

        private readonly RoomSession room;
        private readonly GameplaySession session;
        private readonly Func<string, bool> ready;
        private readonly IDisposable subscription;
        private readonly Random random;
        private readonly int[] host = new int[3], guest = new int[3];
        private Phase phase;
        private int revision, partnerNumber;
        private string partnerId;
        private bool shared, paused, disposed, awaitingSnapshot;
        private long generation;
        private double now, nextSync, nextCheck, retryAt;
        private byte[] pending;
        internal event System.Action Changed;

        internal OxygenRelay(RoomSession room, GameplaySession session, Func<string, bool> ready)
        {
            this.room = room;
            this.session = session;
            this.ready = ready;
            random = new Random(Guid.NewGuid().GetHashCode());
            subscription = session.Subscribe(Channel, Receive);
        }

        internal int Cleared { get; private set; }
        internal int Lives { get; private set; }
        internal int Target { get; private set; }
        internal int FirstPick { get; private set; }
        internal bool Inviting => phase == Phase.Invitation;
        internal bool Playing => phase == Phase.Running;
        internal bool Won => phase == Phase.Won;
        internal bool Lost => phase == Phase.Lost;
        internal bool Pending => pending != null;
        internal bool Paused => paused || awaitingSnapshot || !session.Ready;
        internal bool Participant => room.IsHost || (partnerNumber > 0 && room.LocalPlayerId == partnerId);
        internal bool CanStart => !disposed && room.IsHost && !Playing && !Inviting && session.Ready;
        internal bool CanAccept => !disposed && !room.IsHost && Inviting && !Paused && !Pending;
        private bool HostFirst => Cleared % 2 == 0;
        private bool HostTurn => HostFirst == (FirstPick == 0);
        internal bool MyTurn => Playing && Participant && !Paused && !Pending && room.IsHost == HostTurn;
        internal int[] Choices => room.IsHost ? host : guest;
        internal int[] PartnerChoices => shared && room.IsHost == HostFirst ? (room.IsHost ? guest : host) : null;
        internal bool Shared => shared;
        internal bool CanShare => Playing && Participant && !Paused && !Pending && !shared &&
            FirstPick == 0 && room.IsHost != HostFirst;

        internal bool Start()
        {
            if (!CanStart) return false;
            Cleared = FirstPick = Target = partnerNumber = 0;
            Lives = 3;
            shared = paused = false;
            partnerId = null;
            phase = Phase.Invitation;
            Commit();
            return true;
        }

        internal bool Accept() => CanAccept && Submit(Command.Join);
        internal bool Share() => CanShare && Submit(Command.Reveal);
        internal bool Pick(int index) => index >= 0 && index < 3 && MyTurn && Submit((Command)((int)Command.Valve0 + index));
        internal bool Cancel() => (Playing || Inviting) && Participant && Submit(Command.Leave);

        private bool Submit(Command command)
        {
            if (disposed || Pending || !session.Ready) return false;
            if (room.IsHost) return Apply(room.LocalPlayerId, command);
            // One action per revision, replayed verbatim until the host advances.
            pending = Request(command);
            retryAt = now + 1.5;
            session.SendToHost(Channel, pending);
            Changed?.Invoke();
            return true;
        }

        private void NewPuzzle()
        {
            // Distinct residues modulo 3 on one side and equal residues on
            // the other give exactly one solution among all nine sums.
            int scale = Cleared < 2 ? 4 : Cleared < 4 ? 2 : 1;
            int baseA = random.Next(2, 6), baseB = random.Next(2, 6);
            for (int i = 0; i < 3; ++i)
            {
                host[i] = (baseA + i + random.Next(0, 3) * 3) * scale * Unit;
                guest[i] = (baseB + i * 3) * scale * Unit;
            }
            Target = host[random.Next(3)] + guest[random.Next(3)];
            FirstPick = 0;
            shared = false;
        }

        private bool Apply(string sender, Command command)
        {
            if (command == Command.Join && Inviting && sender != room.LocalPlayerId)
            {
                var peer = room.Players.FirstOrDefault(p => p.Id == sender && p.Connected);
                if (peer == null) return false;
                partnerId = sender;
                partnerNumber = peer.Number;
                phase = Phase.Running;
                NewPuzzle();
            }
            else if (command == Command.Leave && (Playing || Inviting) &&
                     (sender == room.LocalPlayerId || sender == partnerId))
            {
                phase = Phase.Idle;
                paused = false;
                partnerId = null;
                partnerNumber = 0;
            }
            else
            {
                if (!Playing || paused || !ready(partnerId)) return false;
                bool fromHost = sender == room.LocalPlayerId;
                if (!fromHost && sender != partnerId) return false;
                if (command == Command.Reveal)
                {
                    if (FirstPick != 0 || fromHost == HostFirst || shared) return false;
                    shared = true;
                }
                else
                {
                    int index = command - Command.Valve0;
                    if (index < 0 || index >= 3 || fromHost != HostTurn) return false;
                    int picked = (fromHost ? host : guest)[index];
                    if (FirstPick == 0) FirstPick = picked;
                    else
                    {
                        if (FirstPick + picked == Target) ++Cleared;
                        else --Lives;
                        if (Cleared == Goal) phase = Phase.Won;
                        else if (Lives == 0) phase = Phase.Lost;
                        else NewPuzzle();
                    }
                }
            }
            Commit();
            return true;
        }

        private void Commit()
        {
            ++revision;
            foreach (var player in room.Players)
                if (player.Connected && player.Id != room.LocalPlayerId && ready(player.Id))
                    Reply(player.Id);
            Changed?.Invoke();
        }

        private byte[] Request(Command command)
        {
            var data = new byte[5];
            data[0] = (byte)command;
            WriteInt(data, 1, revision);
            return data;
        }

        private static void WriteInt(byte[] bytes, int offset, int value)
        {
            for (int i = 0; i < 4; i++) bytes[offset + i] = (byte)(value >> (8 * i));
        }

        private static int ReadInt(byte[] bytes, int offset)
        {
            return bytes[offset] | bytes[offset + 1] << 8 | bytes[offset + 2] << 16 | bytes[offset + 3] << 24;
        }

        // Snapshots are self-contained. Each endpoint only sees its own valves
        // until its partner chooses to share. No reliable stream of old turns.
        private void Reply(string id, bool rejected = false)
        {
            var data = new byte[SnapshotBytes];
            WriteInt(data, 0, revision);
            WriteInt(data, 4, partnerNumber);
            data[8] = (byte)phase;
            data[9] = (byte)Cleared;
            data[10] = (byte)Lives;
            data[11] = (byte)(Target / Unit);
            data[12] = (byte)(FirstPick / Unit);
            data[13] = (byte)((shared ? 1 : 0) | (paused ? 2 : 0) | (rejected ? 4 : 0));
            if (id == partnerId && Playing)
            {
                for (int i = 0; i < 3; i++) data[14 + i] = (byte)(guest[i] / Unit);
                if (shared && !HostFirst)
                    for (int i = 0; i < 3; i++) data[17 + i] = (byte)(host[i] / Unit);
            }
            session.SendToPlayer(id, Channel, data);
        }

        private void Receive(GameplayMessage message)
        {
            var data = message.Payload;
            if (room.IsHost)
            {
                if (data.Length != 5 || data[0] > (byte)Command.Valve2) return;
                if (data[0] == (byte)Command.Sync) Reply(message.SenderId);
                else if (ReadInt(data, 1) != revision || !Apply(message.SenderId, (Command)data[0]))
                    Reply(message.SenderId, true);
                return;
            }
            if (data.Length != SnapshotBytes || data[8] > (byte)Phase.Lost || data[9] > Goal ||
                data[10] > 3 || data[13] > 7) return;
            int latest = ReadInt(data, 0);
            if (latest < revision) return;
            if (!awaitingSnapshot && latest == revision && (!Pending || (data[13] & 4) == 0)) return;
            awaitingSnapshot = false;
            pending = null;
            revision = latest;
            partnerNumber = ReadInt(data, 4);
            partnerId = room.Players.FirstOrDefault(p => p.Number == partnerNumber)?.Id;
            phase = (Phase)data[8];
            Cleared = data[9];
            Lives = data[10];
            Target = data[11] * Unit;
            FirstPick = data[12] * Unit;
            shared = (data[13] & 1) != 0;
            paused = (data[13] & 2) != 0;
            for (int i = 0; i < 3; i++)
            {
                guest[i] = data[14 + i] * Unit;
                host[i] = data[17 + i] * Unit;
            }
            Changed?.Invoke();
        }

        internal void Pump(double seconds)
        {
            if (disposed) return;
            now = seconds;
            if (room.IsHost)
            {
                if (!Playing || now < nextCheck) return;
                nextCheck = now + 0.25;
                bool wait = !ready(partnerId);
                if (wait && !room.Players.Any(p => p.Id == partnerId))
                { Cancel(); return; }
                if (wait != paused) { paused = wait; Commit(); }
                return;
            }
            long current = session.AdmissionGeneration;
            if (current != generation)
            {
                generation = current;
                awaitingSnapshot = true;
                nextSync = 0;
                pending = null;
                Changed?.Invoke();
            }
            if (current == 0) return;
            if (Pending && seconds >= retryAt)
            {
                session.SendToHost(Channel, pending);
                retryAt = seconds + 1.5;
            }
            if (!Pending && seconds >= nextSync)
            {
                nextSync = seconds + (awaitingSnapshot ? 1.5 : Playing || Inviting ? 3 : 12);
                session.SendToHost(Channel, Request(Command.Sync));
            }
        }

        public void Dispose()
        {
            disposed = true;
            pending = null;
            subscription.Dispose();
            Changed = null;
        }
    }
}
