using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ForgeLightToolkit.Editor.FileTypes.Gcnk {
    public class BvhCollisionData : ScriptableObject {
        public List<Vector4> BvhCenters = new();
        public List<Vector4> BvhSizes = new();
        public List<int> Depth = new();

        internal bool LoadCollision(Stream collisionStream) {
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
    }
}
