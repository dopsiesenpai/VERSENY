using UnityEngine;
using System.Collections.Generic;

// Reuse the existing trunk, needle material and snow pass for both mountain conifers.
internal static class RidgeCanopy
{
    static Mesh fir,spruce;

    static Mesh Crown(Bounds bounds,bool narrow)
    {
        var v=new List<Vector3>();
        var uv=new List<Vector2>();
        var colors=new List<Color32>();
        var t=new List<int>();
        float height=bounds.size.y;
        int tiers=narrow?8:6;
        const int spokes=16;
        for(int layer=0;layer<tiers;layer++){
            float f=layer/(float)tiers;
            float width=bounds.extents.x*(narrow?.8f:1.03f)*Mathf.Pow(1-f,narrow?.68f:.51f);
            float baseY=bounds.min.y+height*f;
            int start=v.Count;
            for(int j=0;j<=spokes;j++){
                float angle=j*(2*Mathf.PI/spokes)+layer*2.4f;
                Vector3 axis=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float jitter=Mathf.PerlinNoise(3+axis.x*2,layer+axis.z*2);
                float reach=width*(j%2==0?1f:.68f)*(.89f+.18f*jitter);
                float drop=height*(narrow?.05f:.024f)*jitter;
                float u=j/4f;
                v.Add(axis*reach+Vector3.up*(baseY-drop));
                v.Add(axis*reach*.57f+Vector3.up*(baseY+height*.087f));
                v.Add(Vector3.up*Mathf.Min(bounds.max.y,baseY+height*.26f));
                uv.Add(new Vector2(u,0));uv.Add(new Vector2(u,.46f));uv.Add(new Vector2(u,1));
                colors.Add(new Color32(159,185,174,255));colors.Add(new Color32(204,222,204,255));
                colors.Add(new Color32(237,244,230,255));
                if(j==0)continue;
                int a=start+(j-1)*3;
                t.Add(a);t.Add(a+1);t.Add(a+3);
                t.Add(a+3);t.Add(a+1);t.Add(a+4);
                t.Add(a+1);t.Add(a+2);t.Add(a+4);
            }
        }
        var mesh=new Mesh{name=narrow?"Spruce crown":"Fir crown"};
        mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(t,0);
        mesh.RecalculateNormals();mesh.RecalculateTangents();
        return mesh;
    }

    internal static RidgeVerge.Patch[] Diversify(RidgeVerge.Patch[] source){
        var result=new List<RidgeVerge.Patch>();
        foreach(var p in source){
            if(!p.mesh || p.mesh.name!="Crown" || p.positions.Length<3){result.Add(p);continue;}
            if(!fir)fir=Crown(p.mesh.bounds,false);
            if(!spruce)spruce=Crown(p.mesh.bounds,true);
            var groups=new[]{new List<int>(),new List<int>(),new List<int>()};
            for(int i=0;i<p.positions.Length;i++){
                Vector3 root=p.positions[i];
                float stand=Mathf.PerlinNoise(root.x*.043f+71,root.z*.043f-13);
                groups[stand<.32f?1:stand>.67f?2:0].Add(i);
            }
            for(int group=0;group<3;group++){
                var ids=groups[group];
                if(ids.Count==0)continue;
                var part=new RidgeVerge.Patch{
                    mesh=group==0?p.mesh:group==1?fir:spruce,
                    distantMesh=p.distantMesh,material=p.material,range=p.range,minimumRange=p.minimumRange,
                    positions=new Vector3[ids.Count],rotations=new Quaternion[ids.Count],scales=new Vector3[ids.Count]
                };
                for(int i=0;i<ids.Count;i++){
                    int k=ids[i];part.positions[i]=p.positions[k];part.rotations[i]=p.rotations[k];part.scales[i]=p.scales[k];
                }
                result.Add(part);
            }
        }
        return result.ToArray();
    }
}