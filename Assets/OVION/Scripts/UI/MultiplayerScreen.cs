using Mirror;
using kcp2k;
using UnityEngine;
using UnityEngine.UI;

namespace Ovion
{
    /// <summary>
    /// Main menu multiplayer panel: Host, Join, settings.
    /// </summary>
    public sealed class MultiplayerScreen : UIWindow, IBuildable
    {
        private UIManager _ui;
        private InputField _ipField, _portField, _nameField;
        private Text _statusLabel;
        private Button _hostBtn, _joinBtn, _stopBtn;

        public void Build(UIManager ui)
        {
            _ui = ui;
            var body = WindowFrame.Create(this, "Multiplayer", new Vector2(540, 500), ui);

            // Player name
            UIFactory.Label(body, "nl", "Your Name", 20, TextAnchor.MiddleLeft, UIFactory.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(400, 28));
            _nameField = UIFactory.InputField(body, "Name", "Player", "Player");
            ((RectTransform)_nameField.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(400, 44));

            // IP address
            UIFactory.Label(body, "il", "Server IP", 20, TextAnchor.MiddleLeft, UIFactory.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(400, 28));
            _ipField = UIFactory.InputField(body, "IP", "localhost", "localhost");
            ((RectTransform)_ipField.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -136), new Vector2(400, 44));

            // Port
            UIFactory.Label(body, "pl", "Port", 20, TextAnchor.MiddleLeft, UIFactory.TextDim)
                .rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -192), new Vector2(400, 28));
            _portField = UIFactory.InputField(body, "Port", "7777", "7777");
            ((RectTransform)_portField.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -228), new Vector2(400, 44));

            // Status
            _statusLabel = UIFactory.Label(body, "status", "Not connected", 18, TextAnchor.MiddleCenter, UIFactory.TextDim);
            _statusLabel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(400, 32));

            // Buttons
            _hostBtn = UIFactory.Button(body, "Host", "🏠 Host Game",
                OnHost, 22, new Color(0.1f, 0.4f, 0.15f));
            ((RectTransform)_hostBtn.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-106, -340), new Vector2(200, 52));

            _joinBtn = UIFactory.Button(body, "Join", "🔗 Join Game",
                OnJoin, 22, new Color(0.1f, 0.25f, 0.5f));
            ((RectTransform)_joinBtn.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(106, -340), new Vector2(200, 52));

            _stopBtn = UIFactory.Button(body, "Stop", "✕ Disconnect",
                OnStop, 20, new Color(0.4f, 0.1f, 0.1f));
            ((RectTransform)_stopBtn.transform).Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -406), new Vector2(200, 44));
            _stopBtn.gameObject.SetActive(false);
        }

        private void OnHost()
        {
            ApplySettings();
            NetworkManager.singleton.StartHost();
            SetStatus("Hosting on port " + _portField.text, new Color(0.3f, 1f, 0.5f));
            _hostBtn.gameObject.SetActive(false);
            _joinBtn.gameObject.SetActive(false);
            _stopBtn.gameObject.SetActive(true);
        }

        private void OnJoin()
        {
            ApplySettings();
            NetworkManager.singleton.networkAddress = _ipField.text;
            NetworkManager.singleton.StartClient();
            SetStatus($"Connecting to {_ipField.text}:{_portField.text}...", new Color(1f, 0.85f, 0.3f));
            _hostBtn.gameObject.SetActive(false);
            _joinBtn.gameObject.SetActive(false);
            _stopBtn.gameObject.SetActive(true);
        }

        private void OnStop()
        {
            if (NetworkServer.active && NetworkClient.isConnected) NetworkManager.singleton.StopHost();
            else if (NetworkServer.active) NetworkManager.singleton.StopServer();
            else NetworkManager.singleton.StopClient();

            SetStatus("Disconnected", UIFactory.TextDim);
            _hostBtn.gameObject.SetActive(true);
            _joinBtn.gameObject.SetActive(true);
            _stopBtn.gameObject.SetActive(false);
        }

        private void ApplySettings()
        {
            if (NetworkManager.singleton == null) return;
            if (ushort.TryParse(_portField.text, out ushort port))
            {
                var kcp = NetworkManager.singleton.GetComponent<kcp2k.KcpTransport>();
                if (kcp != null) kcp.Port = port;
            }
        }

        private void SetStatus(string msg, Color col)
        {
            if (_statusLabel == null) return;
            _statusLabel.text  = msg;
            _statusLabel.color = col;
        }

        public override void Refresh() { }
    }
}
