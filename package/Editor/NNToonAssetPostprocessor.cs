#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

namespace NNToon
{
    internal class NNToonAssetPostprocessor : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            var id = Shader.PropertyToID("_lilToonVersion");
            foreach(var path in importedAssets)
            {
                if(!path.EndsWith(".mat")) continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!lilMaterialUtils.CheckShaderIsNNToon(material)) continue;

                lilStartup.MigrateMaterial(material);
                if(lilShaderUtils.IsMultiShaderName(material.shader.name))
                {
                    lilMaterialUtils.SetupMultiMaterial(material);
                }
            }
        }
    }
}
#endif
