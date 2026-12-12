using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Bonkipelago.UI
{
    internal static class GreedShrinePreview
    {
        private const int IndexBufferOffset = 116;
        private const int VertexBufferOffset = 68;
        private const int VertexStride = 40;

        internal static RenderTexture Render(UnlockPreviewCamera camera, Material material)
        {
            var path = Path.Combine(Application.dataPath, "sharedassets2.assets");
            var assets = File.ReadAllBytes(path);
            var meshData = FindAsset(assets, "ShrineGreed");
            var textureData = FindAsset(assets, "FBX_Greed_Color");
            var mesh = new Mesh { name = "ShrineGreed" };
            Texture2D texture = null;
            try
            {
                ReadMesh(meshData, mesh);
                var width = BitConverter.ToInt32(textureData[24..]);
                var height = BitConverter.ToInt32(textureData[28..]);
                var format = (TextureFormat)BitConverter.ToInt32(textureData[40..]);
                var offset = BitConverter.ToInt64(textureData[112..]);
                var size = BitConverter.ToInt32(textureData[120..]);
                if (width != 128 || height != 128 || format != TextureFormat.RGBA32 || size < width * height * 4)
                    throw new InvalidDataException("Unexpected Greed Shrine texture layout");

                using var reader = new BinaryReader(File.OpenRead(path + ".resS"));
                if (offset < 0 || offset > reader.BaseStream.Length - size) throw new InvalidDataException("Invalid Greed Shrine texture offset");
                reader.BaseStream.Position = offset;
                var pixels = reader.ReadBytes(width * height * 4);
                if (pixels.Length != width * height * 4) throw new EndOfStreamException();
                texture = new Texture2D(width, height, format, false) { filterMode = FilterMode.Point };
                texture.LoadRawTextureData(pixels);
                texture.Apply();
                return camera.Render(mesh, new[] { material }, Color.white, texture);
            }
            finally
            {
                Object.Destroy(mesh);
                if (texture != null) Object.Destroy(texture);
            }
        }

        private static ReadOnlySpan<byte> FindAsset(ReadOnlySpan<byte> assets, string name)
        {
            var index = assets.IndexOf(Encoding.ASCII.GetBytes(name));
            if (index < 4 || BitConverter.ToInt32(assets[(index - 4)..]) != name.Length)
                throw new InvalidDataException("Missing map asset " + name);
            return assets[(index - 4)..];
        }

        private static void ReadMesh(ReadOnlySpan<byte> data, Mesh mesh)
        {
            var count = BitConverter.ToInt32(data[40..]);
            var indexCount = BitConverter.ToInt32(data[24..]);
            if (BitConverter.ToInt32(data[16..]) != 1 || count is <= 0 or > 65535 ||
                indexCount is <= 0 or > 65535 || indexCount % 3 != 0 ||
                BitConverter.ToInt32(data[(IndexBufferOffset - 4)..]) != indexCount * 2)
                throw new InvalidDataException("Unexpected Greed Shrine index layout");
            var indices = MemoryMarshal.Cast<byte, ushort>(data.Slice(IndexBufferOffset, indexCount * 2));
            var vertices = data[((IndexBufferOffset + indices.Length * 2 + 3) & ~3)..];
            if (BitConverter.ToInt32(vertices) != count || BitConverter.ToInt32(vertices[4..]) != 14 ||
                BitConverter.ToInt32(vertices[(VertexBufferOffset - 4)..]) != VertexStride * count)
                throw new InvalidDataException("Unexpected Greed Shrine vertex layout");

            var channels = vertices.Slice(8, 14 * 4);
            if (!channels[..8].SequenceEqual(new byte[] { 0, 0, 0, 3, 0, 12, 0, 3 }) ||
                !channels.Slice(16, 4).SequenceEqual(new byte[] { 0, 24, 0, 2 }))
                throw new InvalidDataException("Unsupported Greed Shrine position, normal or UV format");

            var triangles = new int[indexCount];
            for (var i = 0; i < triangles.Length; i++)
            {
                if (indices[i] >= count) throw new InvalidDataException("Invalid Greed Shrine triangle");
                triangles[i] = indices[i];
            }
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            for (var i = 0; i < count; i++)
            {
                var vertex = vertices.Slice(VertexBufferOffset + VertexStride * i, VertexStride);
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
    }
}
