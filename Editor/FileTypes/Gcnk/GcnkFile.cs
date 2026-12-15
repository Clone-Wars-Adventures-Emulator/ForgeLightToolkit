// Uncomment to serialize the Index and Vertex buffer into the saved unity asset
//#define DEBUG_GCNK

using Ionic.Zlib;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor.AssetImporters;
using ForgeLightToolkit.Editor.FileTypes.Gck2;
using ForgeLightToolkit.Editor.FileTypes.Gzne;

namespace ForgeLightToolkit.Editor.FileTypes.Gcnk {
    public class GcnkFile : ScriptableObject {
        public int Version;

        public Vector2Int Coords;

        public List<Tile> Tiles = new();
        public Texture2D DetailMask;
        public List<ExportRenderBatch> ExportRenderBatches = new();

#if !DEBUG_GCNK
        [NonSerialized]
#endif
        public ushort[] IndexBuffer;
#if !DEBUG_GCNK
        [NonSerialized]
#endif
        public Vertex[] VertexBuffer;

        public Mesh Mesh;

        public List<Vector4> BvhCenters = new();
        public List<Vector4> BvhSizes = new();
        public List<int> Depth = new();

        public bool Load(string filePath, out bool empty) {
            name = Path.GetFileNameWithoutExtension(filePath);

            var reader = new Reader(File.OpenRead(filePath));
            if (reader.Remaining == 5) {
                empty = true;
                return false;
            }
            empty = false;

            var magic = new string(reader.ReadChars(4));
            if (magic != "GCNK") {
                return false;
            }

            Version = reader.ReadInt32();
            if (Version is < 0 or > 6) {
                return false;
            }

            var chunkUncompressedLength = reader.ReadInt32();
            var chunkCompressedLength = reader.ReadInt32();

            var chunkCompressedData = reader.ReadBytes(chunkCompressedLength);

            var chunkDecompressedStream = new MemoryStream();

            using (var compressedStream = new MemoryStream(chunkCompressedData))
            using (var zlibStream = new ZlibStream(compressedStream, CompressionMode.Decompress)) {
                zlibStream.CopyTo(chunkDecompressedStream);
            }

            if (chunkDecompressedStream.Position != chunkUncompressedLength) {
                return false;
            }

            chunkDecompressedStream.Position = 0;

            if (!LoadChunk(chunkDecompressedStream)) {
                return false;
            }

            var collisionUncompressedLength = reader.ReadInt32();
            var collisionCompressedLength = reader.ReadInt32();

            var collisionCompressedData = reader.ReadBytes(collisionCompressedLength);

            var collisionDecompressedStream = new MemoryStream();

            using (var compressedStream = new MemoryStream(collisionCompressedData))
            using (var zlibStream = new ZlibStream(compressedStream, CompressionMode.Decompress)) {
                zlibStream.CopyTo(collisionDecompressedStream);
            }

            if (collisionDecompressedStream.Position != collisionUncompressedLength) {
                return false;
            }

            collisionDecompressedStream.Position = 0;

            if (!LoadCollision(collisionDecompressedStream)) {
                return false;
            }

            if (!CreateChunkMesh()) {
                return false;
            }

            return true;
        }

