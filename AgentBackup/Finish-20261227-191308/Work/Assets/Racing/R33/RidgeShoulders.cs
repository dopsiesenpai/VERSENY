using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Cosmetic roadside batches. All points are in world space, with no gameplay colliders.
internal sealed class RidgeShoulders
{
    const int Span=24;
    readonly Camera camera;
    readonly Vector3[] path;
    readonly Material surface;
    readonly List<Rail> rails=new();
    readonly List<Vector3> points=new(4096);
    readonly List<Color32> colors=new(4096);
    readonly List<int> indices=new(8192);
    readonly Plane[] planes=new Plane[6];
    readonly int ignore;
    readonly int count;
    int cursor;
    struct Rail {
        public Vector3[] vertices;
        public Mesh[] groups;
        public int side;
    }
    public RidgeShoulders(Camera view,R33Drive car){
        camera=view;
        path=car.route.Center;
        ignore=~(1<<car.gameObject.layer);
        count=(path.Length+Span-1)/Span;
        var shader=Resources.Load<Shader>("RidgeFX/ShoulderSurface");
        if(shader && shader.isSupported)surface=new Material(shader);
    }
    public void Register(MeshFilter rail){
        Mesh mesh=rail.sharedMesh;
        // Each authored cross section contains six folds and eight support vertices.
        if(!surface || !mesh || !mesh.isReadable || mesh.vertexCount!=path.Length*14)return;
        Vector3[] v=mesh.vertices;
        Matrix4x4 matrix=rail.transform.localToWorldMatrix;
        for(int i=0;i<v.Length;i++)v[i]=matrix.MultiplyPoint3x4(v[i]);
        rails.Add(new Rail{vertices=v,side=rail.name.EndsWith("-1")?-1:1,groups=new Mesh[count]});
    }
    void Triangle(Vector3 a,Vector3 b,Vector3 c,Color32 color){
        int k=points.Count;
        points.Add(a);points.Add(b);points.Add(c);
        colors.Add(color);colors.Add(color);colors.Add(color);
        indices.Add(k);indices.Add(k+1);indices.Add(k+2);
    }
    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 shade){
        Triangle(a,b,c,shade); Triangle(a,c,d,shade);
    }
    void Box(Vector3 p,Vector3 x,Vector3 y,Vector3 z,Color32 color){
        void Pair(Vector3 u,Vector3 v,Vector3 w){
            Quad(p+w-u-v,p+w+u-v,p+w+u+v,p+w-u+v,color);
            Quad(p-w-u-v,p-w-u+v,p-w+u+v,p-w+u-v,color);
        }
        Pair(x,y,z);Pair(y,z,x);Pair(z,x,y);
    }
    Mesh Build(Rail rail,int group){
        points.Clear();colors.Clear();indices.Clear();
        int first=group*Span;
        var random=new System.Random(first*937+rail.side*73+3219);
        float Rand(float min,float max)=>Mathf.Lerp(min,max,(float)random.NextDouble());
        var metal=new Color32(101,108,116,255);
        var dark=new Color32(43,46,49,255);
        var bolt=new Color32(166,165,158,255);
        Vector3 up=Vector3.up;
        for(int i=first;i<Mathf.Min(first+Span,path.Length);i++){
            Vector3 post=rail.vertices[14*i+1];
            Vector3 along=(path[(i+1)%path.Length]-path[(i+path.Length-1)%path.Length]).normalized;
            Vector3 outer=Vector3.Cross(up,along).normalized*rail.side;
            if(Vector3.Dot(post-path[i],outer)<0)outer=-outer;
            Vector3 top=rail.vertices[14*i+4];
            // Caps enclose the tops of the supports. Reinforcement plates follow the rail.
            Box(top+outer*.142f-up*.012f,outer*.086f,up*.02f,along*.085f,metal);
            if(i%3==0){
                Vector3 center=post+up*.117f-outer*.014f;
                Box(center,outer*.012f,up*.14f,along*.072f,dark);
                Box(center-outer*.013f,outer*.01f,up*.135f,along*.061f,metal);
                for(int j=-1;j<=1;j+=2)
                    Box(center-outer*.027f+up*(j*.087f),outer*.009f,up*.018f,along*.019f,bolt);
            }
            if(i%4==0){
                Box(top+up*.044f,outer*.063f,up*.051f,along*.036f,dark);
                Box(top+up*.048f,outer*.047f,up*.032f,along*.04f,new Color32(255,181,61,254));
            }
            if(i<3 || i>=path.Length-3)continue;
            Vector3 foot=post-outer*.34f;
            if(!Physics.Raycast(foot+up,Vector3.down,out var ground,2.1f,ignore,QueryTriggerInteraction.Ignore) || ground.normal.y<.74f)continue;
            Vector3 p=ground.point;
            Vector3 n=ground.normal;
            Vector3 x=Vector3.ProjectOnPlane(outer,n).normalized;
            Vector3 z=Vector3.ProjectOnPlane(along,n).normalized;
            // Contact patch and drainage slot on the outside shoulder only.
            if(ground.collider.name.StartsWith("Continuous guard"))continue;
            if(i%7==0 && RidgeSnow.RoadCover(p.y)<.1f){
                Box(p+n*.002f,x*.105f,n*.004f,z*.34f,dark);
                for(int j=-4;j<=4;j++)Box(p+n*.009f+z*(j*.067f),x*.095f,n*.003f,z*.011f,metal);
            }
            float cover=RidgeSnow.RoadCover(p.y);
            int cluster=(int)Rand(3,8);
            for(int j=0;j<cluster;j++){
                Vector3 rock=p+x*Rand(-.18f,.08f)+z*Rand(-.62f,.62f);
                float size=Rand(.018f,.066f);
                var stone=Color32.Lerp(new Color32(68,61,52,255),new Color32(152,138,119,255),Rand(0,1));
                if(cover>.55f)stone=new Color32(177,187,202,255);
                Vector3 peak=rock+n*(size*.65f);
                Vector3 a=rock-x*size-z*size*.5f,b=rock+x*size,c=rock+z*size;
                Triangle(a,b,peak,stone);Triangle(b,c,peak,stone);Triangle(c,a,peak,stone);
                if(cover<.15f && j%3==0){
                    Vector3 leaf=rock-z*.15f+n*.009f;
                    Quad(leaf-z*.064f,leaf+x*.033f,leaf+z*.075f,leaf-x*.025f+n*.009f,new Color32(137,81,33,255));
                }
            }
            if(Mathf.PerlinNoise(i*.107f,4+rail.side)<.48f)continue;
            Vector3 outside=post+outer*Rand(.75f,2.55f);
            if(!Physics.Raycast(outside+up*2.3f,-up,out var bank,4.5f,ignore,QueryTriggerInteraction.Ignore) || bank.normal.y<.42f)continue;
            if(bank.collider.name=="Road" || bank.collider.name=="EdgePaint")continue;
            // Uneven clumps of fern fronds with short shoots on the windward edge.
            for(int j=0;j<11;j++){
                Vector3 axis=Quaternion.AngleAxis(j*137.51f,bank.normal)*Vector3.ProjectOnPlane(along,bank.normal).normalized;
                Vector3 w=Vector3.Cross(bank.normal,axis)*Rand(.028f,.072f);
                Vector3 origin=bank.point-bank.normal*.035f;
                Vector3 middle=origin+axis*.13f+up*Rand(.12f,.36f);
                Vector3 tip=middle+axis*Rand(.08f,.25f)+up*Rand(-.07f,.11f);
                var green=Color32.Lerp(new Color32(39,54,31,255),new Color32(99,107,53,255),Rand(0,1));
                Triangle(origin,middle-w,middle+w,green);
                Triangle(middle-w,tip,middle+w,cover>.45f?new Color32(193,203,213,255):green);
            }
        }
        var mesh=new Mesh{name="Roadside fittings "+group};
        mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();mesh.UploadMeshData(true);
        return mesh;
    }
    public void Draw(int sample){
        if(!surface || rails.Count==0)return;
        int current=sample/Span;
        GeometryUtility.CalculateFrustumPlanes(camera,planes);
        int budget=1;
        for(int k=0;k<rails.Count;k++){
            Rail rail=rails[(cursor+k)%rails.Count];
            for(int j=0;j<5;j++){
                int group=(current+(j%2==0?-j/2:(j+1)/2)+count)%count;
                var mesh=rail.groups[group];
                if(!mesh && budget>0){
                    mesh=rail.groups[group]=Build(rail,group);
                    budget--;
                }
                if(!mesh || mesh.bounds.SqrDistance(camera.transform.position)>12100 ||
                    !GeometryUtility.TestPlanesAABB(planes,mesh.bounds))continue;
                var settings=new RenderParams(surface){camera=camera,worldBounds=mesh.bounds,
                    shadowCastingMode=ShadowCastingMode.Off,receiveShadows=true};
                Graphics.RenderMesh(settings,mesh,0,Matrix4x4.identity);
            }
        }
        cursor=(cursor+1)%rails.Count;
    }
    public void Dispose(){
        foreach(var rail in rails)foreach(var mesh in rail.groups)if(mesh)Object.Destroy(mesh);
        if(surface)Object.Destroy(surface);
    }
}