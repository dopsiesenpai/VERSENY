using System.Collections.Generic;
using UnityEngine;

// Copy geometry only. Physics, audio listeners, checkpoint triggers and input never enter this tree.
internal sealed class RemoteCarView
{
    internal readonly Transform root;
    readonly Transform[] wheels = new Transform[4], hubs = new Transform[4];
    readonly List<DriveSample> buffer = new(12);
    readonly Color color;
    readonly MaterialPropertyBlock paint = new();
    readonly List<MeshRenderer> body = new();
    readonly List<MeshRenderer> lamps = new();
    float rotation;
    internal RemoteCarView(R33Drive car, int slot)
    {
        color = RacePanel.Colors[slot];
        root = new GameObject("Driver " + (slot + 1)).transform;
        var panels = car.transform.Find("Agera Body");
        var coating = panels ? panels.GetComponent<MeshRenderer>()?.sharedMaterial : null;
        var copies = new Dictionary<Transform, Transform> { [car.transform] = root };
        Transform Copy(Transform original)
        {
            if (copies.TryGetValue(original, out var existing)) return existing;
            var t = new GameObject(original.name).transform;
            copies.Add(original, t);
            t.SetParent(Copy(original.parent), false);
            t.localPosition = original.localPosition;
            t.localRotation = original.localRotation;
            t.localScale = original.localScale;
            return t;
        }
        foreach (var src in car.GetComponentsInChildren<MeshRenderer>())
        {
            if (!src.enabled || !src.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
            var go = Copy(src.transform).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = src.sharedMaterials;
            renderer.shadowCastingMode = src.shadowCastingMode;
            if (coating && src.sharedMaterial == coating) body.Add(renderer);
            if (src.name == "Agera Tail Rings" || (car.brakeLens && src.sharedMaterial == car.brakeLens)) lamps.Add(renderer);
        }
        for (int i = 0; i < 4; i++) { wheels[i] = Copy(car.spins[i]); hubs[i] = Copy(car.hubs[i]); }
        root.localScale = car.transform.lossyScale;
        root.gameObject.SetActive(false);
    }

    internal void Push(DriveSample next)
    {
        if (buffer.Count > 0)
        {
            var last = buffer[^1];
            if (next.sequence <= last.sequence) return;
            if (next.generation != last.generation || next.time - last.time > .5) buffer.Clear();
        }
        if (buffer.Count == 12) buffer.RemoveAt(0);
        buffer.Add(next);
    }

    internal void Draw(double now, Vector3 local)
    {
        if (buffer.Count == 0) return;
        double target = now - .1;
        while (buffer.Count > 1 && buffer[1].time <= target) buffer.RemoveAt(0);
        var a = buffer[0];
        var b = buffer.Count > 1 ? buffer[1] : a;
        float dt = (float)(target - a.time);
        float t = dt / Mathf.Max(.001f, (float)(b.time - a.time));
        var p = buffer.Count > 1 ? Vector3.Lerp(a.position, b.position, t) : a.position + a.velocity * Mathf.Clamp(dt, 0, .15f);
        root.SetPositionAndRotation(p, Quaternion.Slerp(a.rotation, b.rotation, t));
        bool visible = (p - local).sqrMagnitude > 5 && now - b.time < 2;
        if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        if (!visible) return;
        rotation = Mathf.Repeat(rotation + Vector3.Dot(a.velocity, root.forward) * Time.deltaTime * 170f, 360);
        for (int i = 0; i < 4; i++)
        {
            wheels[i].localRotation = Quaternion.Euler(rotation, 0, 0);
            if (i < 2) hubs[i].localRotation = Quaternion.Euler(0, a.steer, 0);
        }
        paint.SetColor("_BaseColor", color);
        paint.SetColor("_EmissionColor", color * (a.boost ? .55f : .06f));
        foreach (var part in body) part.SetPropertyBlock(paint);
        paint.Clear();
        paint.SetColor("_BaseColor", a.brake ? new Color(3.2f, .025f, .012f) : new Color(.93f, .009f, .005f));
        paint.SetColor("_EmissionColor", Color.red * (a.brake ? 6f : .3f));
        foreach (var lamp in lamps) lamp.SetPropertyBlock(paint);
        paint.Clear();
    }
}
