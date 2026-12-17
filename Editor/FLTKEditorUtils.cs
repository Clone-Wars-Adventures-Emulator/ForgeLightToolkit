using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ForgeLightToolkit.Editor {
    [InitializeOnLoad]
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

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int LineNumber([CallerLineNumber] int lineNumber = 0) {
            return lineNumber;
        }

        #region Asset Path Caching
        private static readonly HashSet<string> CachedExtensions = new(StringComparer.OrdinalIgnoreCase) {
            // Stage 0 Assets (native unity or FLTK without other pre-req)
            ".cdt",
            ".gck2",
            ".gzne",
            ".png",
            ".dsk",

            // Stage 1 Assets
            ".dma",
            ".dme",
            ".gcnk",

            // Stage 2 Assets
            ".adr",
        };

        // map of the FileName to its path on disk. Use IgnoreCase to account for Windows and SOE being mean to us...
        private static readonly Dictionary<string, string> FileNameToPath = new(StringComparer.OrdinalIgnoreCase);

        private static bool cacheInit = false;

        static FLTKEditorUtils() {
            InitCache();
        }

        public static bool CheckAssetFileExists(string assetName) {
            return FileNameToPath.ContainsKey(assetName);
        }

        public static T FindAsset<T>(string sourceAsset, string assetName, AssetImportContext ctx) where T : UnityEngine.Object {
            if (!cacheInit) {
                InitCache();
            }

            if (!FileNameToPath.TryGetValue(assetName, out var assetPath)) {
                if (ctx != null) {
                    ctx.LogImportError($"{sourceAsset} did not find {assetName}");
                } else {
                    Debug.LogError($"{sourceAsset} did not find {assetName}");
                }
                return null;
            }

            T obj = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (obj == null) {
                if (ctx != null) {
                    ctx.LogImportError($"{sourceAsset} did find a file at {assetPath}, but did not find a relevant {typeof(T).Name}");
                } else {
                    Debug.LogError($"{sourceAsset} did find a file at {assetPath}, but did not find a relevant {typeof(T).Name}");
                }
                // don't return, we still want the ctx to depend on the assets at that location to ensure reimport of this later
            }

            GUID guid = AssetDatabase.GUIDFromAssetPath(assetPath);
            if (ctx != null) {
                if (guid != default) {
                    ctx.DependsOnArtifact(guid);
                }
                ctx.DependsOnSourceAsset(guid);
            }

            return obj;
        }

        private static void InitCache() {
            FileNameToPath.Clear();

            foreach (var path in Directory.EnumerateFiles("Assets", "*.*", SearchOption.AllDirectories)) {
                CachePath(path.Replace("\\", "/"));
            }

            cacheInit = true;
        }

        private static void CachePath(string path, bool forceEvict = false) {
            var ext = Path.GetExtension(path);
            if (!CachedExtensions.Contains(ext)) {
                // silently ignore files with bad extensions
                return;
            }

            var name = Path.GetFileName(path);
            if (FileNameToPath.TryGetValue(name, out var existing)) {
                if (!forceEvict) {
                    // Dont scream about PNGs, they will likely be duplicated by the nature of various things (especially if you also use OFUCU with FLTK)
                    // Also dont scream if the existing path matches the supplied path
                    if (!ext.Equals(".png", StringComparison.InvariantCultureIgnoreCase) && !existing.Equals(path, StringComparison.InvariantCultureIgnoreCase)) {
                        Debug.LogError($"Already tracking a {name} at {existing}. Will ignore {path}");
                    }
                    return;
                }
                // if force evict, overwrite the existing one
                FileNameToPath[name] = path;
            } else {
                FileNameToPath.Add(name, path);
            }
        }

        private static void RemovePath(string path) {
            var name = Path.GetFileName(path);
            if (FileNameToPath.TryGetValue(path, out var existing)) {
                if (path.Equals(existing)) {
                    FileNameToPath.Remove(name);
                }
            }
        }

        private class GlobalPostProcessor : AssetPostprocessor {
            // If someone drops a file into the editor while its open, this will pick it up and add it to the cache
            private void OnPreprocessAsset() {
                if (cacheInit) {
                    CachePath(assetPath, true);
                }
            }

            // this will catch all asset changes that occur, but will run after they have finished, 
            private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths, bool didDomainReload) {
                if (didDomainReload || !cacheInit) {
                    return;
                }

                foreach (var path in deletedAssets) {
                    RemovePath(path);
                }

                foreach (var path in importedAssets) {
                    CachePath(path);
                }

                for (int i = 0; i < movedAssets.Length; i++) {
                    RemovePath(movedFromAssetPaths[i]);
                    CachePath(movedAssets[i]);
                }
            }
        }
        #endregion Asset Path Caching
    }
}
