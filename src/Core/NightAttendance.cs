using Origins.Application;

namespace Origins.Core;

// Only sessions alive at dusk may earn a completed night. Slot and life epoch
// prevent a reconnect or death+respawn within one tick from rejoining the cohort.
internal sealed class NightAttendance
{
    private readonly Dictionary<int,(Session Token,long Epoch)> _members=[];
    public int Count => _members.Count;
    public void Clear() => _members.Clear();
    public void Add(int slot,Session token,long epoch) => _members.Add(slot,(token,epoch));
    public void Prune<T>(T context,Func<T,int,Session,long,bool> eligible)
    {
        // .NET 9 permits removal while enumerating Dictionary without invalidation.
        foreach(var pair in _members)
            if(!eligible(context,pair.Key,pair.Value.Token,pair.Value.Epoch)) _members.Remove(pair.Key);
    }
    public IEnumerable<Session> Completed()
    {
        foreach(var member in _members.Values) yield return member.Token;
    }
}
