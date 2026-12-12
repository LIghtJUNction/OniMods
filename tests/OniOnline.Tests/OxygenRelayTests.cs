using System;
using System.Linq;
using OniOnline.Network;
using OniOnline.Runtime;
using OniOnline.Sdk;

internal static class OxygenRelayTests
{
    private sealed class Fixture : IDisposable
    {
        internal readonly DeterministicRoomNetwork Network = new DeterministicRoomNetwork(766861);
        internal readonly RoomSession[] Rooms;
        private readonly ModSyncSession[] sync;
        private readonly GameplaySession[] sdk;
        private readonly OxygenRelay[] games;
        internal OxygenRelay Host => games[0];
        internal OxygenRelay Guest => games[1];
        internal OxygenRelay Other => games[2];
        internal int Failures;

        internal Fixture(int players = 2)
        {
            Rooms = new RoomSession[players];
            sync = new ModSyncSession[players];
            sdk = new GameplaySession[players];
            games = new OxygenRelay[players];
            var manifest = new ModManifest(new[] { new ModManifestEntry("test.oxygen", "1",
                ModSyncPolicy.Required, ModDistributionSource.Local, 0, new string('a', 64)) });
            Network.Settings.Delay = .22;
            Network.Settings.Jitter = .14;
            Network.Settings.Drop = .18;
            Network.Settings.ReliableOrdered = true;
            Network.Settings.Reorder = .1;
            for (int i = 0; i < Rooms.Length; ++i)
            {
                var profile = GameplayFramework.CreateNativeProfile("Relay" + i, "766861", "", false);
                Rooms[i] = new RoomSession(i == 0 ? Network.Host : Network.Connect(), profile, "", "Relay",
                    reconnect: i == 0 ? null : () => Network.Connect(),
                    options: new SessionOptions { RetryJitter = () => .5 });
                sync[i] = new ModSyncSession(Rooms[i], manifest);
                sdk[i] = new GameplaySession(Rooms[i], () => null, () => null, sync[i].IsReady, sync[i].AdmissionGenerationFor);
                sdk[i].HandlerFailed += _ => Failures++;
                games[i] = new OxygenRelay(Rooms[i], sdk[i], sync[i].IsReady);
            }
            Until(() => sdk.All(s => s.Ready) && Rooms.Skip(1).All(r => sync[0].IsReady(r.LocalPlayerId)));
        }

        internal void Step()
        {
            Network.Advance(.02);
            for (int i = 0; i < Rooms.Length; ++i)
            {
                sync[i].Pump(Network.Now);
                sdk[i].Pump(Network.Now);
                Rooms[i].Pump(Network.Now);
                sync[i].Pump(Network.Now);
                games[i].Pump(Network.Now);
            }
        }

        internal void Until(Func<bool> done)
        {
            for (int i = 0; i < 2000; ++i)
            {
                Step();
                if (done()) return;
            }
            throw new Exception("Relay timeout at " + Network.Now + ": host=" + Rooms[0].LastError +
                " guest=" + Rooms[1].LastError + " cleared=" + Host.Cleared + "/" + Guest.Cleared +
                " paused=" + Host.Paused + "/" + Guest.Paused + " pending=" + Guest.Pending);
        }

        internal void Start(Action<bool, string> check)
        {
            check(Host.Start() && !Host.Start(), "only one active invitation");
            Until(() => Guest.CanAccept);
            check(Guest.Accept() && !Guest.Accept(), "single pending join");
            Until(() => Host.Playing && Guest.Playing && !Guest.Pending);
        }

        public void Dispose()
        {
            foreach (var game in games) game.Dispose();
            foreach (var session in sdk) session.Dispose();
            foreach (var barrier in sync) barrier.Dispose();
            foreach (var room in Rooms.Reverse()) room.Dispose();
            Network.Dispose();
        }
    }

    private static bool IsRelay(byte[] frame)
    {
        var packet = Protocol.Decode(frame);
        return packet.Kind == PacketKind.Application && packet.Payload != null &&
            System.Text.Encoding.ASCII.GetString(packet.Payload).Contains(OxygenRelay.Channel);
    }

