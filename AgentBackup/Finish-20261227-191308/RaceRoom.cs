using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum RaceStage : byte { Waiting, Loading, Countdown, Racing, Results }

public struct DriverRow : INetworkSerializeByMemcpy, IEquatable<DriverRow>
{
    public ulong id;
    public int slot, gates, milliseconds;
    public bool ready, loaded, left;
    public bool Done => milliseconds != 0;
    public string Result => milliseconds < 0 ? "DNF" : milliseconds > 0 ?
        TimeSpan.FromMilliseconds(milliseconds).ToString(@"mm\:ss\.fff") : loaded ? "ON TRACK" : "LOADING";
    public bool Equals(DriverRow other) => id == other.id && slot == other.slot && gates == other.gates &&
        milliseconds == other.milliseconds && ready == other.ready && loaded == other.loaded && left == other.left;
}

public struct DriveSample : INetworkSerializeByMemcpy
{
    public int round, sequence, generation;
    public double time;
    public Vector3 position, velocity;
    public Quaternion rotation;
    public float steer;
    public bool brake, boost;
}

public sealed class RaceRoom : NetworkBehaviour
{
    public static RaceRoom Active { get; private set; }
    public readonly NetworkVariable<int> Round = new(0);
    readonly NetworkVariable<RaceStage> phase = new();
    readonly NetworkVariable<double> start = new(), deadline = new();
    NetworkList<DriverRow> rows;
    readonly DriveSample[] last = new DriveSample[4];
    readonly RemoteCarView[] ghosts = new RemoteCarView[4];
    readonly int[] order = new int[4];
    readonly float[] progress = new float[4];
    readonly double[] gateTimes = new double[4];
    R33Race race;
    RaceFinishManager finish;
    int sequence, generation, boundRound;
    double nextSend, loadingAt;
    Vector3 previous;
    bool sceneComplete, returning;
    public RaceStage Stage => phase.Value;
    public double Now => NetworkManager.ServerTime.Time;
    public double GoAt => start.Value;
    public ulong LocalId => NetworkManager.LocalClientId;
    public int Count => rows.Count;
    public bool Joined => Index(LocalId) >= 0;
    public DriverRow Mine => Joined ? rows[Index(LocalId)] : default;
    public bool Finished => Mine.Done || Stage == RaceStage.Results;
    public string Remaining => deadline.Value > 0 && Stage == RaceStage.Racing ?
        Mathf.Max(0, Mathf.CeilToInt((float)(deadline.Value - Now))) + " S LEFT" : "ESC / MENU";
    public bool CanStart
    {
        get
        {
            if (Count < 2 || Stage != RaceStage.Waiting || returning) return false;
            for (int i = 0; i < Count; i++) if (!rows[i].ready) return false;
            return true;
        }
    }

    void Awake() => rows = new NetworkList<DriverRow>();

    public override void OnNetworkSpawn()
    {
        Active = this;
        DontDestroyOnLoad(gameObject);
        if (!IsServer) return;
        NetworkManager.OnClientConnectedCallback += Add;
        NetworkManager.OnClientDisconnectCallback += Remove;
        NetworkManager.SceneManager.OnLoadEventCompleted += LoadedScene;
        foreach (var id in NetworkManager.ConnectedClientsIds) Add(id);
    }

    public override void OnNetworkDespawn()
    {
        if (Active == this) Active = null;
        if (NetworkManager)
        {
            NetworkManager.OnClientConnectedCallback -= Add;
            NetworkManager.OnClientDisconnectCallback -= Remove;
            if (NetworkManager.SceneManager != null) NetworkManager.SceneManager.OnLoadEventCompleted -= LoadedScene;
        }
        ClearCars();
    }

    int Index(ulong id)
    {
        for (int i = 0; i < Count; i++) if (rows[i].id == id) return i;
        return -1;
    }

    void Add(ulong id)
    {
        if (Index(id) >= 0) return;
        if (Stage != RaceStage.Waiting || Count >= 4 || returning) { NetworkManager.DisconnectClient(id); return; }
        int mask = 0;
        for (int i = 0; i < Count; i++) mask |= 1 << rows[i].slot;
        int slot = 0;
        while ((mask & (1 << slot)) != 0) slot++;
        rows.Add(new DriverRow { id = id, slot = slot });
    }

    void Remove(ulong id)
    {
        int i = Index(id);
        if (i < 0 || id == 0 || NetworkManager.ShutdownInProgress) return;
        if (Stage == RaceStage.Waiting) rows.RemoveAt(i);
        else
        {
            var row = rows[i];
            row.left = true;
            if (!row.Done) row.milliseconds = -1;
            rows[i] = row;
        }
    }

    public void ToggleReady() => ReadyRpc(!Mine.ready);
    [Rpc(SendTo.Server)]
    void ReadyRpc(bool ready, RpcParams rpc = default)
    {
        int i = Index(rpc.Receive.SenderClientId);
        if (i < 0 || Stage != RaceStage.Waiting || returning) return;
        var row = rows[i]; row.ready = ready; rows[i] = row;
    }

