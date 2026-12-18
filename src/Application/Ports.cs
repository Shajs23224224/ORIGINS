using System.Collections.Immutable;

namespace Origins.Application;

public readonly record struct Session(long AccountId, long Generation);
public readonly record struct ValidHit(Session Source, long Sequence, int EffectiveDamage, long MonotonicMs);
public enum Outcome { Rejected, Submitted, Confirmed, Unknown }
public interface IHealthGateway
{
    Outcome TryHeal(Session player, int amount, long requestId);
}

// Solo valores inmutables cruzan la frontera entre el juego y el escritor SQLite.
internal readonly record struct Account(long Id, string Registered);
internal readonly record struct Visit(Account Owner, Guid Key);
internal readonly record struct ClockSample(long Connected, long Alive, long Utc, long BloodAlive = 0);
internal readonly record struct Skill(int Rank, long ReadyUtc);

internal readonly record struct EvolutionProgress(int Branch=0,int Kills=0,int Elites=0,int Bosses=0,int Minibosses=0,int Missions=0,long AbsorbedHp=0,int BloodMoons=0,long LunarNights=0,int GeneticQuality=1);

internal sealed record Progress(
    string Race, string Stage, long Xp, int Level, int FreePoints, int Blood, int Determination,
    ImmutableSortedDictionary<string,int> Attributes,
    ImmutableSortedDictionary<string,Skill> Abilities, EvolutionProgress Evolution=default);

internal sealed record Profile(
    long AccountId, long Revision, Progress State, long CreatedUtc, long SeenUtc,
    long Visits, long Connected, long Alive, long InVisit, long AliveInVisit, long BloodClockMs = 0, long BloodInVisit = 0);

internal sealed record Change(Guid OperationId, string Kind, long ExpectedRevision, Progress Next);
internal enum Commit { Saved, Duplicate, Conflict }
internal sealed record Receipt(Commit Result, Profile Current);

// Estas llamadas son síncronas solamente en el hilo dedicado. Ningún TSPlayer llega a este puerto.
internal interface IStore : IDisposable
{
    Profile Checkpoint(Visit visit, ClockSample sample, bool opening);
    Receipt Apply(Visit visit, Change change, long utc);
}
