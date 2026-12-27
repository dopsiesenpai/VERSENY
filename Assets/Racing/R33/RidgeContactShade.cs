using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// Project small ellipsoids onto opaque depth, including irregular slopes and raised snow.
internal sealed class RidgeContactShade
{
    static RidgeContactShade active;
    readonly Camera camera;
    readonly Mesh volume;
    readonly Material material;
    readonly Matrix4x4[] batch=new Matrix4x4[511];

    public RidgeContactShade(Camera view){
        camera=view;
        var shader=Resources.Load<Shader>("RidgeFX/ContactShade");
        if(!shader || !shader.isSupported || !SystemInfo.supportsInstancing)return;
        material=new Material(shader){enableInstancing=true};
        volume=new Mesh{name="Contact shade bounds"};
        volume.vertices=new Vector3[]{new(-1,-1,-1),new(1,-1,-1),new(1,1,-1),new(-1,1,-1),
            new(-1,-1,1),new(1,-1,1),new(1,1,1),new(-1,1,1)};
        volume.triangles=new[]{0,2,1,0,3,2,4,5,6,4,6,7,0,4,7,0,7,3,1,2,6,1,6,5,0,1,5,0,5,4,3,7,6,3,6,2};
        active=this;
    }

    internal static Matrix4x4 Patch(Vector3 p,float radius,float height)=>
        Matrix4x4.TRS(p,Quaternion.identity,new Vector3(radius,height,radius));

    internal static void Draw(Camera camera,IList<Matrix4x4> items,int count,bool trunks=false){
        var owner=active;
        if(owner==null || owner.camera!=camera || !owner.material || count==0)return;
        Vector3 eye=camera.transform.position;
        int n=0;
        for(int i=0;i<count;i++){
            Matrix4x4 m=items[i];
            Vector3 point=m.GetColumn(3);
            if((point-eye).sqrMagnitude>76*76)continue;
            owner.batch[n++]=trunks?Patch(point,.86f,.65f):m;
            if(n==owner.batch.Length){owner.Flush(n);n=0;}
        }
        if(n>0)owner.Flush(n);
    }

    void Flush(int n){
        var draw=new RenderParams(material){camera=camera,shadowCastingMode=ShadowCastingMode.Off,
            receiveShadows=false,lightProbeUsage=LightProbeUsage.Off};
        Graphics.RenderMeshInstanced(draw,volume,0,batch,n);
    }
    public void Dispose(){
        if(active==this)active=null;
        if(volume)Object.Destroy(volume);
        if(material)Object.Destroy(material);
    }
}