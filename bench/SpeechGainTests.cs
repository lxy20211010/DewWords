using System;
using DewWords;

sealed partial class Check
{
    static void SpeechGainTests()
    {
        SpeechGain.Apply(Span<short>.Empty);
        short[] quiet={0,1,-1,10000,-10000};
        SpeechGain.Apply(quiet);
        CheckThat(quiet.AsSpan().SequenceEqual(new short[]{0,2,-2,15849,-15849}),"linear +4 dB and polarity");

        // Full-scale peaks at both ends, across block boundaries and in a partial last block.
        var speech=new short[4411];
        Array.Fill(speech,(short)8000);
        speech[0]=speech[110]=short.MinValue;
        speech[109]=speech[^1]=short.MaxValue;
        SpeechGain.Apply(speech);
        CheckThat(speech[0]<0&&speech[109]>0&&speech[110]<0&&speech[^1]>0,"peak polarity");
        CheckThat(Array.TrueForAll(speech,s=>Math.Abs((int)s)<=30500),"peak protection");
        CheckThat(speech[2000]>speech[111]&&speech[2000]>speech[^2],"release and lookahead");
        for(int i=112;i<speech.Length-1;i++)
            CheckThat(Math.Abs(speech[i]-speech[i-1])<100,"no sudden gain changes");

        // A loud transient must not make a higher volume setting sound quieter.
        var louder=new short[speech.Length];
        Array.Fill(speech,(short)7000);
        Array.Fill(louder,(short)8084);
        speech[500]=28000;
        louder[500]=32336;
        SpeechGain.Apply(speech);
        SpeechGain.Apply(louder);
        CheckThat(louder[3000]>speech[3000]&&louder[500]<=30500,"loud settings stay distinct");

        Array.Clear(speech);
        long before=GC.GetAllocatedBytesForCurrentThread();
        SpeechGain.Apply(speech);
        CheckThat(GC.GetAllocatedBytesForCurrentThread()==before,"no allocation per utterance");
        CheckThat(Array.TrueForAll(speech,s=>s==0),"muted PCM stays silent");
        short[] original={0,3000,-4000,0};
        int last=0;
        for(int volume=100;volume<=Voice.MaxVolume;volume+=5){
            short[] test=(short[])original.Clone();
            SpeechGain.Apply(test,volume);
            CheckThat(test[0]==0&&test[1]>last&&test[2]<0,"boost steps and polarity");
            last=test[1];
        }
        Array.Fill(speech,short.MaxValue);
        speech[110]=short.MinValue;
        SpeechGain.Apply(speech,Voice.MaxVolume);
        CheckThat(Array.TrueForAll(speech,s=>Math.Abs((int)s)<=30500),"maximum volume peak protection");
        Console.WriteLine("Speech gain: silence, +4 dB, extreme peaks, smooth recovery and allocations OK");
    }
}
