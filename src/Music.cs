using System.IO.Compression;
using System.Runtime.InteropServices;

namespace NovaLauncher;

// "Eclipse", a música ambiente do Nova. Vai dentro do programa e toca em círculo, sem emenda.
public static unsafe class Music
{
    const int Rate = 24000, Frames = Rate / 10, Buffers = 4;
    static readonly float[] Volumes = [0, 0.16f, 0.34f, 0.7f];
    static readonly AutoResetEvent Wake = new(false);
    static volatile float _want;
    static bool _started;
    static int _at; // onde parou: ao voltar, continua dali

    // Segundos já entregues à placa de som, para a prova.
    public static double At => _at / 2.0 / Rate;

    public static void Set(int level)
    {
        float to = Volumes[Math.Clamp(level, 0, 3)];
        if (to == _want) return;
        _want = to;
        if (!_started) { _started = true; new Thread(Loop) { IsBackground = true, Name = "musica" }.Start(); }
        Wake.Set();
    }

    // Guardada como meio e diferença entre os lados, em variações: compacta bem e volta idêntica.
    public static short[] Unpack()
    {
        using var s = typeof(Music).Assembly.GetManifestResourceStream("eclipse")!;
        using var z = new ZLibStream(s, CompressionMode.Decompress);
        using var all = new MemoryStream(9_300_000);
        z.CopyTo(all);
        var d = all.GetBuffer().AsSpan(0, (int)all.Length);
        int n = d.Length / 4;
        var o = new short[n * 2];
        int m = 0, mv = 0, e = 0, ev = 0;
        for (int i = 0; i < n; i++)
        {
            mv += (short)(d[i] | d[n + i] << 8); m += mv;
            ev += (short)(d[2 * n + i] | d[3 * n + i] << 8); e += ev;
            int r = m - (e >> 1);
            o[i * 2] = (short)(r + e); o[i * 2 + 1] = (short)r;
        }
        return o;
    }

    static void Loop()
    {
        var head = (Sound.Header*)NativeMemory.AllocZeroed(Buffers, (nuint)sizeof(Sound.Header));
        var data = (short*)NativeMemory.AllocZeroed(Buffers * Frames * 2, 2);
        using var free = new AutoResetEvent(false);
        var format = new Sound.Format { Tag = 1, Channels = 2, Rate = Rate, Bytes = Rate * 4, Align = 4, Bits = 16 };
        while (true)
        {
            while (_want == 0) Wake.WaitOne();
            if (Sound.waveOutOpen(out IntPtr line, uint.MaxValue, in format, free.SafeWaitHandle.DangerousGetHandle(), 0, 0x50000) != 0) { Thread.Sleep(3000); continue; }
            short[] song = Unpack();
            float now = 0;
            bool ok = true;
            for (int b = 0; b < Buffers; b++)
            {
                head[b] = new Sound.Header { Data = (IntPtr)(data + b * Frames * 2), Length = Frames * 4 };
                Sound.waveOutPrepareHeader(line, &head[b], (uint)sizeof(Sound.Header));
                head[b].Flags |= 1;
            }
            int silent = 0;
            while (ok && silent < Buffers)
            {
                for (int b = 0; b < Buffers && ok; b++)
                {
                    if ((head[b].Flags & 1) == 0) continue;
                    short* o = data + b * Frames * 2;
                    float want = _want;
                    // Entra em uns 3 segundos e sai em menos de 1.
                    float up = 0.7f / (Rate * 3f), down = Math.Max(now, 0.05f) / (Rate * 0.25f);
                    for (int i = 0; i < Frames; i++)
                    {
                        now = now < want ? Math.Min(want, now + up) : now > want ? Math.Max(want, now - down) : now;
                        o[i * 2] = (short)(song[_at] * now); o[i * 2 + 1] = (short)(song[_at + 1] * now);
                        if ((_at += 2) >= song.Length) _at = 0;
                    }
                    silent = now == 0 && want == 0 ? silent + 1 : 0;
                    head[b].Flags &= ~1u;
                    ok = Sound.waveOutWrite(line, &head[b], (uint)sizeof(Sound.Header)) == 0;
                }
                if (ok) ok = free.WaitOne(3000); // sem resposta: a saída de som sumiu
            }
            Sound.waveOutReset(line);
            for (int b = 0; b < Buffers; b++) Sound.waveOutUnprepareHeader(line, &head[b], (uint)sizeof(Sound.Header));
            Sound.waveOutClose(line);
            if (!ok) Thread.Sleep(2000);
        }
    }
}
