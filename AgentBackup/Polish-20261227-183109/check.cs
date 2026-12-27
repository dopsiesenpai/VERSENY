var lines=new System.Collections.Generic.List<string>();
foreach(string name in new[]{"Road","EdgePaint","Continuous guard 1"}){
var f=GameObject.Find(name).GetComponent<MeshFilter>();var m=f.sharedMesh;
using var meshes=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(m);
var d=meshes[0];using var p=new Unity.Collections.NativeArray<Vector3>(m.vertexCount,Unity.Collections.Allocator.Temp);
using var u=new Unity.Collections.NativeArray<Vector2>(m.vertexCount,Unity.Collections.Allocator.Temp);d.GetVertices(p);d.GetUVs(0,u);
lines.Add(name);foreach(int i in new[]{0,1,2,3,4,5,14,15,400,401})lines.Add(p[i].ToString()+" "+u[i].ToString());}
return lines.ToArray();
