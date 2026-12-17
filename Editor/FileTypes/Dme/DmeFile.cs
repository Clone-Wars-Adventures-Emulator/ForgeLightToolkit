using ForgeLightToolkit.Editor.FileTypes.Dma;
using ForgeLightToolkit.Editor.XmlData;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ForgeLightToolkit.Editor.FileTypes.Dme {
    public class DmeFile : ScriptableObject {
        [HideInInspector] public DmaFile DmaFile;

        public Bounds Bounds;

        public List<SubMesh> submeshes = new();

        public List<MeshEntry> MeshEntries = new();
        public List<SubMeshDefinition> Definitions = new();
        public List<BoneCompressionMapping> BonePalletMapping = new();

        // bone related stuff, all of these are together, but for some reason they are not part of a struct...
        public List<Matrix4x4> InverseGlobalBindTransforms = new();
        public List<(Vector3 min, Vector3 max)> BoneBounds = new();
        public List<uint> BoneIdentifierHashes = new();
        
        internal bool Load(AssetImportContext ctx) {
            var filePath = ctx.assetPath;
            name = Path.GetFileNameWithoutExtension(filePath);

            var reader = new Reader(File.OpenRead(filePath));

            var magic = new string(reader.ReadChars(4));
            if (magic != "DMOD") {
                return false;
            }

            var version = reader.ReadInt32();

            DmaFile = CreateInstance<DmaFile>();
            var dmaFileData = reader.ReadBytes(reader.ReadInt32());
            if (!DmaFile.Load(filePath, dmaFileData)) {
                return false;
            }

            Bounds.SetMinMax(reader.ReadVector3(), reader.ReadVector3());

            var meshCount = DmaFile.MaterialEntries.Count;
            if (version >= 3) {
                meshCount = reader.ReadInt32();
            }

            if (meshCount != DmaFile.MaterialEntries.Count) {
                return false;
            }

            for (var i = 0; i < meshCount; i++) {
                var meshEntry = new MeshEntry {
                    MaterialIndex = reader.ReadInt32(),
                    SubMeshCount = reader.ReadInt32(),

                    Unknown3 = reader.ReadInt32(),
                    Unknown4 = reader.ReadInt32(),

                    VertexSize = reader.ReadInt32(),
                    VertexCount = reader.ReadInt32(),

                    IndexSize = reader.ReadInt32(),
                    IndexCount = reader.ReadInt32()
                };

                meshEntry.VertexBuffer = reader.ReadBytes(meshEntry.VertexCount * meshEntry.VertexSize);
                meshEntry.IndexBuffer = reader.ReadBytes(meshEntry.IndexCount * meshEntry.IndexSize);
                MeshEntries.Add(meshEntry);
            }

            // interesting serialization choice here tbh
            int defEntries = reader.ReadInt32();
            for (int i = 0; i < defEntries; i++) {
                var dirEntry = new SubMeshDefinition {
                    DrawMask = reader.ReadUInt32(),
                    BoneMappingStart = reader.ReadUInt32(),
                    BoneMappingCount = reader.ReadUInt32(),
                    BonePalletOffset = reader.ReadUInt32(),
                    Unknown = reader.ReadUInt32(),
                    VertexRangeStart = reader.ReadUInt32(),
                    VertexCount = reader.ReadUInt32(),
                    IndexRangeStart = reader.ReadUInt32(),
                    IndexCount = reader.ReadUInt32(),
                };
                Definitions.Add(dirEntry);
            }

            int bonePalletCount = reader.ReadInt32();
            for (int i = 0; i < bonePalletCount; i++) {
                var map = new BoneCompressionMapping() {
                    SkeletonIndex = reader.ReadInt16(),
                    LocalIndex = reader.ReadInt16(),
                };
                BonePalletMapping.Add(map);
            }

            int skeleEleCount = reader.ReadInt32();
            for (int i = 0; i < skeleEleCount; i++) {
                Vector3 r1 = reader.ReadVector3();
                Vector3 r2 = reader.ReadVector3();
                Vector3 r3 = reader.ReadVector3();
                Vector3 translate = reader.ReadVector3();

                var matrix = new Matrix4x4() {
                    m00 = r1.x,
                    m01 = r1.y,
                    m02 = r1.z,
                    m03 = translate.x,
                    m10 = r2.x,
                    m11 = r2.y,
                    m12 = r2.z,
                    m13 = translate.y,
                    m20 = r3.x,
                    m21 = r3.y,
                    m22 = r3.z,
                    m23 = translate.z,
                    m30 = 0,
                    m31 = 0,
                    m32 = 0,
                    m33 = 1
                };

                var (pos, rot, scale) = AxisConversion.Components(matrix);

                InverseGlobalBindTransforms.Add(Matrix4x4.TRS(pos, rot, scale));
            }
            for (int i = 0; i < skeleEleCount; i++) {
                var min = reader.ReadVector3();
                var max = reader.ReadVector3();
                BoneBounds.Add((min, max));
            }
            // This one we may need to link the IDs from this 
            for (int i = 0; i < skeleEleCount; i++) {
                BoneIdentifierHashes.Add(reader.ReadUInt32());
            }

            // TODO: There is technically more data here, but im going to ignore it

            int createdSubmeshes = 0;
            for (int i = 0; i < MeshEntries.Count; i++) {
                var meshEntry = MeshEntries[i];
                // TODO: handle this if better
                if (meshEntry.MaterialIndex < DmaFile.MaterialEntries.Count) {
                    var materialEntry = DmaFile.MaterialEntries[meshEntry.MaterialIndex];

                    for (int j = 0; j < meshEntry.SubMeshCount; j++) {
                        var mesh = CreateMesh(ctx, meshEntry, materialEntry, Definitions[createdSubmeshes], createdSubmeshes);
                        if (mesh != null) {
                            submeshes.Add(new SubMesh() { mesh = mesh, meshEntryIdx = i });
                            createdSubmeshes++;
                        }
                    }
                }
            }

            return true;
        }

        public Mesh CreateMesh(AssetImportContext ctx, MeshEntry meshEntry, MaterialEntry materialEntry, SubMeshDefinition subMeshDef, int meshIndex) {
            var mesh = new Mesh {
                name = $"{name}_submesh_{meshIndex:d2}",
            };

            var materialDefinition = MaterialInfo.Instance?.MaterialDefinitions.SingleOrDefault(x => x.NameHash == materialEntry.Hash);
            if (materialDefinition is null) {
                ctx.LogImportError($"{name}@{meshIndex} Failed to find material definition {materialEntry.Hash}.");
                return null;
            }

            var drawStyle = materialDefinition.DrawStyles.First();
            if (drawStyle is null) {
                ctx.LogImportError($"{name}@{meshIndex} Material Definition {materialDefinition.Name} doesn't contain a DrawStyle.");
                return null;
            }

            var inputLayout = MaterialInfo.Instance?.InputLayouts.SingleOrDefault(x => x.NameHash == drawStyle.InputLayoutHash);
            if (inputLayout is null) {
                ctx.LogImportError($"{name}@{meshIndex} Failed to find Input Layout {drawStyle.InputLayout} by hash.");
                return null;
            }

            // Vertices
            var vertices = new Vector3[subMeshDef.VertexCount];
            var positionEntry = inputLayout.Entries.SingleOrDefault(x => x.Usage == MaterialInfo.InputLayout.Entry.EntryUsage.Position);
            if (positionEntry is null) {
                ctx.LogImportError($"{name}@{meshIndex} InputLayout {inputLayout.Name} doesn't specify a position entry.");
                return null;
            }

            if (positionEntry.Type == MaterialInfo.InputLayout.Entry.EntryType.Float3) {
                for (var i = 0; i < subMeshDef.VertexCount; i++) {
                    var startIndex = positionEntry.Offset + (i + (int) subMeshDef.VertexRangeStart) * meshEntry.VertexSize;

                    var x = BitConverter.ToSingle(meshEntry.VertexBuffer, startIndex + 0);
                    var y = BitConverter.ToSingle(meshEntry.VertexBuffer, startIndex + 4);
                    var z = BitConverter.ToSingle(meshEntry.VertexBuffer, startIndex + 8);

                    vertices[i] = AxisConversion.Position(new Vector3(x, y, z));
                    //vertices[i] = new Vector3(x, y, z);
                }
            } else {
                ctx.LogImportError($"{name}@{meshIndex} Unimplemented Input Layout Type \"{positionEntry.Type}\" for Position.");
                return null;
            }
            mesh.SetVertices(vertices);

            // Normals
            var normals = new Vector3[subMeshDef.VertexCount];
            var normalEntry = inputLayout.Entries.SingleOrDefault(x => x.Usage == MaterialInfo.InputLayout.Entry.EntryUsage.Normal);
            if (normalEntry is not null) {
                if (normalEntry.Type == MaterialInfo.InputLayout.Entry.EntryType.Float3) {
                    for (var i = 0; i < subMeshDef.VertexCount; i++) {
                        var startIndex = normalEntry.Offset + (i + (int) subMeshDef.VertexRangeStart) * meshEntry.VertexSize;

                        var x = BitConverter.ToSingle(meshEntry.VertexBuffer, startIndex + 0);
                        var y = BitConverter.ToSingle(meshEntry.VertexBuffer, startIndex + 4);
                        var z = BitConverter.ToSingle(meshEntry.VertexBuffer, startIndex + 8);

                        normals[i] = AxisConversion.Position(new Vector3(x, y, z));
                        //normals[i] = new Vector3(x, y, z);
                    }
                } else {
                    ctx.LogImportError($"{name}@{meshIndex} Unimplemented Input Layout Type \"{normalEntry.Type}\" for Normal.");
                    return null;
                }
            }
            mesh.SetNormals(normals);

            // UVs
            foreach (var texCoordEntry in inputLayout.Entries.Where(x => x.Usage == MaterialInfo.InputLayout.Entry.EntryUsage.TexCoord)) {
                var uvs = new Vector2[subMeshDef.VertexCount];

                if (texCoordEntry.Type == MaterialInfo.InputLayout.Entry.EntryType.Float2) {
                    for (var i = 0; i < subMeshDef.VertexCount; i++) {
                        var startIndex = texCoordEntry.Offset + (i + (int) subMeshDef.VertexRangeStart) * meshEntry.VertexSize;

                        var x = BitConverter.ToSingle(meshEntry.VertexBuffer, startIndex + 0);
                        var y = BitConverter.ToSingle(meshEntry.VertexBuffer, startIndex + 4);

                        uvs[i] = new Vector2(x, y);
                    }
                } else {
                    ctx.LogImportError($"{name}@{meshIndex} Unimplemented Input Layout Type \"{texCoordEntry.Type}\" for TexCoord, UsageIndex {texCoordEntry.UsageIndex}.");
                    return null;
                }

                mesh.SetUVs(texCoordEntry.UsageIndex, uvs);
            }

            // mesh weights
            var weightLayout = inputLayout.Entries.SingleOrDefault(x => x.Usage == MaterialInfo.InputLayout.Entry.EntryUsage.BlendWeight);
            var weightIdxLayout = inputLayout.Entries.SingleOrDefault(x => x.Usage == MaterialInfo.InputLayout.Entry.EntryUsage.BlendIndices);
            if (weightLayout != null && weightIdxLayout != null) {
                // in theory, the bone map of the DME maps a local bone index (so a value in the indices) to a global (whole skeleton) index
                Dictionary<int, int> map = new();
                for (int i = (int) subMeshDef.BoneMappingStart; i < subMeshDef.BoneMappingStart + subMeshDef.BoneMappingCount; i++) {
                    var mapping = BonePalletMapping[i];
                    map.Add(mapping.LocalIndex, mapping.SkeletonIndex);
                }

                var bonesPerVert = new byte[subMeshDef.VertexCount];
                var boneWeights = new List<BoneWeight1>();

                int largestIdx = 0;

                for (int i = 0; i < subMeshDef.VertexCount; i++) {
                    // will not be checking the types, can assert that CWA always is Float3 for weights and D3DColor for idxs
                    int weightOffset = weightLayout.Offset + (i + (int) subMeshDef.VertexRangeStart) * meshEntry.VertexSize;
                    int indexOffset = weightIdxLayout.Offset + (i + (int) subMeshDef.VertexRangeStart) * meshEntry.VertexSize;

                    var x = BitConverter.ToSingle(meshEntry.VertexBuffer, weightOffset + 0);
                    var y = BitConverter.ToSingle(meshEntry.VertexBuffer, weightOffset + 4);
                    var z = BitConverter.ToSingle(meshEntry.VertexBuffer, weightOffset + 8);
                    var w = Mathf.Abs(x + y + z - 1);
                    // if w is some very small number (for a float), clamp to 0
                    if (w < 1e-5) {
                        w = 0;
                    }

                    var r = demap(x, meshEntry.VertexBuffer[indexOffset + 0], map);
                    var g = demap(y, meshEntry.VertexBuffer[indexOffset + 1], map);
                    var b = demap(z, meshEntry.VertexBuffer[indexOffset + 2], map);
                    var a = demap(w, meshEntry.VertexBuffer[indexOffset + 3], map);

                    List<(float f, byte b)> list = new();
                    if (r.idx != 0 || r.zeroSignificant) {
                        list.Add((x, r.idx));
                    }
                    if (g.idx != 0 || g.zeroSignificant) {
                        list.Add((y, g.idx));
                    }
                    if (b.idx != 0 || b.zeroSignificant) {
                        list.Add((z, b.idx));
                    }
                    if (a.idx != 0 || a.zeroSignificant) {
                        list.Add((w, a.idx));
                    }

                    list.Sort((a, b) => a.f.CompareTo(b.f));

                    largestIdx = Mathf.Max(largestIdx, Mathf.Max(r.idx, Mathf.Max(g.idx, Mathf.Max(b.idx, a.idx))));

                    bonesPerVert[i] = (byte) list.Count;
                    foreach (var (f, idx) in list) {
                        boneWeights.Add(new BoneWeight1() { boneIndex = idx, weight = f });
                    }
                }

                // InverseGlobalBindTransforms is exactly what is needed for the bind poses
                mesh.bindposes = InverseGlobalBindTransforms.ToArray();

                var bonesPerVertexArray = new NativeArray<byte>(bonesPerVert, Allocator.Temp);
                var weightsArray = new NativeArray<BoneWeight1>(boneWeights.ToArray(), Allocator.Temp);
                mesh.SetBoneWeights(bonesPerVertexArray, weightsArray);
            }

            // Indices
            var indices = new int[subMeshDef.IndexCount];
            for (var i = 0; i < subMeshDef.IndexCount; i++) {
                int indexDataPosition = (i + (int) subMeshDef.IndexRangeStart) * meshEntry.IndexSize;
                indices[i] = meshEntry.IndexSize switch {
                    2 => BitConverter.ToInt16(meshEntry.IndexBuffer, indexDataPosition),
                    4 => BitConverter.ToInt32(meshEntry.IndexBuffer, indexDataPosition),
                    _ => throw new NotImplementedException()
                };

                // Note: Submesh index values are for the whole array of vertices, NOT for the submesh. We need to subtract the vertex range start from the value to account for this
                indices[i] -= (int) subMeshDef.VertexRangeStart;
            }
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);

            return mesh;
        }

        private (byte idx, bool zeroSignificant) demap(float test, byte original, Dictionary<int, int> map) {
            // if the float is significantly close to 0, we can ignore the value and just return (0, false);
            if (test < 1e-5) {
                return (0, false);
            }

            // very important
            if (map.TryGetValue(original, out var to)) {
                return ((byte) to, true);
            }

            return (original, true);
        }
    }

    [Serializable]
    public class BoneCompressionMapping {
        public short SkeletonIndex;
        public short LocalIndex;
    }

    [Serializable]
    public class SubMeshDefinition {
        public uint DrawMask;
        public uint BoneMappingStart;
        public uint BoneMappingCount;
        // This is always 0
        public uint BonePalletOffset;
        // this always matches BoneMappingCount
        public uint Unknown;
        public uint VertexRangeStart;
        public uint VertexCount;
        public uint IndexRangeStart;
        public uint IndexCount;
    }

    [Serializable]
    public class SubMesh {
        public Mesh mesh;
        public int meshEntryIdx;
    }
}
