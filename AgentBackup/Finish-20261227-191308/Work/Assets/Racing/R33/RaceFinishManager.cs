using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class RaceFinishManager : MonoBehaviour
{
    [SerializeField] private R33Race race;
    [SerializeField] private SimpleCarAutopilot autopilot;
    [SerializeField] private BoxCollider rearWall;
    [SerializeField] private RaceCheckpoint[] checkpoints;
    [SerializeField] private RaceCheckpoint finishLine;
    [SerializeField] private CinemachineBrain brain;
    [SerializeField] private CinemachineOrbitalFollow orbit;
    [SerializeField] private CanvasGroup results;
    [SerializeField] private Text finalTime;
    [SerializeField] private Text bestTime;
    [SerializeField] private GameObject newBestBadge;
    [SerializeField] private Button restartButton;

    private int nextCheckpoint;
    float[] currentSplits, bestSplits;
    string splitKey;
    internal float Delta {get;private set;}
    internal float DeltaUntil {get;private set;}
    void ReadSplits(){
        bestSplits=null;
        currentSplits=new float[checkpoints.Length];
        splitKey=BestKey+".splits.v1";
        foreach(var gate in checkpoints) splitKey+="."+gate.RouteIndex;
        splitKey+="."+FinishRouteIndex;
        if(GameConfig.Online || !float.IsFinite(BestTime) || BestTime<=0 || PlayerPrefs.GetFloat(splitKey,-1)!=BestTime)return;
        var saved=new float[checkpoints.Length];
        float previous=0;
        for(int i=0;i<saved.Length;i++){
            float t=PlayerPrefs.GetFloat(splitKey+"."+i,-1);
            if(!float.IsFinite(t)||t<=previous||t>=BestTime)return;
            saved[i]=previous=t;
        }
        bestSplits=saved;
    }
    void SaveSplits(float finish){
        if(debugRun || GameConfig.Online || !float.IsFinite(finish))return;
        float previous=0;
        foreach(float t in currentSplits){
            if(!float.IsFinite(t)||t<=previous||t>=finish)return;
            previous=t;
        }
        for(int i=0;i<currentSplits.Length;i++)PlayerPrefs.SetFloat(splitKey+"."+i,currentSplits[i]);
        PlayerPrefs.SetFloat(splitKey,finish);
    }
    private bool debugRun;
    private bool loadingHome;
    private bool cursorVisible;
    private CursorLockMode cursorLock;
    private R33Garage garage;
    [SerializeReference, HideInInspector] private FinishCinematic cinematic;
    private string BestKey => "R33.Best." + gameObject.scene.name +
        (GameConfig.SelectedMode == RaceMode.VsAI ? ".VsAI." + GameConfig.SelectedDifficulty : ".1Lap");

    public bool Finished { get; private set; }
    public float BestTime { get; private set; }
    public bool IsFinishNext => nextCheckpoint == checkpoints.Length;
    public int FinishRouteIndex => finishLine.RouteIndex;
    public int NextRouteIndex => IsFinishNext ? FinishRouteIndex : checkpoints[nextCheckpoint].RouteIndex;

    private void Awake()
    {
        garage = race.car.GetComponent<R33Garage>();
        BestTime = PlayerPrefs.GetFloat(BestKey);
        if(!float.IsFinite(BestTime) || BestTime<0)BestTime=0;
        if (GameConfig.SelectedMode == RaceMode.SinglePlayer && !PlayerPrefs.HasKey(BestKey) &&
            float.TryParse(PlayerPrefs.GetString("R33Best1"), out float legacyBest) &&
            float.IsFinite(legacyBest) && legacyBest > 0)
            BestTime = legacyBest;
        ReadSplits();
    }

    internal int GateCount => checkpoints.Length;

    internal bool ValidOnlineGate(int index, Vector3 position, Vector3 velocity)
    {
        if (index < 0 || index > GateCount) return false;
        var gate = index == GateCount ? finishLine : checkpoints[index];
        var box = gate.GetComponent<BoxCollider>();
        // The chassis center can still be behind the trigger when the front bumper enters.
        return Vector3.Dot(velocity, gate.transform.forward) > .5f &&
            velocity.sqrMagnitude < 22500f && box.bounds.SqrDistance(position) < 25f;
    }

    internal void ApplyOnline(int gates, int milliseconds)
    {
        nextCheckpoint = gates;
        if (Finished || milliseconds == 0) return;
        Finished = true;
        cursorVisible = Cursor.visible;
        cursorLock = Cursor.lockState;
        if (milliseconds < 0) { race.car.SetStartHold(true); return; }
        rearWall.enabled = false;
        autopilot.Begin(race, FinishRouteIndex);
        race.enabled = false;
        cinematic ??= new FinishCinematic(brain, orbit);
        cinematic.Play();
    }

    internal void PassGate(RaceCheckpoint gate, Rigidbody body)
    {
        if (Finished || body != race.car.rb || Vector3.Dot(body.linearVelocity, gate.transform.forward) <= 0.5f)
            return;

        if (GameConfig.Online)
        {
            if (RaceRoom.Active)
                RaceRoom.Active.Cross(gate == finishLine ? GateCount : System.Array.IndexOf(checkpoints, gate), body);
            return;
        }
        if (nextCheckpoint < checkpoints.Length && gate == checkpoints[nextCheckpoint])
        {
            float now=race.clockSeconds;
            if(!float.IsFinite(now) || now<=0 || debugRun || !race.HasStarted ||
                (nextCheckpoint>0 && now<=currentSplits[nextCheckpoint-1]))return;
            currentSplits[nextCheckpoint]=now;
            if(bestSplits!=null){
                Delta=now-bestSplits[nextCheckpoint];
                DeltaUntil=Time.time+2.5f;
            }
            nextCheckpoint++;
        }
        else if (gate == finishLine)
            CrossFinishLine();
    }

    public void CrossFinishLine()
    {
        if (GameConfig.Online || Finished || !IsFinishNext || !float.IsFinite(race.clockSeconds) || race.clockSeconds <= 0 ||
            (!debugRun && nextCheckpoint>0 && currentSplits[nextCheckpoint-1]>=race.clockSeconds))
            return;

        Finished = true;
        float time = race.clockSeconds;
        bool newBest = !debugRun && (BestTime <= 0 || time < BestTime);
        if (newBest)
        {
            SaveSplits(time);
            BestTime = time;
            PlayerPrefs.SetFloat(BestKey, BestTime);
            PlayerPrefs.Save();
        }

        finalTime.text = FormatTime(time);
        bestTime.text = FormatTime(BestTime);
        newBestBadge.SetActive(newBest);
        cursorVisible = Cursor.visible;
        cursorLock = Cursor.lockState;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        rearWall.enabled = false;
        autopilot.Begin(race, FinishRouteIndex);
        race.enabled = false;
        cinematic ??= new FinishCinematic(brain, orbit);
        cinematic.Play();
        ShowResults(true);
    }

    private void LateUpdate()
    {
        if(results && results.gameObject.activeSelf && Finished && !GameConfig.Online)
            results.alpha=Mathf.MoveTowards(results.alpha,1,Time.unscaledDeltaTime*6);
        if (RacePauseMenu.IsPaused) return;
        if (loadingHome) return;
        if (GameConfig.Online)
        {
            if (Finished) cinematic?.Advance(Time.deltaTime);
            return;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && (keyboard.f1Key.wasPressedThisFrame || keyboard.f2Key.wasPressedThisFrame
            || keyboard.f3Key.wasPressedThisFrame)
            && !garage.IsOpen)
        {
            if (Finished) Restart();
            nextCheckpoint = checkpoints.Length;
            debugRun = true;
            DeltaUntil=0;
            if (keyboard.f2Key.wasPressedThisFrame) race.JumpToSnowApproach();
            else if (keyboard.f3Key.wasPressedThisFrame) race.JumpToRainApproach();
            else race.JumpToFinishApproach(finishLine.RouteIndex);
        }
#endif
        if (!Finished)
            return;

        cinematic?.Advance(Time.deltaTime);
        ShowResults(!garage.IsOpen);
    }

    public void OpenGarage()
    {
        if (Finished && !loadingHome && garage.TryOpen())
            ShowResults(false);
    }

    public void GoHome()
    {
        if (!Finished || loadingHome || garage.IsOpen)
            return;

        loadingHome = true;
        RestoreCursor();
        ShowResults(false);
        SceneManager.LoadSceneAsync(GameConfig.HomeScene);
    }

    public void Restart()
    {
        if (GameConfig.Online) return;
        if (loadingHome || garage.IsOpen)
            return;

        ShowResults(false);
        if (Finished)
            RestoreCursor();

        Finished = false;
        debugRun = false;
        DeltaUntil=Delta=0;
        ReadSplits();
        nextCheckpoint = 0;
        cinematic?.Stop();
        autopilot.enabled = false;
        rearWall.enabled = true;
        race.ResetRun();
        race.enabled = true;
    }

    private void ShowResults(bool show)
    {
        if (results.gameObject.activeSelf == show)
            return;

        if(show)results.alpha=0;
        results.gameObject.SetActive(show);
        if (show && EventSystem.current)
            EventSystem.current.SetSelectedGameObject(restartButton.gameObject);
    }

    private void OnDestroy()
    {
        if (Finished && !loadingHome)
            RestoreCursor();
    }

    private void RestoreCursor()
    {
        Cursor.lockState = cursorLock;
        Cursor.visible = cursorVisible;
    }

    private static string FormatTime(float seconds){
        int ms=Mathf.RoundToInt(seconds*1000);
        return $"{ms/60000:00}:{ms/1000%60:00}.{ms%1000:000}";
    }
}
