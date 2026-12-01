using System.Collections.Generic;
using UnityEngine;

// Uma única fita VHS quebrada em 6 pedaços (3 colunas x 2 linhas, cortes tortos e bordas lascadas).
// Cada coletável é um desses pedaços, com sua parte do rótulo, do carretel e da fita magnética solta.
public static class TapeFragment
{
    private const float HalfW = 0.095f, HalfD = 0.0525f, Thick = 0.025f;
    private const float Scale = 1.8f;

    private static readonly Vector2[][] Cuts =
    {
        new[] { new Vector2(-0.035f, HalfD), new Vector2(-0.022f, -HalfD) },
        new[] { new Vector2(0.028f, HalfD), new Vector2(0.041f, -HalfD) },
        new[] { new Vector2(-HalfW, 0.009f), new Vector2(HalfW, -0.007f) },
    };

    private static readonly Vector2[] Hubs = { new Vector2(-0.042f, -0.014f), new Vector2(0.042f, -0.014f) };

    private static Material shell, label, hub, ribbon;

    private static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }

    public static void Build(Transform root, int index)
    {
        Materials();
        int col = index % 3, row = (index / 3) % 2;

        List<Vector2> poly = new List<Vector2> { new Vector2(-HalfW, -HalfD), new Vector2(-HalfW, HalfD), new Vector2(HalfW, HalfD), new Vector2(HalfW, -HalfD) };
        if (col == 0) poly = Clip(poly, Cuts[0], new Vector2(-HalfW, 0f));
        if (col == 1) { poly = Clip(poly, Cuts[0], new Vector2(HalfW, 0f)); poly = Clip(poly, Cuts[1], new Vector2(-HalfW, 0f)); }
        if (col == 2) poly = Clip(poly, Cuts[1], new Vector2(HalfW, 0f));
        poly = Clip(poly, Cuts[2], new Vector2(0f, row == 0 ? HalfD : -HalfD));

        Vector2 c = Vector2.zero;
        foreach (Vector2 p in poly) c += p;
        c /= poly.Count;

        Transform body = new GameObject("Pedaco").transform;
        body.SetParent(root, false);
        body.localScale = Vector3.one * Scale;
        body.localRotation = Quaternion.Euler(index % 2 == 0 ? 7f : -6f, index * 23f, index % 3 == 1 ? 5f : -4f);

        System.Random rng = new System.Random(1975 + index * 31);
        List<Vector2> jagged = Jag(poly, rng);
        Piece(body, "Casco", jagged, c, -Thick * 0.5f, Thick * 0.5f, shell);

        List<Vector2> lab = new List<Vector2>(poly);
        lab = Clip(lab, new[] { new Vector2(-0.07f, -1f), new Vector2(-0.07f, 1f) }, new Vector2(1f, 0f));
        lab = Clip(lab, new[] { new Vector2(0.07f, -1f), new Vector2(0.07f, 1f) }, new Vector2(-1f, 0f));
        lab = Clip(lab, new[] { new Vector2(-1f, 0.014f), new Vector2(1f, 0.014f) }, new Vector2(0f, 1f));
        lab = Clip(lab, new[] { new Vector2(-1f, 0.045f), new Vector2(1f, 0.045f) }, new Vector2(0f, -1f));
        if (lab.Count >= 3 && Mathf.Abs(Area(lab)) > 1e-5f)
            Piece(body, "Rotulo", lab, c, Thick * 0.5f, Thick * 0.5f + 0.0012f, label);

        foreach (Vector2 h in Hubs)
        {
            if (!Inside(poly, h)) continue;
            GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Kill(cyl.GetComponent<Collider>());
            cyl.name = "Carretel";
            cyl.transform.SetParent(body, false);
            cyl.transform.localPosition = new Vector3(h.x - c.x, 0.0015f, h.y - c.y);
            cyl.transform.localScale = new Vector3(0.024f, Thick * 0.56f, 0.024f);
            cyl.GetComponent<Renderer>().sharedMaterial = hub;
        }

        Ribbon(body, poly, c, rng);
    }

    private static void Materials()
    {
        if (shell != null) return;
        shell = Mat(new Color(0.055f, 0.055f, 0.06f), 0.35f);
        shell.name = "FitaCasco";
        label = Mat(new Color(0.92f, 0.9f, 0.84f), 0.1f);
        label.name = "FitaRotulo";
        hub = Mat(new Color(0.85f, 0.85f, 0.82f), 0.3f);
        hub.name = "FitaCarretel";
        ribbon = Mat(new Color(0.22f, 0.15f, 0.09f), 0.75f);
        ribbon.name = "FitaMagnetica";
    }

    private static Material Mat(Color color, float smooth)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        Material m = s != null ? new Material(s) : new Material(Shader.Find("Standard"));
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        return m;
    }

    // Fita magnética solta saindo da borda quebrada.
    private static void Ribbon(Transform body, List<Vector2> poly, Vector2 c, System.Random rng)
    {
        Vector2 a = poly[0], b = poly[1];
        float best = -1f;
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
            if (OnBorder(p, q)) continue;
            float len = (q - p).sqrMagnitude;
            if (len > best) { best = len; a = p; b = q; }
        }
        Vector2 mid = (a + b) * 0.5f;
        Vector2 dir = mid - c;
        dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.right;
        Vector3 pos = new Vector3(mid.x - c.x, 0f, mid.y - c.y);
        float heading = Mathf.Atan2(dir.y, dir.x);
        float bend = (float)(rng.NextDouble() < 0.5 ? -1 : 1) * 0.55f;
        for (int i = 0; i < 7; i++)
        {
            const float seg = 0.012f;
            Vector3 step = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading)) * seg;
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Kill(s.GetComponent<Collider>());
            s.name = "FitaMagnetica";
            s.transform.SetParent(body, false);
            s.transform.localPosition = pos + step * 0.5f + Vector3.up * (Mathf.Sin(i * 1.3f) * 0.002f - 0.004f);
            s.transform.localRotation = Quaternion.Euler(Mathf.Sin(i * 0.9f) * 25f, -heading * Mathf.Rad2Deg, 0f);
            s.transform.localScale = new Vector3(seg * 1.1f, 0.0006f, 0.0125f);
            s.GetComponent<Renderer>().sharedMaterial = ribbon;
            pos += step;
            heading += bend * (0.6f + (float)rng.NextDouble() * 0.6f);
        }
    }

    private static void Piece(Transform parent, string name, List<Vector2> poly, Vector2 c, float y0, float y1, Material mat)
    {
        List<Vector3> v = new List<Vector3>();
        List<int> tris = new List<int>();
        int n = poly.Count;
        Vector3 L(Vector2 p, float y) => new Vector3(p.x - c.x, y, p.y - c.y);

        Vector2 center = Vector2.zero;
        foreach (Vector2 p in poly) center += p;
        center /= n;
        bool ccw = Area(poly) > 0f;

        // tampa de cima e de baixo (leque a partir do centro)
        int top = v.Count;
        v.Add(L(center, y1));
        for (int i = 0; i < n; i++) v.Add(L(poly[i], y1));
        for (int i = 0; i < n; i++)
        {
            int a = top + 1 + i, b = top + 1 + (i + 1) % n;
            if (ccw) tris.AddRange(new[] { top, b, a }); else tris.AddRange(new[] { top, a, b });
        }
        int bot = v.Count;
        v.Add(L(center, y0));
        for (int i = 0; i < n; i++) v.Add(L(poly[i], y0));
        for (int i = 0; i < n; i++)
        {
            int a = bot + 1 + i, b = bot + 1 + (i + 1) % n;
            if (ccw) tris.AddRange(new[] { bot, a, b }); else tris.AddRange(new[] { bot, b, a });
        }
        // laterais (vértices próprios para ficar facetado)
        for (int i = 0; i < n; i++)
        {
            Vector2 p = poly[i], q = poly[(i + 1) % n];
            int s = v.Count;
            v.Add(L(p, y0)); v.Add(L(q, y0)); v.Add(L(q, y1)); v.Add(L(p, y1));
            if (ccw) tris.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            else tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }

        Mesh mesh = new Mesh { name = name };
        mesh.SetVertices(v);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // Bordas de quebra ganham dentes; bordas originais da fita ficam retas.
    private static List<Vector2> Jag(List<Vector2> poly, System.Random rng)
    {
        List<Vector2> o = new List<Vector2>();
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
            o.Add(p);
            if (OnBorder(p, q)) continue;
            Vector2 d = q - p;
            Vector2 nrm = new Vector2(-d.y, d.x).normalized;
            const int teeth = 4;
            for (int k = 1; k < teeth; k++)
            {
                float j = ((float)rng.NextDouble() * 2f - 1f) * 0.0035f;
                o.Add(p + d * (k / (float)teeth) + nrm * j);
            }
        }
        return o;
    }

    private static bool OnBorder(Vector2 p, Vector2 q)
    {
        const float e = 1e-4f;
        return (Mathf.Abs(Mathf.Abs(p.x) - HalfW) < e && Mathf.Abs(p.x - q.x) < e) ||
               (Mathf.Abs(Mathf.Abs(p.y) - HalfD) < e && Mathf.Abs(p.y - q.y) < e);
    }

    private static List<Vector2> Clip(List<Vector2> poly, Vector2[] line, Vector2 keep)
    {
        Vector2 a = line[0], b = line[1];
        float side = Mathf.Sign(Cross(b - a, keep - a));
        List<Vector2> o = new List<Vector2>();
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
            float dp = Cross(b - a, p - a) * side, dq = Cross(b - a, q - a) * side;
            if (dp >= 0f) o.Add(p);
            if ((dp >= 0f) != (dq >= 0f))
            {
                float t = dp / (dp - dq);
                o.Add(p + (q - p) * t);
            }
        }
        return o;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private static float Area(List<Vector2> poly)
    {
        float s = 0f;
        for (int i = 0; i < poly.Count; i++) s += Cross(poly[i], poly[(i + 1) % poly.Count]);
        return s * 0.5f;
    }

    private static bool Inside(List<Vector2> poly, Vector2 p)
    {
        float sign = 0f;
        for (int i = 0; i < poly.Count; i++)
        {
            float c = Cross(poly[(i + 1) % poly.Count] - poly[i], p - poly[i]);
            if (Mathf.Abs(c) < 1e-9f) continue;
            if (sign == 0f) sign = Mathf.Sign(c);
            else if (Mathf.Sign(c) != sign) return false;
        }
        return true;
    }
}
