using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;

namespace DewWords;

// One in-memory mono WAV per chunk. Keep the voice's sample rate instead of
// assuming that Apple supplies the same 22.05 kHz as Windows.
internal sealed class MacWave:IDisposable
{
    private const int Header=44;
    private byte[] bytes=Array.Empty<byte>();
    private int sampleRate,frames;

    internal byte[] Bytes=>bytes;
    internal bool HasSamples=>frames!=0;
    internal int Length=>Header+frames*2;
    internal int DurationMs=>(int)(frames*1000L/sampleRate);

    private Span<short> Reserve(int rate,int count)
    {
        if(rate is <8000 or >96000||sampleRate!=0&&sampleRate!=rate||count<=0||count>rate*60-frames)
            throw new InvalidDataException("Invalid or oversized speech buffer.");
        sampleRate=rate;
        int start=Length;
        frames+=count;
        if(Length>bytes.Length){
            var next=ArrayPool<byte>.Shared.Rent(Length);
            if(bytes.Length>0){
                bytes.AsSpan(0,start).CopyTo(next);
                ArrayPool<byte>.Shared.Return(bytes);
            }
            bytes=next;
        }
        return MemoryMarshal.Cast<byte,short>(bytes.AsSpan(start,count*2));
    }

    internal void Append(nint data,int count,int rate,bool floats)
    {
        if(data==0)throw new InvalidDataException("Missing speech samples.");
        var output=Reserve(rate,count);
        if(!floats){
            Marshal.Copy(data,bytes,Length-count*2,count*2);
            return;
        }
        var scratch=ArrayPool<float>.Shared.Rent(count);
        try{
            Marshal.Copy(data,scratch,0,count);
            for(int i=0;i<count;i++)
                output[i]=(short)MathF.Round(Math.Clamp(scratch[i],-1f,1f)*32767);
        }finally{ArrayPool<float>.Shared.Return(scratch);}
    }

    internal void Finish(int volume)
    {
        if(frames==0)throw new InvalidDataException("Apple returned an empty recording.");
        var samples=MemoryMarshal.Cast<byte,short>(bytes.AsSpan(Header,frames*2));
        int end=samples.Length;
        while(end>0&&samples[end-1]==0)end--;
        if(end==0)throw new InvalidDataException("Apple returned no audible speech.");
        frames=Math.Min(frames,end+sampleRate/20);
        SpeechGain.Apply(samples[..frames],volume,sampleRate);

        void Word(int offset,int value)=>BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset),value);
        Word(0,0x46464952);Word(4,Length-8);Word(8,0x45564157); // RIFF, size, WAVE
        Word(12,0x20746d66);Word(16,16);Word(20,0x00010001); // fmt, PCM, mono
        Word(24,sampleRate);Word(28,sampleRate*2);Word(32,0x00100002); // 2-byte blocks, 16 bits
        Word(36,0x61746164);Word(40,frames*2); // data
    }

    public void Dispose()
    {
        if(bytes.Length>0)ArrayPool<byte>.Shared.Return(bytes);
        bytes=Array.Empty<byte>();
    }
}
