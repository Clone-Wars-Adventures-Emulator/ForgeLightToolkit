// Enable this if you want to be able to see the BVH data on a newly loaded world
//#define ENABLE_VISUALIZE_BVH

using ForgeLightToolkit.Editor.FileTypes.Agr;
using ForgeLightToolkit.Editor.FileTypes.Gcnk;
using ForgeLightToolkit.Editor.FileTypes.Gzne;
using ForgeLightToolkit.Runtime;
#if ENABLE_VISUALIZE_BVH
using ForgeLightToolkit.Runtime.EditorDebug;
#endif
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ForgeLightToolkit.Editor {
    public class LoadWorldWindow : EditorWindow {
        private const int VerticalSpace = 15;
        private const int HorizontalSpace = 15;
        private const int HorizontalTabbedSpace = 25;

        [SerializeField] private string worldName = "";
#if ENABLE_VISUALIZE_BVH
        [SerializeField] private bool visualizeBvh;
#endif

        private SerializedObject so;
        private SerializedObject SObject => so ??= new(this);

        [MenuItem("ForgeLight/Load World")]
        public static void ShowWindow() {
            GetWindow<LoadWorldWindow>("Load World");
        }

        private void OnGUI() {
            GUILayout.BeginArea(new Rect(0, 0, Screen.width / EditorGUIUtility.pixelsPerPoint, Screen.height / EditorGUIUtility.pixelsPerPoint));

            GUILayout.Space(VerticalSpace);

            GUILayout.BeginHorizontal();
            GUILayout.Space(HorizontalSpace);
            GUILayout.Label("World Name", EditorStyles.boldLabel);
            GUILayout.Space(HorizontalSpace);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Space(HorizontalSpace);
            GUILayout.Label("Example: JediTemple", EditorStyles.miniBoldLabel);
            GUILayout.Space(HorizontalSpace);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Space(HorizontalSpace);
            EditorGUILayout.PropertyField(SObject.FindProperty("worldName"), new GUIContent());
            GUILayout.Space(HorizontalSpace);
            GUILayout.EndHorizontal();

            GUILayout.Space(VerticalSpace);

#if ENABLE_VISUALIZE_BVH
            GUILayout.BeginHorizontal();
            GUILayout.Space(HorizontalSpace);
            GUILayout.Label(
                "Please read the tooltips on the following boxes " +
                "to ensure you know what you are doing before " +
                "you run with any of the options selected.", EditorStyles.wordWrappedLabel);
            GUILayout.Space(HorizontalSpace);
            GUILayout.EndHorizontal();

            var vizProp = SObject.FindProperty("visualizeBvh");
            GUILayout.BeginHorizontal();
            GUILayout.Space(HorizontalTabbedSpace);
            vizProp.boolValue = GUILayout.Toggle(visualizeBvh, new GUIContent("Visualize BVH", "Visualize the Bounding Volume Hierarchy of the world to be loaded. Only works in fast mode."));
            GUILayout.Space(HorizontalSpace);
            GUILayout.EndHorizontal();
#endif

            if (SObject.hasModifiedProperties) {
                SObject.ApplyModifiedPropertiesWithoutUndo();
            }

            GUILayout.BeginHorizontal();
            GUILayout.Space(HorizontalTabbedSpace);
            if (GUILayout.Button("Load World", GUILayout.ExpandWidth(false))) {
                try {
                    var fileName = worldName;
                    var ext = Path.GetExtension(fileName);
                    if (string.IsNullOrEmpty(ext)) {
                        fileName = $"{fileName}.gzne";
                    } else if (!ext.Equals("gzne", StringComparison.InvariantCultureIgnoreCase)) {
                        fileName = Path.ChangeExtension(fileName, "gzne");
                    }

                    var gzneFile = FLTKEditorUtils.FindAsset<GzneFile>("LoadWorldWindow", fileName, null);
                    if (gzneFile != null) {
                        LoadWorld(gzneFile, worldName);
                    }
                } catch (Exception e) {
                    Debug.LogError($"Caught Exception when trying to import world {worldName}");
                    Debug.LogException(e);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(VerticalSpace);

            GUILayout.EndArea();
        }

        // ReSharper disable Unity.PerformanceAnalysis
        private void LoadWorld(GzneFile gzneFile, string loadedWorldName) {
            GameObject worldObject = new($"World_{loadedWorldName}");
            var flWorld = worldObject.AddComponent<ForgelightWorld>();
            flWorld.worldName = loadedWorldName;

            Dictionary<int, RuntimeObject> loadedRuntimeObjects = new();

            for (var x = gzneFile.MinChunkX; x <= gzneFile.MaxChunkX; x += gzneFile.TilePerChunkAxis) {
                for (var y = gzneFile.MinChunkZ; y <= gzneFile.MaxChunkZ; y += gzneFile.TilePerChunkAxis) {
                    var chunkFileName = $"{loadedWorldName}_{x}_{y}";

                    var gcnkFile = FLTKEditorUtils.FindAsset<GcnkFile>(loadedWorldName, $"{chunkFileName}.gcnk", null);
                    if (gcnkFile == null) {
                        continue;
                    }

                    var chunkObject = new GameObject($"Chunk ({gcnkFile.Coords.x}, {gcnkFile.Coords.y})") {
                        transform = {
                            parent = worldObject.transform
                        }
                    };

#if ENABLE_VISUALIZE_BVH
                    if (visualizeBvh) {
                        var bvhData = FLTKEditorUtils.FindAsset<BvhCollisionData>(loadedWorldName, $"{chunkFileName}.gcnk", null);
                        // This should only be loaded when in editor and not saved as part of any scene or prefab
                        var collisionGizmo = chunkObject.AddComponent<CollisionGizmo>();
                        float maxDepth = bvhData.Depth.Max();
                        for (var i = 0; i < bvhData.Depth.Count; i++) {
                            var alpha = 1.0f;
                            if (maxDepth > 0) {
                                alpha = bvhData.Depth[i] / maxDepth;
                            }
                            var color = new Color(0f, 0f, 1f, alpha);
                            collisionGizmo.bvhData.Add(new CollisionGizmo.BvhData() {
                                center = bvhData.BvhCenters[i],
                                size = bvhData.BvhSizes[i],
                                color = color,
                            });
                        }
                    }
#endif

                    if (!gzneFile.HideTerrain) {
                        var path = AssetDatabase.GetAssetPath(gcnkFile);
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

                        var runtimeObject = (GameObject) PrefabUtility.InstantiatePrefab(prefab);
                        runtimeObject.transform.parent = chunkObject.transform;
                    }

                    foreach (var tile in gcnkFile.Tiles) {
                        foreach (var runtimeObject in tile.RuntimeObjects) {
                            if (runtimeObject.ObjectId > 0) {
                                if (!loadedRuntimeObjects.TryAdd(runtimeObject.ObjectId, runtimeObject)) {
                                    continue;
                                }
                            } else {
                                if (!loadedRuntimeObjects.TryAdd(runtimeObject.SpawnContext, runtimeObject)) {
                                    continue;
                                }
                            }

                            var fileExtension = Path.GetExtension(runtimeObject.FileName);

                            if (fileExtension == ".adr") {
                                LoadAdrFile(loadedWorldName, runtimeObject.FileName, chunkObject, runtimeObject.Position, runtimeObject.Scale, runtimeObject.Rotation, runtimeObject.SpawnContext);
                            } else if (fileExtension == ".agr") {
                                Debug.Log($"AGR_MARKER: {runtimeObject.FileName}");

                                var agrFile = FLTKEditorUtils.FindAsset<AgrFile>(loadedWorldName, runtimeObject.FileName, null);

                                if (agrFile == null) {
                                    Debug.LogError($"Failed to load Agr. {runtimeObject.FileName}");
                                    continue;
                                }

                                foreach (var actor in agrFile.ActorSet.Actors) {
                                    LoadAdrFile(loadedWorldName, actor.Name, chunkObject, runtimeObject.Position, runtimeObject.Scale, runtimeObject.Rotation, runtimeObject.SpawnContext);
                                }
                            }
                        }

                        for (int i = 0; i < tile.RawLights.Count; i++) {
                            // TODO: need to handle this
                            var rawLight = tile.RawLights[i];
                            var lightObject = new GameObject($"Light ({rawLight.Name})") {
                                transform = {
                                    parent = chunkObject.transform,
                                    position = rawLight.Position
                                }
                            };

                            Light lightComp = lightObject.AddComponent<Light>();

                            SetLightProperties(lightComp, rawLight);

                            // TODO: its probably easier to just persist the raw light's data....
                            // persist this data so that we can reset the light to default via a button in the inspector if we want to
                            var flLight = lightObject.AddComponent<ForgelightLight>();
                            flLight.uniqueLightId = ForgelightLight.CreateUniqueLightId(tile.Coords.x, tile.Coords.y, i, rawLight.ColorName);
                        }
                    }
                }
            }

            addWallsToGameObject(flWorld, gzneFile);

            var areas = Directory.EnumerateFiles("Assets", "*.xml", SearchOption.AllDirectories)
                .Where(p => p != null && Path.GetFileNameWithoutExtension(p).Equals($"{loadedWorldName}Areas"))
                .ToArray();
            if (areas.Length > 0) {
                if (areas.Length > 1) {
                    Debug.LogError(@$"Found {areas.Length} areas for world type {loadedWorldName}
Using: {areas[0]}
Ignored: [{string.Join("\n  ", areas.Where((_, i) => i != 0))}
]");
                }

                var areaObjs = AreaXml.Read(areas[0]);
                foreach (var area in areaObjs) {
                    IExternals.ApplyAreaXmlToWorld(worldObject, area);
                }
            }
        }

        // ReSharper disable Unity.PerformanceAnalysis
        private void LoadAdrFile(string loadContext, string adrFileName, GameObject parentObject, Vector4 position, float scale, Quaternion rotation, int runtimeId = 0) {
            // if a prefab was created with the (as of yet non existent) editor option, use that instead.
            // TODO: remove this false when that feature is added
            if (false && FLTKEditorUtils.CheckAssetFileExists(Path.ChangeExtension(adrFileName, "prefab"))) {
                var existingPrefab = FLTKEditorUtils.FindAsset<GameObject>(loadContext, Path.ChangeExtension(adrFileName, "prefab"), null);
                GameObject loadedObject = PrefabUtility.InstantiatePrefab(existingPrefab, parentObject.transform) as GameObject;
                loadedObject.transform.SetLocalPositionAndRotation(position, rotation);
                loadedObject.transform.localScale = Vector3.one * scale;

                if (!loadedObject.TryGetComponent<ForgelightObject>(out var forgelightObject)) {
                    Debug.LogWarning($"Prefab for {adrFileName} was missing the ForgelightObject component. Adding a new instance");
                    forgelightObject = loadedObject.AddComponent<ForgelightObject>();
                    forgelightObject.adrFileName = adrFileName;
                }

                // Runtime instance IDs of objects shouldnt be saved in the prefab, which means each instantiation needs it's id
                forgelightObject.runtimeObjectId = runtimeId;

                return;
            }

            var adrAssetPrefab = FLTKEditorUtils.FindAsset<GameObject>(loadContext, adrFileName, null);
            if (adrAssetPrefab == null) {
                Debug.LogError($"Failed to load Adr prefab object. {adrFileName}");
                return;
            }

            var runtimeObject = (GameObject) PrefabUtility.InstantiatePrefab(adrAssetPrefab);
            if (parentObject != null) {
                runtimeObject.transform.parent = parentObject.transform;
            }
            runtimeObject.transform.SetLocalPositionAndRotation(position, rotation);
            runtimeObject.transform.localScale = new Vector3(scale, scale, scale);

            // TODO: what is the real runtime data for this stuff?
            // add the runtime data for this object
            var flo = runtimeObject.AddComponent<ForgelightObject>();
            flo.adrFileName = adrFileName;
            flo.runtimeObjectId = runtimeId;
        }

        private static void addWallsToGameObject(ForgelightWorld toModify, GzneFile gzneFile) {
            if (gzneFile.wallMeshes.Count > 0) {
                if (toModify.invisibleWallsRoot == null) {
                    var parentGo = new GameObject("InvisibleWalls");
                    parentGo.transform.SetParent(toModify.transform, false);
                    toModify.invisibleWallsRoot = parentGo.transform;
                }

                foreach (var wallMesh in gzneFile.wallMeshes) {
                    var wallGo = new GameObject(wallMesh.name);
                    wallGo.transform.SetParent(toModify.invisibleWallsRoot, false);
                    var meshCollide = wallGo.AddComponent<MeshCollider>();
                    meshCollide.sharedMesh = wallMesh;
                }
            }
        }

        public static GzneFile FindSingularGzne(string worldName) {
            var gzneFileAssetGuids = AssetDatabase.FindAssets($"glob:\"{worldName}.gzne\"");

            if (gzneFileAssetGuids.Length == 0) {
                Debug.LogError($"Could not find a world file to match calculated world name {worldName}");
                return null;
            }
            if (gzneFileAssetGuids.Length > 1) {
                Debug.LogError($"Found {gzneFileAssetGuids.Length} world files to match calculated world name {worldName}, only expecting one...");
                return null;
            }
            return AssetDatabase.LoadAssetAtPath<GzneFile>(AssetDatabase.GUIDToAssetPath(gzneFileAssetGuids[0]));
        }

        public static GcnkFile[] FindTilesForWorld(GzneFile gzneFile) {
            string worldName = gzneFile.name;

            List<GcnkFile> chunks = new();
            for (var x = gzneFile.MinChunkX; x <= gzneFile.MaxChunkX; x += gzneFile.TilePerChunkAxis) {
                for (var y = gzneFile.MinChunkZ; y <= gzneFile.MaxChunkZ; y += gzneFile.TilePerChunkAxis) {
                    var chunkFileName = $"{worldName}_{x}_{y}";

                    var gcnkFileAssetPaths = AssetDatabase.FindAssets($"glob:\"{chunkFileName}.gcnk\"").Select(AssetDatabase.GUIDToAssetPath).ToArray();
                    if (gcnkFileAssetPaths.Length == 0) {
                        continue;
                    }
                    if (gcnkFileAssetPaths.Length > 1) {
                        Debug.LogError($"Found {gcnkFileAssetPaths.Length} cunk files for {chunkFileName}, only expecting one...\nUsing the first one at {gcnkFileAssetPaths[0]}");
                    }

                    var chunk = AssetDatabase.LoadAssetAtPath<GcnkFile>(gcnkFileAssetPaths[0]);
                    chunks.Add(chunk);
                }
            }

            return chunks.ToArray();
        }

        public static void SetLightProperties(Light unityLight, RawLight rawLight) {
            unityLight.range = rawLight.Range;
            unityLight.color = rawLight.Color;
            unityLight.intensity = rawLight.Intensity;
            unityLight.lightmapBakeType = LightmapBakeType.Baked;
        }
    }
}
