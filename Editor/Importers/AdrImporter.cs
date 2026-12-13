using ForgeLightToolkit.Editor.FileTypes.Adr;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace ForgeLightToolkit.Editor.Importers {
    // Queue weight to be after DME, DMA, DSK, and all other importers
    [ScriptedImporter(1, "adr", FLTKEditorUtils.QUEUE_OFF_STAGE_2_ADR)]
    public class AdrImporter : ScriptedImporter {
        public override void OnImportAsset(AssetImportContext ctx) {
            if (string.IsNullOrEmpty(ctx.assetPath)) {
                ctx.LogImportError($"Invalid asset path. ({ctx.assetPath})");
                return;
            }

            var adrFile = ScriptableObject.CreateInstance<AdrFile>();

            // Logging the error here allows the ADR file to still be searchable in the asset manager with t:adrFile
            ctx.AddObjectToAsset("Adr", adrFile);

            if (!adrFile.Load(ctx.assetPath)) {
                ctx.LogImportError($"Failed to load adr file. ({ctx.assetPath})");
                return;
            }

            adrFile.CreateAssetObject(ctx);
        }
    }
}
