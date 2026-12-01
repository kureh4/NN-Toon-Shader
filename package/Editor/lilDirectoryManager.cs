#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NNToon
{
    internal class lilDirectoryManager
    {
        public const string editorSettingTempPath           = "Temp/NNToonEditorSetting";
        public const string languageSettingTempPath         = "Temp/NNToonLanguageSetting";
        public const string versionInfoTempPath             = "Temp/NNToonVersion";
        public const string packageListTempPath             = "Temp/NNToonPackageList";
        public const string forceOptimizeBuildTempPath      = "Temp/NNToonForceOptimizeBuild";
        public const string postBuildTempPath               = "Temp/NNToonPostBuild";
        public const string startupTempPath                 = "Temp/NNToonStartup";

        public static string GetPackageJsonPath()           => GUIDToPath("7c0532ffd66e55860eac5174eaef0035"); // "package.json"
        public static string GetBaseShaderFolderPath()      => GUIDToPath("0184c4c1572eea3e7570b9c9018c1d6d"); // "BaseShaderResources"
        public static string GetEditorFolderPath()          => GUIDToPath("1a307c62b15fde8a85794927656495b2"); // "Editor"
        public static string GetPresetsFolderPath()         => GUIDToPath("fac6494379a1ef6f10b5d80031293bec"); // "Presets"
        public static string GetEditorPath()                => GUIDToPath("80982df8ed4c690b7668df81841ad888"); // "Editor/lilInspector.cs"
        public static string GetShaderFolderPath()          => GUIDToPath("bbd40877c375ab4cd2bf6a8951b50084"); // "Shader"
        public static string GetShaderPipelinePath()        => GUIDToPath("32299664512e2e042bbc351c1d46d383"); // "Shader/Includes/lil_pipeline.hlsl";
        public static string GetShaderCommonPath()          => GUIDToPath("4560fccfecf28832e4c34599c109bed5"); // "Shader/Includes/lil_common.hlsl";
        public static string GetGUIBoxInDarkPath()          => GUIDToPath("e63e270c339a4544e132c3dcfba5e42c"); // "Editor/Resources/gui_box_inner_dark.guiskin"
        public static string GetGUIBoxInLightPath()         => GUIDToPath("6c319337a07f678ec7f016d95028b072"); // "Editor/Resources/gui_box_inner_light.guiskin"
        public static string GetGUIBoxInHalfDarkPath()      => GUIDToPath("05327871949464513fbe948723d90c6b"); // "Editor/Resources/gui_box_inner_half_dark.guiskin"
        public static string GetGUIBoxInHalfLightPath()     => GUIDToPath("cf14b66ce7cf365674b93d4e06628849"); // "Editor/Resources/gui_box_inner_half_light.guiskin"
        public static string GetGUIBoxOutDarkPath()         => GUIDToPath("4d4197b05c4fefe0ac257702c2b526ae"); // "Editor/Resources/gui_box_outer_dark.guiskin"
        public static string GetGUIBoxOutLightPath()        => GUIDToPath("322cdfba1158dc92b2052073090ce720"); // "Editor/Resources/gui_box_outer_light.guiskin"
        public static string GetGUICustomBoxDarkPath()      => GUIDToPath("c5136dc2db52c12a45a355a8249c1067"); // "Editor/Resources/gui_custom_box_dark.guiskin"
        public static string GetGUICustomBoxLightPath()     => GUIDToPath("f816294d10d31fa84413239a91e8e5c8"); // "Editor/Resources/gui_custom_box_light.guiskin"
        public static string GetCurrentRPPath()             => GUIDToPath("6e551af5780b86108e5bf45303abbc14"); // "Editor/CurrentRP.txt"
        public static string GetClusterCreatorKitPath()     => GUIDToPath("6f11c0d5c326e4a6c851aa1c02ff11ee"); // "ClusterCreatorKit/package.json"
        public static string GetMainFolderPath() // "Packages/jp.nekoneko.nntoon"
        {
            string editorPath = GetEditorFolderPath();
            return editorPath.Substring(0, editorPath.Length - 7);
        }
        public static string GetShaderSettingPath()         => "ProjectSettings/NNToonSetting.json";     // "ProjectSettings/NNToonSetting.json"
        public static string GetSettingLockPath()           => GetMainFolderPath() + "/SettingLock.json"; // "SettingLock.json"
        public static string[] GetShaderFolderPaths()       => new[] {GetShaderFolderPath()};
        public static string GetSettingFolderPath()         => GetMainFolderPath();
        public static string GUIDToPath(string GUID)        => AssetDatabase.GUIDToAssetPath(GUID);

        public static bool ExistsClusterCreatorKit() => !string.IsNullOrEmpty(GetClusterCreatorKitPath());

        public static IEnumerable<string> FindAssetsPath(string filter, string[] folders)
        {
            return AssetDatabase.FindAssets(filter, folders).Select(id => GUIDToPath(id));
        }

        public static IEnumerable<string> FindAssetsPath(string filter)
        {
            return AssetDatabase.FindAssets(filter).Select(id => GUIDToPath(id));
        }

        public static IEnumerable<T> FindAssets<T>(string filter, string[] folders) where T : Object
        {
            return FindAssetsPath(filter, folders).Select(p => AssetDatabase.LoadAssetAtPath<T>(p));
        }

        public static IEnumerable<T> FindAssets<T>(string filter) where T : Object
        {
            return FindAssetsPath(filter).Select(p => AssetDatabase.LoadAssetAtPath<T>(p));
        }
    }
}
#endif