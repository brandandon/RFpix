// ProcessLoopback.cs - one program's sound on Windows (PcSound.cs): Windows' per-program loopback, Windows 10 build
// 20348 or newer. NAudio doesn't wrap it, so this asks Windows directly: ActivateAudioInterfaceAsync on the
// "process loopback" device, with the program's process number, then waits for Windows to answer. What comes back is
// an ordinary Windows sound client, used like any other (NAudio's AudioClient), except that it has no format of its
// own: RFpix asks for 48 kHz, 16-bit, stereo, and Windows converts to that.
// (As Microsoft's own sample, "Application loopback audio capture": the program's whole process tree, since a
// browser plays its sound from a helper process.)

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NAudio.CoreAudioApi;

namespace RFpix.Audio.Wasapi;

[SupportedOSPlatform("windows")]
internal static class ProcessLoopback
{
    private const string Device = @"VAD\Process_Loopback";
    private const int ActivationTypeProcessLoopback = 1;   // AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK
    private const int IncludeProcessTree = 0;              // PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE
    private const ushort VtBlob = 65;

    /// <summary>A Windows sound client for one process's sound (and its children's). Throws if Windows refuses.</summary>
    public static AudioClient Activate(int processId)
    {
        // AUDIOCLIENT_ACTIVATION_PARAMS: the type, then AUDIOCLIENT_PROCESS_LOOPBACK_PARAMS (process, mode).
        IntPtr parameters = Marshal.AllocHGlobal(12);
        try
        {
            Marshal.WriteInt32(parameters, 0, ActivationTypeProcessLoopback);
            Marshal.WriteInt32(parameters, 4, processId);
            Marshal.WriteInt32(parameters, 8, IncludeProcessTree);
            var blob = new BlobPropVariant { Vt = VtBlob, Size = 12, Data = parameters };
            var done = new Completion();
            ActivateAudioInterfaceAsync(Device, typeof(NAudio.CoreAudioApi.Interfaces.IAudioClient).GUID, ref blob, done, out var operation);
            if (!done.Finished.Wait(TimeSpan.FromSeconds(5)))
                throw new AudioException("Windows didn't answer when asked for the program's sound.");
            operation.GetActivateResult(out int result, out object client);
            Marshal.ThrowExceptionForHR(result);
            return new AudioClient((NAudio.CoreAudioApi.Interfaces.IAudioClient)client);
        }
        finally
        {
            Marshal.FreeHGlobal(parameters);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BlobPropVariant   // a PROPVARIANT holding a BLOB
    {
        public ushort Vt;
        public ushort Reserved1, Reserved2, Reserved3;
        public uint Size;
        public IntPtr Data;
    }

    [DllImport("Mmdevapi.dll", ExactSpelling = true, PreserveSig = false)]
    private static extern void ActivateAudioInterfaceAsync(
        [MarshalAs(UnmanagedType.LPWStr)] string deviceInterfacePath,
        [MarshalAs(UnmanagedType.LPStruct)] Guid riid,
        ref BlobPropVariant activationParams,
        IActivateAudioInterfaceCompletionHandler completionHandler,
        out IActivateAudioInterfaceAsyncOperation activationOperation);

    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivateAudioInterfaceCompletionHandler
    {
        void ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation);
    }

    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivateAudioInterfaceAsyncOperation
    {
        void GetActivateResult(out int activateResult, [MarshalAs(UnmanagedType.IUnknown)] out object activatedInterface);
    }

    // Windows calls back from its own thread, so the handler says it can be called from any (IAgileObject).
    [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAgileObject { }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class Completion : IActivateAudioInterfaceCompletionHandler, IAgileObject
    {
        public readonly ManualResetEventSlim Finished = new(false);
        public void ActivateCompleted(IActivateAudioInterfaceAsyncOperation activateOperation) => Finished.Set();
    }
}