        private bool LoadChunk(Stream chunkStream) {
            var reader = new Reader(chunkStream);

            var tileCount = reader.ReadInt32();
            for (var i = 0; i < tileCount; i++) {
                var tile = new Tile(Version);
                tile.Deserialize(reader);

                if (i == 0) {
                    Coords = tile.Coords;
                }

                Tiles.Add(tile);
            }

            var exportRenderBatchCount = reader.ReadInt32();
            for (var i = 0; i < exportRenderBatchCount; i++) {
                var exportRenderBatch = new ExportRenderBatch();
                exportRenderBatch.Deserialize(reader);

                ExportRenderBatches.Add(exportRenderBatch);
            }

            var detailMaskCount = reader.ReadInt32();
            if (detailMaskCount > 0) {
                if (Version < 4) {
                    throw new NotImplementedException();
                } else {
                    var detailMaskSize = reader.ReadInt32();

                    if (detailMaskCount == 1) {
                        var data = new byte[detailMaskSize * detailMaskSize * 2 / 2];

                        for (var i = 0; i < data.Length; i += 2) {
                            var pixel = reader.ReadByte();

                            data[i] = (byte) ((pixel >> 4) * 16);
                            data[i + 1] = (byte) ((pixel & 15) * 16);
                        }

                        DetailMask = new Texture2D(detailMaskSize, detailMaskSize, TextureFormat.R8, false) {
                            name = name
                        };

                        DetailMask.LoadRawTextureData(data);
                        DetailMask.Apply();
                    } else if (detailMaskCount == 2) {
                        var data = new byte[detailMaskSize * detailMaskSize * 4 / 2];

                        for (var i = 0; i < data.Length; i += 2) {
                            data[i + 1] = reader.ReadByte();
                        }

                        DetailMask = new Texture2D(detailMaskSize, detailMaskSize, TextureFormat.ARGB4444, false) {
                            name = name
                        };

                        DetailMask.LoadRawTextureData(data);
                        DetailMask.Apply();
                    } else if (detailMaskCount == 4) {
                        var data = reader.ReadBytes(detailMaskSize * detailMaskSize * 4 / 2);

                        DetailMask = new Texture2D(detailMaskSize, detailMaskSize, TextureFormat.ARGB4444, false) {
                            name = name
                        };

                        DetailMask.LoadRawTextureData(data);
                        DetailMask.Apply();
                    } else {
                        reader.Skip(detailMaskSize * detailMaskSize * detailMaskCount / 2);

                        Debug.Log($"Unknown Detail Mask Count: {detailMaskCount} File: {name}");
                    }
                }
            }

            var indexBufferCount = reader.ReadInt32();
            IndexBuffer = new ushort[indexBufferCount];
            for (int i = 0; i < IndexBuffer.Length; i++) {
                IndexBuffer[i] = reader.ReadUInt16();
            }

            if (!reader.IsLittleEndian) {
                var unknown = reader.ReadInt32();
                reader.Skip(unknown);
            }

            var vertexBufferCount = reader.ReadInt32();
            VertexBuffer = new Vertex[vertexBufferCount];
            for (var i = 0; i < VertexBuffer.Length; i++) {
                var vertexBuffer = new Vertex();
                vertexBuffer.Deserialize(reader);

                VertexBuffer[i] = vertexBuffer;
            }

            return true;
        }

        private bool LoadCollision(Stream collisionStream) {
            var reader = new Reader(collisionStream);

            while (!reader.ReachedEnd && reader.ReadInt32() > 0) {
                reader.Skip(28);
                var aabbMin = reader.ReadVector4();
                var aabbMax = reader.ReadVector4();
                var quantization = reader.ReadVector4();
                var bulletVersion = reader.ReadInt32();
                var nodeCount = reader.ReadInt32();
                var useQuantization = reader.ReadByte() != 0;

                reader.Skip(83);
                var traversalMode = reader.ReadInt32();
                reader.Skip(20);
                var subtreeHeaderCount = reader.ReadInt32();
                reader.Skip(8);

                int?[] escapeIndices = new int?[nodeCount];

                for (var i = 0; i < nodeCount; i++) {
                    Vector3 size;
                    Vector3 center;
                    int? escapeIndex = null;
                    if (useQuantization) {
                        var aabbMinX = reader.ReadUInt16();
                        var aabbMinY = reader.ReadUInt16();
                        var aabbMinZ = reader.ReadUInt16();
                        var aabbMaxX = reader.ReadUInt16();
                        var aabbMaxY = reader.ReadUInt16();
                        var aabbMaxZ = reader.ReadUInt16();
                        var escapeOrTriangleIndex = reader.ReadInt32();
                        if (escapeOrTriangleIndex < 0) {
                            escapeIndex = -escapeOrTriangleIndex;
                        }

                        size = new Vector3(
                            (aabbMaxX - aabbMinX) / quantization.x,
                            (aabbMaxY - aabbMinY) / quantization.y,
                            (aabbMaxZ - aabbMinZ) / quantization.z
                        );
                        center = new Vector3(
                            aabbMinX / quantization.x + size.x / 2.0f + aabbMin.x,
                            aabbMinY / quantization.y + size.y / 2.0f + aabbMin.y,
                            aabbMinZ / quantization.z + size.z / 2.0f + aabbMin.z
                        );
                    } else {
                        var aabbMinNode = reader.ReadVector4();
                        var aabbMaxNode = reader.ReadVector4();
                        escapeIndex = reader.ReadInt32();
                        var subPart = reader.ReadInt32();
                        var triangleIndex = reader.ReadInt32();
                        reader.Skip(20);

                        size = new Vector3(
                            aabbMaxNode.x - aabbMinNode.x,
                            aabbMaxNode.y - aabbMinNode.y,
                            aabbMaxNode.z - aabbMinNode.z
                        );
                        center = new Vector3(
                            aabbMinNode.x + size.x / 2.0f,
                            aabbMinNode.y + size.y / 2.0f,
                            aabbMinNode.z + size.z / 2.0f
                        );

                        BvhCenters.Add(center);
                        BvhSizes.Add(size);
                    }

                    center.z = -center.z;

                    BvhCenters.Add(center);
                    BvhSizes.Add(size);

                    escapeIndices[i] = escapeIndex;
                }

                int[] depth = new int[nodeCount];
                Array.Fill(depth, int.MaxValue);
                if (nodeCount > 0) {
                    depth[0] = 0;
                    for (var i = 0; i < nodeCount; i++) {
                        // Left child
                        if (i + 1 < nodeCount) {
                            depth[i + 1] = Math.Min(depth[i + 1], depth[i] + 1);
                        }

                        // Right child
                        var escapeIndex = escapeIndices[i];
                        if (escapeIndex != null && escapeIndex < nodeCount) {
                            depth[(int) escapeIndex] = Math.Min(depth[(int) escapeIndex], depth[i] + 1);
                        }
                    }
                }
                Depth.AddRange(depth);

                for (var i = 0; i < subtreeHeaderCount; i++) {
                    reader.Skip(32);
                }
            }

            return true;
        }

