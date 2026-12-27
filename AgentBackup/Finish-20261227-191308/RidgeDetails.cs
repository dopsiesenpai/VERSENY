using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// Reuse the authored road and rail UVs. No colliders, floating decals or per-post objects.
public sealed class RidgeDetails : MonoBehaviour
{
    readonly List<(Mesh mesh,Matrix4x4 matrix,RenderParams draw)> layers=new();
    Material material;
    Camera view;
    void Start(){
        view=GetComponent<Camera>();
        var shader=Resources.Load<Shader>("RidgeFX/RouteDetail");
        if(!shader || !shader.isSupported) return;
        material=new Material(shader);
        foreach(var f in Object.FindObjectsByType<MeshFilter>()){
            int kind=f.name switch {"Road"=>0,"EdgePaint"=>1,"Continuous guard 1" or "Continuous guard -1"=>2,_=>-1};
            if(kind<0 || !f.sharedMesh || !f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled)continue;
            var block=new MaterialPropertyBlock();
            block.SetFloat("_LayerKind",kind);
            var draw=new RenderParams(material){matProps=block,camera=view,worldBounds=r.bounds,
                shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
            layers.Add((f.sharedMesh,f.transform.localToWorldMatrix,draw));
        }
    }
    void LateUpdate(){
        foreach(var layer in layers)
            if(layer.draw.worldBounds.SqrDistance(view.transform.position)<12100)
                Graphics.RenderMesh(layer.draw,layer.mesh,0,layer.matrix);
    }
    void OnDestroy(){if(material)Destroy(material);}
}
