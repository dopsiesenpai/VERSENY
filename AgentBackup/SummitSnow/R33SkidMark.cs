using UnityEngine;

// Road-aligned rubber strips. Vertices stay in world space when the car moves.
public sealed class R33SkidMark : MonoBehaviour
{
    const int Capacity = 512;
    readonly Vector3[] vertices = new Vector3[Capacity];
    readonly Color[] colors = new Color[Capacity];
    readonly int[] indices = new int[(Capacity / 2 - 1) * 6];
    MaterialPropertyBlock block;
    Mesh mesh;
    MeshRenderer view;
    Vector3 previous;
    int count;
    bool first = true, ended;
    float expires;

    public bool Full => count >= Capacity;

    public void Initialize(Material material)
    {
        block = new MaterialPropertyBlock();
        mesh = new Mesh { name = "Drift rubber strip" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        view = gameObject.AddComponent<MeshRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        view.receiveShadows = false;
        for (int i = 0; i < Capacity; i++) colors[i] = Color.white;
        for (int pair = 1; pair < Capacity / 2; pair++)
        {
            int v = pair * 2, index = (pair - 1) * 6;
            indices[index] = v - 2; indices[index + 1] = v;
            indices[index + 2] = v - 1; indices[index + 3] = v - 1;
            indices[index + 4] = v; indices[index + 5] = v + 1;
        }
    }

    public void Add(Vector3 position, Vector3 normal)
    {
        if (first) { previous = position; first = false; return; }
        Vector3 direction = position - previous;
        if (direction.sqrMagnitude < .0036f || Full) return;
        Vector3 side = Vector3.Cross(normal, direction).normalized * .15f;
        if (count == 0)
        {
            vertices[count++] = previous - side;
            vertices[count++] = previous + side;
        }
        vertices[count++] = position - side;
        vertices[count++] = position + side;
        previous = position;
        mesh.SetVertices(vertices, 0, count);
        mesh.SetColors(colors, 0, count);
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
        block.SetColor("_Color", new Color(.006f, .006f, .008f, .95f * Mathf.Clamp01(left / 3f)));
        view.SetPropertyBlock(block);
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
}
