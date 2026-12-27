using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;

// 4 m tiles, 25 cm contacts. Only the moving 64 m window is uploaded.
// The CPU owns contact history, so no GPU readbacks are needed.
internal sealed class RidgeSurfaceState
{
    const int Size = 16, Width = 256;
    sealed class Tile
    {
        public readonly Color32[] pixels = new Color32[Size * Size];
        public float last, height, retention = 1, runoff;
        public readonly Vector2[] marks = new Vector2[Size*Size];
        public bool surveyed, covered;
    }
    readonly Dictionary<Vector2Int,Tile> tiles = new();
    readonly Texture2D window = new(Width,Width,TextureFormat.RGBA32,false,true)
        { wrapMode=TextureWrapMode.Clamp, name="Ridge surface history" };
    readonly Color32[] pixels = new Color32[Width*Width];
    readonly R33Drive driver;
    float next, snowMass = 1, thaw, gust, exposure=1;
    Vector2 wind;
    public float Exposure => exposure;
    public float Water {get; private set;}
    public float Blizzard {get; private set;}
    public float SnowRate {get; private set;}
    public float Temperature {get; private set;}
    public RidgeSurfaceState(R33Drive car) { driver=car; }

    static Vector2Int Key(Vector3 p) => new(FloorToInt(p.x*.25f),FloorToInt(p.z*.25f));
    static int Index(Vector3 p) => (FloorToInt(p.x*4)&15)+16*(FloorToInt(p.z*4)&15);
    Tile Get(Vector2Int key)
    {
        if(!tiles.TryGetValue(key,out var tile))
            tiles.Add(key,tile=new Tile {last=Time.time-.1f});
        return tile;
    }

