using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Bonkipelago.UI
{
    internal static class MapModelPreview
    {
        private const int IndexBufferOffset = 116;
        private const int VertexBufferOffset = 68;

        internal static RenderTexture Render(UnlockPreviewCamera camera, Material shaderSource, string source)
        {
            var tumbleweed = source == "m_tumbleweed 1";
            var path = Path.Combine(Application.dataPath, "sharedassets2.assets");
            var assets = File.ReadAllBytes(path);
            var mesh = new Mesh { name = tumbleweed ? "Icosphere" : "ShrineGreed" };
            Texture2D texture = null;
            Material material = null;
            try
            {
                ReadMesh(FindAsset(assets, mesh.name), mesh, tumbleweed ? 32 : 40);
                var textureData = FindAsset(assets, tumbleweed ? "sprite_0097" : "FBX_Greed_Color");
                texture = ReadTexture(path, textureData, tumbleweed);
                if (!tumbleweed)
                    return camera.Render(mesh, new[] { shaderSource }, Color.white, texture);

                material = new Material(shaderSource) { name = source };
                ApplyTumbleweedMaterial(material, FindAsset(assets, source));
                return camera.Render(mesh, new[] { material }, null, texture);
            }
            finally
            {
                Object.Destroy(mesh);
                if (texture != null) Object.Destroy(texture);
                if (material != null) Object.Destroy(material);
            }
        }

        private static void ApplyTumbleweedMaterial(Material material, ReadOnlySpan<byte> data)
        {
            data = data[..4096];
            material.EnableKeyword("_MK_ALPHA_CLIPPING");
            material.EnableKeyword("_MK_SPECULAR_ISOTROPIC");
            material.EnableKeyword("_MK_VERTEX_ANIMATION_SINE");
            material.EnableKeyword("_MK_VERTEX_ANIMATION_STUTTER");
            foreach (var key in new[] { "_AlphaCutoff", "_OutlineSize", "_RenderFace", "_VertexAnimationIntensity", "_IndirectFade" })
                material.SetFloat(key, BitConverter.ToSingle(Property(data, key)));
            foreach (var key in new[] { "_AlbedoColor", "_OutlineColor", "_GoochDarkColor" })
                material.SetColor(key, MemoryMarshal.Read<Color>(Property(data, key)));
            material.SetVector("_VertexAnimationFrequency", MemoryMarshal.Read<Vector4>(Property(data, "_VertexAnimationFrequency")));
        }

        private static ReadOnlySpan<byte> Property(ReadOnlySpan<byte> data, string name) =>
            FindAsset(data, name)[Align4(sizeof(int) + name.Length)..];

        private static Texture2D ReadTexture(string path, ReadOnlySpan<byte> data, bool tumbleweed)
        {
            var header = data[Align4(sizeof(int) + BitConverter.ToInt32(data))..];
            var width = BitConverter.ToInt32(header[4..]);
            var height = BitConverter.ToInt32(header[8..]);
            var format = (TextureFormat)BitConverter.ToInt32(header[20..]);
            var offset = BitConverter.ToInt64(header[92..]);
            var size = BitConverter.ToInt32(header[100..]);
            var edge = tumbleweed ? 1024 : 128;
            var bytes = edge * edge * (tumbleweed ? 1 : 4);
            if (width != edge || height != edge || format != (tumbleweed ? TextureFormat.DXT5 : TextureFormat.RGBA32) || size < bytes)
                throw new InvalidDataException("Unexpected map texture layout");

            using var reader = new BinaryReader(File.OpenRead(path + ".resS"));
            if (offset < 0 || offset > reader.BaseStream.Length - size) throw new InvalidDataException("Invalid map texture offset");
            reader.BaseStream.Position = offset;
            var pixels = reader.ReadBytes(bytes);
            if (pixels.Length != bytes) throw new EndOfStreamException();
            var texture = new Texture2D(width, height, format, false) { filterMode = FilterMode.Point };
            try
            {
                texture.LoadRawTextureData(pixels);
                texture.Apply();
                return texture;
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
        }

        private static ReadOnlySpan<byte> FindAsset(ReadOnlySpan<byte> assets, string name)
        {
            var index = assets.IndexOf(Encoding.ASCII.GetBytes(name));
            if (index < 4 || BitConverter.ToInt32(assets[(index - 4)..]) != name.Length)
                throw new InvalidDataException("Missing map asset " + name);
            return assets[(index - 4)..];
        }

        private static void ReadMesh(ReadOnlySpan<byte> data, Mesh mesh, int vertexStride)
        {
            var count = BitConverter.ToInt32(data[40..]);
            var indexCount = BitConverter.ToInt32(data[24..]);
            if (BitConverter.ToInt32(data[16..]) != 1 || count is <= 0 or > 65535 ||
                indexCount is <= 0 or > 65535 || indexCount % 3 != 0 ||
                BitConverter.ToInt32(data[(IndexBufferOffset - 4)..]) != indexCount * 2)
                throw new InvalidDataException("Unexpected map mesh index layout");
            var indices = MemoryMarshal.Cast<byte, ushort>(data.Slice(IndexBufferOffset, indexCount * 2));
            var vertices = data[Align4(IndexBufferOffset + indices.Length * sizeof(ushort))..];
            if (BitConverter.ToInt32(vertices) != count || BitConverter.ToInt32(vertices[4..]) != 14 ||
                BitConverter.ToInt32(vertices[(VertexBufferOffset - 4)..]) != vertexStride * count)
                throw new InvalidDataException("Unexpected map mesh vertex layout");

            var channels = vertices.Slice(8, 14 * 4);
            if (!channels[..8].SequenceEqual(new byte[] { 0, 0, 0, 3, 0, 12, 0, 3 }) ||
                !channels.Slice(16, 4).SequenceEqual(new byte[] { 0, 24, 0, 2 }))
                throw new InvalidDataException("Unsupported map mesh position, normal or UV format");

            var triangles = new int[indexCount];
            for (var i = 0; i < triangles.Length; i++)
            {
                if (indices[i] >= count) throw new InvalidDataException("Invalid map mesh triangle");
                triangles[i] = indices[i];
            }
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                var vertex = vertices.Slice(VertexBufferOffset + vertexStride * i, vertexStride);
                positions[i] = MemoryMarshal.Read<Vector3>(vertex);
                normals[i] = MemoryMarshal.Read<Vector3>(vertex[12..]);
                uv[i] = MemoryMarshal.Read<Vector2>(vertex[24..]);
            }
            mesh.vertices = positions;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
        }

        private static int Align4(int offset)
        {
            var remainder = offset % 4;
            return remainder == 0 ? offset : offset + (4 - remainder);
        }
    }
}
