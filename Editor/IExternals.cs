using ForgeLightToolkit.Editor.FileTypes.Adr;
using ForgeLightToolkit.Editor.FileTypes.Gzne;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ForgeLightToolkit.Editor {
    public interface IExternals {
        private static readonly List<IExternals> externals = new();

        [InitializeOnLoadMethod]
        private static void InitExternals() {
            externals.Clear();
            var iet = typeof(IExternals);

            HashSet<Type> goodTypes = new();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                foreach (var type in assembly.GetTypes()) {
                    if (type.GetInterfaces().Contains(iet)) {
                        goodTypes.Add(type);
                    }
                }
            }

            foreach (var type in goodTypes) {
                externals.Add((IExternals) Activator.CreateInstance(type));
            }

            externals.Sort((a, b) => a.Weight.CompareTo(b.Weight));
        }

        internal static void ApplyExtensionsToPrefab(GameObject prefabInstance, AdrFile adrFile) {
            foreach (var external in externals) {
                external.ExtendAdrPrefab(prefabInstance, adrFile);
            }
        }

        internal static void ApplyAreaXmlToWorld(GameObject worldRoot, AreaXml area) {
            foreach (var external in externals) {
                if (external.ApplyAreaXml(worldRoot, area)) {
                    return;
                }
            }
        }

        internal static string GetUnityShaderForMaterial(string forgeLightMaterialName) {
            foreach (var external in externals) {
                var ret = external.SelectShaderForForgeLightMaterialName(forgeLightMaterialName);
                if (ret != null) {
                    return ret;
                }
            }

            return $"FLTK/Built-In/{forgeLightMaterialName}";
        }

        // Higher runs later
        public int Weight { get; }
        /// <summary>
        /// Extend the prefabInstance GameObject with data specific to the given adr file just before it is saved as a prefab
        /// </summary>
        /// <param name="prefabInstance">The GameObject instance that is about to be saved as a prefab that should be extended with custom data</param>
        /// <param name="adrFile">The adr data instance from the FLTK parsers</param>
        public void ExtendAdrPrefab(GameObject prefabInstance, AdrFile adrFile);

        /// <summary>
        /// Given the AreaXml instance, apply the correct areas to the given world. Return true if the call to this method actually modified the created world and applied the area.
        /// </summary>
        /// <param name="worldRoot">The root GameObject of the generated GZNE world</param>
        /// <param name="area">The area data to apply to the root of the world</param>
        /// <returns>True if the area data was applied to the world, false otherwise</returns>
        public bool ApplyAreaXml(GameObject worldRoot, AreaXml area);

        /// <summary>
        /// Given a Forge Light material name, select the name of the Unity shader to use for any materials.
        /// </summary>
        /// <param name="forgeLightName">The Forge Light shader name, such as DualTextureRigid</param>
        /// <returns>The name of the unity shader to load, or null if no override is defined by this selector</returns>
        public string SelectShaderForForgeLightMaterialName(string forgeLightName);
    }
}
