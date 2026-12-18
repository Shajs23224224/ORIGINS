namespace Origins.Core;

internal sealed class LunarCalendar(string path)
{
    public long Nights { get; private set; }
    public void Load()
    {
        Nights=0;
        if(!File.Exists(path)) return;
        if(!long.TryParse(File.ReadAllText(path),out long value)||value<0)
            throw new InvalidDataException("Invalid lunar calendar.");
        Nights=value;
    }
    public LunarEvent Advance(bool hardmode,bool pumpkinUnlocked,bool frostUnlocked)
    {
        long next=checked(Nights+1);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+".tmp";
        using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
        {
            var bytes=System.Text.Encoding.UTF8.GetBytes(next.ToString(System.Globalization.CultureInfo.InvariantCulture));
            stream.Write(bytes);
            stream.Flush(true);
        }
        File.Move(temp,path,true);
        Nights=next;
        return LunarHeritage.Scheduled(next,hardmode,pumpkinUnlocked,frostUnlocked);
    }
}
