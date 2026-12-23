namespace Origins.Core;

internal static class AlienReturn
{
    // Offsets in pixels, sampled every half tile. Include tile-aligned feet
    // for low ceilings even when death occurred partway through a tile.
    public static IEnumerable<(float X,float Y)> Nearby(float x,float y,int width,int height)
    {
        var points=new HashSet<(float X,float Y)>();
        void Add(float a,float b)
        {
            float dx=a-x,dy=b-y;
            if(dx*dx+dy*dy<=160*160)points.Add((a,b));
        }
        for(int i=-20;i<=20;i++)
        for(int j=-20;j<=20;j++)
        {
            Add(x+i*8,y+j*8);
            Add(MathF.Round((x+width/2f)/8)*8-width/2f+i*8,
                MathF.Round((y+height)/8)*8-height+j*8);
        }
        return points.OrderBy(p=>(p.X-x)*(p.X-x)+(p.Y-y)*(p.Y-y)).ThenBy(p=>p.Y).ThenBy(p=>p.X);
    }
}
