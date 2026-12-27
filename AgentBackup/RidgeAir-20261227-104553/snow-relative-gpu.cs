var go=new GameObject("Snow motion verification");var cam=go.AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.cullingMask=1<<30;
var rt=new RenderTexture(512,512,24);cam.targetTexture=rt;
var shader=Resources.Load<Shader>("RidgeFX/ValleyAir");var mat=new Material(shader){enableInstancing=true};mat.SetFloat("_Snow",1);
var tex=new Texture2D(512,512,TextureFormat.RGB24,false);
var mesh=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
var draw=new RenderParams(mat){camera=cam,worldBounds=new Bounds(Vector3.zero,40*Vector3.one),layer=30};
void Render(UnityEngine.Rendering.ScriptableRenderContext ctx,Camera c){if(c==cam) Graphics.RenderMeshPrimitives(draw,mesh,0,6144);}
UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=Render;
int Sample(){var old=RenderTexture.active;RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,512,512),0,0);tex.Apply();RenderTexture.active=old;return tex.GetPixels32().Count(p=>p.r>65);}
try{
mat.SetVector("_ObserverVelocity",Vector4.zero);for(int i=0;i<4;i++)await Task.Yield();int parked=Sample();
mat.SetVector("_ObserverVelocity",new Vector4(0,0,65,0));for(int i=0;i<4;i++)await Task.Yield();int fast=Sample();
return (parked,fast,ShaderUtil.GetShaderMessages(shader).Select(m=>m.message).ToArray());}
finally{UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=Render;cam.targetTexture=null;UnityEngine.Object.Destroy(go);UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);UnityEngine.Object.Destroy(mat);}
