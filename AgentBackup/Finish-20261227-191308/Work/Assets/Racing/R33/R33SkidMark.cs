using UnityEngine;

// World-space sections follow the contact path. Snow and asphalt use different profiles.
public sealed class R33SkidMark : MonoBehaviour
{
    const int Rows = 256;
    bool dirty;
    System.Collections.Generic.Stack<R33SkidMark> pool;

    internal static R33SkidMark Rent(Material material, bool snow, System.Collections.Generic.Stack<R33SkidMark> cache)
    {
        while (cache.Count > 0)
        {
            var strip = cache.Pop();
            if (!strip) continue;
            strip.count = 0;
            strip.distance = 0;
            strip.first = true;
            strip.ended = strip.dirty = false;
            strip.mesh.Clear();
            strip.view.sharedMaterial = material;
            strip.view.SetPropertyBlock(null);
            strip.gameObject.SetActive(true);
            return strip;
        }
        var fresh = new GameObject(snow ? "Packed snow track" : "Rubber track").AddComponent<R33SkidMark>();
        fresh.Initialize(material, snow);
        fresh.pool = cache;
        return fresh;
    }
    // Half section from packed center to undisturbed snow, in metres above asphalt.
    static readonly Vector2[] Profile = {
        new(0, .026f), new(.045f, .015f), new(.095f, .018f), new(.13f, .023f),
        new(.15f, .052f), new(.183f, .093f), new(.218f, .078f), new(.28f, RidgeSnow.Depth)
    };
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
        columns = snowTrack ? Profile.Length * 2 - 1 : 2;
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

    private void AddRow(Vector3 center, Vector3 normal, Vector3 side, float snow, float slide)
    {
        if (!SnowTrack)
        {
            tread[count] = new Vector4(0, distance, 0, 1);
            vertices[count++] = center - side * .15f;
            tread[count] = new Vector4(1, distance, 0, 1);
            vertices[count++] = center + side * .15f;
            return;
        }

        Vector3 road = center - normal * .023f;
        for (int i = 0; i < columns; i++)
        {
            int offset = i - Profile.Length + 1;
            Vector2 section = Profile[Mathf.Abs(offset)];
            float sign = Mathf.Sign(offset);
            float across = section.x * sign;
            float height = section.y;
            float width = 1f + .16f * Mathf.Abs(slide);
            if (height > RidgeSnow.Depth)
            {
                float noise = Mathf.PerlinNoise(distance * 2.4f, 5f + sign) - .5f;
                height += noise * .034f + slide * sign * .018f;
                width += noise * .075f;
            }
            tread[count] = new Vector4(across, distance, snow, 0);
            vertices[count++] = road + side * (across * width) + normal * Mathf.Lerp(.012f, height, snow);
        }
    }

    public void Add(Vector3 position, Vector3 normal, float snow, float slide)
    {
        if (first) { previous = position; first = false; return; }
        Vector3 direction = position - previous;
        if (direction.sqrMagnitude < .0036f || Full) return;
        Vector3 side = Vector3.Cross(normal, direction).normalized;
        if (count == 0) AddRow(previous, normal, side, snow, slide);
        distance += direction.magnitude;
        AddRow(position, normal, side, snow, slide);
        previous = position;
        dirty = true;
    }

    void LateUpdate()
    {
        if (!dirty) return;
        dirty = false;
        mesh.SetVertices(vertices, 0, count);
        mesh.SetUVs(0, tread, 0, count);
        mesh.SetIndices(indices, 0, (count / columns - 1) * IndicesPerRow, MeshTopology.Triangles, 0);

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
        if (left > 3f) return;
        if (left <= 0)
        {
            if (pool == null || pool.Count >= 8) Destroy(gameObject);
            else
            {
                gameObject.SetActive(false);
                pool.Push(this);
            }
            return;
        }
        block ??= new MaterialPropertyBlock();
        block.SetColor("_Color", new Color(.006f, .006f, .008f, .95f * Mathf.Clamp01(left / 3f)));
        view.SetPropertyBlock(block);
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
}
