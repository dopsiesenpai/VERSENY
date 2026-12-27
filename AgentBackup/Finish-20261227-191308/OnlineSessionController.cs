using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class OnlineSessionController : MonoBehaviour
{
    public static OnlineSessionController Instance { get; private set; }
    public bool Visible { get; private set; }
    public bool Busy { get; private set; }
    public string Status { get; private set; } = "";
    public string Code => session?.Code ?? "";
    public bool InRace => SceneManager.GetActiveScene().name == "R33Ridge";
    NetworkManager manager;
    GameObject prefab;
    ISession session;
    bool background, closing, lost;
    float missingSince;

    public static void Open()
    {
        if (!Instance)
        {
            var go = new GameObject("Private racing");
            go.SetActive(false);
            Instance = go.AddComponent<OnlineSessionController>();
            var nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = go.AddComponent<UnityTransport>(),
                ProtocolVersion = 1,
                TickRate = 30
            };
            Instance.manager = nm;
            Instance.prefab = Resources.Load<GameObject>("RaceRoom");
            go.AddComponent<RacePanel>();
            go.SetActive(true);
            DontDestroyOnLoad(go);
            nm.AddNetworkPrefab(Instance.prefab);
            nm.OnClientDisconnectCallback += Instance.Disconnected;
        }
        Instance.Visible = true;
        Instance.background = Application.runInBackground;
        Application.runInBackground = true;
        Instance.Status = "";
    }

    public async void Connect(string code)
    {
        if (Busy || session != null || manager.IsListening) return;
        Busy = true;
        lost = false;
        Status = "CONNECTING...";
        try
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
#if UNITY_EDITOR
                options.SetProfile("editor"+System.Diagnostics.Process.GetCurrentProcess().Id);
#endif
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            if (!this) return;
            GameConfig.SelectRace(RaceMode.Online);
            bool host = code.Length == 0;
            Status = host ? "CREATING ROOM..." : "JOINING ROOM...";
            if (host)
            {
                var settings = new SessionOptions { MaxPlayers = 4, IsPrivate = true }.WithRelayNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(settings);
            }
            else session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
            if (!this) return;
            session.Deleted += OnLost;
            session.RemovedFromSession += OnLost;
            if (host) Instantiate(prefab).GetComponent<NetworkObject>().Spawn(false);
            float until = Time.realtimeSinceStartup + 18;
            while (this && (!RaceRoom.Active || !RaceRoom.Active.Joined) && !lost && Time.realtimeSinceStartup < until)
                await Task.Yield();
            if (!this) return;
            if (lost || !RaceRoom.Active || !RaceRoom.Active.Joined) throw new TimeoutException();
            Status = "";
        }
        catch (Exception ex)
        {
            if (!this) return;
            Debug.LogWarning("Private race connection failed: " + ex.Message);
            await Cleanup();
            Status = code.Length == 0 ? "Could not host. Check Unity Services and retry." : "Check the code, room availability and connection.";
        }
        finally { if (this) Busy = false; }
    }

    internal async void LockRoom(bool locked)
    {
        if (session is not IHostSession host) return;
        try { host.IsLocked = locked; await host.SavePropertiesAsync(); }
        catch (Exception ex) { Debug.LogWarning("Room visibility update failed: " + ex.Message); }
    }

    void Disconnected(ulong id)
    {
        if (!closing && (!manager.IsServer || id == 0)) lost = true;
    }
    void OnLost() => lost = true;

    void Update()
    {
        if (!Visible || Busy || session == null) return;
        if (manager.IsListening && RaceRoom.Active && !lost) missingSince = 0;
        else if (missingSince == 0) missingSince = Time.realtimeSinceStartup;
        else if (Time.realtimeSinceStartup - missingSince > .5f) Leave(true);
    }

    async Task Cleanup()
    {
        closing = true;
        var old = session;
        session = null;
        if (old != null)
        {
            old.Deleted -= OnLost;
            old.RemovedFromSession -= OnLost;
            try
            {
                if (old is IHostSession host && old.IsHost) await host.DeleteAsync();
                else await old.LeaveAsync();
            }
            catch (Exception ex) { Debug.LogWarning("Room closed: " + ex.Message); }
        }
        if (!this) return;
        if (manager.IsListening) manager.Shutdown();
        while (this && manager.ShutdownInProgress) await Task.Yield();
        closing = lost = false;
        missingSince = 0;
        GameConfig.SelectRace(RaceMode.SinglePlayer);
    }

    public async void Leave(bool disconnected = false)
    {
        if (Busy || !Visible) return;
        Busy = true;
        Status = "LEAVING ROOM...";
        await Cleanup();
        if (!this) return;
        if (InRace)
        {
            var load = SceneManager.LoadSceneAsync(GameConfig.HomeScene);
            while (!load.isDone) await Task.Yield();
        }
        if (!this) return;
        Busy = Visible = false;
        Application.runInBackground = background;
        var menu = FindAnyObjectByType<MainMenuController>();
        if (menu) menu.CloseOnline(disconnected);
    }
}
