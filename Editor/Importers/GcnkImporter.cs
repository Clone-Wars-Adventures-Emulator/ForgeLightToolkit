using ForgeLightToolkit.Editor.FileTypes.Gcnk;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ForgeLightToolkit.Editor.Importers {
    [ScriptedImporter(1, "gcnk", FLTKEditorUtils.QUEUE_OFF_STAGE_1_POST_IMAGES)]
    public class GcnkImporter : ScriptedImporter {
        public override void OnImportAsset(AssetImportContext ctx) {
            if (string.IsNullOrEmpty(ctx.assetPath)) {
                ctx.LogImportError($"Invalid asset path. ({ctx.assetPath})");
                return;
            }

            var gcnkFile = ScriptableObject.CreateInstance<GcnkFile>();

            ctx.AddObjectToAsset("Gcnk", gcnkFile);

            if (!gcnkFile.Load(ctx.assetPath, out var empty)) {
                if (!empty) {
                    // only log an import failure as a failure if the file wasnt empty
                    ctx.LogImportError($"Failed to load gcnk file. ({ctx.assetPath})");
                }
                return;
            }

            ctx.AddObjectToAsset("Mesh", gcnkFile.Mesh);

            if (gcnkFile.DetailMask != null) {
                ctx.AddObjectToAsset("DetailMask", gcnkFile.DetailMask);
            }

            gcnkFile.CreateAssetObject(ctx);
        }
    }
}
