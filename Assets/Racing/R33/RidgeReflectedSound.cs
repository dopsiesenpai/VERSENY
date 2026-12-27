using UnityEngine;

// Keep the delay line on the engine source so tire and impact warnings stay dry.
[DisallowMultipleComponent]
public sealed class RidgeReflectedSound : MonoBehaviour
{
    const int Mask = 16383;
    readonly float[] history = new float[Mask+1];
    volatile float leftGain, rightGain, leftTime, rightTime;
    volatile int reset;
    int cursor, seen;
    float l, r, dl, dr, lowL, lowR;

    internal void Clear()
    {
        leftGain=rightGain=0;
        reset++;
    }

    internal void Probe(bool left, float metres, float send)
    {
        float samples=Mathf.Clamp(AudioSettings.outputSampleRate*2*metres/343f, 1, Mask-2);
        if(left){leftTime=samples;leftGain=send;}
        else {rightTime=samples;rightGain=send;}
    }

    float Read(float delay)
    {
        int whole=(int)delay;
        float a=history[(cursor-whole)&Mask];
        return a+(history[(cursor-whole-1)&Mask]-a)*(delay-whole);
    }

    void OnAudioFilterRead(float[] data,int channels)
    {
        if(seen!=reset){
            seen=reset;
            System.Array.Clear(history,0,history.Length);
            l=r=lowL=lowR=dl=dr=0;
        }
        float a=leftGain,b=rightGain,x=leftTime,y=rightTime;
        if(l<.0001f)dl=x;
        if(r<.0001f)dr=y;
        for(int i=0;i<data.Length;i+=channels){
            history[cursor]=channels>1?(data[i]+data[i+1])*.5f:data[i];
            l+=(a-l)*.00065f;r+=(b-r)*.00065f;
            dl+=(x-dl)*.00036f;dr+=(y-dr)*.00036f;
            lowL+=(Read(dl)-lowL)*.42f;
            lowR+=(Read(dr)-lowR)*.42f;
            if(channels==1)data[i]+=.6f*(l*lowL+r*lowR);
            else {
                data[i]+=l*lowL+.17f*r*lowR;
                data[i+1]+=r*lowR+.17f*l*lowL;
            }
            cursor=(cursor+1)&Mask;
        }
    }
}