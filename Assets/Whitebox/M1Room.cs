using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HideAndSeek
{
    public sealed partial class M1Room : MonoBehaviour
    {
        public NetworkManager net;
        public M1GameState statePrefab;
        public M1View view;
        public M1GameState State { get; private set; }
        public bool SlowLoad { get; set; }
        public string Status { get; private set; } = "";
        public string Code => session?.Code ?? "";
        public bool Busy { get; private set; }
        public bool TwoPlayers { get; set; } = false;
        public int FromRound { get; set; } = 1;
        public int GamesPerSeries { get; set; } = 3;
        public ulong Chosen { get; set; }

        ISession session;
        SinglePlayerTransport soloTransport;
        NetworkTransport multiplayerTransport;
        int prepared;
        public StreetMap MapChoice { get; set; } = StreetMap.Random;
        string joinCode = "", lanAddress = "127.0.0.1", hostAddresses = "";
        bool developerOptions;
        public float Sensitivity { get; private set; }
        bool profileB, profileFixed;
        Font font;

        Vector2 menuScroll;

        void Awake()
        {
            Sensitivity = PlayerPrefs.GetFloat("lookSensitivity", .12f);
            AudioListener.volume = PlayerPrefs.GetFloat("masterVolume", .75f);
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            multiplayerTransport = net.NetworkConfig.NetworkTransport;
            soloTransport = net.gameObject.AddComponent<SinglePlayerTransport>();
            net.NetworkConfig.ConnectionApproval = true;
            net.ConnectionApprovalCallback = (req, res) =>
            {
                bool open = !State || State.phase.Value is M1Phase.Lobby or M1Phase.Result or M1Phase.Aborted;
                res.Approved = open && net.ConnectedClientsIds.Count < 8;
                res.CreatePlayerObject = false;
                res.Reason = res.Approved ? "" : !open ? "对局进行中，请在结算后加入" : "房间已满（8 人）";
            };
            net.OnServerStarted += SpawnState;
            net.OnClientDisconnectCallback += id =>
            {
                if (!net.IsServer || id == net.LocalClientId)
                    Status = "连接已关闭 " + net.DisconnectReason;
            };
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 16);
        }

        void SpawnState()
        {
            State = Instantiate(statePrefab);
            State.NetworkObject.Spawn();
        }

        public void StartSolo() => StartLocalGame(TutorialStep.None);
        public void StartTutorial(bool startAsOfficer = false) => StartLocalGame(startAsOfficer ? TutorialStep.Count : TutorialStep.Jump);

        void StartLocalGame(TutorialStep lesson)
        {
            if (Busy || net.IsListening || net.ShutdownInProgress || session != null) return;
            net.NetworkConfig.NetworkTransport = soloTransport;
            try
            {
                if (!net.StartHost()) throw new Exception("无法启动本地单机");
                if (lesson == TutorialStep.None) State.BeginSolo(MapChoice, GamesPerSeries);
                else if (lesson == TutorialStep.AmbushSetup) State.BeginAmbushLesson();
                else State.BeginTutorial(lesson == TutorialStep.Count);
                Status = "";
            }
            catch (Exception error)
            {
                if (net.IsListening) net.Shutdown();
                Status = "启动失败 · " + error.GetBaseException().Message;
                Debug.LogError(Status);
            }
        }

        public async Task Connect(bool cloud, bool host, string code = "", bool secondProfile = false, ushort lanPort = 17777)
        {
            if (Busy || net.IsListening || net.ShutdownInProgress || session != null) return;
            net.NetworkConfig.NetworkTransport = multiplayerTransport;
            Busy = true;
            Status = "正在连接…";
            string step = "连接本机房间";
            try
            {
                if (cloud)
                {
                    step = "初始化 Unity Services";
                    if (UnityServices.State != ServicesInitializationState.Initialized)
                        await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(secondProfile ? "m1-b" : "m1-a"));
                    profileFixed = true;
                    step = "匿名登录";
                    if (!AuthenticationService.Instance.IsSignedIn)
                        await AuthenticationService.Instance.SignInAnonymouslyAsync();
                    step = host ? "创建云房间" : "按房间码加入";
                    session = host
                        ? await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions
                            { MaxPlayers = 8, IsPrivate = true }.WithRelayNetwork())
                        : await MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant());
                }
                else
                {
                    string address = string.IsNullOrWhiteSpace(code) ? "127.0.0.1" : code.Trim();
                    if (!IPAddress.TryParse(address, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
                        throw new Exception("请输入房主的 IPv4 地址");
                    net.GetComponent<UnityTransport>().SetConnectionData(address, lanPort, host ? "0.0.0.0" : null);
                    if (host) hostAddresses = string.Join(" / ", Dns.GetHostAddresses(Dns.GetHostName())
                        .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)));
                    if (!(host ? net.StartHost() : net.StartClient())) throw new Exception("本机连接启动失败");
                    if (host) State.OpenWaiting();
                }
                Status = cloud ? "私人房间" : host ? "局域网地址  " + hostAddresses : "局域网房间";
            }
            catch (Exception error)
            {
                Status = "连接失败 · " + step + " · " + error.GetBaseException().Message;
                Debug.LogWarning("M1 connect failed: " + Status);
                if (net.IsListening) net.Shutdown();
            }
            finally { Busy = false; }
        }

        public async Task Leave()
        {
            if (Busy) return;
            Busy = true;
            try
            {
                if (session != null)
                {
                    if (session.IsHost) await session.AsHost().DeleteAsync();
                    else await session.LeaveAsync();
                }
                Status = "已离开房间";
            }
            catch (Exception e) { Status = e.Message; }
            finally
            {
                session = null;
                if (net.IsListening) net.Shutdown();
                prepared = 0;
                Busy = false;
            }
        }

        void Update()
        {
            if (!State && net.IsConnectedClient) State = FindFirstObjectByType<M1GameState>();
            if (!State || !State.IsSpawned) { prepared = 0; return; }
            if (net.IsHost && State.lobbyMap.Value != MapChoice) State.lobbyMap.Value = MapChoice;
        }

        // One loader owns both the menu backdrop and all match scene changes.
        IEnumerator Start()
        {
            if (Environment.GetCommandLineArgs().Contains("-officerPractice")) StartTutorial(true);
            M1GameState waitingState=null;
            int visitedSession=0;
            while (true)
            {
                var game = State;
                bool connected = game && game.IsSpawned;
                if (connected && game.Waiting && (waitingState!=game || visitedSession!=game.waitingSession.Value))
                {
                    waitingState=game;
                    visitedSession=game.waitingSession.Value;
                    game.RestoreStreetForExploration();
                    menuScroll=Vector2.zero;
                }
                var map = connected ? (game.Waiting ? ExplorationMap : game.activeMap.Value) : StreetMap.ParcelStreet;
                var scene = SceneManager.GetSceneByName(StreetMaps.Scene(map));
                if (!scene.isLoaded)
                {
                    var other = SceneManager.GetSceneByName(StreetMaps.Scene(
                        map == StreetMap.Market ? StreetMap.ParcelStreet : StreetMap.Market));
                    if (other.isLoaded)
                    {
                        if (connected) game.ForgetStreet();
                        yield return SceneManager.UnloadSceneAsync(other);
                    }
                    yield return SceneManager.LoadSceneAsync(StreetMaps.Scene(map), LoadSceneMode.Additive);
                    continue;
                }
                if (connected && game.phase.Value == M1Phase.Loading && prepared != game.match.Value)
                {
                    int epoch = prepared = game.match.Value;
                    game.PrepareProps(view.streetProps, scene);
                    if (SlowLoad && !game.IsSolo) yield return new WaitForSecondsRealtime(3);
                    if (game && game.IsSpawned && game.match.Value == epoch && game.phase.Value == M1Phase.Loading)
                        game.ReadyRpc(epoch);
                }
                yield return null;
            }
        }

        public void Begin() => State.Begin(Chosen, FromRound, TwoPlayers, MapChoice, GamesPerSeries);

        public StreetMap ExplorationMap
        {
            get
            {
                int i=State.ExplorerIndex(net.LocalClientId);
                return i<0 ? StreetMap.ParcelStreet : State.explorers[i].map;
            }
        }

        void Multiplayer(bool connected, M1Phase phase)
        {
            if (Code.Length > 0 && GUILayout.Button("复制房间码   " + Code)) { GUIUtility.systemCopyBuffer = Code; Status = "已复制房间码"; }
            if (connected && phase != M1Phase.Loading)
            {
                if (phase == M1Phase.Aborted) GUILayout.Label("名单内玩家掉线 · 小局终止");
                Stat(Icon.Group,string.Join("   ", Enumerable.Range(0,State.roster.Count).Select(i => $"P{State.roster[i]+1}")) + $"   ({State.roster.Count}/8)");
                if (developerOptions) SlowLoad = GUILayout.Toggle(SlowLoad, "本端延迟就绪 3 秒");
                if (net.IsHost)
                {
                    if (Nav(Icon.Play,"进入等待大厅",primary)) State.OpenWaiting();
                }
                else GUILayout.Label("等待房主进入探索大厅");
            }
            if (connected && phase == M1Phase.Loading)
            {
                GUILayout.Label(StreetMaps.Title(State.activeMap.Value),boldInk);
                int ready = 0;
                foreach (var seat in State.seats) if (seat.ready) ready++;
                Stat(Icon.Supply,$"{ready} / {State.seats.Count}");
                var bar=GUILayoutUtility.GetRect(1,5,GUILayout.ExpandWidth(true));
                Block(bar,Kraft);
                bar.width*=ready/(float)Mathf.Max(1,State.seats.Count);
                Block(bar,Jade);
            }
            if (Nav(Icon.Back,"离开房间")) _ = Leave();
        }
    }
}