    public void StartRace()
    {
        if (!IsServer || !CanStart) return;
        OnlineSessionController.Instance.LockRoom(true);
        phase.Value = RaceStage.Loading;
        Round.Value++;
        start.Value = deadline.Value = 0;
        sceneComplete = false;
        loadingAt = Now;
        Array.Clear(gateTimes, 0, 4);
        var result = NetworkManager.SceneManager.LoadScene("R33Ridge", LoadSceneMode.Single);
        if (result != SceneEventProgressStatus.Started) ReturnToRoom();
    }

    void LoadedScene(string name, LoadSceneMode mode, System.Collections.Generic.List<ulong> completed,
        System.Collections.Generic.List<ulong> timedOut)
    {
        foreach (var id in timedOut) if (id != 0) NetworkManager.DisconnectClient(id);
        if (name == "R33Ridge") sceneComplete = true;
        if (name == GameConfig.HomeScene)
        {
            returning = false;
            OnlineSessionController.Instance.LockRoom(false);
        }
    }

    public void Rematch()
    {
        if (IsServer && Stage == RaceStage.Results) ReturnToRoom();
    }

    void ReturnToRoom()
    {
        for (int i = Count - 1; i >= 0; i--)
        {
            var row = rows[i];
            if (row.left) rows.RemoveAt(i);
            else rows[i] = new DriverRow { id = row.id, slot = row.slot };
        }
        phase.Value = RaceStage.Waiting;
        deadline.Value = 0;
        returning = true;
        if (NetworkManager.SceneManager.LoadScene(GameConfig.HomeScene, LoadSceneMode.Single) != SceneEventProgressStatus.Started)
            OnlineSessionController.Instance.Leave(true);
    }

    void ClearCars()
    {
        for (int i = 0; i < 4; i++)
        {
            if (ghosts[i]?.root) Destroy(ghosts[i].root.gameObject);
            ghosts[i] = null;
            last[i] = default;
            progress[i] = 0;
        }
        race = null;
        finish = null;
        sequence = generation = 0;
        nextSend = 0;
    }

    public void Bind(R33Race local, RaceFinishManager manager)
    {
        ClearCars();
        race = local;
        finish = manager;
        boundRound = Round.Value;
        // Roster indices are contiguous even when a player leaves an empty slot.
        int grid = Index(LocalId);
        float lane = Count <= 2 ? (grid == 0 ? -1.65f : 1.65f) : (grid - (Count - 1) * .5f) * 1.95f;
        local.car.Respawn(0, 0, lane);
        local.car.SetStartHold(true);
        previous = local.car.rb.position;
        LoadedRpc(boundRound);
    }

    [Rpc(SendTo.Server)]
    void LoadedRpc(int round, RpcParams rpc = default)
    {
        int i = Index(rpc.Receive.SenderClientId);
        if (i < 0 || round != Round.Value || Stage != RaceStage.Loading) return;
        var row = rows[i]; row.loaded = true; rows[i] = row;
    }

    void Advance()
    {
        int present = 0, loaded = 0, done = 0;
        for (int i = 0; i < Count; i++)
        {
            var row = rows[i];
            if (!row.left) { present++; if (row.loaded) loaded++; }
            if (row.Done) done++;
        }
        if (Stage == RaceStage.Loading || Stage == RaceStage.Countdown)
        {
            if (present < 2 || (Stage == RaceStage.Loading && Now - loadingAt > 45)) { ReturnToRoom(); return; }
            if (Stage == RaceStage.Loading && sceneComplete && loaded == present)
            {
                start.Value = Now + 3.25;
                phase.Value = RaceStage.Countdown;
            }
            if (Stage == RaceStage.Countdown && Now >= GoAt) phase.Value = RaceStage.Racing;
        }
        if (Stage != RaceStage.Racing) return;
        if (done < Count && (deadline.Value == 0 || Now < deadline.Value)) return;
        for (int i = 0; i < Count; i++)
        {
            var row = rows[i];
            if (!row.Done) { row.milliseconds = -1; rows[i] = row; }
        }
        phase.Value = RaceStage.Results;
    }