        private bool CreateChunkMesh() {
            Mesh = new Mesh {
                name = name
            };

            var vertices = VertexBuffer.Select(x => x.Position).ToList();
            Mesh.SetVertices(vertices);

            var normals = VertexBuffer.Select(x => x.Normal).ToList();
            Mesh.SetNormals(normals);

            var colors = VertexBuffer.Select(x => x.Color).ToList();
            Mesh.SetColors(colors);

            // Hack - Unity doesn't support multiple colors per vertex.
            var colors2 = VertexBuffer.Select(x => x.Color2).ToList();
            Mesh.SetUVs(7, colors2);

            var uvs = VertexBuffer.Select(x => x.TexCoord / 1024).ToList();
            Mesh.SetUVs(0, uvs);

            var uvs2 = VertexBuffer.Select(x => x.TexCoord2 / 256).ToList();
            Mesh.SetUVs(1, uvs2);

            Mesh.subMeshCount = ExportRenderBatches.Count;

            for (var i = 0; i < ExportRenderBatches.Count; i++) {
                var exportRenderBatch = ExportRenderBatches[i];

                var indices = IndexBuffer.Skip(exportRenderBatch.IndexOffset).Take(exportRenderBatch.IndexCount).ToArray();
                Mesh.SetIndices(indices, MeshTopology.Triangles, i, baseVertex: exportRenderBatch.VertexOffset);
            }

            return true;
        }

        public bool CreateAssetObject(AssetImportContext ctx) {
            // need this for the eco data later
            var gzneAssetName = name[..name.IndexOf($"_{Coords.x}_{Coords.y}")] + ".gzne";
            var gzne = FLTKEditorUtils.FindAsset<GzneFile>(name, gzneAssetName, ctx);
            if (gzne == null) {
                return false;
            }

            var go = new GameObject("ChunkMesh");

            // if the gzne specifies no terrain, create an empty object
            if (gzne.HideTerrain) {
                ctx.AddObjectToAsset("prefab", go);
                ctx.SetMainObject(go);

                return true;
            }

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = Mesh;

            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = Mesh;

            var renderer = go.AddComponent<MeshRenderer>();
            var materials = new Material[Mesh.subMeshCount];

            foreach (var tile in Tiles) {
                var materialName = IExternals.GetUnityShaderForMaterial($"RuntimeTerrain{tile.EcoDataList.Count}");

                var shader = Shader.Find(materialName);
                if (shader == null) {
                    Debug.LogError($"Did not find shader for {materialName}");
                    materials[tile.Index] = null;
                    continue;
                }

                var material = new Material(shader) {
                    name = $"{name}_Tile_{tile.Index}"
                };
                materials[tile.Index] = material;
                ctx.AddObjectToAsset(material.name, material);

                var gck2 = FLTKEditorUtils.FindAsset<Gck2File>(name, $"{name}.gck2", ctx);
                if (gck2 != null) {
                    material.mainTexture = gck2.Texture;
                }

                if (DetailMask != null) {
                    material.SetTexture("_DetailMaskMap", DetailMask);
                }

                for (int i = 0; i < tile.EcoDataList.Count; i++) {
                    var idx = tile.EcoDataList[i];
                    var ecoData = gzne.EcoData[idx];

                    material.SetFloat($"_DetailRepeat{i}", ecoData.Scale);

                    var tex = FLTKEditorUtils.FindAsset<Texture2D>(name, Path.ChangeExtension(ecoData.Texture, "png"), ctx);
                    if (tex != null) {
                        // TODO: does null fail the chunk?

                        material.SetTexture($"_DetailColorMap{i}", tex);
                    }
                }
            }

            renderer.sharedMaterials = materials;

            // set the object on the context
            ctx.AddObjectToAsset("prefab", go);
            ctx.SetMainObject(go);

            return true;
        }
    }
}
