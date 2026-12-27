var g=GameObject.Find("MidnightRidge"); return g ? g.GetComponentsInChildren<MeshRenderer>().Take(20).Select(r=>r.name+" "+r.sharedMaterial?.name+" "+r.bounds).ToArray():new[]{"none"};
