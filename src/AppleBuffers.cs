using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using static DewWords.AppleAudio;

namespace DewWords;

// Apple's block ABI passes a block pointer and an AVAudioBuffer. Copy a
// capture-free block to the heap, so Apple can retain it past cancellation.
// The pointer identifies the job. A late callback cannot touch a retired wave.
internal sealed class AppleBuffers
{
    private const string SystemLib="/usr/lib/libSystem.B.dylib";
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Receiver(nint block,nint buffer);
    [StructLayout(LayoutKind.Sequential)]
    private struct Block
    {
        internal nint Isa;
        internal int Flags,Reserved;
        internal nint Invoke,Descriptor;
    }
    [DllImport(SystemLib,EntryPoint="_Block_copy")] private static extern nint Copy(ref Block block);
    [DllImport(SystemLib,EntryPoint="_Block_release")] private static extern void ReleaseBlock(nint block);

    private static readonly Dictionary<nint,AppleBuffers> active=new();
    private static readonly Receiver receive=Receive;
    private static readonly nint[] descriptor=GC.AllocateArray<nint>(2,pinned:true);
    private static readonly Block template;
    private static readonly nint pcmClass,length,format,sampleRate,stride,floatData,shortData;
    static AppleBuffers()
    {
        if(IntPtr.Size!=8)throw new PlatformNotSupportedException("Apple speech requires 64-bit macOS.");
        pcmClass=Class("AVAudioPCMBuffer");
        length=Sel("frameLength");format=Sel("format");sampleRate=Sel("sampleRate");
        stride=Sel("stride");floatData=Sel("floatChannelData");shortData=Sel("int16ChannelData");
        descriptor[1]=Marshal.SizeOf<Block>();
        template=new Block{
            Isa=NativeLibrary.GetExport(NativeLibrary.Load(SystemLib),"_NSConcreteStackBlock"),
            Invoke=Marshal.GetFunctionPointerForDelegate(receive),
            Descriptor=Marshal.UnsafeAddrOfPinnedArrayElement(descriptor,0)
        };
    }

    private readonly MacWave wave;
    private readonly ManualResetEventSlim done;
    private Exception? failure;

    private AppleBuffers(MacWave wave,ManualResetEventSlim done){this.wave=wave;this.done=done;}

    internal static bool Render(nint synth,nint utterance,MacWave wave,Func<bool> cancelled)
    {
        nint write=Sel("writeUtterance:toBufferCallback:");
        if(!Responds(synth,write))throw new PlatformNotSupportedException("Apple speech buffers are unavailable.");
        using var done=new ManualResetEventSlim();
        var job=new AppleBuffers(wave,done);
        var literal=template;
        nint block=Copy(ref literal);
        if(block==0)throw new InvalidOperationException("Cannot create audio callback.");
        try{
            lock(active)active.Add(block,job);
            Write(synth,write,utterance,block);
            long deadline=Environment.TickCount64+15000;
            while(!done.Wait(15)){
                if(cancelled())return false;
                if(Environment.TickCount64>=deadline)throw new TimeoutException("Apple speech synthesis timed out.");
            }
            if(job.failure!=null)throw new InvalidDataException("Apple speech buffer failed.",job.failure);
            return !cancelled();
        }finally{
            lock(active)active.Remove(block);
            try{
                if(!done.IsSet||job.failure!=null)Flag(synth,Sel("stopSpeakingAtBoundary:"),0);
            }finally{ReleaseBlock(block);}
        }
    }

    private static void Receive(nint block,nint buffer)
    {
        lock(active){
            if(!active.TryGetValue(block,out var job)||job.done.IsSet)return;
            // No managed exception may unwind through Apple's callback.
            try{
                if(!Flag(buffer,Sel("isKindOfClass:"),pcmClass))throw new InvalidDataException("Expected PCM speech.");
                int frames=checked((int)Count(buffer,length));
                if(frames==0){job.done.Set();return;}
                if(Send(buffer,stride)!=1)throw new InvalidDataException("Interleaved speech audio is unsupported.");
                int rate=checked((int)Number(Send(buffer,format),sampleRate));
                nint channels=Send(buffer,floatData);
                bool floats=channels!=0;
                if(!floats)channels=Send(buffer,shortData);
                if(channels==0)throw new InvalidDataException("Unsupported Apple audio format.");
                nint data=Marshal.ReadIntPtr(channels);
                // Some voices finish with a single silent sample instead of a zero-length buffer.
                if(frames==1&&data!=0&&job.wave.HasSamples&&(floats?Marshal.ReadInt32(data):Marshal.ReadInt16(data))==0){
                    job.done.Set();
                    return;
                }
                job.wave.Append(data,frames,rate,floats);
            }catch(Exception error){
                job.failure=error;
                job.done.Set();
            }
        }
    }
}
