using System.Runtime.InteropServices;
using MonKey.Spike.Speech;

namespace MonKey.Spike.Native;

/// <summary>
/// Uscita audio su Windows con waveOut (winmm): PCM 16 bit mono sul dispositivo predefinito.
/// waveOut suona i blocchi nell'ordine in cui arrivano; ogni blocco resta in memoria non gestita
/// finché Windows non lo segna come finito, poi si libera alla prima occasione.
/// </summary>
internal sealed partial class WaveOutPlayer : IAudioOutput
{
    private const uint WaveMapper = 0xFFFFFFFF;   // dispositivo predefinito
    private const uint CallbackNull = 0;
    private const uint WhdrDone = 0x00000001;
    private static readonly int HeaderSize = Marshal.SizeOf<WaveHdr>();
    private static readonly int FlagsOffset = (int)Marshal.OffsetOf<WaveHdr>(nameof(WaveHdr.dwFlags));

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct WaveFormatEx
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public nint lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public nint dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public nint lpNext;
        public nint reserved;
    }

    [LibraryImport("winmm.dll")]
    private static partial uint waveOutOpen(out nint handle, uint deviceId, in WaveFormatEx format,
        nint callback, nint instance, uint flags);

    [LibraryImport("winmm.dll")]
    private static partial uint waveOutPrepareHeader(nint handle, nint header, uint size);

    [LibraryImport("winmm.dll")]
    private static partial uint waveOutUnprepareHeader(nint handle, nint header, uint size);

    [LibraryImport("winmm.dll")]
    private static partial uint waveOutWrite(nint handle, nint header, uint size);

    [LibraryImport("winmm.dll")]
    private static partial uint waveOutReset(nint handle);

    [LibraryImport("winmm.dll")]
    private static partial uint waveOutClose(nint handle);

    private readonly Lock gate = new();
    private readonly List<nint> pending = new();   // intestazioni consegnate a waveOut, con i loro dati
    private nint device;
    private int deviceRate;

    public void Enqueue(float[] samples, int sampleRate)
    {
        if (samples.Length == 0) return;
        lock (gate)
        {
            Sweep();
            if (device == 0 || deviceRate != sampleRate)
            {
                CloseDevice();
                var format = new WaveFormatEx
                {
                    wFormatTag = 1,   // PCM
                    nChannels = 1,
                    nSamplesPerSec = (uint)sampleRate,
                    nAvgBytesPerSec = (uint)sampleRate * 2,
                    nBlockAlign = 2,
                    wBitsPerSample = 16,
                };
                if (waveOutOpen(out device, WaveMapper, format, 0, 0, CallbackNull) != 0)
                {
                    device = 0;
                    return;   // nessun dispositivo audio: la voce tace, la tastiera continua
                }
                deviceRate = sampleRate;
            }

            int bytes = samples.Length * 2;
            nint data = Marshal.AllocHGlobal(bytes);
            var pcm = new short[samples.Length];
            for (int i = 0; i < samples.Length; i++)
                pcm[i] = (short)Math.Clamp(samples[i] * 32767f, short.MinValue, short.MaxValue);
            Marshal.Copy(pcm, 0, data, pcm.Length);

            nint header = Marshal.AllocHGlobal(HeaderSize);
            Marshal.StructureToPtr(new WaveHdr { lpData = data, dwBufferLength = (uint)bytes }, header, false);
            if (waveOutPrepareHeader(device, header, (uint)HeaderSize) != 0)
            {
                Free(header);
                return;
            }
            pending.Add(header);
            waveOutWrite(device, header, (uint)HeaderSize);
        }
    }

    public void Stop()
    {
        lock (gate)
        {
            if (device != 0) waveOutReset(device);   // tutti i blocchi risultano finiti
            Sweep();
        }
    }

    public void Dispose()
    {
        lock (gate) CloseDevice();
    }

    private void CloseDevice()
    {
        if (device == 0) return;
        waveOutReset(device);
        Sweep();
        waveOutClose(device);
        device = 0;
    }

    /// <summary>Libera i blocchi già suonati (o interrotti).</summary>
    private void Sweep()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            nint header = pending[i];
            if ((Marshal.ReadInt32(header, FlagsOffset) & WhdrDone) == 0) continue;
            waveOutUnprepareHeader(device, header, (uint)HeaderSize);
            Free(header);
            pending.RemoveAt(i);
        }
    }

    private static void Free(nint header)
    {
        Marshal.FreeHGlobal(Marshal.ReadIntPtr(header));   // lpData è il primo campo
        Marshal.FreeHGlobal(header);
    }
}