    void Update()
    {
        if (!IsSpawned || !Joined) return;
        if (IsServer) Advance();
        if (!race || Stage == RaceStage.Waiting || boundRound != Round.Value) return;
        var me = Mine;
        finish.ApplyOnline(me.gates, me.milliseconds);
        if (Now >= nextSend && !me.Done)
        {
            nextSend = Now + .05;
            var car = race.car;
            var rb = car.rb;
            if ((rb.position - previous).sqrMagnitude > 100) generation++;
            previous = rb.position;
            var sample = new DriveSample
            {
                sequence = ++sequence,
                round = boundRound,
                time = Now,
                generation = generation,
                position = rb.position,
                velocity = rb.linearVelocity,
                rotation = rb.rotation,
                brake = car.brakingNow,
                boost = car.boosting,
                steer = Mathf.DeltaAngle(0, car.hubs[0].localEulerAngles.y)
            };
            SendPoseRpc(sample);
            last[me.slot] = sample;
        }
        for (int i = 0; i < Count; i++)
        {
            var row = rows[i];
            if (row.id == LocalId) continue;
            var view = ghosts[row.slot];
            if (view == null) continue;
            if (row.left || row.Done) view.root.gameObject.SetActive(false);
            else view.Draw(Now, race.car.rb.position);
        }
    }

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    void SendPoseRpc(DriveSample sample, RpcParams rpc = default)
    {
        int i = Index(rpc.Receive.SenderClientId);
        if (i < 0 || !race || sample.round != Round.Value || rows[i].Done || Stage == RaceStage.Waiting) return;
        int slot = rows[i].slot;
        var prior = last[slot];
        if (sample.sequence <= prior.sequence || !double.IsFinite(sample.time) || Math.Abs(sample.time - Now) > 3 ||
           !(sample.position.sqrMagnitude < 1e10f) || !(sample.velocity.sqrMagnitude < 22500f) ||
           !(Mathf.Abs(Quaternion.Dot(sample.rotation, sample.rotation) - 1) < .02f) || !float.IsFinite(sample.steer)) return;
        if (prior.sequence > 0 && (sample.time < prior.time ||
           Vector3.Distance(prior.position, sample.position) > 40 + 150 * (sample.time - prior.time))) return;
        Accept(slot, sample);
        RelayPoseRpc(slot, sample);
    }

    [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Server)]
    void RelayPoseRpc(int slot, DriveSample sample) => Accept(slot, sample);

    void Accept(int slot, DriveSample sample)
    {
        if (!race || sample.round != boundRound || slot == Mine.slot || sample.sequence <= last[slot].sequence) return;
        last[slot] = sample;
        ghosts[slot] ??= new RemoteCarView(race.car, slot);
        ghosts[slot].Push(sample);
    }

    public void Cross(int gate, Rigidbody body)
    {
        if (Now >= GoAt && GoAt > 0 && !Finished)
            GateRpc(boundRound, gate, Now, body.position, body.linearVelocity);
    }

    [Rpc(SendTo.Server)]
    void GateRpc(int round, int gate, double at, Vector3 position, Vector3 velocity, RpcParams rpc = default)
    {
        int i = Index(rpc.Receive.SenderClientId);
        if (i < 0 || round != Round.Value || Stage != RaceStage.Racing || !finish) return;
        var row = rows[i];
        var sample = last[row.slot];
        if (row.Done || gate != row.gates || !double.IsFinite(at) || at <= GoAt || at <= gateTimes[row.slot] ||
           at > Now + .25 || Now - at > 3 || sample.sequence == 0 || Math.Abs(sample.time - at) > 2 ||
           !(Vector3.Distance(position, sample.position) < 12 + 150 * Math.Abs(at - sample.time)) ||
           !finish.ValidOnlineGate(gate, position, velocity)) return;
        gateTimes[row.slot] = at;
        if (gate == finish.GateCount)
        {
            row.milliseconds = Math.Max(1, (int)Math.Round((at - GoAt) * 1000));
            if (deadline.Value == 0) deadline.Value = Now + 60;
        }
        else row.gates++;
        rows[i] = row;
    }

    bool Ahead(DriverRow a, DriverRow b)
    {
        if (a.milliseconds != b.milliseconds)
        {
            if (a.milliseconds < 0 || b.milliseconds < 0) return b.milliseconds < 0;
            return a.milliseconds > 0 && (b.milliseconds == 0 || a.milliseconds < b.milliseconds);
        }
        if (a.Done || Stage == RaceStage.Waiting) return a.slot < b.slot;
        if (a.gates != b.gates) return a.gates > b.gates;
        return progress[a.slot] > progress[b.slot];
    }

    public DriverRow Ordered(int rank)
    {
        for (int i = 0; i < Count; i++)
        {
            int j = i;
            while (j > 0 && Ahead(rows[i], rows[order[j - 1]])) { order[j] = order[j - 1]; j--; }
            order[j] = i;
        }
        return rows[order[rank]];
    }

    public int Place
    {
        get
        {
            if (!race) return 1;
            for (int i = 0; i < Count; i++)
            {
                int slot = rows[i].slot;
                Vector3 p = last[slot].position;
                int sample = race.car.route.Nearest(p);
                progress[slot] = race.CourseDistance(p, sample);
                if (rows[i].gates == 0 && progress[slot] > race.CourseLength * .8f) progress[slot] -= race.CourseLength;
            }
            for (int i = 0; i < Count; i++) if (Ordered(i).id == LocalId) return i + 1;
            return 1;
        }
    }

    internal void DrawMap(Func<Vector3, Vector2> project)
    {
        for (int i = 0; i < 4; i++)
        {
            if (ghosts[i] == null || !ghosts[i].root || !ghosts[i].root.gameObject.activeSelf) continue;
            var p = project(ghosts[i].root.position);
            GUI.color = RacePanel.Colors[i];
            GUI.DrawTexture(new Rect(Mathf.Clamp(p.x, 6, 194) - 4, Mathf.Clamp(p.y, 6, 194) - 4, 8, 8), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }
}
