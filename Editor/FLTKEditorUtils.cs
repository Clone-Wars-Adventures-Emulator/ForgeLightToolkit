using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ForgeLightToolkit.Editor {
    public static class FLTKEditorUtils {
        /// <summary>
        /// Use this for things that require PNGS to be loaded or other assets that are imported by unity or do not have an import order
        /// </summary>
        public const int QUEUE_OFF_STAGE_1_POST_IMAGES = 2;
        /// <summary>
        /// Use this for things that require the items in stage 1. This is usually only going to be used by the ADR importer
        /// </summary>
        public const int QUEUE_OFF_STAGE_2_ADR = 6;
        /// <summary>
        /// Use this for things that depend on ADRs. If GZNE's or GCNKs are ever modified to place ADRs as part of a game object, this would happen there
        /// </summary>
        public const int QUEUE_OFF_STAGE_3_POST_ADR = 15;

        public static uint JenkinsOneAtATimeHash(string value) {
            var hash = 0;

            foreach (var valueChar in value) {
                hash += valueChar;
                hash += hash << 10;
                hash ^= hash >> 6;
            }

            hash += hash << 3;
            hash ^= hash >> 11;
            hash += hash << 15;

            return (uint) hash;
        }

        public static T FindAsset<T>(string sourceAsset, string assetName, AssetImportContext ctx) where T : UnityEngine.Object {
            var baseAssetName = Path.GetFileNameWithoutExtension(assetName);
            var ext = Path.GetExtension(assetName);

            var files = Directory.EnumerateFiles("Assets", $"*{ext}", SearchOption.AllDirectories)
                // Windows file system is case insensitive, and of course SOE couldnt stick to once casing.
                // EX: Tower_MortarCannon_Rank1.adr requires Tower_MortarCannon_Rank1_LOD0.dme, but the file as extracted from the pack is Tower_MortarCannon_Rank1_lod0....
                .Where(p => baseAssetName.Equals(Path.GetFileNameWithoutExtension(p), StringComparison.InvariantCultureIgnoreCase))
                .Select(p => AssetDatabase.LoadAssetAtPath<T>(p))
                .Where(a => a != null);

            var count = files.Count();

            if (count == 0) {
                if (ctx != null) {
                    ctx.LogImportError($"{sourceAsset} did not find any {typeof(T).Name} assets for {assetName}");
                } else {
                    Debug.LogError($"{sourceAsset} did not find any {typeof(T).Name} assets for {assetName}");
                }
                return null;
            } else if (count == 1) {
                return files.First();
            } else {
                if (ctx != null) {
                    ctx.LogImportWarning($"{sourceAsset} found more than one {typeof(T).Name} for {assetName}. Using the first of: [{string.Join("\n  ", files)}\n]");
                } else {
                    Debug.LogWarning($"{sourceAsset} found more than one {typeof(T).Name} for {assetName}. Using the first of: [{string.Join("\n  ", files)}\n]");
                }
                return files.First();
            }
        }
    }
}
