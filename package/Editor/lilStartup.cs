#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEngine.Networking;
using System;
using System.IO;
using System.Collections;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;

namespace NNToon
{
    public static class lilStartup
    {
        [InitializeOnLoadMethod]
        public static void lilStartupMethod()
        {
            //------------------------------------------------------------------------------------------------------------------------------
            // Variables
            AssetDatabase.importPackageStarted -= PackageVersionChecker;
            AssetDatabase.importPackageStarted += PackageVersionChecker;
            EditorApplication.playModeStateChanged -= PlayModeStateChanged;
            EditorApplication.playModeStateChanged += PlayModeStateChanged;

            //------------------------------------------------------------------------------------------------------------------------------
            // Shader setting
            NNToonSetting shaderSetting = null;
            NNToonSetting.InitializeShaderSetting(ref shaderSetting);
            string currentRPPath = lilDirectoryManager.GetCurrentRPPath();
            if(File.Exists(currentRPPath))
            {
                var srRP = new StreamReader(currentRPPath);
                string shaderRP = srRP.ReadLine();
                string shaderAPI = srRP.ReadLine();
                string shaderLTCGI = srRP.ReadLine();
                srRP.Close();

                bool shouldRewrite = false;
                string projectRP = lilRenderPipelineReader.GetRP().ToString();
                string projectAPI = SystemInfo.graphicsDeviceType.ToString();
                #if LILTOON_LTCGI
                string projectLTCGI = "LTCGI";
                #else
                string projectLTCGI = "";
                #endif
                var swRP = new StreamWriter(currentRPPath,false);
                swRP.WriteLine(projectRP);
                swRP.WriteLine(projectAPI);
                swRP.WriteLine(projectLTCGI);
                swRP.Close();

                if(shaderRP != projectRP)
                {
                    Debug.Log("[NNToon] Switch " + shaderRP + " to " + projectRP);
                    shouldRewrite = true;
                }

                if(shaderAPI != projectAPI)
                {
                    Debug.Log("[NNToon] Switch " + shaderAPI + " to " + projectAPI);
                    shouldRewrite = true;
                }

                if(shaderLTCGI != projectLTCGI)
                {
                    Debug.Log("[NNToon] Switch LTCGI");
                    shouldRewrite = true;
                }

                if(shouldRewrite)
                {
                    if(shaderSetting.isDebugOptimize)
                    {
                        NNToonSetting.ApplyShaderSettingOptimized();
                    }
                    else
                    {
                        if(lilShaderAPI.IsTextureLimitedAPI())
                        {
                            NNToonSetting.TurnOffAllShaderSetting(ref shaderSetting);
                            NNToonSetting.CheckTextures(ref shaderSetting);
                        }

                        NNToonSetting.TurnOnAllShaderSetting(ref shaderSetting);
                        NNToonSetting.ApplyShaderSetting(shaderSetting);
                    }
                }
            }

            //------------------------------------------------------------------------------------------------------------------------------
            // Version check
            if(string.IsNullOrEmpty(lilEditorParameters.instance.versionInfo))
            {
                // NNUpdateNotice checks the official feeds instead.
            }

            //------------------------------------------------------------------------------------------------------------------------------
            // Update
            if(shaderSetting.previousVersion != lilConstants.currentVersionValue)
            {
                // Migrate Materials
                if(shaderSetting.isMigrateInStartUp) EditorApplication.delayCall += MigrateMaterials;
                shaderSetting.previousVersion = lilConstants.currentVersionValue;
                NNToonSetting.SaveShaderSetting(shaderSetting);

                #if UNITY_2019_4_OR_NEWER
                    // Update custom shaders
                    var folders = new List<string>();
                    foreach(var shaderPath in lilDirectoryManager.FindAssetsPath("t:shader").Where(p => p.Contains(".nncontainer")))
                    {
                        string folder = Path.GetDirectoryName(shaderPath);
                        if(folders.Contains(folder)) continue;
                        var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
                        int versionIndex = shader.FindPropertyIndex("_lilToonVersion");
                        if(
                            versionIndex != -1 &&
                            shader.GetPropertyDefaultFloatValue(versionIndex) == lilConstants.currentVersionValue &&
                            !ShaderUtil.ShaderHasError(shader)
                        ) continue;
                        folders.Add(folder);
                    }
                    foreach(var folder in folders)
                    {
                        AssetDatabase.ImportAsset(folder, ImportAssetOptions.ImportRecursive);
                    }
                #endif
            }

            //------------------------------------------------------------------------------------------------------------------------------
            // Turn on all settings when auto
            if(!string.IsNullOrEmpty(lilEditorParameters.instance.modifiedShaders)) 
            {
                EditorApplication.delayCall -= NNToonSetting.SetShaderSettingAfterBuild;
                EditorApplication.delayCall += NNToonSetting.SetShaderSettingAfterBuild;
            }
        }

        private static void PlayModeStateChanged(PlayModeStateChange playModeStateChange)
        {
            if(playModeStateChange == PlayModeStateChange.EnteredEditMode)
            {
                NNToonSetting.SetShaderSettingAfterBuild();
            }
        }

