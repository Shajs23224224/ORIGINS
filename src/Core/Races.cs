using Origins.Application;
namespace Origins.Core;
internal static class Races
{
    internal static readonly Dictionary<string,string> Public = new(StringComparer.OrdinalIgnoreCase) {
        ["humano"]="Determinación", ["vampiro"]="Sangre", ["demonio"]="Ira infernal", ["angel"]="Gracia divina", ["elfo"]="Esencia natural", ["no_muerto"]="Esencia necrótica", ["licantropo"]="Instinto bestial", ["draconido"]="Núcleo dracónico", ["enano"]="Tenacidad" };
    internal static bool Known(string code) => Public.ContainsKey(code) || code == "slime";
    internal static Change Choose(Profile profile, string code)
    {
        if(profile.State.Race != "sin_elegir" || !Known(code)) throw new InvalidOperationException("Elección inválida.");
        return new(Guid.NewGuid(), "race_select", profile.Revision, profile.State with { Race=code, Blood=code=="vampiro"?50:0 });
    }
}