    // Survey only the approaching strip. Downhill tiles receive some runoff,
    // while sheltered sections receive no direct precipitation.
    void Survey(Vector2Int key,float y)
    {
        var t=Get(key);
        if(t.surveyed) return;
        var center=new Vector3(key.x*4+2,y,key.y*4+2);
        int mask=~(1<<driver.gameObject.layer);
        if(!Physics.Raycast(center+Vector3.up*9,Vector3.down,out var hit,18,mask,QueryTriggerInteraction.Ignore)
            || hit.collider.name!="Road") return;
        t.surveyed=true;
        t.height=hit.point.y;
        t.covered=Physics.Raycast(hit.point+Vector3.up*.4f,Vector3.up,18,mask,QueryTriggerInteraction.Ignore);
        float slope=Vector3.ProjectOnPlane(hit.normal,Vector3.up).magnitude;
        t.retention=1-Clamp01(slope*4)*.65f;
    }
    static readonly Vector2Int[] Neighbours={Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
    void UpdateTile(Tile tile,Vector2Int key)
    {
        float dt=Time.time-tile.last;
        if(dt<.045f) return;
        tile.last=Time.time;
        float drain=0;
        if(tile.surveyed && Water>.001f)
        {
            Tile receiver=null;
            float lowest=tile.height;
            foreach(var offset in Neighbours)
                if(tiles.TryGetValue(key+offset,out var n)&&n.surveyed&&n.height<lowest)
                    {receiver=n; lowest=n.height;}
            if(receiver!=null)
            {
                drain=Min(.45f,(tile.height-lowest)*1.4f)*Water;
                receiver.runoff=Min(.35f,receiver.runoff+drain*Min(dt,.2f));
            }
        }
        tile.runoff*=Exp(-dt*.95f);
        byte storage=(byte)(255*Clamp01(.85f*tile.retention+tile.runoff-drain*.4f));
        byte open=tile.covered?(byte)0:(byte)255;
        float refill=Exp(-dt*(.055f+SnowRate*.03f+Water*.27f));
        float fillSnow=Exp(-dt*(.002f+SnowRate*.033f+thaw*.06f));
        for(int i=0;i<tile.pixels.Length;i++)
        {
            ref var mark=ref tile.marks[i];
            mark.x*=refill;
            mark.y*=fillSnow;
            tile.pixels[i]=new Color32((byte)mark.x,(byte)mark.y,storage,open);
        }
    }

    public void Tick(float rain,float sunlight,float snowfall,bool blizzard)
    {
        var p=driver.rb.position;
        float dt=Time.deltaTime;
        gust=.5f+.5f*Sin(Time.time*.47f+Sin(Time.time*.21f));
        Temperature=2.1f+(155-p.y)*.081f+sunlight*1.4f;
        SnowRate=Clamp01(snowfall);
        Blizzard=blizzard ? .72f+.28f*gust : SnowRate*SmoothStep(0,1,InverseLerp(.56f,1,gust));
        wind+=new Vector2(.36f+gust*1.35f,Sin(Time.time*.34f)*.76f)*dt;
        Shader.SetGlobalVector("_RidgeWind",new Vector4(wind.x,wind.y,gust,Blizzard));
        thaw=Clamp01((Temperature-1)/5)*snowfall;
        snowMass=Clamp(snowMass+dt*(SnowRate*.017f-thaw*.048f),.52f,1.15f);
        Water=MoveTowards(Water,rain,dt*(rain>Water?.19f:.011f+sunlight*.017f));
        Shader.SetGlobalVector("_RidgeClimate",new Vector4(snowMass,thaw,Water,Blizzard));
        if(Time.time<next) return;
        next=Time.time+1f/12f;
        // Skip physics surveys and texture uploads on dry valley stretches.
        if(p.y<92 && SnowRate==0 && Water==0)
        {
            exposure=1;
            Shader.SetGlobalVector("_RidgeWindow",Vector4.zero);
            return;
        }
        var axis=driver.transform.forward;
        for(int j=-1;j<=5;j++)
            for(int k=-1;k<=1;k++)
                Survey(Key(p+axis*(j*4)+driver.transform.right*(k*4)),p.y+axis.y*j*4);
        exposure=Physics.Raycast(p+Vector3.up*1.6f,Vector3.up,18,~(1<<driver.gameObject.layer),
            QueryTriggerInteraction.Ignore)?0:1;
        var start=Key(p)-new Vector2Int(8,8);
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
        {
            var key=start+new Vector2Int(x,y);
            if(tiles.TryGetValue(key,out var t))
            {
                UpdateTile(t,key);
                for(int row=0;row<16;row++)
                    System.Array.Copy(t.pixels,row*16,pixels,(y*16+row)*Width+x*16,16);
            }
            else
                for(int row=0;row<16;row++)
                    System.Array.Fill(pixels,new Color32(0,0,217,255),(y*16+row)*Width+x*16,16);
        }
        window.SetPixelData(pixels,0);
        window.Apply(false,false);
        Shader.SetGlobalTexture("_RidgeHistory",window);
        Shader.SetGlobalVector("_RidgeWindow",new Vector4(start.x*4,start.y*4,1f/64,1));
    }
    internal float LooseBank(Vector3 point)
    {
        var tile=Get(Key(point));
        return 1f-Mathf.SmoothStep(0,1,Mathf.Clamp01(tile.marks[Index(point)].y/(255f*.24f)));
    }
    public void Read(Vector3 p,ref float wet,ref float pool,ref float snow,out float ice,out float slush)
    {
        var t=Get(Key(p));
        int idx=Index(p);
        var c=t.pixels[idx];
        var mark=t.marks[idx];
        if(t.covered) {wet=pool=snow=0;}
        wet*=1-mark.x/255f*.6f;
        pool=Clamp01(pool*(c.b==0?.85f:c.b/255f)*(1-mark.x/255f));
        float packed=mark.y/255f;
        snow=Clamp01(snow*snowMass)*(1-.4f*packed);
        float band=4*snow*(1-snow);
        slush=band*Clamp01(thaw+.18f);
        ice=Clamp01(packed*.36f+band*(1-thaw)*.55f)*Clamp01(snow*4);
    }
    public void Sweep(Vector3 a,Vector3 b,float wet,float snow)
    {
        float distance=Vector3.Distance(a,b);
        if(distance<.015f||distance>6) return;
        int steps=CeilToInt(distance*6);
        for(int i=1;i<=steps;i++)
        {
            var p=Vector3.Lerp(a,b,(float)i/steps);
            var t=Get(Key(p));
            ref var mark=ref t.marks[Index(p)];
            float stepLength=distance/steps;
            mark.x=Min(245,mark.x+265*wet*stepLength);
            mark.y=Min(245,mark.y+335*snow*stepLength);
        }
    }
    public void Reset()
    {
        tiles.Clear();
        Water=next=0;
        snowMass=1;
        Shader.SetGlobalVector("_RidgeWindow",Vector4.zero);
    }
    public void Dispose()
    {
        Shader.SetGlobalVector("_RidgeWindow",Vector4.zero);
        Shader.SetGlobalVector("_RidgeClimate",new Vector4(1,0,0,0));
        Shader.SetGlobalVector("_RidgeWind",Vector4.zero);
        Object.Destroy(window);
    }
}
