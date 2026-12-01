#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NekoNeko.NNToon
{
    [Serializable] internal class PropInfo { public string name,label,jp,group,groupJp,section,sectionJp,textureKeyword,uiBlock,uiSub; public bool toggle; public string[] options,keywords; public int[] values; }
    [Serializable] internal class ActionInfo { public string key,value; }
    [Serializable] internal class PresetInfo { public int mode; public ActionInfo[] actions; }
    [Serializable] internal class Schema { public PropInfo[] properties; public PresetInfo[] presets; public string[] featureKeywords; }
    internal static class Alpha
    {
        internal const string Root="Packages/jp.nekoneko.nntoon";
        internal const string OutputRoot="Assets/nekoneko/NNToonShaderGenerated";
        internal static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent=Path.GetDirectoryName(folder).Replace('\\','/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(folder));
        }
        internal const string ShaderName="Hidden/NN/Legacy/Toon Shader";
        static Schema data;
        internal static Schema Data { get { if(data==null) { var text=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Editor/NNToonSchema.json"); if(!text)throw new FileNotFoundException("NNToonSchema.json"); data=JsonUtility.FromJson<Schema>(text.text); } return data; } }
        internal static bool IsNN(Material m) { return m && m.shader && m.shader.name==ShaderName; }
        internal static float Num(Material m,string p) { if(!m.HasProperty(p))return 0; int i=m.shader.FindPropertyIndex(p); return i>=0&&m.shader.GetPropertyType(i)==ShaderPropertyType.Int?m.GetInteger(p):m.GetFloat(p); }
        internal static void SetNum(Material m,string p,float v) { if(!m.HasProperty(p))return; int i=m.shader.FindPropertyIndex(p); if(i>=0&&m.shader.GetPropertyType(i)==ShaderPropertyType.Int)m.SetInteger(p,Mathf.RoundToInt(v)); else m.SetFloat(p,v); }
        // Rebuild only keywords actually described by upstream property metadata.
        // Unknown/unmapped keywords are preserved, including imported Poi materials' keywords.
        internal static void Sync(Material m)
        {
            if(!IsNN(m))return;
            var declared=new HashSet<string>(Data.featureKeywords,StringComparer.Ordinal);
            var managed=new HashSet<string>(StringComparer.Ordinal); var active=new HashSet<string>(StringComparer.Ordinal);
            foreach(var p in Data.properties)
            {
                if(!m.HasProperty(p.name))continue;
                if(!string.IsNullOrEmpty(p.textureKeyword)&&declared.Contains(p.textureKeyword))
                { managed.Add(p.textureKeyword); if(m.GetTexture(p.name))active.Add(p.textureKeyword); }
                if(p.keywords==null||p.keywords.Length==0)continue;
                foreach(var k in p.keywords)if(declared.Contains(k))managed.Add(k);
                int at=p.toggle?(Num(m,p.name)>0.5f?0:-1):Array.IndexOf(p.values??new int[0],Mathf.RoundToInt(Num(m,p.name)));
                if(at>=0&&at<p.keywords.Length&&declared.Contains(p.keywords[at]))active.Add(p.keywords[at]);
            }
            foreach(var k in managed){ if(active.Contains(k))m.EnableKeyword(k);else m.DisableKeyword(k); }
        }
        internal static void ApplyPreset(Material m,int mode)
        {
            var preset=Data.presets.FirstOrDefault(x=>x.mode==mode); if(preset==null)return;
            SetNum(m,"_Mode",mode);
            foreach(var a in preset.actions)
            {
                if(a.key=="render_type"){m.SetOverrideTag("RenderType",a.value);continue;}
                if(a.key=="render_queue"){if(int.TryParse(a.value,out int queue))m.renderQueue=queue;continue;}
                if(float.TryParse(a.value,NumberStyles.Float,CultureInfo.InvariantCulture,out float value))SetNum(m,a.key,value);
            }
            Sync(m);
        }
        internal static Material Create(){var s=Shader.Find(ShaderName); if(!s)throw new InvalidOperationException("NN shader was not imported"); var m=new Material(s); ApplyPreset(m,0);Sync(m);return m;}
        [MenuItem("ねこねこツール/NN - Toon Shader/旧版互換/新規マテリアル")]
        static void New(){try{var m=Create(); ProjectWindowUtil.CreateAsset(m,"NN Toon Material.mat");}catch(Exception e){Debug.LogException(e);}}
        [MenuItem("ねこねこツール/NN - Toon Shader/旧版互換/Poiyomiから複製変換")]
        static void Convert()
        {
            var inputs=Selection.objects.OfType<Material>().Where(m=>m.shader&&m.shader.name==".poiyomi/Poiyomi Toon").ToArray();
            if(inputs.Length==0){EditorUtility.DisplayDialog("NN Toon","Projectで未Lockの標準Poiyomi Toonマテリアルを選択してください。","OK");return;}
            var shader=Shader.Find(ShaderName); if(!shader){Debug.LogError("NN Shader not found");return;}
            var created=new List<UnityEngine.Object>();
            foreach(var old in inputs)
            {
                var p=AssetDatabase.GetAssetPath(old); var folder=Path.GetDirectoryName(p).Replace('\\','/'); if(!folder.StartsWith("Assets/",StringComparison.Ordinal) && folder!="Assets"){folder=OutputRoot;EnsureFolder(folder);}
                var copy=new Material(old); int q=old.renderQueue; string tag=old.GetTag("RenderType",false,""); var kw=old.shaderKeywords;
                copy.shader=shader;copy.shaderKeywords=kw;copy.renderQueue=q;copy.SetOverrideTag("RenderType",tag); SetNum(copy,"_NNLilLighting",0);SetNum(copy,"_ForgotToLockMaterial",0); SetNum(copy,"_ShaderOptimizerEnabled",0);
                // Keep original keyword state initially; user may explicitly resync metadata.
                string path=AssetDatabase.GenerateUniqueAssetPath(folder+"/"+old.name+"_NN.mat");AssetDatabase.CreateAsset(copy,path);created.Add(copy);
            }
            AssetDatabase.SaveAssets();Selection.objects=created.ToArray();
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/旧版互換/テストマテリアル生成（12個）")]
        static void Samples()
        {
            string dir=OutputRoot+"/AlphaSamples";EnsureFolder(dir);var assets=new List<UnityEngine.Object>();
            for(int i=0;i<12;i++)
            {
                var m=Create();m.SetColor("_Color",Color.HSVToRGB((i%4)/4f,.55f,.8f)); SetNum(m,"_LightingMode",1);SetNum(m,"_ShadingEnabled",1);
                if(i>=4){SetNum(m,"_EnableEmission",1);m.SetColor("_EmissionColor",Color.HSVToRGB((i%4)/4f,.6f,1));SetNum(m,"_EmissionStrength",.2f+(i%4)*.3f);}
                if(i>=8){SetNum(m,"_NNLilLighting",1);SetNum(m,"_NNLightMinLimit",.1f);SetNum(m,"_NNMonochromeLighting",.5f);SetNum(m,"_EnableRimLighting",1);SetNum(m,"_RimBlendStrength",.3f);}
                Sync(m); string p=AssetDatabase.GenerateUniqueAssetPath(dir+"/NN_"+i.ToString("00")+".mat");AssetDatabase.CreateAsset(m,p);assets.Add(m);
            }
            AssetDatabase.SaveAssets();Selection.objects=assets.ToArray();Debug.Log("NN alpha: 12 materials created. All use the same editable shader asset.");
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/旧版互換/選択マテリアル 共有状況・容量テスト")]
        static void Report()
        {
            var mats=Selection.objects.OfType<Material>().Where(IsNN).Distinct().ToArray(); if(mats.Length==0){EditorUtility.DisplayDialog("NN Toon","ProjectでNNマテリアルを選択してください。","OK");return;}
            var sb=new System.Text.StringBuilder();sb.AppendLine("NN - Toon Shader v0.1.5-alpha.1 / shared shader check");sb.AppendLine("Unity="+Application.unityVersion+" graphics="+SystemInfo.graphicsDeviceType);sb.AppendLine("materials="+mats.Length+" unique shader assets="+mats.Select(m=>AssetDatabase.GetAssetPath(m.shader)).Distinct().Count());
            var groups=mats.GroupBy(m=>string.Join(" ",m.shaderKeywords.OrderBy(k=>k,StringComparer.Ordinal))).ToArray();sb.AppendLine("keyword configurations="+groups.Length); foreach(var g in groups)sb.AppendLine("group="+g.Count()+" keywords="+g.Key);
            foreach(var m in mats)sb.AppendLine(m.name+" / shader supported="+m.shader.isSupported+" / shader messages="+ShaderUtil.GetShaderMessages(m.shader).Length);
            var dir=Path.GetFullPath("Library/NNToonAlphaTests/"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));Directory.CreateDirectory(dir);
            try{var build=new AssetBundleBuild{assetBundleName="nn_materials",assetNames=mats.Select(AssetDatabase.GetAssetPath).Distinct().ToArray()};var result=BuildPipeline.BuildAssetBundles(dir,new[]{build},BuildAssetBundleOptions.ChunkBasedCompression|BuildAssetBundleOptions.ForceRebuildAssetBundle,BuildTarget.StandaloneWindows64);if(result==null)sb.AppendLine("Build FAILED");else sb.AppendLine("bundle bytes="+new FileInfo(Path.Combine(dir,"nn_materials")).Length);}
            catch(Exception e){sb.AppendLine("Build ERROR: "+e);}
            sb.AppendLine("Not a VRChat bundle or GPU benchmark. Unity shader_feature variants remain; no Thry lock or NDMF hook.");string path=Path.Combine(dir,"Report.txt");File.WriteAllText(path,sb.ToString());Debug.Log(sb.ToString());EditorUtility.RevealInFinder(path);
        }
    }
}
#endif
