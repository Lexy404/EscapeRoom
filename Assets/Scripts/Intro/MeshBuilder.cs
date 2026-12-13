using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Small helper for building procedural meshes (tubes along polylines, noisy blobs, quads).
/// Used by the forest generator and the fall chute.
/// </summary>
public class MeshBuilder
{
    public readonly List<Vector3> vertices = new List<Vector3>();
    public readonly List<Vector3> normals = new List<Vector3>();
    public readonly List<Vector2> uvs = new List<Vector2>();
    public readonly List<int> triangles = new List<int>();

    public int VertexCount => vertices.Count;

    public void Clear()
    {
        vertices.Clear();
        normals.Clear();
        uvs.Clear();
        triangles.Clear();
    }

    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name };
        if (vertices.Count > 65000)
            mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Adds a tube following <paramref name="points"/> with per-point radii.
    /// Frames are parallel-transported so the tube does not twist.
    /// </summary>
    /// <param name="inward">Faces point inside (for tunnels the camera travels through).</param>
    /// <param name="radiusNoise">Optional extra radius per (pointIndex, angle01).</param>
    /// <param name="capEnd">Close the last ring with a cone tip.</param>
    public void AddTube(IList<Vector3> points, IList<float> radii, int sides, float uvLengthScale,
        bool inward = false, System.Func<int, float, float> radiusNoise = null, bool capEnd = false,
        Vector3? initialNormal = null)
    {
        int count = points.Count;
        if (count < 2)
            return;

        int start = vertices.Count;
        var tangent = (points[1] - points[0]).normalized;
        var normal = initialNormal ?? AnyPerpendicular(tangent);
        normal = Vector3.ProjectOnPlane(normal, tangent).normalized;
        if (normal.sqrMagnitude < 1e-6f)
            normal = AnyPerpendicular(tangent);

        float length = 0f;
        for (int i = 0; i < count; i++)
        {
            Vector3 newTangent;
            if (i == 0)
                newTangent = (points[1] - points[0]).normalized;
            else if (i == count - 1)
                newTangent = (points[i] - points[i - 1]).normalized;
            else
                newTangent = (points[i + 1] - points[i - 1]).normalized;

            if (i > 0)
            {
                length += Vector3.Distance(points[i], points[i - 1]);
                // Parallel transport of the normal.
                var rotation = Quaternion.FromToRotation(tangent, newTangent);
                normal = rotation * normal;
                normal = Vector3.ProjectOnPlane(normal, newTangent).normalized;
            }
            tangent = newTangent;
            var binormal = Vector3.Cross(tangent, normal);

            for (int s = 0; s <= sides; s++)
            {
                float a01 = (float)s / sides;
                float angle = a01 * Mathf.PI * 2f;
                var dir = Mathf.Cos(angle) * normal + Mathf.Sin(angle) * binormal;
                float r = radii[i] + (radiusNoise != null ? radiusNoise(i, a01 % 1f) : 0f);
                vertices.Add(points[i] + dir * r);
                normals.Add(inward ? -dir : dir);
                uvs.Add(new Vector2(a01, length * uvLengthScale));
            }
        }

        int ring = sides + 1;
        for (int i = 0; i < count - 1; i++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = start + i * ring + s;
                int b = a + 1;
                int c = a + ring;
                int d = c + 1;
                // Unity front faces: cross(v1 - v0, v2 - v0) points toward the viewer.
                // Along the ring the angle grows so that cross(tangent, angular) points inward.
                if (inward)
                {
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
                else
                {
                    triangles.Add(a); triangles.Add(b); triangles.Add(c);
                    triangles.Add(b); triangles.Add(d); triangles.Add(c);
                }
            }
        }

        if (capEnd)
        {
            int tip = vertices.Count;
            vertices.Add(points[count - 1] + tangent * radii[count - 1] * 1.5f);
            normals.Add(tangent);
            uvs.Add(new Vector2(0.5f, length * uvLengthScale + 0.1f));
            int last = start + (count - 1) * ring;
            for (int s = 0; s < sides; s++)
            {
                triangles.Add(last + s);
                triangles.Add(last + s + 1);
                triangles.Add(tip);
            }
        }
    }

    /// <summary>Adds a noise-displaced, roughly spherical blob (rocks, foliage clumps, fungi).</summary>
    public void AddBlob(Vector3 center, Vector3 scale, Quaternion rotation, float roughness, int seed, int rings = 5, int sides = 7)
    {
        int start = vertices.Count;
        for (int r = 0; r <= rings; r++)
        {
            float v = (float)r / rings;
            float phi = v * Mathf.PI;
            for (int s = 0; s <= sides; s++)
            {
                float u = (float)s / sides;
                float theta = u * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                float n = Mathf.PerlinNoise(dir.x * 1.7f + seed * 0.37f, dir.y * 1.7f + dir.z * 1.3f + seed * 0.11f);
                float k = 1f + (n - 0.5f) * 2f * roughness;
                var local = Vector3.Scale(dir * k, scale);
                vertices.Add(center + rotation * local);
                normals.Add((rotation * Vector3.Scale(dir, new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z))).normalized);
                uvs.Add(new Vector2(u * 2f, v));
            }
        }

        int ring = sides + 1;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = start + r * ring + s;
                int b = a + 1;
                int c = a + ring;
                int d = c + 1;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }
        }
    }

    /// <summary>Adds a flat, slightly rough disc facing <paramref name="normal"/> (end caps of logs).</summary>
    public void AddDisc(Vector3 center, Vector3 normal, float radius, int sides, float roughness = 0.08f)
    {
        normal = normal.normalized;
        var u = AnyPerpendicular(normal);
        var v = Vector3.Cross(normal, u);
        int start = vertices.Count;
        vertices.Add(center);
        normals.Add(normal);
        uvs.Add(new Vector2(0.5f, 0.5f));
        for (int s = 0; s <= sides; s++)
        {
            float a = (float)s / sides * Mathf.PI * 2f;
            float r = radius * (1f + (Mathf.PerlinNoise(Mathf.Cos(a) + center.x, Mathf.Sin(a) + center.z) - 0.5f) * 2f * roughness);
            var dir = Mathf.Cos(a) * u + Mathf.Sin(a) * v;
            vertices.Add(center + dir * r);
            normals.Add(normal);
            uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }
        for (int s = 0; s < sides; s++)
        {
            // Front face where cross(v1 - v0, v2 - v0) points; cross(dir_s, dir_s+1) = normal.
            triangles.Add(start);
            triangles.Add(start + 1 + s);
            triangles.Add(start + 2 + s);
        }
    }

    /// <summary>Adds a single quad (two-sided if requested).</summary>
    public void AddQuad(Vector3 center, Vector3 right, Vector3 up, bool twoSided)
    {
        int start = vertices.Count;
        var n = Vector3.Cross(right, up).normalized;
        vertices.Add(center - right - up); vertices.Add(center + right - up);
        vertices.Add(center + right + up); vertices.Add(center - right + up);
        for (int i = 0; i < 4; i++) normals.Add(-n);
        uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
        triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
        if (twoSided)
        {
            triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
        }
    }

    public static Vector3 AnyPerpendicular(Vector3 v)
    {
        var p = Vector3.Cross(v, Vector3.up);
        if (p.sqrMagnitude < 1e-4f)
            p = Vector3.Cross(v, Vector3.right);
        return p.normalized;
    }
}
