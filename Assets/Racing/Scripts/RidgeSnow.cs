using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class RidgeSnow
{
    private static readonly int Mode = Shader.PropertyToID("_SnowMode");
    private static readonly int Amount = Shader.PropertyToID("_SnowAmount");
    private static readonly int TreeMask = Shader.PropertyToID("_TreeMask");

    private readonly Material snow;
    internal const float Depth = .055f;
    internal const float RoadStart = 152f;
    private const float RoadFull = 198f;
    private readonly List<Surface> roads = new();
    private readonly MaterialPropertyBlock road = new();
    private readonly MaterialPropertyBlock ground = new();
    private readonly MaterialPropertyBlock crown = new();
    private readonly MaterialPropertyBlock car = new();
    private readonly MaterialPropertyBlock card = new();
    private readonly List<Surface> terrain = new();
    private readonly List<Surface> panels = new();
    private static readonly int Wetness = Shader.PropertyToID("_Wetness");
    private float cover, wetness;
    private readonly Plane[] frustum=new Plane[6];
    readonly Mesh banks;
    readonly MaterialPropertyBlock bankMaterial=new();

    internal static float Crest(int sample,int side) =>
        .16f+.25f*Mathf.PerlinNoise(sample*.175f,side+3);

    static Mesh BuildBanks(Vector3[] route)
    {
        // Taper into the outside half metre of each shoulder, below the guardrail.
        var vertices=new List<Vector3>();
        var triangles=new List<int>();
        for(int side=-1;side<=1;side+=2)
        {
            bool joined=false;
            for(int j=1;j<route.Length-1;j++)
            {
                Vector3 p=route[j];
                if(p.y<RoadStart-3) {joined=false; continue;}
                var right=Vector3.Cross(Vector3.up,route[j+1]-route[j-1]).normalized*side;
                float cover=RoadCover(p.y);
                float crest=cover*Crest(j,side);
                int start=vertices.Count;
                vertices.Add(p+right*5.28f+Vector3.up*(cover*.043f-.012f));
                vertices.Add(p+right*5.59f+Vector3.up*crest*.78f);
                vertices.Add(p+right*5.89f+Vector3.up*crest);
                vertices.Add(p+right*6.21f-Vector3.up*.06f);
                if(joined)
                    for(int k=start;k<start+3;k++)
                    {
                        int a=side>0?k-4:k, b=side>0?k:k-4;
                        triangles.Add(a); triangles.Add(b); triangles.Add(a+1);
                        triangles.Add(b); triangles.Add(b+1); triangles.Add(a+1);
                    }
                joined=true;
            }
        }
        var mesh=new Mesh {name="Plowed ridge shoulders"};
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals();
        return mesh;
    }

    public static RidgeSnow Active { get; set; }

    private readonly struct Surface
    {
        public readonly MeshRenderer Renderer;
        public readonly Mesh Mesh;
        public readonly int Submesh;

        public Surface(MeshRenderer renderer, Mesh mesh, int submesh)
        {
            Renderer = renderer;
            Mesh = mesh;
            Submesh = submesh;
        }
    }

    public static float RoadCover(float altitude) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(RoadStart, RoadFull, altitude));

    // Match the terrain snow line and slope in SnowCover.shader. Grain is visual only.
    internal static float TerrainCover(float altitude, float normalY) =>
        Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(124f,175f,altitude)) *
        Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.29f,.73f,normalY));

    public static float Snowfall(float altitude) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(120f, 171f, altitude));

    public RidgeSnow(R33Drive driver)
    {
        var shader = Resources.Load<Shader>("RidgeFX/SnowCover");
        if (!shader || !shader.isSupported) return;
        snow = new Material(shader) { enableInstancing = true };
        snow.SetTexture("_SnowDetail", Resources.Load<Texture2D>("RidgeFX/SnowDetail"));
        road.SetFloat(Mode, 4);
        road.SetVector("_RoadSnowHeights", new Vector4(RoadStart, RoadFull, Depth, 0));
        car.SetFloat(Mode, 1);
        crown.SetFloat(Mode, 2);
        card.SetFloat(Mode, 3);

        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>())
        {
            if (renderer.name == "Road" || renderer.name == "EdgePaint")
                AddSurfaces(renderer, roads, false);
            else if (renderer.name == "Ravines and cut banks" || renderer.name.StartsWith("Continuous guard") || renderer.name.StartsWith("Rail ") ||
                     renderer.name.StartsWith("Rock "))
                AddSurfaces(renderer, terrain, false);
        }

        if (!driver) return;
        banks=BuildBanks(driver.route.Center);
        bankMaterial.SetFloat(Mode,5);
        bankMaterial.SetVector("_RoadSnowHeights",new Vector4(RoadStart,RoadFull,0,0));
        foreach (var renderer in driver.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (renderer.name == "Wing")
                AddSurfaces(renderer, panels, false);
            else
                AddSurfaces(renderer, panels, true);
        }
    }

    private static void AddSurfaces(MeshRenderer renderer, List<Surface> surfaces, bool paintedOnly)
    {
        if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return;
        var materials = renderer.sharedMaterials;
        for (int i = 0; i < Mathf.Min(materials.Length, filter.sharedMesh.subMeshCount); i++)
        {
            if (!paintedOnly || (materials[i] && materials[i].name.StartsWith("Agera Gloss")))
                surfaces.Add(new Surface(renderer, filter.sharedMesh, i));
        }
    }

    public void Accumulate(float snowfall, float speedKph, float rainIntensity)
    {
        float deposit = snowfall * Mathf.Lerp(.063f,.031f,Mathf.InverseLerp(0,240,speedKph));
        float loss = (1-snowfall)*.042f + Mathf.InverseLerp(115,260,speedKph)*.01f;
        cover = Mathf.Clamp01(cover + Time.deltaTime * (deposit*(1-rainIntensity)*(1-cover*.63f) - loss*cover));
        cover = Mathf.MoveTowards(cover, 0, Time.deltaTime * .31f * rainIntensity);
        wetness = rainIntensity;
        car.SetFloat(Amount, cover);
        car.SetFloat(Wetness, wetness);
    }

    public void Draw(Camera camera)
    {
        if (!snow || !camera.isActiveAndEnabled) return;
        GeometryUtility.CalculateFrustumPlanes(camera,frustum);
        DrawSurfaces(camera, terrain, ground);
        DrawSurfaces(camera, roads, road);
        if(banks && camera.transform.position.y>105)
        {
            var draw=new RenderParams(snow) {camera=camera,matProps=bankMaterial,worldBounds=banks.bounds,
                shadowCastingMode=ShadowCastingMode.Off};
            Graphics.RenderMesh(draw,banks,0,Matrix4x4.identity);
        }
        if (cover <= .02f && wetness <= 0) return;
        DrawSurfaces(camera, panels, car);
    }

    private void DrawSurfaces(Camera camera, List<Surface> surfaces, MaterialPropertyBlock properties)
    {
        var draw = new RenderParams(snow) { camera = camera, matProps = properties,
            shadowCastingMode=ShadowCastingMode.Off, lightProbeUsage=LightProbeUsage.Off };
        foreach (var surface in surfaces)
        {
            if (!surface.Renderer || (!surface.Renderer.enabled || !surface.Renderer.gameObject.activeInHierarchy)) continue;
            draw.worldBounds = surface.Renderer.bounds;
            if(draw.worldBounds.SqrDistance(camera.transform.position)>310*310 ||
               !GeometryUtility.TestPlanesAABB(frustum,draw.worldBounds)) continue;
            if(properties==ground && draw.worldBounds.max.y<114 && (RidgeRain.Active?.RoadWater ?? 0)<=0) continue;
            if(properties==road && draw.worldBounds.max.y<RoadStart) continue;
            draw.layer = surface.Renderer.gameObject.layer;
            Graphics.RenderMesh(draw, surface.Mesh, surface.Submesh, surface.Renderer.localToWorldMatrix);
        }
    }

    public void DrawTrees(RenderParams draw, Mesh mesh, Matrix4x4[] matrices, int count,
        Texture silhouette = null)
    {
        if (!snow || count == 0 || draw.worldBounds.max.y < 115f) return;
        draw.material = snow;
        draw.matProps = silhouette ? card : crown;
        if (silhouette) card.SetTexture(TreeMask, silhouette);
        draw.shadowCastingMode = ShadowCastingMode.Off;
        Graphics.RenderMeshInstanced(draw, mesh, 0, matrices, count);
    }

    public void Dispose()
    {
        if(banks) Object.Destroy(banks);
        if (snow) Object.Destroy(snow);
    }
}

