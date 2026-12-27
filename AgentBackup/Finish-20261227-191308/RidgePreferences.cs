using UnityEngine;

internal static class RidgePreferences
{
    internal static readonly string[] Names={"Camera motion","Dynamic FOV","Peripheral blur","Vibration","HUD size"};
    static readonly string[] Keys={"Ridge.Motion","Ridge.Fov","Ridge.Blur","Ridge.Pad","Ridge.Hud"};
    static readonly int[] values=new int[5];
    internal static float Motion=>values[0]*.25f;
    internal static bool Fov=>values[1]>0;
    internal static bool Blur=>values[2]>0;
    internal static float Pad=>values[3]*.25f;
    internal static float Hud=>.8f+values[4]*.1f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Load(){
        int[] defaults={4,1,1,3,2};
        for(int i=0;i<5;i++) values[i]=Mathf.Clamp(PlayerPrefs.GetInt(Keys[i],defaults[i]),0,Max(i));
    }
    static int Max(int i)=>i==1||i==2?1:4;
    internal static void Cycle(int i){
        values[i]=(values[i]+1)%(Max(i)+1);
        PlayerPrefs.SetInt(Keys[i],values[i]);
        PlayerPrefs.Save();
    }
    internal static string Label(int i)=>Names[i]+"    "+(Max(i)==1?(values[i]>0?"ON":"OFF"):(i==4?80+values[i]*10:values[i]*25)+"%");
}
