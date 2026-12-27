using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace NovaLauncher;

// Jogos já instalados que estão na biblioteca do Hydra. Só lê, e só os registros de jogos: o mesmo arquivo guarda o login dele.
public class Hydra : StoreSource
{
    public override string Key => "hydra";
    public override string Name => "Biblioteca externa";

    protected override IEnumerable<Game> Find()
    {
        return Each(Records("!games!"), p =>
        {
            using var doc = JsonDocument.Parse(p.Value);
            JsonElement j = doc.RootElement;
            string? S(string n) => j.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            if (j.TryGetProperty("isDeleted", out var gone) && gone.ValueKind == JsonValueKind.True) return null;
            // Os que estão na pasta da Steam já aparecem por ela.
            if (S("executablePath") is not { } exe || !File.Exists(exe) || Folder(Path.GetDirectoryName(exe)) is not { } folder) return null;
            Game g = Make(p.Key["!games!".Length..], S("title") ?? Path.GetFileNameWithoutExtension(exe), folder);
            g.Launch = exe;
            g.Args = S("launchOptions") ?? "";
            if (S("shop") == "steam" && int.TryParse(S("objectId"), out int id)) g.SteamId = id;
            if (j.TryGetProperty("playTimeInMilliseconds", out var ms) && ms.ValueKind == JsonValueKind.Number) g.Minutes = (int)(ms.GetDouble() / 60_000);
            if (DateTimeOffset.TryParse(S("lastTimePlayed"), System.Globalization.CultureInfo.InvariantCulture, out var last)) g.LastPlayed = last.ToUnixTimeSeconds();
            return g;
        });
    }
    protected override void Open(Game g) => Exe(g.Launch!, g.Args);

    static Dictionary<string, byte[]> Records(params string[] prefixes)
    {
        string data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string? db = new[] { "hydralauncher-native", "hydralauncher" }.Select(d => Path.Combine(data, d, "hydra-db")).FirstOrDefault(Directory.Exists);
        return db == null ? [] : LevelDb.Read(db, prefixes);
    }

    // Recompilações que ele instalou: a pasta, e o nome e as imagens do jogo a que ela pertence.
    public static List<(string Folder, string? Title, string? Cover, string? Hero)> Recomps()
    {
        var all = new List<(string, string?, string?, string?)>();
        var records = Records("!recompilationInstalls!", "!games!launchbox:");
        foreach (var (key, value) in records.Where(p => p.Key.StartsWith("!recomp")))
        {
            string slug = key[(key.LastIndexOf('!') + 1)..];
            string? folder = null, title = null, cover = null, hero = null;
            try { using var d = JsonDocument.Parse(value); folder = d.RootElement.ValueKind == JsonValueKind.String ? d.RootElement.GetString() : null; } catch (JsonException) { }
            if (folder == null || !Directory.Exists(folder)) continue;
            foreach (byte[] g in records.Where(p => p.Key.StartsWith("!games!")).Select(p => p.Value))
            {
                using var d = JsonDocument.Parse(g);
                JsonElement j = d.RootElement;
                string? S(string n) => j.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                if (!j.TryGetProperty("discs", out var discs) || discs.ValueKind != JsonValueKind.Array
                    || !discs.EnumerateArray().Any(x => x.TryGetProperty("recompilationSlug", out var s) && s.GetString() == slug)) continue;
                (title, cover, hero) = (S("title"), S("iconUrl"), S("libraryHeroImageUrl"));
            }
            all.Add((folder, title, cover, hero));
        }
        return all;
    }
}

