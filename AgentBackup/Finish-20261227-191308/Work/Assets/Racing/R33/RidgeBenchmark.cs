#if DEBUG || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Profiling;

// Explicit local benchmark only. No gameplay shortcuts or network access in a release player.
public sealed class RidgeBenchmark : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot(){
        if(Application.isEditor || !Debug.isDebugBuild || System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-ridgeBenchmark")<0)return;
        var host=new GameObject("Driving benchmark");
        DontDestroyOnLoad(host);
        host.AddComponent<RidgeBenchmark>();
    }
    struct Frame {public float ms,speed; public double cpu,gpu; public long alloc; public int run,section; }
    IEnumerator Start(){
        Application.runInBackground=true;
        GameConfig.SelectRace(RaceMode.SinglePlayer);
        yield return SceneManager.LoadSceneAsync(GameConfig.RaceScene);
        var race=Object.FindAnyObjectByType<R33Race>();
        if(!race){Application.Quit(2);yield break;}
        while(!race.HasStarted)yield return null;
        var car=race.car;
        var frames=new Frame[3600];
        var data=new FrameTiming[1];
        int count=0;
        int snow=System.Array.FindIndex(car.route.Center,p=>p.y>200);
        int[] sections={0,snow,0};
        using(var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame")){
            for(int section=0;section<sections.Length;section++){
                if(section==2 && RidgeRain.Active!=null){
                    car.Respawn(0);RidgeRain.Active.Target=1;
                    yield return new WaitForSeconds(10);
                }
                for(int run=-1;run<3;run++){
                    car.Respawn(sections[section]);
                    yield return new WaitForSeconds(.9f);
                    car.rb.linearVelocity=car.rb.rotation*Vector3.forward*(120/3.6f);
                    float until=Time.time+1.1f;
                    while(Time.time<until && count<frames.Length){
                        FrameTimingManager.CaptureFrameTimings();
                        yield return null;
                        if(run<0)continue;
                        bool valid=FrameTimingManager.GetLatestTimings(1,data)>0;
                        frames[count++]=new Frame{run=run,section=section,ms=Time.unscaledDeltaTime*1000,speed=car.speed,
                            cpu=valid?data[0].cpuFrameTime:0,gpu=valid?data[0].gpuFrameTime:0,alloc=gc.Valid?gc.LastValue:-1};
                    }
                }
            }
        }
        string path=Path.Combine(Path.GetDirectoryName(Application.dataPath),"RidgeBenchmark.csv");
        using(var writer=new StreamWriter(path)){
            writer.WriteLine("section,run,frameMs,kph,cpuMs,gpuMs,allocated");
            for(int i=0;i<count;i++){
                var f=frames[i];
                writer.WriteLine(System.FormattableString.Invariant($"{f.section},{f.run},{f.ms},{f.speed},{f.cpu},{f.gpu},{f.alloc}"));
            }
        }
        Debug.Log($"Benchmark complete {count} frames {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName}");
        Application.Quit();
    }
}
#endif
