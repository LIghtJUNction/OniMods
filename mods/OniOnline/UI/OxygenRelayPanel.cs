using OniOnline.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniOnline.UI
{
    // Both the lobby and the in-colony communicator render the same session.
    internal sealed class OxygenRelayPanel
    {
        private readonly OnlineRuntime runtime;
        private readonly GameObject root, actions;
        private readonly TextMeshProUGUI status;
        private readonly Button start, accept, cancel, share;
        private readonly Button[] valves = new Button[3];

        internal OxygenRelayPanel(Transform parent, OnlineRuntime runtime)
        {
            this.runtime = runtime;
            var column = OnlineWidgets.Column(parent, "OxygenRelay", 4, 4);
            root = column.gameObject;
            OnlineWidgets.Surface(root, OnlineWidgets.InsetColor, true);
            var top = OnlineWidgets.Row(column, 36);
            status = OnlineWidgets.Label(top, "", 15);
            status.textWrappingMode = TextWrappingModes.Normal;
            OnlineWidgets.Size(status.gameObject, -1, 36, 1);
            start = Button(top, "Start", "start", () => runtime.Relay?.Start(), 124);
            accept = Button(top, "Accept", "accept", () => runtime.Relay?.Accept(), 78);
            cancel = Button(top, "Cancel", "cancel", () => runtime.Relay?.Cancel(), 70);
            var row = OnlineWidgets.Row(column, 32);
            actions = row.gameObject;
            for (int i = 0; i < valves.Length; i++)
            {
                int index = i;
                valves[i] = Button(row, "Pick" + i, null, () => runtime.Relay?.Pick(index), -1);
            }
            share = Button(row, "Share", "share", () => runtime.Relay?.Share(), 102);
            root.SetActive(false);
        }

        private static string T(string key) { return OnlineText.Get("relay." + key); }

        private static Button Button(Transform row, string name, string key, System.Action action, float width)
        {
            var button = OnlineWidgets.Button(row, key == null ? "" : T(key), action, width);
            button.name = "Relay" + name;
            button.GetComponentInChildren<TextMeshProUGUI>().fontSize = 15;
            OnlineWidgets.Size(button.gameObject, width, 30, width < 0 ? 1 : 0);
            if (name != "Cancel") OnlineWidgets.Tint(button, OnlineWidgets.AccentColor);
            return button;
        }

        internal void Refresh()
        {
            var game = runtime.Relay;
            bool visible = game != null && (game.CanStart || game.Inviting || game.Playing || game.Won || game.Lost);
            root.SetActive(visible);
            if (!visible) return;
            start.gameObject.SetActive(game.CanStart);
            accept.gameObject.SetActive(game.CanAccept);
            cancel.gameObject.SetActive(game.Participant && (game.Playing || game.Inviting));
            cancel.interactable = !game.Pending && runtime.Session?.Joined == true;
            actions.SetActive(game.Playing && game.Participant);
            if (!game.Playing)
            {
                status.text = T(game.Pending ? "pending" : game.Inviting ? game.Participant ? "waiting" : "invite" :
                    game.Won ? "won" : game.Lost ? "lost" : "rules");
                return;
            }

            for (int i = 0; i < valves.Length; i++)
            {
                valves[i].interactable = game.MyTurn;
                if (game.Participant)
                    valves[i].GetComponentInChildren<TextMeshProUGUI>().text = game.Choices[i] + " g/s";
            }
            share.gameObject.SetActive(game.CanShare);
            string line = string.Format(T("progress"), game.Cleared + 1, game.Lives, game.Target);
            string instruction;
            if (game.Paused) instruction = T("paused");
            else if (game.Pending) instruction = T("pending");
            else if (!game.Participant) instruction = T("watching");
            else if (!game.MyTurn) instruction = T(game.CanShare ? "hint" : "partner");
            else if (game.FirstPick != 0) instruction = string.Format(T("complete"), game.FirstPick);
            else if (game.PartnerChoices != null) instruction = T("options") + " " + string.Join(" / ", game.PartnerChoices);
            else instruction = T("first");
            status.text = line + "\n" + instruction;
        }
    }
}
