using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace NovaLauncher;

public enum Tone { Move, Choose, Back, Edge, Play }

// Os sons do Nova, criados por conta no primeiro uso: nenhum arquivo, nenhuma espera na interface.
public static unsafe class Sound
{
    const int Rate = 48000;
    static readonly double[] Volumes = [0, 0.35, 0.65, 1];
    static readonly BlockingCollection<(Tone Tone, int Level)> Asked = new(4);
    static bool _started;

    public static void Play(Tone t)
    {
        int level = Math.Clamp(Store.All.Look.Sound, 0, 3);
        if (level == 0) return;
        if (!_started) { _started = true; new Thread(Loop) { IsBackground = true, Name = "som" }.Start(); }
        Asked.TryAdd((t, level)); // se estiver atrasado, melhor pular do que tocar fora de hora
    }

    // Graves, curtos e sem ataque seco. O de abrir cresce junto com o eclipse.
    public static short[] Make(Tone t, double volume)
    {
        (double Hz, double Gain)[] parts; double secs, rise, fall, bend = 0, gain;
        switch (t)
        {
            case Tone.Move: (parts, secs, rise, fall, bend, gain) = ([(330, 1), (660, 0.18)], 0.09, 0.004, 0.020, -0.10, 0.20); break;
            case Tone.Choose: (parts, secs, rise, fall, gain) = ([(294, 1), (440, 0.7), (588, 0.15)], 0.24, 0.006, 0.055, 0.20); break;
            case Tone.Back: (parts, secs, rise, fall, bend, gain) = ([(262, 1), (392, 0.3)], 0.20, 0.006, 0.045, -0.22, 0.21); break;
            case Tone.Edge: (parts, secs, rise, fall, gain) = ([(110, 1), (165, 0.4)], 0.13, 0.004, 0.030, 0.30); break;
            default: (parts, secs, rise, fall, gain) = ([(98, 1), (147, 0.8), (196.6, 0.6), (293.2, 0.35), (440.8, 0.12)], 1.9, 0.42, 0.40, 0.17); break;
        }
        var o = new short[(int)(secs * Rate)];
        double total = parts.Sum(p => p.Gain);
        var phase = new double[parts.Length];
        for (int i = 0; i < o.Length; i++)
        {
            double at = i / (double)Rate, v = 0;
            double up = Math.Min(1, at / rise), envelope = up * up * (3 - 2 * up) * Math.Exp(-Math.Max(0, at - rise) / fall) * Math.Min(1, (secs - at) / 0.01);
            for (int k = 0; k < parts.Length; k++)
            {
                phase[k] += 2 * Math.PI * parts[k].Hz * (1 + bend * at / secs) / Rate;
                v += Math.Sin(phase[k]) * parts[k].Gain;
            }
            o[i] = (short)(v / total * envelope * gain * volume * 32767);
        }
        return o;
    }

    static void Loop()
    {
        const int voices = 4;
        var line = new IntPtr[voices];
        var head = (Header*)NativeMemory.AllocZeroed(voices, (nuint)sizeof(Header));
        var made = new Dictionary<(Tone, int), (IntPtr Data, int Bytes)>();
        int next = 0;
        var format = new Format { Tag = 1, Channels = 1, Rate = Rate, Bytes = Rate * 2, Align = 2, Bits = 16 };
        while (true)
        {
            // Sem uso por um tempo: solta a placa de som.
            if (!Asked.TryTake(out var ask, 8000))
            {
                for (int i = 0; i < voices; i++) if (line[i] != 0) Drop(i);
                ask = Asked.Take();
            }
            if (!made.TryGetValue(ask, out var wave))
            {
                short[] s = Make(ask.Tone, Volumes[ask.Level]);
                wave = ((IntPtr)NativeMemory.Alloc((nuint)s.Length * 2), s.Length * 2);
                Marshal.Copy(s, 0, wave.Data, s.Length);
                made[ask] = wave;
            }
            int v = next; next = (next + 1) % voices;
            if (line[v] != 0 && waveOutReset(line[v]) != 0) Drop(v); // a saída mudou ou foi desligada
            if (line[v] == 0 && waveOutOpen(out line[v], uint.MaxValue, in format, 0, 0, 0) != 0) { line[v] = 0; continue; }
            if ((head[v].Flags & 2) != 0) waveOutUnprepareHeader(line[v], &head[v], (uint)sizeof(Header));
            head[v] = new Header { Data = wave.Data, Length = (uint)wave.Bytes };
            waveOutPrepareHeader(line[v], &head[v], (uint)sizeof(Header));
            if (waveOutWrite(line[v], &head[v], (uint)sizeof(Header)) != 0) Drop(v);
        }
        void Drop(int i)
        {
            waveOutReset(line[i]);
            if ((head[i].Flags & 2) != 0) waveOutUnprepareHeader(line[i], &head[i], (uint)sizeof(Header));
            waveOutClose(line[i]);
            head[i] = default; line[i] = 0;
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)] internal struct Format { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Align, Bits, Extra; }
    [StructLayout(LayoutKind.Sequential)] internal struct Header { public IntPtr Data; public uint Length, Recorded; public IntPtr User; public uint Flags, Loops; public IntPtr Next, Reserved; }
    [DllImport("winmm.dll")] internal static extern int waveOutOpen(out IntPtr h, uint device, in Format f, IntPtr callback, IntPtr instance, uint flags);
    [DllImport("winmm.dll")] internal static extern int waveOutPrepareHeader(IntPtr h, Header* w, uint size);
    [DllImport("winmm.dll")] internal static extern int waveOutUnprepareHeader(IntPtr h, Header* w, uint size);
    [DllImport("winmm.dll")] internal static extern int waveOutWrite(IntPtr h, Header* w, uint size);
    [DllImport("winmm.dll")] internal static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] internal static extern int waveOutClose(IntPtr h);
}
