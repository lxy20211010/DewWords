using System;

namespace DewWords;

// Mono PCM16, processed in place on the speech worker.
internal static class SpeechGain
{
    private const float Target=1.5848932f, Peak=30500f; // +4 dB, about 0.6 dB headroom
    internal static void Apply(Span<short> samples,int volume=100,int sampleRate=22050)
    {
        if(samples.IsEmpty)return;
        int window=Math.Max(1,sampleRate/200); // 5 ms of lookahead, 110 samples on Windows
        // The platform handles 0–100. Extend gain before limiting.
        float extra=Math.Clamp(volume,100,Voice.MaxVolume)/100f;
        float boost=EstimateGain(samples,window)*extra;
        // Stronger settings recover between syllables instead of keeping a
        // preceding consonant's peak reduction on the entire word.
        float release=Target*(.035f+.18f*(extra-1));
        float limit=Ceiling(samples,window),gain=Math.Min(limit,boost);
        while(!samples.IsEmpty){
            int count=Math.Min(window,samples.Length);
            var block=samples[..count];
            samples=samples[count..];
            // Both endpoints respect this block's peak. Ease back up after a loud syllable.
            float next=Ceiling(samples,window);
            float end=Math.Min(Math.Min(limit,next),Math.Min(boost,gain+release));
            float step=(end-gain)/count;
            for(int i=0;i<count;i++)
                block[i]=(short)MathF.Round(block[i]*(gain+step*i));
            gain=end;
            limit=next;
        }
    }

    private static float Ceiling(ReadOnlySpan<short> samples,int window)
    {
        int peak=1;
        foreach(short s in samples[..Math.Min(window,samples.Length)])
            peak=Math.Max(peak,Math.Abs((int)s));
        return Peak/peak;
    }

    // Estimate the energy lost on loud blocks and cap compensation at +6 dB.
    private static float EstimateGain(ReadOnlySpan<short> samples,int window)
    {
        double lost=0,available=0;
        float previous=Target;
        while(!samples.IsEmpty){
            float current=Ceiling(samples,window);
            float limit=Math.Min(previous,current);
            var block=samples[..Math.Min(window,samples.Length)];
            long energy=0;
            foreach(short s in block)energy+=s*s;
            if(limit<Target)lost+=energy*(Target*Target-limit*limit);
            else available+=energy;
            previous=current;
            samples=samples[block.Length..];
        }
        return available==0?Target:(float)Math.Min(2,Math.Sqrt(Target*Target+lost/available));
    }
}
