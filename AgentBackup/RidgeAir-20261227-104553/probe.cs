var go=new GameObject("Air test");var c=go.AddComponent<Camera>();c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=Color.black;c.cullingMask=1<<30;var rt=new RenderTexture(512,512,24); c.targetTexture=rt;
var mat=new Material(Resources.Load<Shader>("RidgeFX/ValleyAir")){enableInstancing=true};var tex=new Texture2D(512,512,TextureFormat.RGB24,false);
try {var draw=new RenderParams(mat){camera=c,worldBounds=new Bounds(Vector3.zero,40*Vector3.one),layer=30};for(int j=0;j<4;j++){Graphics.RenderMeshPrimitives(draw,Resources.GetBuiltinResource<Mesh>("Quad.fbx"),0,6144);await Task.Yield();}
var old=RenderTexture.active;RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,512,512),0,0);tex.Apply();RenderTexture.active=old;return tex.GetPixels32().Count(p=>p.r>20);}
finally{c.targetTexture=null;UnityEngine.Object.Destroy(go);UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);UnityEngine.Object.Destroy(mat);}
