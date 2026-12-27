using UnityEngine;

// Road-aligned rubber strips. Vertices stay in world space when the car moves.
public sealed class R33SkidMark : MonoBehaviour
{
    const int Rows = 256;
    static readonly float[] SnowProfile = { -.25f, -.183f, -.14f, .14f, .183f, .25f };
    int columns;
    int IndicesPerRow => (columns - 1) * 6;
    Vector3[] vertices;
    Vector4[] tread;
    int[] indices;
    MaterialPropertyBlock block;
    Mesh mesh;
    MeshRenderer view;
    Vector3 previous;
    int count;
    bool first = true, ended;
    float expires, distance;

    public bool Full => count >= vertices.Length;

    public bool SnowTrack { get; private set; }

    public void ContinueFrom(R33SkidMark strip)
    {
        // Share the last edge so a long track stays continuous across meshes.
        System.Array.Copy(strip.vertices, strip.count - columns, vertices, 0, columns);
        System.Array.Copy(strip.tread, strip.count - columns, tread, 0, columns);
        count = columns;
        previous = strip.previous;
        distance = strip.distance;
        first = false;
    }

    public void Initialize(Material material, bool snowTrack)
    {
        SnowTrack = snowTrack;
        columns = snowTrack ? SnowProfile.Length : 2;
        vertices = new Vector3[Rows * columns];
        tread = new Vector4[vertices.Length];
        indices = new int[(Rows - 1) * IndicesPerRow];
        mesh = new Mesh { name = snowTrack ? "Snow groove" : "Drift rubber strip" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        view = gameObject.AddComponent<MeshRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        int index = 0;
        for (int row = 1; row < Rows; row++)
        {
            for (int column = 0; column < columns - 1; column++)
            {
                int v = row * columns + column;
                indices[index++] = v - columns;
                indices[index++] = v;
                indices[index++] = v - columns + 1;
                indices[index++] = v - columns + 1;
                indices[index++] = v;
                indices[index++] = v + 1;
            }
        }
    }

    private void AddRow(Vector3 center, Vector3 normal, Vector3 side, float snow)
    {
        for (int i = 0; i < columns; i++)
        {
            float across = SnowTrack ? SnowProfile[i] : (i == 0 ? -.15f : .15f);
            float lift = 0f;
            if (SnowTrack)
            {
                // Contact sits 23 mm above asphalt. Pile loose snow beyond each tread edge.
                float height = RidgeSnow.Depth - .023f;
                if (i == 1 || i == 4)
                    lift = height + .034f + .026f * Mathf.PerlinNoise(distance * 3f, i);
                else if (i == 0 || i == 5)
                    lift = height;
            }
            float u = SnowTrack ? .5f + across * 2f : i;
            tread[count] = new Vector4(u, distance, snow, SnowTrack ? 0 : 1);
            vertices[count++] = center + side * across + normal * (lift * snow);
        }
    }

    public void Add(Vector3 position, Vector3 normal, float snow)
    {
        if (first) { previous = position; first = false; return; }
        Vector3 direction = position - previous;
        if (direction.sqrMagnitude < .0036f || Full) return;
        Vector3 side = Vector3.Cross(normal, direction).normalized;
        if (count == 0) AddRow(previous, normal, side, snow);
        distance += direction.magnitude;
        AddRow(position, normal, side, snow);
        previous = position;
        mesh.SetVertices(vertices, 0, count);
        mesh.SetUVs(0, tread, 0, count);
        mesh.SetIndices(indices, 0, (count / columns - 1) * IndicesPerRow, MeshTopology.Triangles, 0);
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
