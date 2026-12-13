using System;
using System.Threading;
using UnityEngine;

// Runs on the audio thread on the existing listener: no allocations or gameplay API calls.
public sealed class MageAudioLimiter : MonoBehaviour
{
    public volatile int Blocks;
    public volatile float Peak;
    public volatile float Rms;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // Optional diagnostic tap, silent and allocation-free until explicitly armed by a test.
    public float[] CaptureBuffer { get; private set; }
    public volatile int CapturedSamples;
    public volatile int CapturedChannels;
    public void BeginCapture(int seconds=5)
    {
        CapturedSamples=0;CapturedChannels=0;
        CaptureBuffer=new float[AudioSettings.outputSampleRate*2*Mathf.Clamp(seconds,1,15)];
    }
    public void EndCapture()=>CaptureBuffer=null;
#endif
    void OnAudioFilterRead(float[] data,int channels)
    {
        double energy=0; float peak=0;
        for(int i=0;i<data.Length;i++)
        {
            float x=data[i]; float absolute=Math.Abs(x);
            if(absolute>.85f) x=(float)(Math.Sign(x)*(.85+.15*(1-Math.Exp(-(absolute-.85)/.15))));
            data[i]=x; energy+=x*x; peak=Math.Max(peak,Math.Abs(x));
        }
        Peak=peak; Rms=(float)Math.Sqrt(energy/Math.Max(1,data.Length)); Interlocked.Increment(ref Blocks);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        var capture=CaptureBuffer;
        if(capture!=null)
        {
            int at=CapturedSamples,count=Math.Min(data.Length,capture.Length-at);
            if(count>0){Array.Copy(data,0,capture,at,count);CapturedChannels=channels;CapturedSamples=at+count;}
        }
#endif
    }
}
