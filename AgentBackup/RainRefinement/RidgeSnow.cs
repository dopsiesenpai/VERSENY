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
    private float cover;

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
            else if (renderer.name == "Ravines and cut banks")
                AddSurfaces(renderer, terrain, false);
        }

        if (!driver) return;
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

    internal bool WashOff()
    {
        cover = Mathf.MoveTowards(cover, 0, Time.deltaTime * .42f);
        return cover <= .02f;
    }

    public void Accumulate(float snowfall, float speedKph)
    {
        float deposit = snowfall * Mathf.Lerp(.063f,.031f,Mathf.InverseLerp(0,240,speedKph));
        float loss = (1-snowfall)*.023f + Mathf.InverseLerp(115,260,speedKph)*.01f;
        cover = Mathf.Clamp01(cover + Time.deltaTime * (deposit*(1-cover*.63f) - loss*cover));
    }

    public void Draw(Camera camera)
    {
        if (!snow || !camera.isActiveAndEnabled) return;
        DrawSurfaces(camera, terrain, ground);
        DrawSurfaces(camera, roads, road);
        if (cover <= .02f) return;
        car.SetFloat(Amount, cover);
        DrawSurfaces(camera, panels, car);
    }

    private void DrawSurfaces(Camera camera, List<Surface> surfaces, MaterialPropertyBlock properties)
    {
        var draw = new RenderParams(snow) { camera = camera, matProps = properties };
        foreach (var surface in surfaces)
        {
            if (!surface.Renderer || (!surface.Renderer.enabled || !surface.Renderer.gameObject.activeInHierarchy)) continue;
            draw.worldBounds = surface.Renderer.bounds;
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
        if (snow) Object.Destroy(snow);
    }
}