// Leitura de um banco LevelDB sem abri-lo de fato: não trava nem altera nada, mesmo com o dono aberto.
static class LevelDb
{
    public static Dictionary<string, byte[]> Read(string dir, string[] prefixes)
    {
        byte[][] want = [.. prefixes.Select(Encoding.UTF8.GetBytes)];
        var all = new Dictionary<string, (ulong Seq, byte[]? Value)>();
        void Put(ReadOnlySpan<byte> key, ulong seq, bool alive, ReadOnlySpan<byte> value)
        {
            bool ours = false;
            foreach (byte[] w in want) ours |= key.StartsWith(w);
            if (!ours) return;
            string k = Encoding.UTF8.GetString(key);
            if (!all.TryGetValue(k, out var had) || had.Seq <= seq) all[k] = (seq, alive ? value.ToArray() : null);
        }
        foreach (string f in Directory.GetFiles(dir))
            try
            {
                string ext = Path.GetExtension(f);
                if (ext is ".ldb" or ".sst") Table(Bytes(f), Put); else if (ext == ".log") Log(Bytes(f), Put);
            }
            // O dono pode apagar ou reescrever um arquivo no meio da leitura.
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException) { Store.Log("LevelDB " + Path.GetFileName(f), e); }
        return all.Where(p => p.Value.Value != null).ToDictionary(p => p.Key, p => p.Value.Value!);
    }

    delegate void Add(ReadOnlySpan<byte> key, ulong seq, bool alive, ReadOnlySpan<byte> value);

    static byte[] Bytes(string f)
    {
        using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var b = new byte[s.Length];
        int n = s.ReadAtLeast(b, b.Length, false);
        return n == b.Length ? b : b[..n];
    }

    static int Int(ReadOnlySpan<byte> b, ref int p)
    {
        int r = 0;
        for (int s = 0; ; s += 7) { byte c = b[p++]; r |= (c & 127) << s; if (c < 128) return r; if (s > 28) throw new InvalidDataException("número inválido"); }
    }

    static void Table(byte[] d, Add add)
    {
        if (d.Length < 48 || BinaryPrimitives.ReadUInt64LittleEndian(d.AsSpan(d.Length - 8)) != 0xdb4775248b80fb57) return;
        int p = d.Length - 48;
        Int(d, ref p); Int(d, ref p);
        int at = Int(d, ref p), size = Int(d, ref p);
        Block(d, at, size, (_, h) => { int q = 0, a = Int(h, ref q), n = Int(h, ref q); Block(d, a, n, (k, v) => { if (k.Length >= 8) { ulong t = BinaryPrimitives.ReadUInt64LittleEndian(k[^8..]); add(k[..^8], t >> 8, (t & 255) == 1, v); } }); });
    }

    delegate void Pair(ReadOnlySpan<byte> key, ReadOnlySpan<byte> value);
    static void Block(byte[] d, int at, int size, Pair each)
    {
        byte kind = d[at + size];
        if (kind > 1) throw new InvalidDataException("compressão desconhecida: " + kind);
        ReadOnlySpan<byte> b = kind == 1 ? Snappy(d.AsSpan(at, size)) : d.AsSpan(at, size);
        int end = b.Length - 4 - 4 * BinaryPrimitives.ReadInt32LittleEndian(b[^4..]);
        byte[] key = new byte[256];
        for (int p = 0; p < end;)
        {
            int same = Int(b, ref p), more = Int(b, ref p), n = Int(b, ref p);
            if (same + more > key.Length) Array.Resize(ref key, (same + more) * 2);
            b.Slice(p, more).CopyTo(key.AsSpan(same));
            p += more;
            each(key.AsSpan(0, same + more), b.Slice(p, n));
            p += n;
        }
    }

    static byte[] Snappy(ReadOnlySpan<byte> b)
    {
        int p = 0, o = 0;
        var to = new byte[Int(b, ref p)];
        while (p < b.Length)
        {
            int t = b[p++], n, back;
            if ((t & 3) == 0)
            {
                n = t >> 2;
                if (n >= 60) { int x = n - 59; n = 0; for (int i = 0; i < x; i++) n |= b[p++] << (8 * i); }
                b.Slice(p, ++n).CopyTo(to.AsSpan(o));
                p += n; o += n;
                continue;
            }
            if ((t & 3) == 1) { n = ((t >> 2) & 7) + 4; back = (t >> 5) << 8 | b[p++]; }
            else if ((t & 3) == 2) { n = (t >> 2) + 1; back = b[p] | b[p + 1] << 8; p += 2; }
            else { n = (t >> 2) + 1; back = BinaryPrimitives.ReadInt32LittleEndian(b[p..]); p += 4; }
            if (back <= 0 || back > o) throw new InvalidDataException("bloco danificado");
            for (; n > 0; n--, o++) to[o] = to[o - back];
        }
        return to;
    }

    // O que ainda não foi para as tabelas: gravações em sequência, em pedaços dentro de blocos de 32 KB.
    static void Log(byte[] d, Add add)
    {
        var whole = new List<byte>();
        for (int p = 0; p + 7 <= d.Length;)
        {
            int left = 32768 - p % 32768;
            if (left < 7) { p += left; continue; }
            int n = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(p + 4)), kind = d[p + 6];
            p += 7;
            if (kind == 0 || p + n > d.Length) break;
            if (kind is 1 or 2) whole.Clear();
            whole.AddRange(d.AsSpan(p, n));
            p += n;
            if (kind is not (1 or 4) || whole.Count < 12) continue;
            byte[] r = [.. whole];
            ulong seq = BinaryPrimitives.ReadUInt64LittleEndian(r);
            int count = BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(8)), q = 12;
            for (int i = 0; i < count; i++)
            {
                bool alive = r[q++] == 1;
                int kn = Int(r, ref q), k = q; q += kn;
                int vn = alive ? Int(r, ref q) : 0, v = q; q += vn;
                add(r.AsSpan(k, kn), seq + (ulong)i, alive, r.AsSpan(v, vn));
            }
        }
    }
}
