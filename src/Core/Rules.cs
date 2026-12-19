using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace Origins.Core;

internal sealed record Blood(int Initial, int Capacity, int DecayOnlineSeconds, int NormalKill, int BossKill);
internal sealed record Leech(int BaseBps, int CriticalBps, int CriticalAtOrBelowPercent, int CapRollingSecond, bool Pvp);
internal sealed record Night(int Heal, int PeriodSeconds);
internal sealed record Frenzy(int Cost, int BonusBps, int DurationSeconds, int CooldownSeconds);
internal sealed record Stage(string Id, long Xp, int? BaseBps = null);

internal sealed record Rules(int Version, string Mode, string Race, Blood Blood, Leech Drain,
    Night Night, Frenzy Frenzy, ImmutableArray<Stage> Stages)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        MaxDepth = 12
    };

    public static Rules Parse(string text)
    {
        using var json = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 12 });
        CheckKeys(json.RootElement);
        var rules = json.Deserialize<Rules>(Options) ?? throw new InvalidDataException("JSON vacío.");
        rules.Validate();
        return rules;
    }

    private static void CheckKeys(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var value in element.EnumerateArray()) CheckKeys(value);
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var prop in element.EnumerateObject())
            {
                Require(seen.Add(prop.Name), "clave JSON repetida");
                CheckKeys(prop.Value);
            }
        }
    }

    private static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidDataException($"Regla inválida ({detail}).");
    }

    private void Validate()
    {
        Require(Version == 1 && (Mode is "observe" or "active") && Race == "vampiro", "version, mode o race");
        Require(Blood.Capacity == 100 && Blood.DecayOnlineSeconds == 60,
                "el esquema actual admite capacidad 100 y minutos de 60 segundos");
        Require(Blood.Initial is >= 0 and <= 100 && Blood.NormalKill is >= 0 and <= 100 &&
                Blood.BossKill is >= 0 and <= 100, "blood");
        Require(Drain.BaseBps >= 0 && Drain.BaseBps <= Drain.CriticalBps &&
                Drain.CriticalBps <= 10000 && Drain.CriticalAtOrBelowPercent is >= 1 and <= 99 &&
                Drain.CapRollingSecond is > 0 and <= 1000 && !Drain.Pvp, "drain");
        Require(Night.Heal >= 0 && Night.Heal <= Drain.CapRollingSecond &&
                Night.PeriodSeconds is > 0 and <= 86400, "night");
        Require(Frenzy.DurationSeconds > 0 && Frenzy.CooldownSeconds >= Frenzy.DurationSeconds &&
                Frenzy.CooldownSeconds <= 86400 && Frenzy.Cost is >= 0 and <= 100 &&
                Frenzy.BonusBps >= 0 && Frenzy.BonusBps <= 10000 - Drain.CriticalBps, "frenzy");
        Require(!Stages.IsDefaultOrEmpty && Stages.Length <= 100, "stages");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        long previous = -1;
        foreach (var stage in Stages)
        {
            if (stage is null) throw new InvalidDataException("Etapa nula.");
            Require(Regex.IsMatch(stage.Id, @"\A[a-z][a-z0-9_]{0,31}\z") && ids.Add(stage.Id), "id de etapa");
            Require(stage.Xp > previous, "experiencia de etapas");
            Require(!stage.BaseBps.HasValue || (stage.BaseBps >= 0 && stage.BaseBps <= Drain.CriticalBps),
                    "tasa de etapa");
            previous = stage.Xp;
        }
        Require(Stages[0].Id == "inicial" && Stages[0].Xp == 0 && Stages[0].BaseBps is null, "etapa inicial");
    }
}

internal static class Resource
{
    public static string Read(string file)
    {
        using var stream = typeof(Resource).Assembly.GetManifestResourceStream("Origins." + file)
                           ?? throw new InvalidOperationException($"Falta el recurso incorporado {file}.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}

internal static class ConfigFile
{
    public const string FileName = "vampiro.json";
    public static Rules SetMode(string folder,string mode)
    {
        if(mode is not ("active" or "observe")) throw new InvalidDataException("Modo inválido.");
        string path=Path.Combine(folder,FileName);
        string original=ReadText(path);
        var current=Rules.Parse(original);
        if(current.Mode==mode) return current;
        var root=System.Text.Json.Nodes.JsonNode.Parse(original)!.AsObject();
        root["mode"]=mode;
        string updated=root.ToJsonString(new JsonSerializerOptions { WriteIndented=true });
        var next=Rules.Parse(updated);
        if(Encoding.UTF8.GetByteCount(updated)>65536) throw new InvalidDataException("Configuración demasiado grande.");
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,updated,new UTF8Encoding(false));
            if(ReadText(path)!=original) throw new IOException("La configuración cambió.");
            File.Move(temp,path,true);
        }
        finally { File.Delete(temp); }
        return next;
    }

    public static Rules Open(string folder, bool firstRun)
    {
        var path = Path.Combine(folder, FileName);
        if (firstRun && !File.Exists(path))
        {
            var template = Resource.Read(FileName);
            _ = Rules.Parse(template);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, template, new UTF8Encoding(false));
                File.Move(temp, path, false);
            }
            finally { File.Delete(temp); }
        }

        return Rules.Parse(ReadText(path));
    }

    private static string ReadText(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length is < 2 or > 65536) throw new InvalidDataException("Tamaño JSON fuera de rango.");
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        return reader.ReadToEnd();
    }
}
