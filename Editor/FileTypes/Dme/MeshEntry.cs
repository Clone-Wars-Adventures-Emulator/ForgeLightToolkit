// Uncomment if you want to serialize the vertex and index buffers into the unity asset for use with external tools
//#define DEBUG_ME

using System;
using UnityEngine;

namespace ForgeLightToolkit.Editor.FileTypes.Dme {
    [Serializable]
    public class MeshEntry {
        public int MaterialIndex;
        public int SubMeshCount;

        public int Unknown3;
        public int Unknown4;

        public int VertexSize;
        public int VertexCount;

        public int IndexSize;
        public int IndexCount;

        #if !DEBUG_ME
        [NonSerialized]
        #endif
        [HideInInspector] public byte[] VertexBuffer;
        #if !DEBUG_ME
        [NonSerialized]
        #endif
        [HideInInspector] public byte[] IndexBuffer;
    }
}
