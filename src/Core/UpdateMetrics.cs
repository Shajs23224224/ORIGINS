using System.Diagnostics;

namespace Origins.Core;

// Observational counters for the Origins update only, not the server's TPS.
internal sealed class UpdateMetrics
{
    private long _samples,_total,_peak,_over;
    public void Record(long ticks)
    {
        Interlocked.Add(ref _total,ticks);
        if(ticks>Stopwatch.Frequency/60) Interlocked.Increment(ref _over);
        long peak=Interlocked.Read(ref _peak);
        while(ticks>peak)
        {
            long previous=Interlocked.CompareExchange(ref _peak,ticks,peak);
            if(previous==peak) break;
            peak=previous;
        }
        Interlocked.Increment(ref _samples);
    }
    public (long Samples,double MeanMs,double PeakMs,long OverBudget) Snapshot()
    {
        long count=Interlocked.Read(ref _samples);
        double scale=1000d/Stopwatch.Frequency;
        return (count,count==0?0:Interlocked.Read(ref _total)*scale/count,
            Interlocked.Read(ref _peak)*scale,Interlocked.Read(ref _over));
    }
}
