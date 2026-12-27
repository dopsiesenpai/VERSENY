using UnityEngine;

// Road-aligned rubber strips. Vertices stay in world space when the car moves.
public sealed class R33SkidMark : MonoBehaviour
{
    const int Capacity = 512;
    readonly Vector3[] vertices = new Vector3[Capacity];
    readonly Vector4[] tread = new Vector4[Capacity];
    readonly int[] indices = new int[(Capacity / 2 - 1) * 6];
    MaterialPropertyBlock block;
    Mesh mesh;
    MeshRenderer view;
    Vector3 previous;
    int count;
    bool first = true, ended;
    float expires, distance;

    public bool Full => count >= Capacity;

    public bool SnowTrack { get; private set; }

    public void ContinueFrom(R33SkidMark strip)
    {
        // Share the last edge so a long track stays continuous across meshes.
        System.Array.Copy(strip.vertices, strip.count - 2, vertices, 0, 2);
        System.Array.Copy(strip.tread, strip.count - 2, tread, 0, 2);
        count = 2;
        previous = strip.previous;
        distance = strip.distance;
        first = false;
    }

    public void Initialize(Material material, bool snowTrack)
    {
        SnowTrack = snowTrack;
        mesh = new Mesh { name = snowTrack ? "Snow groove" : "Drift rubber strip" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        view = gameObject.AddComponent<MeshRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        for (int pair = 1; pair < Capacity / 2; pair++)
        {
            int v = pair * 2, index = (pair - 1) * 6;
            indices[index] = v - 2; indices[index + 1] = v;
            indices[index + 2] = v - 1; indices[index + 3] = v - 1;
            indices[index + 4] = v; indices[index + 5] = v + 1;
        }
    }

    public void Add(Vector3 position, Vector3 normal, float snow)
    {
        if (first) { previous = position; first = false; return; }
        Vector3 direction = position - previous;
        if (direction.sqrMagnitude < .0036f || Full) return;
        Vector3 side = Vector3.Cross(normal, direction).normalized * .15f;
        if (count == 0)
        {
            tread[count] = new Vector4(0, distance, snow, SnowTrack ? 0 : 1);
            tread[count + 1] = new Vector4(1, distance, snow, SnowTrack ? 0 : 1);
            vertices[count++] = previous - side;
            vertices[count++] = previous + side;
        }
        distance += direction.magnitude;
        tread[count] = new Vector4(0, distance, snow, SnowTrack ? 0 : 1);
        tread[count + 1] = new Vector4(1, distance, snow, SnowTrack ? 0 : 1);
        vertices[count++] = position - side;
        vertices[count++] = position + side;
        previous = position;
        mesh.SetVertices(vertices, 0, count);
        mesh.SetUVs(0, tread, 0, count);
        mesh.SetIndices(indices, 0, (count / 2 - 1) * 6, MeshTopology.Triangles, 0);
        mesh.RecalculateBounds();
    }

    public void Finish(float lifetime)
    {
        if (ended) return;
        ended = true;
        expires = Time.time + lifetime;
    }

    void Update()
    {
        if (!ended) return;
        float left = expires - Time.time;
        if (left <= 0) { Destroy(gameObject); return; }
        block ??= new MaterialPropertyBlock();
        block.SetColor("_Color", new Color(.006f, .006f, .008f, .95f * Mathf.Clamp01(left / 3f)));
        view.SetPropertyBlock(block);
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
}
