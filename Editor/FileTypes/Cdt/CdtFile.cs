// Uncomment if you want to debug the vertex and index data for this collider
//#define DEBUG_GCNK

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ForgeLightToolkit.Editor.FileTypes.Cdt {
    public class CdtFile : ScriptableObject {
        public enum EnumUnknownEnum : uint {
            Unknown = 0,
            Default = 0x01,
            UnknownPurpose_0x02 = 0x02,
            UnknownPurpose_0x03 = 0x03,
            UnknownPurpose_0x05 = 0x05,
            UnknownPurpose_0x0A = 0x0A,
            UnknownPurpose_0x26 = 0x26,
            UnknownPurpose_0x27 = 0x27,
            UnknownPurpose_0x28 = 0x28,
            UnknownPurpose_0x29 = 0x29,
            UnknownPurpose_0x2A = 0x2A,
            UnknownPurpose_0x2B = 0x2B,
            UnknownPurpose_0x2C = 0x2C,
            HighBitDefault = 0x80000001
        }

        public bool invertMeshIndicies = true;

        #if !DEBUG_GCNK
        [NonSerialized]
        #endif
        public List<Vector3> vertices = new();
        #if !DEBUG_GCNK
        [NonSerialized]
        #endif
        public List<int> indices = new();
        public EnumUnknownEnum unknownEnum;
        public Mesh colliderMesh;

        public bool Load(string filePath, byte[] buffer) {
            name = Path.GetFileNameWithoutExtension(filePath);

            var reader = new Reader(buffer);

            return LoadInternal(reader);
        }

        public bool Load(string filePath) {
            name = Path.GetFileNameWithoutExtension(filePath);

            var reader = new Reader(File.OpenRead(filePath));

            return LoadInternal(reader);
        }

        private bool LoadInternal(Reader reader) {
            var magic = new string(reader.ReadChars(4));

            if (magic != "CDTA") {
                return false;
            }

            var version = reader.ReadUInt32();

            if (version != 1) {
                return false;
            }

            unknownEnum = (EnumUnknownEnum) reader.ReadUInt32();

            var numEntries = reader.ReadUInt32();
            if (numEntries != 1) {
                Debug.LogError($"Technically, the CDT file spec supports more than one entry ({name} has {numEntries}), but FLTK doesnt right now.");
                return false;
            }

            var alwaysZero = reader.ReadUInt32();

            var vertexCount = reader.ReadUInt32();
            for (int i = 0; i < vertexCount; i++) {
                var x = reader.ReadSingle();
                var y = reader.ReadSingle();
                var z = reader.ReadSingle();

                vertices.Add(AxisConversion.Position(new Vector3(x, y, z)));
            }

            var triangleCount = reader.ReadUInt32();
            for (int i = 0; i < triangleCount; i++) {
                indices.Add(reader.ReadUInt16());
                indices.Add(reader.ReadUInt16());
                indices.Add(reader.ReadUInt16());
            }

            // because unity and forgelight disagree on the z axis (only sometimes....), we need to reverse the indicies here to get the front face facing the right way
            //var reversedIndicies = new List<int>(indices);
            //if (invertMeshIndicies) {
            //    reversedIndicies.Reverse();
            //}

            colliderMesh = new Mesh();
            colliderMesh.SetVertices(vertices);
            //colliderMesh.SetIndices(reversedIndicies, MeshTopology.Triangles, 0);
            colliderMesh.SetIndices(indices, MeshTopology.Triangles, 0);
            colliderMesh.name = $"{name}_Collider";

            // Will be ignoring the bullet physics BVH data here, unity likely makes its own for mesh colliders

            return true;
        }
    }
}