    internal static void Run(Action<bool, string> check)
    {
        using (var room = new Fixture(3))
        {
            check(room.Host.Start(), "host invites the entire room");
            room.Until(() => room.Guest.CanAccept && room.Other.CanAccept);
            check(room.Guest.Accept() && room.Other.Accept(), "two guests race for the seat");
            room.Until(() => room.Guest.Playing && room.Other.Playing && !room.Guest.Pending && !room.Other.Pending);
            check(room.Guest.Participant != room.Other.Participant, "one partner per round");
            var partner = room.Guest.Participant ? room.Guest : room.Other;
            var spectator = room.Guest.Participant ? room.Other : room.Guest;
            check(!spectator.Share() && !spectator.Cancel() && !spectator.Pick(0) &&
                spectator.Choices.All(v => v == 0), "observer cannot act or read the partner's valves");
            check(partner.Share(), "winning guest can reveal");
            room.Until(() => room.Host.PartnerChoices != null && spectator.Shared);
            int first = Array.FindIndex(room.Host.Choices, v => partner.Choices.Contains(room.Host.Target - v));
            check(room.Host.Pick(first), "host starts the round");
            room.Until(() => partner.MyTurn && spectator.FirstPick > 0);
            check(!spectator.MyTurn && !spectator.Pick(0), "observer cannot finish a turn for the guest");
            check(partner.Pick(Array.IndexOf(partner.Choices, partner.Target - partner.FirstPick)), "partner scores");
            room.Until(() => spectator.Cleared == 1 && partner.Cleared == 1);
            check(room.Host.Cancel(), "host can stop a running game");
            room.Until(() => !spectator.Playing && !partner.Playing);
            check(room.Failures == 0 && room.Host.CanStart, "observer follows the end of a round");
        }

        using (var pair = new Fixture())
        {
            var host = pair.Host;
            var guest = pair.Guest;
            pair.Start(check);
            bool lostRequest = false, lostSnapshot = false;
            pair.Network.Settings.DropBeforeDelivery = (fromHost, frame) => {
                if (!IsRelay(frame)) return false;
                if (!fromHost && !lostRequest) return lostRequest = true;
                if (fromHost && host.Shared && !lostSnapshot) return lostSnapshot = true;
                return false;
            };
            check(guest.Share(), "second valve can announce its choices");
            pair.Until(() => host.Shared && guest.Shared && !guest.Pending);
            check(lostRequest && lostSnapshot, "request and host response loss both exercised");
            pair.Network.Settings.DropBeforeDelivery = null;
            for (int round = 0; round < OxygenRelay.Goal; round++)
            {
                var first = round % 2 == 0 ? host : guest;
                var second = round % 2 == 0 ? guest : host;
                check(!second.Pick(0) && first.MyTurn, "turn order enforced");
                if (round > 0) check(second.Share(), "partner can reveal once");
                pair.Until(() => first.PartnerChoices != null && !guest.Pending);
                check(second.Choices.SequenceEqual(first.PartnerChoices), "partner receives actual valve rates");
                int index = Enumerable.Range(0, 3).Single(i => second.Choices.Contains(first.Target - first.Choices[i]));
                check(first.Pick(index) && !first.Pick(index), "only one first valve selection in flight");
                pair.Until(() => second.MyTurn && second.FirstPick > 0 && !guest.Pending);
                int next = Array.IndexOf(second.Choices, second.Target - second.FirstPick);
                check(second.Pick(next), "second valve completes the flow");
                if (round == 0)
                {
                    // The host counted this turn, but the guest has not seen the confirmation.
                    pair.Until(() => host.Cleared == 1);
                    check(guest.Pending, "interrupted after commit and before acknowledgment");
                    pair.Network.CutAll();
                    pair.Until(() => host.Paused && guest.Paused);
                    check(!host.Pick(0) && !guest.Pick(0), "paused turns cannot mutate the puzzle");
                }
                pair.Until(() => host.Cleared == round + 1 && guest.Cleared == host.Cleared &&
                    !host.Paused && !guest.Paused && !guest.Pending && host.Target == guest.Target);
                check(host.Lives == 3 && guest.Lives == 3, "retries never double-charge a turn");
            }
            check(host.Won && guest.Won && !guest.Cancel() && pair.Failures == 0, "both peers won cleanly");
            check(pair.Network.Retransmissions > 0 && pair.Network.Refused == 0, "weak link stayed bounded");
            pair.Start(check);
            for (int left = 2; left >= 0; --left)
            {
                check(host.Pick(0), "host picks after restart");
                pair.Until(() => guest.MyTurn);
                check(guest.Pick(Array.FindIndex(guest.Choices, v => v + guest.FirstPick != guest.Target)), "wrong valve");
                pair.Until(() => guest.Lives == left && !guest.Pending);
            }
            check(host.Lost && guest.Lost && !guest.Pick(0), "loss and terminal state match");
            pair.Start(check);
            check(guest.Cancel(), "partner can end the activity without leaving chat");
            pair.Until(() => host.CanStart && !guest.Playing && !guest.Pending);
            check(pair.Rooms[1].SendChat("再来一局") && pair.Failures == 0, "room chat remains available");
            pair.Until(() => pair.Rooms[0].Chat.Any(line => line.Text == "再来一局"));
            Console.WriteLine($"PASS oxygen relay: 220±140 ms simulated, 18% loss with retransmits={pair.Network.Retransmissions}, " +
                $"peak queue={pair.Network.PeakScheduled}, lost request+reply, mid-turn reconnect, win, loss, replay and chat.");
        }
    }
}