        private static IEnumerator GetLatestVersionInfo()
        {
            using(UnityWebRequest webRequest = UnityWebRequest.Get(lilConstants.versionInfoURL))
            {
                yield return webRequest.SendWebRequest();
                #if UNITY_2020_2_OR_NEWER
                    if(webRequest.result == UnityWebRequest.Result.Success)
                #else
                    if(!webRequest.isNetworkError && !webRequest.isHttpError)
                #endif
                {
                    string versionInfo = webRequest.downloadHandler.text;
                    if(!string.IsNullOrWhiteSpace(versionInfo) && versionInfo.TrimStart().StartsWith("{"))
                    {
                        lilEditorParameters.instance.versionInfo = versionInfo;
                    }
                }
            }
        }

        internal static void MigrateMaterials()
        {
            EditorApplication.delayCall -= MigrateMaterials;
            foreach(var material in lilDirectoryManager.FindAssets<Material>("t:material"))
            {
                MigrateMaterial(material);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        internal static void MigrateMaterial(Material material)
        {
            if(!lilMaterialUtils.CheckShaderIsNNToon(material)) return;
            var id = material.shader.GetPropertyNameId(material.shader.FindPropertyIndex("_lilToonVersion"));
            int version = 0;
            if(material.HasProperty(id)) version = (int)material.GetFloat(id);
            if(version >= lilConstants.currentVersionValue) return;
            Debug.Log("[NNToon]Run migration: " + material.name);
            material.SetFloat(id, lilConstants.currentVersionValue);

            // 1.2.7 -> 1.2.8
            if(version < 21)
            {
                if(material.shader.name.Contains("NN/NNToonMulti"))
                {
                    int renderQueue = lilMaterialUtils.GetTrueRenderQueue(material);
                    material.shader = material.HasProperty("_UseOutline") && material.GetFloat("_UseOutline") != 0.0f ? Shader.Find("Hidden/NNToonMultiOutline") : Shader.Find("NN/NNToonMulti");
                    material.renderQueue = renderQueue;
                }
            }
        }

        private static void PackageVersionChecker(string packageName)
        {
            int indexlil = packageName.IndexOf("NNToon_");
            if(indexlil < 0) indexlil = packageName.IndexOf("jp.nekoneko.nntoon-");
            if(indexlil < 0) return;

            if(lilDirectoryManager.GetSettingLockPath().Contains("Packages"))
            {
                if(!EditorUtility.DisplayDialog("NNToon", lilLanguageManager.GetLoc("sDialogImportPackage"), lilLanguageManager.GetLoc("sYes"), lilLanguageManager.GetLoc("sNo")))
                {
                    CoroutineHandler.StartStaticCoroutine(ClosePackageImportWindow());
                    return;
                }
            }

            string packageVerString = packageName.Substring(indexlil + 8);

            var semPackage = new SemVerParser(packageVerString, true);
            var semCurrent = new SemVerParser(lilConstants.currentVersionName);
            if(semPackage == null || semCurrent == null) return;

            if(semPackage < semCurrent)
            {
                if(!EditorUtility.DisplayDialog("NNToon", lilLanguageManager.GetLoc("sDialogImportOldVer"), lilLanguageManager.GetLoc("sYes"), lilLanguageManager.GetLoc("sNo")))
                {
                    CoroutineHandler.StartStaticCoroutine(ClosePackageImportWindow());
                    return;
                }
            }
        }

        private static IEnumerator ClosePackageImportWindow()
        {
            var type = typeof(Editor).Assembly.GetType("UnityEditor.PackageImport");
            var method = typeof(EditorWindow).GetMethod("HasOpenInstances", BindingFlags.Static | BindingFlags.Public);
            if(method != null)
            {
                var genmethod = method.MakeGenericMethod(type);
                while(!(bool)genmethod.Invoke(null,null))
                {
                    yield return null;
                }
                EditorWindow.GetWindow(type).Close();
            }
        }

        private static int[] ReadSemVer(string sem)
        {
            var parts = sem.Split('.');
            if(parts.Length < 3) return null;
            int major, minor, patch;
            try
            {
                major = int.Parse(parts[0]);
                minor = int.Parse(parts[1]);
                patch = int.Parse(parts[2]);
            }
            catch
            {
                return null;
            }
            return new[]{major,minor,patch};
        }
    }

    //------------------------------------------------------------------------------------------------------------------------------
    // based on CoroutineHandler.cs
    // https://github.com/Unity-Technologies/EndlessRunnerSampleGame/blob/master/Assets/Scripts/CoroutineHandler.cs
    public class CoroutineHandler : MonoBehaviour
    {
        protected static CoroutineHandler m_Instance;
        public static CoroutineHandler Instance
        {
            get
            {
                if(m_Instance == null)
                {
                    var o = new GameObject("CoroutineHandler")
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    m_Instance = o.AddComponent<CoroutineHandler>();
                }

                return m_Instance;
            }
        }

        public void OnDisable()
        {
            if(m_Instance) Destroy(m_Instance.gameObject);
        }

        public static Coroutine StartStaticCoroutine(IEnumerator coroutine)
        {
            return Instance.StartCoroutine(coroutine);
        }
    }
}
#endif