using System;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public sealed class RidgeVerge : MonoBehaviour
{
    [Serializable]
    public class Patch
    {
        public Mesh mesh;
        public Mesh distantMesh;
        public Material material;
        public float range;
        public float minimumRange;
        public Vector3[] positions;
        public Quaternion[] rotations;
        public Vector3[] scales;
        [NonSerialized] public Matrix4x4[] matrices;
        [NonSerialized] public Vector4[] spheres;
        [NonSerialized] public bool tree, crown, card;
    }

    public const float TreeDistance = 225f;
    public Patch[] patches;
    public Bounds bounds;
    private Patch[] original, stands;
    private readonly Matrix4x4[] near = new Matrix4x4[511];
    private readonly Matrix4x4[] far = new Matrix4x4[511];
    private readonly Plane[] planes = new Plane[6];

    private void OnEnable() => RenderPipelineManager.beginCameraRendering += Draw;
    private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

    private void Draw(ScriptableRenderContext context, Camera camera)
    {
        if (patches == null || (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView))
            return;
        GeometryUtility.CalculateFrustumPlanes(camera, planes);
        if (!GeometryUtility.TestPlanesAABB(planes, bounds)) return;
        Vector3 eye = camera.transform.position;
        if(Application.isPlaying && original!=patches){
            original=patches;
            stands=RidgeCanopy.Diversify(patches);
        }
        foreach (var patch in (Application.isPlaying ? stands : patches))
        {
            if (patch.mesh == null || patch.material == null || bounds.SqrDistance(eye) > patch.range * patch.range)
                continue;
            if (patch.matrices == null || patch.spheres == null)
            {
                patch.matrices = new Matrix4x4[patch.positions.Length];
                patch.spheres = new Vector4[patch.positions.Length];
                string meshName=patch.mesh.name;
                patch.crown=meshName=="Crown" || meshName=="Spruce crown" || meshName=="Fir crown";
                patch.tree=patch.crown || meshName=="Trunk";
                patch.card=meshName=="Distant pine silhouette";
                var local=patch.mesh.bounds;
                if(patch.distantMesh) local.Encapsulate(patch.distantMesh.bounds);
                for (int i = 0; i < patch.positions.Length; i++)
                {
                    Vector3 scale=patch.scales[i];
                    Quaternion rotation=patch.rotations[i];
                    if(patch.tree || patch.card){
                        var p=patch.positions[i];
                        float shape=Mathf.PerlinNoise(p.x*.17f,p.z*.17f)-.5f;
                        float stand=Mathf.PerlinNoise(p.x*.027f+52,p.z*.027f);
                        float age=stand<.34f?.78f:stand>.68f?1.09f:1;
                        float canopyRadius=age*(1-shape*.32f)*(stand<.34f?1.16f:.98f);
                        scale=Vector3.Scale(scale,new Vector3(canopyRadius,age*(1+shape*.34f),canopyRadius));
                        if(patch.tree) rotation=Quaternion.AngleAxis(shape*142,Vector3.up)*rotation;
                    }
                    var matrix = Matrix4x4.TRS(patch.positions[i],rotation,scale);
                    patch.matrices[i]=matrix;
                    var center=matrix.MultiplyPoint3x4(local.center);
                    float radius=Vector3.Scale(local.extents,scale).magnitude;
                    patch.spheres[i]=new Vector4(center.x,center.y,center.z,radius+(patch.tree?4f:1f));
                }
            }
            var settings = new RenderParams(patch.material) {
                camera = camera, worldBounds = bounds, receiveShadows = true,
                shadowCastingMode = patch.tree ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off, lightProbeUsage = LightProbeUsage.Off
            };
            var blur = patch.tree
                ? RidgeAirflow.TreePass(camera) : null;
            bool crown = patch.crown;
            bool card = patch.card;
            Texture silhouette = card ? patch.material.GetTexture("_BaseMap") : null;
            void DrawNear(int count)
            {
                Graphics.RenderMeshInstanced(settings, patch.mesh, 0, near, count);
                if(patch.tree && !crown)RidgeContactShade.Draw(camera,near,count,true);
                if (camera.cameraType == CameraType.Game && (crown || silhouette))
                    RidgeSnow.Active?.DrawTrees(settings, patch.mesh, near, count, silhouette);
                if (!blur) return;
                var overlay = settings;
                overlay.material = blur;
                overlay.shadowCastingMode = ShadowCastingMode.Off;
                Graphics.RenderMeshInstanced(overlay, patch.mesh, 0, near, count);
            }
            var distantSettings=settings;
            distantSettings.shadowCastingMode=ShadowCastingMode.Off;
            int closeCount = 0, farCount = 0;
            float shadowRange=Mathf.Min(85,QualitySettings.shadowDistance);
            float shadowRadiusSq=patch.tree ? shadowRange*shadowRange : 0f;
            float maxDistance=patch.card ? Mathf.Min(camera.farClipPlane+60,patch.range) : patch.range;
            float maxSq=maxDistance*maxDistance;
            for (int i = 0; i < patch.positions.Length; i++)
            {
                float d = (patch.positions[i] - eye).sqrMagnitude;
                if (d > maxSq || d < patch.minimumRange * patch.minimumRange) continue;
                // A streamed grove can span both sides of a hairpin. Keep nearby shadow
                // casters, then reject distant instances outside the two side planes.
                if (d > shadowRadiusSq)
                {
                    var sphere=patch.spheres[i];
                    Vector3 point=sphere;
                    float margin=sphere.w;
                    if (planes[0].GetDistanceToPoint(point)<-margin ||
                        planes[1].GetDistanceToPoint(point)<-margin) continue;
                }
                if (patch.distantMesh && d > TreeDistance * TreeDistance)
                {
                    far[farCount++] = patch.matrices[i];
                    if (farCount == far.Length)
                    {
                        Graphics.RenderMeshInstanced(distantSettings, patch.distantMesh, 0, far, farCount);
                        farCount = 0;
                    }
                }
                else
                {
                    near[closeCount++] = patch.matrices[i];
                    if (closeCount == near.Length)
                    {
                        DrawNear(closeCount);
                        closeCount = 0;
                    }
                }
            }
            if (closeCount > 0) DrawNear(closeCount);
            if (farCount > 0) Graphics.RenderMeshInstanced(distantSettings, patch.distantMesh, 0, far, farCount);
        }
    }
}


