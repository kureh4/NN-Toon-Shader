#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NekoNeko.NNToon
{
    // Read-only preflight. A candidate is never a certification of rendering parity.
    internal sealed class NNMaterialPreflight : EditorWindow
    {
        [Serializable] internal sealed class Variant { public string sourceShader, targetShader; public string[] matching; }
        [Serializable] internal sealed class Property { public string name, type; }
        [Serializable] internal sealed class Rule { public Property[] source, target; public string status, condition; }
        [Serializable] internal sealed class Schema { public int schemaVersion; public Variant[] lilVariants; public Rule[] poiRules; }
        private const string SchemaGuid = "52f4eac189764dbaa870482b1c891bc4";
        private GameObject avatar;
        private Material material;
        private Vector2 scroll;
        private string report = "";
        [MenuItem("ねこねこツール/NN - Toon Shader/マテリアル変換事前検査")]
        private static void Open()
        {
            var w = GetWindow<NNMaterialPreflight>("NN 変換事前検査");
            w.material = Selection.activeObject as Material;
            w.avatar = Selection.activeGameObject;
        }
        private void OnGUI()
        {
            avatar = (GameObject)EditorGUILayout.ObjectField("アバター / オブジェクト",avatar,typeof(GameObject),true);
            material = (Material)EditorGUILayout.ObjectField("個別マテリアル",material,typeof(Material),false);
            EditorGUILayout.HelpBox("読み取り専用の宣言検査です。実際の変換やアセット編集は行いません。描画・アニメーションの互換性は未認証です。",MessageType.Info);
            using(new EditorGUI.DisabledScope(!avatar && !material))
                if(GUILayout.Button("事前検査")) Run();
            if(!string.IsNullOrEmpty(report))
            {
                if(GUILayout.Button("レポートをコピー")) EditorGUIUtility.systemCopyBuffer=report;
                scroll=EditorGUILayout.BeginScrollView(scroll);
                EditorGUILayout.TextArea(report,GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();
            }
        }
        internal static Schema Load()
        {
            var path = AssetDatabase.GUIDToAssetPath(SchemaGuid);
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if(!asset) throw new InvalidOperationException("変換スキーマが見つかりません。");
            var schema=JsonUtility.FromJson<Schema>(asset.text);
            if(schema==null || schema.schemaVersion!=1 || schema.lilVariants==null || schema.poiRules==null)
                throw new InvalidOperationException("未対応の変換スキーマです。");
            return schema;
        }
        private void Run()
        {
            var log=new StringBuilder();
            try
            {
                var schema=Load();
                var mats=new HashSet<Material>();
                if(material) mats.Add(material);
                if(avatar)
                    foreach(var renderer in avatar.GetComponentsInChildren<Renderer>(true))
                        foreach(var m in renderer.sharedMaterials) if(m) mats.Add(m);
                log.AppendLine("NN Material Conversion Preflight / read-only");
                log.AppendLine("対象数: "+mats.Count);
                foreach(var m in mats.OrderBy(m=>m.name))
                {
                    try { Inspect(m,schema,log); }
                    catch(Exception e) { log.AppendLine("検査中断（元データ変更なし）: "+e.Message); }
                }
                log.AppendLine("全件自動置換保留: ソースのバージョン、実効機能、キーワード、パス、アニメーション、描画比較は別途検証が必要です。");
            }
            catch(Exception e) { log.AppendLine("検査中断（元データ変更なし）: "+e.Message); }
            report=log.ToString();
        }
        private static Dictionary<string,int> Index(Shader shader)
        {
            var result=new Dictionary<string,int>(StringComparer.Ordinal);
            for(int i=0;i<shader.GetPropertyCount();i++) result[shader.GetPropertyName(i)]=i;
            return result;
        }
        private static bool DeclaredTypeMatches(ShaderPropertyType actual,string declared)
        {
            if(string.IsNullOrEmpty(declared)) return false;
            string d=declared.Trim().ToLowerInvariant();
            if(d.StartsWith("range(")) return actual==ShaderPropertyType.Range;
            switch(d)
            {
                case "float": return actual==ShaderPropertyType.Float;
                case "int": case "integer": return actual==ShaderPropertyType.Int || actual==ShaderPropertyType.Float; // legacy ShaderLab Int can be reflected as Float
                case "color": return actual==ShaderPropertyType.Color;
                case "vector": return actual==ShaderPropertyType.Vector;
                case "2d": case "3d": case "cube": case "2darray": case "cubearray": return actual==ShaderPropertyType.Texture;
                default: return false;
            }
        }
        private static bool CheckProperty(Shader shader, Dictionary<string,int> index, Property p, StringBuilder log)
        {
            if(p==null || string.IsNullOrEmpty(p.name)) {log.AppendLine("  BLOCK: invalid schema property");return false;}
            if(!index.TryGetValue(p.name,out int i)) {log.AppendLine("  BLOCK: missing "+shader.name+" / "+p.name);return false;}
            var actual=shader.GetPropertyType(i);
            if(!DeclaredTypeMatches(actual,p.type)) {log.AppendLine("  BLOCK: type "+p.name+" expected "+p.type+" actual "+actual);return false;}
            if(actual==ShaderPropertyType.Texture)
            {
                var d=shader.GetPropertyTextureDimension(i).ToString().ToLowerInvariant();
                string expected=p.type.Trim().ToLowerInvariant();
                if(expected=="2d") expected="tex2d";
                else if(expected=="3d") expected="tex3d";
                else if(expected=="2darray") expected="tex2darray";
                if(d!=expected) {log.AppendLine("  BLOCK: texture dimension "+p.name+" / "+d);return false;}
            }
            return true;
        }
        private static void Inspect(Material m, Schema schema, StringBuilder log)
        {
            log.AppendLine("\n--- "+m.name+" ---");
            var src=m.shader;
            if(!src) {log.AppendLine("BLOCK: missing source shader");return;}
            log.AppendLine("Source: "+src.name);
            var variant=schema.lilVariants.FirstOrDefault(v=>v.sourceShader==src.name);
            if(variant!=null) {InspectLil(m,src,variant,log);return;}
            if(src.name==".poiyomi/Poiyomi Toon") {InspectPoi(m,src,schema,log);return;}
            log.AppendLine("BLOCK: 未登録シェーダー。Locked版・別バージョン・旧NNも推測で変換しません。");
        }
        private static void InspectLil(Material m, Shader src, Variant v, StringBuilder log)
        {
            var dst=Shader.Find(v.targetShader);
            if(!dst || !dst.isSupported) {log.AppendLine("BLOCK: target unavailable "+v.targetShader);return;}
            var a=Index(src);var b=Index(dst);
            var known=new HashSet<string>(v.matching,StringComparer.Ordinal);
            int passed=0,blocked=0;
            foreach(var name in known)
            {
                if(!a.TryGetValue(name,out int ai) || !b.TryGetValue(name,out int bi) || !m.HasProperty(name))
                {log.AppendLine("BLOCK: missing "+name);blocked++;continue;}
                var at=src.GetPropertyType(ai);var bt=dst.GetPropertyType(bi);
                if(at!=bt || (at==ShaderPropertyType.Texture && src.GetPropertyTextureDimension(ai)!=dst.GetPropertyTextureDimension(bi)))
                {log.AppendLine("BLOCK: type/dimension "+name);blocked++;continue;}
                if(at==ShaderPropertyType.Range)
                {
                    var limits=dst.GetPropertyRangeLimits(bi);
                    float value=m.GetFloat(name);
                    if(float.IsNaN(value)||float.IsInfinity(value)||value<limits.x||value>limits.y)
                    {log.AppendLine("REVIEW: range "+name+" = "+value);blocked++;continue;}
                }
                passed++;
            }
            var unknown=a.Keys.Where(k=>k!="_DummyProperty"&&!known.Contains(k)).ToArray();
            foreach(var name in unknown) log.AppendLine("REVIEW: unregistered "+name);
            log.AppendLine("Target: "+dst.name+" / declaration candidates "+passed+" / blocked "+blocked+" / unknown "+unknown.Length);
            log.AppendLine("Source version and render parity not verified; replacement disabled.");
        }
        internal static void InspectPoi(Material m, Shader src, Schema schema, StringBuilder log)
        {
            // Preset mapping is deliberately limited; never guess transparent blend semantics.
            var a=Index(src);
            if(!a.TryGetValue("_Mode",out int mi)||!m.HasProperty("_Mode")) {log.AppendLine("BLOCK: missing _Mode");return;}
            var mt=src.GetPropertyType(mi);
            if(mt!=ShaderPropertyType.Float && mt!=ShaderPropertyType.Range && mt!=ShaderPropertyType.Int)
            {log.AppendLine("BLOCK: invalid _Mode type");return;}
            float mode=mt==ShaderPropertyType.Int?m.GetInteger("_Mode"):m.GetFloat("_Mode");
            string target=mode==0?"NN/NNToon Shader":mode==1?"Hidden/NNToonCutout":null;
            if(target==null) {log.AppendLine("BLOCK: unsupported render preset "+mode);return;}
            var dst=Shader.Find(target);
            if(!dst || !dst.isSupported) {log.AppendLine("BLOCK: target unavailable "+target);return;}
            var b=Index(dst);var known=new HashSet<string>(StringComparer.Ordinal);
            int pass=0,blocked=0;
            foreach(var rule in schema.poiRules)
            {
                bool valid=true;
                foreach(var p in rule.source)
                {
                    known.Add(p.name);
                    if(!CheckProperty(src,a,p,log)||!m.HasProperty(p.name)) valid=false;
                }
                foreach(var p in rule.target) if(!CheckProperty(dst,b,p,log)) valid=false;
                if(valid) {pass++;log.AppendLine("REVIEW: "+string.Join(", ",rule.source.Select(p=>p.name))+" -> "+string.Join(", ",rule.target.Select(p=>p.name))+" / "+rule.status+" / "+rule.condition);}
                else blocked++;
            }
            var unclassified = a.Keys.Where(k => !known.Contains(k) && k != "_Mode").ToArray();
            int unknown = unclassified.Length;
            // A changed value helps prioritize mapping work; a default value does NOT prove inactivity.
            var defaults = new Material(src);
            try
            {
                var changed = new List<string>();
                foreach (string p in unclassified)
                {
                    switch (src.GetPropertyType(a[p]))
                    {
                        case ShaderPropertyType.Color: if (m.GetColor(p) != defaults.GetColor(p)) changed.Add(p); break;
                        case ShaderPropertyType.Vector: if (m.GetVector(p) != defaults.GetVector(p)) changed.Add(p); break;
                        case ShaderPropertyType.Int: if (m.GetInteger(p) != defaults.GetInteger(p)) changed.Add(p); break;
                        case ShaderPropertyType.Float:
                        case ShaderPropertyType.Range: if (m.GetFloat(p) != defaults.GetFloat(p)) changed.Add(p); break;
                        case ShaderPropertyType.Texture:
                            if (m.GetTexture(p) != defaults.GetTexture(p) || m.GetTextureScale(p) != defaults.GetTextureScale(p) ||
                                m.GetTextureOffset(p) != defaults.GetTextureOffset(p)) changed.Add(p);
                            break;
                    }
                }
                log.AppendLine("Unclassified changed from shader defaults: " + changed.Count);
                foreach (string p in changed) log.AppendLine("PRIORITY REVIEW: " + p);
                log.AppendLine("Default values do not establish feature inactivity.");
            }
            finally { UnityEngine.Object.DestroyImmediate(defaults); }
            log.AppendLine("Target: "+dst.name+" / rule declarations "+pass+" / blocked "+blocked+" / unclassified "+unknown);
            log.AppendLine("BLOCK: 未分類機能の有効状態・変換条件・バージョン未確認。Poiyomi変換はまだ実行しません。");
        }
    }

    // Explicit preview generation, guarded scene application and persistent restoration.
    internal sealed class NNMaterialConverterWindow : EditorWindow
    {
        private GameObject avatar;
        private Material material;
        private bool confirmed;
        private bool poiPreview;
        private GameObject generatedFor;
        private readonly List<NNConversionBatchAsset> batch = new List<NNConversionBatchAsset>();
        private const string ConversionRoot = "Assets/NN_MaterialConversion";
        private string report = "";
        private Vector2 scroll;
        [MenuItem("ねこねこツール/NN - Toon Shader/マテリアル変換（試験版）")]
        private static void Open()
        {
            var w = GetWindow<NNMaterialConverterWindow>("NN Material Converter");
            w.avatar = Selection.activeGameObject;
            w.material = Selection.activeObject as Material;
            w.confirmed = false;
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            avatar = (GameObject)EditorGUILayout.ObjectField("アバター", avatar, typeof(GameObject), true);
            material = (Material)EditorGUILayout.ObjectField("個別マテリアル", material, typeof(Material), false);
            if (EditorGUI.EndChangeCheck()) { confirmed = false; generatedFor = null; batch.Clear(); report = ""; }
            EditorGUILayout.HelpBox("lilToonの登録済み11形式を検査・変換します。描画一致は未認証。未登録プロパティは保留します。生成は元データとRendererを変更しません。適用は選択アバターの参照のみ変更します。", MessageType.Warning);
            confirmed = EditorGUILayout.ToggleLeft("試験コピーであり、描画比較が必要なことを確認", confirmed);
            poiPreview = EditorGUILayout.ToggleLeft("Poiyomiの基本色・画像だけの比較用コピーも生成（不完全・適用不可）", poiPreview);
            using (new EditorGUI.DisabledScope((!avatar && !material) || !confirmed))
                if (GUILayout.Button("変換コピーを一括生成")) Generate();
            using (new EditorGUI.DisabledScope(!CanEditAvatar() || !confirmed || generatedFor != avatar || batch.Count == 0))
                if (GUILayout.Button("変換コピーをアバターに一括適用（Undo対応）")) Apply();
            using (new EditorGUI.DisabledScope(!CanEditAvatar()))
                if (GUILayout.Button("変換前のマテリアルへ戻す")) Restore();
            using (new EditorGUI.DisabledScope(!avatar || !confirmed || generatedFor != avatar || batch.Count == 0))
                if (GUILayout.Button("差し替えAnimationClipの比較用コピーを生成")) GenerateClipPreviews();
            EditorGUILayout.LabelField("今回の変換コピー: " + batch.Count);
            if (string.IsNullOrEmpty(report)) return;
            if (GUILayout.Button("結果をコピー")) EditorGUIUtility.systemCopyBuffer = report;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private sealed class MaterialProbe : IDisposable
        {
            internal readonly Material Value;
            internal MaterialProbe(Shader shader) { Value = new Material(shader); }
            public void Dispose() { if (Value) UnityEngine.Object.DestroyImmediate(Value); }
        }

        private static readonly HashSet<string> SupportedLil = new HashSet<string>(StringComparer.Ordinal)
        {
            "lilToon", "Hidden/lilToonCutout", "Hidden/lilToonOutline", "Hidden/lilToonTransparent",
            "Hidden/lilToonTwoPassTransparentOutline", "_lil/[Optional] lilToonFakeShadow",
            "Hidden/lilToonLite", "Hidden/lilToonFur", "Hidden/lilToonGem", "_lil/lilToonMulti", "Hidden/lilToonRefraction"
        };

        private static string Check(Material m, Shader dst, string[] matching)
        {
            if (!dst || !dst.isSupported) return "NNシェーダーが使用できません";
            if (!EditorUtility.IsPersistent(m) || EditorUtility.IsDirty(m)) return "元マテリアルを保存してください";
            var known = new HashSet<string>(matching, StringComparer.Ordinal);
            var src = m.shader;
            for (int i = 0; i < src.GetPropertyCount(); i++)
            {
                string p = src.GetPropertyName(i);
                int j = dst.FindPropertyIndex(p);
                if (!known.Contains(p) && p != "_DummyProperty") return "未登録プロパティ: " + p;
                if (j < 0 || src.GetPropertyType(i) != dst.GetPropertyType(j)) return "型または定義の不一致: " + p;
                if (src.GetPropertyType(i) == ShaderPropertyType.Texture && src.GetPropertyTextureDimension(i) != dst.GetPropertyTextureDimension(j))
                    return "テクスチャ次元不一致: " + p;
                if (src.GetPropertyType(i) == ShaderPropertyType.Range)
                {
                    var limits = dst.GetPropertyRangeLimits(j);
                    float value = m.GetFloat(p);
                    if (float.IsNaN(value) || float.IsInfinity(value) || value < limits.x || value > limits.y)
                        return "範囲外: " + p;
                }
            }
            foreach (var k in m.shaderKeywords)
                if (!dst.keywordSpace.FindKeyword(k).isValid) return "未対応キーワード: " + k;
            using (var targetProbe = new MaterialProbe(dst))
            {
                if (m.GetTag("RenderType", false) != targetProbe.Value.GetTag("RenderType", false)) return "RenderType不一致";
                if (m.passCount != targetProbe.Value.passCount) return "パス数不一致";
                for (int i = 0; i < m.passCount; i++)
                    if (m.GetPassName(i) != targetProbe.Value.GetPassName(i)) return "パス名・順序不一致: " + i;
            }
            return null;
        }

        private static bool EqualValues(Material source, Material copy)
        {
            var src = source.shader;
            if (source.renderQueue != copy.renderQueue || source.enableInstancing != copy.enableInstancing ||
                source.doubleSidedGI != copy.doubleSidedGI || source.globalIlluminationFlags != copy.globalIlluminationFlags ||
                source.GetTag("RenderType", false) != copy.GetTag("RenderType", false) ||
                !new HashSet<string>(source.shaderKeywords).SetEquals(copy.shaderKeywords)) return false;
            if (source.passCount != copy.passCount) return false;
            for (int i = 0; i < source.passCount; i++)
            {
                string pass = source.GetPassName(i);
                if (pass != copy.GetPassName(i)) return false;
                if (!string.IsNullOrEmpty(pass))
                {
                    if (source.GetShaderPassEnabled(pass) != copy.GetShaderPassEnabled(pass)) return false;
                }
            }
            for (int i = 0; i < src.GetPropertyCount(); i++)
            {
                string p = src.GetPropertyName(i);
                switch (src.GetPropertyType(i))
                {
                    case ShaderPropertyType.Color: if (source.GetColor(p) != copy.GetColor(p)) return false; break;
                    case ShaderPropertyType.Vector: if (source.GetVector(p) != copy.GetVector(p)) return false; break;
                    case ShaderPropertyType.Int: if (source.GetInteger(p) != copy.GetInteger(p)) return false; break;
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range: if (source.GetFloat(p) != copy.GetFloat(p)) return false; break;
                    case ShaderPropertyType.Texture:
                        if (source.GetTexture(p) != copy.GetTexture(p) || source.GetTextureScale(p) != copy.GetTextureScale(p) ||
                            source.GetTextureOffset(p) != copy.GetTextureOffset(p)) return false;
                        break;
                    default: return false;
                }
            }
            return true;
        }

        private static void CopyPassStates(Material source, Material copy)
        {
            for (int i = 0; i < source.passCount; i++)
            {
                string pass = source.GetPassName(i);
                if (!string.IsNullOrEmpty(pass)) copy.SetShaderPassEnabled(pass, source.GetShaderPassEnabled(pass));
            }
        }

        private void Generate()
        {
            batch.Clear(); generatedFor = avatar;
            var log = new StringBuilder("NN Material Converter / alpha.42 / preview only\n");
            int generated = 0, held = 0, already = 0, poiPartial = 0;
            try
            {
                var schema = NNMaterialPreflight.Load();
                var mats = new HashSet<Material>();
                if (material) mats.Add(material);
                if (avatar)
                    foreach (var renderer in avatar.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in renderer.sharedMaterials) if (m) mats.Add(m);
                string folder = null;
                foreach (var m in mats.OrderBy(m => m.name))
                {
                    Material copy = null;
                    NNConversionBatchAsset info = null;
                    string output = null, mapping = null;
                    try
                    {
                        if (!m.shader) throw new InvalidOperationException("シェーダーなし");
                        string sourceName = m.shader.name;
                        if (sourceName.StartsWith("NN/", StringComparison.Ordinal) || sourceName.StartsWith("Hidden/NNToon", StringComparison.Ordinal))
                        { already++; log.AppendLine("ALREADY NN: " + m.name + " / " + sourceName); continue; }
                        if (sourceName == ".poiyomi/Poiyomi Toon")
                        {
                            NNMaterialPreflight.InspectPoi(m, m.shader, schema, log);
                            if (poiPreview)
                            {
                                string p = SavePoiPartial(m);
                                poiPartial++;
                                log.AppendLine("POI PARTIAL PREVIEW: " + m.name + " -> " + p + " / 基本色・画像のみ。自動適用不可。");
                            }
                            held++; log.AppendLine("KEEP POI: " + m.name + " / 完全変換条件未確定"); continue;
                        }
                        if (!SupportedLil.Contains(sourceName)) throw new InvalidOperationException("対象外: " + sourceName);
                        var variant = schema.lilVariants.FirstOrDefault(v => v.sourceShader == m.shader.name);
                        if (variant == null) throw new InvalidOperationException("対応表なし");
                        var target = Shader.Find(variant.targetShader);
                        string error = Check(m, target, variant.matching);
                        if (error != null) throw new InvalidOperationException(error);
                        copy = NNGlobalMaskArrayBuilder.CopyTyped(m, target);
                        CopyPassStates(m, copy);
                        if (!EqualValues(m, copy)) throw new InvalidOperationException("設定値の読み戻し不一致");
                        if (folder == null)
                        {
                            const string root = "Assets/NN_MaterialConversion";
                            if (!AssetDatabase.IsValidFolder(root)) AssetDatabase.CreateFolder("Assets", "NN_MaterialConversion");
                            string guid = AssetDatabase.CreateFolder(root, "Preview_" + Guid.NewGuid().ToString("N"));
                            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("出力フォルダ作成失敗");
                            folder = AssetDatabase.GUIDToAssetPath(guid);
                        }
                        string safe = string.Concat(m.name.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_'));
                        if (safe.Length > 60) safe = safe.Substring(0, 60);
                        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + safe + "_NN.mat");
                        AssetDatabase.CreateAsset(copy, path);
                        output = path;
                        AssetDatabase.SaveAssetIfDirty(copy);
                        info = ScriptableObject.CreateInstance<NNConversionBatchAsset>();
                        info.source = m;
                        info.generated = copy;
                        info.sourceHash = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(m)).ToString();
                        info.generatedHash = AssetDatabase.GetAssetDependencyHash(path).ToString();
                        string infoPath = AssetDatabase.GenerateUniqueAssetPath(path.Substring(0, path.Length - 4) + "_Mapping.asset");
                        AssetDatabase.CreateAsset(info, infoPath);
                        mapping = infoPath;
                        AssetDatabase.SaveAssetIfDirty(info);
                        batch.Add(info);
                        generated++;
                        log.AppendLine("GENERATED: " + m.name + " -> " + path + " / typed values PASS");
                    }
                    catch (Exception e)
                    {
                        if (mapping != null) AssetDatabase.DeleteAsset(mapping);
                        if (output != null) AssetDatabase.DeleteAsset(output);
                        held++; log.AppendLine("KEEP: " + m.name + " / " + e.Message);
                    }
                    finally
                    {
                        if (copy && !EditorUtility.IsPersistent(copy)) UnityEngine.Object.DestroyImmediate(copy);
                        if (info && !EditorUtility.IsPersistent(info)) UnityEngine.Object.DestroyImmediate(info);
                    }
                }
            }
            catch (Exception e) { log.AppendLine("中断: " + e.Message); }
            log.AppendLine("Generated: " + generated + " / Held: " + held + " / Already NN: " + already);
            log.AppendLine("Poiyomi partial comparison copies: " + poiPartial + " (not applicable)");
            log.AppendLine("元マテリアル・Renderer・AnimationClip未変更。描画比較が必要。");
            report = log.ToString(); Debug.Log(report);
        }


        // Explicitly incomplete comparison sample. Never enters batch or a restoration mapping.
        private static string SavePoiPartial(Material source)
        {
            if (!source || !source.shader || source.shader.name != ".poiyomi/Poiyomi Toon")
                throw new InvalidOperationException("未対応Poiyomi形式");
            if (!EditorUtility.IsPersistent(source) || EditorUtility.IsDirty(source))
                throw new InvalidOperationException("元マテリアルを保存してください");
            var s = source.shader;
            int mi = s.FindPropertyIndex("_Mode");
            if (mi < 0) throw new InvalidOperationException("Modeなし");
            var mt = s.GetPropertyType(mi);
            if (mt != ShaderPropertyType.Int && mt != ShaderPropertyType.Float && mt != ShaderPropertyType.Range)
                throw new InvalidOperationException("Mode型不一致");
            float mode = mt == ShaderPropertyType.Int ? source.GetInteger("_Mode") : source.GetFloat("_Mode");
            string targetName = mode == 0 ? "NN/NNToon Shader" : mode == 1 ? "Hidden/NNToonCutout" : null;
            if (targetName == null) throw new InvalidOperationException("比較コピーはOpaque/Cutoutのみ");
            Shader target = Shader.Find(targetName);
            if (!target || !target.isSupported) throw new InvalidOperationException("NNシェーダー非対応");
            int ci = s.FindPropertyIndex("_Color"), ti = s.FindPropertyIndex("_MainTex");
            int tc = target.FindPropertyIndex("_Color"), tt = target.FindPropertyIndex("_MainTex");
            if (ci < 0 || ti < 0 || tc < 0 || tt < 0 ||
                s.GetPropertyType(ci) != ShaderPropertyType.Color || target.GetPropertyType(tc) != ShaderPropertyType.Color ||
                s.GetPropertyType(ti) != ShaderPropertyType.Texture || target.GetPropertyType(tt) != ShaderPropertyType.Texture ||
                s.GetPropertyTextureDimension(ti) != TextureDimension.Tex2D ||
                target.GetPropertyTextureDimension(tt) != TextureDimension.Tex2D)
                throw new InvalidOperationException("基本プロパティ型不一致");
            Material copy = null;
            string saved = null;
            try
            {
                copy = new Material(target);
                copy.SetColor("_Color", source.GetColor("_Color"));
                copy.SetTexture("_MainTex", source.GetTexture("_MainTex"));
                copy.SetTextureScale("_MainTex", source.GetTextureScale("_MainTex"));
                copy.SetTextureOffset("_MainTex", source.GetTextureOffset("_MainTex"));
                if (mode == 1)
                {
                    int a = s.FindPropertyIndex("_Cutoff"), b = target.FindPropertyIndex("_Cutoff");
                    if (a < 0 || b < 0 || s.GetPropertyType(a) != ShaderPropertyType.Range || target.GetPropertyType(b) != ShaderPropertyType.Range)
                        throw new InvalidOperationException("Cutoff型不一致");
                    float v = source.GetFloat("_Cutoff");
                    var limits = target.GetPropertyRangeLimits(b);
                    if (float.IsNaN(v) || float.IsInfinity(v) || v < limits.x || v > limits.y) throw new InvalidOperationException("Cutoff範囲外");
                    copy.SetFloat("_Cutoff", v);
                    if (copy.GetFloat("_Cutoff") != v) throw new InvalidOperationException("Cutoff読み戻し不一致");
                }
                if (copy.GetColor("_Color") != source.GetColor("_Color") ||
                    copy.GetTexture("_MainTex") != source.GetTexture("_MainTex") ||
                    copy.GetTextureScale("_MainTex") != source.GetTextureScale("_MainTex") ||
                    copy.GetTextureOffset("_MainTex") != source.GetTextureOffset("_MainTex"))
                    throw new InvalidOperationException("基本プロパティ読み戻し不一致");
                const string dir = "Assets/NN_MaterialConversion/Poiyomi_Partial_NotForApply";
                if (!AssetDatabase.IsValidFolder(ConversionRoot)) AssetDatabase.CreateFolder("Assets", "NN_MaterialConversion");
                if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(ConversionRoot, "Poiyomi_Partial_NotForApply");
                string safe = string.Concat(source.name.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_'));
                if (safe.Length > 60) safe = safe.Substring(0, 60);
                string path = AssetDatabase.GenerateUniqueAssetPath(dir + "/" + safe + "_PARTIAL.mat");
                AssetDatabase.CreateAsset(copy, path); saved = path;
                AssetDatabase.SaveAssetIfDirty(copy);
                return path;
            }
            catch { if (saved != null) AssetDatabase.DeleteAsset(saved); throw; }
            finally { if (copy && !EditorUtility.IsPersistent(copy)) UnityEngine.Object.DestroyImmediate(copy); }
        }

        // Copy only clips that reference a validated conversion source. Never assign controllers.
        private void GenerateClipPreviews()
        {
            if (!avatar || generatedFor != avatar || !confirmed) return;
            var log = new StringBuilder("NN Animation conversion / alpha.42 / preview only\n");
            int created = 0;
            try
            {
                var schema = NNMaterialPreflight.Load();
                var map = new Dictionary<Material, Material>();
                foreach (var info in batch)
                {
                    if (!info || !info.source || !info.generated || !info.source.shader || !info.generated.shader ||
                        EditorUtility.IsDirty(info.source) || EditorUtility.IsDirty(info.generated)) continue;
                    var v = schema.lilVariants.FirstOrDefault(x => x.sourceShader == info.source.shader.name);
                    if (v == null || !SupportedLil.Contains(v.sourceShader) || v.targetShader != info.generated.shader.name ||
                        AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(info.source)).ToString() != info.sourceHash ||
                        AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(info.generated)).ToString() != info.generatedHash ||
                        Check(info.source, info.generated.shader, v.matching) != null ||
                        !EqualValues(info.source, info.generated)) continue;
                    map[info.source] = info.generated;
                }
                string folder = null;
                foreach (var clip in Clips())
                {
                    if (EditorUtility.IsDirty(clip)) { log.AppendLine("KEEP (未保存Clip): " + clip.name); continue; }
                    var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                    var changed = new List<KeyValuePair<EditorCurveBinding, ObjectReferenceKeyframe[]>>();
                    int keysChanged = 0;
                    foreach (var binding in bindings)
                    {
                        if (binding.type == null || !typeof(Renderer).IsAssignableFrom(binding.type) ||
                            !(binding.propertyName ?? "").StartsWith("m_Materials.Array.data[", StringComparison.Ordinal)) continue;
                        var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                        bool any = false;
                        for (int i = 0; i < keys.Length; i++)
                            if (keys[i].value is Material m && map.TryGetValue(m, out var next))
                            { keys[i].value = next; keysChanged++; any = true; }
                        if (any) changed.Add(new KeyValuePair<EditorCurveBinding, ObjectReferenceKeyframe[]>(binding, keys));
                    }
                    if (changed.Count == 0) continue;
                    AnimationClip copy = null;
                    string saved = null;
                    try
                    {
                        if (folder == null)
                        {
                            if (!AssetDatabase.IsValidFolder(ConversionRoot)) AssetDatabase.CreateFolder("Assets", "NN_MaterialConversion");
                            string guid = AssetDatabase.CreateFolder(ConversionRoot, "ClipPreview_" + Guid.NewGuid().ToString("N"));
                            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("出力フォルダ作成失敗");
                            folder = AssetDatabase.GUIDToAssetPath(guid);
                        }
                        copy = UnityEngine.Object.Instantiate(clip);
                        copy.name = clip.name + "_NNPreview";
                        foreach (var entry in changed)
                        {
                            AnimationUtility.SetObjectReferenceCurve(copy, entry.Key, entry.Value);
                            var read = AnimationUtility.GetObjectReferenceCurve(copy, entry.Key);
                            if (read.Length != entry.Value.Length) throw new InvalidOperationException("キー数不一致");
                            for (int k = 0; k < read.Length; k++)
                                if (read[k].time != entry.Value[k].time || read[k].value != entry.Value[k].value)
                                    throw new InvalidOperationException("キー読み戻し不一致");
                        }
                        string safe = string.Concat(clip.name.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_'));
                        if (safe.Length > 60) safe = safe.Substring(0, 60);
                        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + safe + "_NNPreview.anim");
                        AssetDatabase.CreateAsset(copy, path); saved = path; AssetDatabase.SaveAssetIfDirty(copy);
                        created++; log.AppendLine("GENERATED CLIP: " + clip.name + " / changed keys: " + keysChanged + " / " + path);
                    }
                    catch (Exception e) { if (saved != null) AssetDatabase.DeleteAsset(saved); log.AppendLine("KEEP CLIP: " + clip.name + " / " + e.Message); }
                    finally { if (copy && !EditorUtility.IsPersistent(copy)) UnityEngine.Object.DestroyImmediate(copy); }
                }
                log.AppendLine("Validated material mappings: " + map.Count + " / Generated clips: " + created);
            }
            catch (Exception e) { log.AppendLine("中断: " + e.Message); }
            log.AppendLine("元Clip・Controller未変更。自動適用なし。プロジェクト全体の候補であり、アバターの実使用を保証しません。");
            report = log.ToString(); Debug.Log(report);
        }
        private bool CanEditAvatar()
        {
            return avatar && !EditorApplication.isPlayingOrWillChangePlaymode &&
                !EditorUtility.IsPersistent(avatar) && avatar.scene.IsValid() && avatar.scene.isLoaded &&
                UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(avatar) == null;
        }

        private AnimationClip[] Clips()
        {
            // Includes serialized clips across the project and clips attached to the avatar.
            // Descriptor/build-generated clips outside this scope are not certified.
            return NNOptimizerPlanner.ProjectClips().Concat(avatar.GetComponentsInChildren<Animator>(true)
                .Where(a => a.runtimeAnimatorController).SelectMany(a => a.runtimeAnimatorController.animationClips))
                .Where(c => c).Distinct().ToArray();
        }

        private static string AnimationRisk(Material source, Material target, AnimationClip[] clips)
        {
            foreach (var clip in clips)
            {
                foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                        if (key.value == source) return "マテリアル差し替え: " + clip.name + " / " + binding.propertyName;
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    string p = binding.propertyName ?? "";
                    if (!p.StartsWith("material.", StringComparison.Ordinal)) continue;
                    p = p.Substring("material.".Length);
                    int dot = p.IndexOf('.');
                    if (dot >= 0) p = p.Substring(0, dot);
                    if (p.EndsWith("_ST", StringComparison.Ordinal)) p = p.Substring(0, p.Length - 3);
                    if (!source.HasProperty(p)) continue;
                    if (!target.HasProperty(p) || source.shader.GetPropertyType(source.shader.FindPropertyIndex(p)) !=
                        target.shader.GetPropertyType(target.shader.FindPropertyIndex(p)))
                        return "非互換プロパティ曲線: " + clip.name + " / " + binding.propertyName;
                }
            }
            return null;
        }

        private void Apply()
        {
            if (!CanEditAvatar() || !confirmed || generatedFor != avatar || batch.Count == 0) return;
            var log = new StringBuilder("NN Material Converter / alpha.42 / apply\n");
            try
            {
                var schema = NNMaterialPreflight.Load();
                var clips = Clips();
                var map = new Dictionary<Material, Material>();
                foreach (var info in batch)
                {
                    if (!info || !info.source || !info.generated) { log.AppendLine("KEEP: 無効な変換情報"); continue; }
                    var source = info.source; var copy = info.generated;
                    string reason = null;
                    var v = schema.lilVariants.FirstOrDefault(x => source.shader && x.sourceShader == source.shader.name);
                    if (v == null || !SupportedLil.Contains(v.sourceShader) || !copy.shader || copy.shader.name != v.targetShader)
                        reason = "変換形式変更";
                    else if (EditorUtility.IsDirty(source) || EditorUtility.IsDirty(copy) ||
                        AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(source)).ToString() != info.sourceHash ||
                        AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(copy)).ToString() != info.generatedHash)
                        reason = "生成後に元またはコピーのデータが変更されました";
                    else reason = Check(source, copy.shader, v.matching) ?? AnimationRisk(source, copy, clips);
                    if (reason == null && !EqualValues(source, copy)) reason = "設定値不一致";
                    if (reason != null) { log.AppendLine("KEEP: " + source.name + " / " + reason); continue; }
                    map[source] = copy;
                    log.AppendLine("PASS: " + source.name + " -> " + copy.name);
                }
                int changed = Replace(map, true, log);
                log.AppendLine("Applied slots: " + changed + " / Validated materials: " + map.Count + " / Clips: " + clips.Length);
                log.AppendLine("元マテリアル・AnimationClip未変更。描画一致・動的生成アニメーションは未検証。");
            }
            catch (Exception e) { log.AppendLine("中断: " + e.Message); }
            report = log.ToString(); Debug.Log(report);
        }

        private void Restore()
        {
            if (!CanEditAvatar()) return;
            var log = new StringBuilder("NN Material Converter / alpha.42 / restore\n");
            try
            {
                var map = new Dictionary<Material, Material>();
                if (AssetDatabase.IsValidFolder(ConversionRoot))
                {
                    var entries = AssetDatabase.FindAssets("t:NNConversionBatchAsset", new[] { ConversionRoot })
                        .Select(g => AssetDatabase.LoadAssetAtPath<NNConversionBatchAsset>(AssetDatabase.GUIDToAssetPath(g)))
                        .Where(a => a && a.source && a.generated).GroupBy(a => a.generated);
                    foreach (var group in entries)
                    {
                        var sources = group.Select(a => a.source).Distinct().ToArray();
                        if (sources.Length == 1) map[group.Key] = sources[0];
                        else log.AppendLine("KEEP: 復元先重複 " + group.Key.name);
                    }
                }
                log.AppendLine("Restored slots: " + Replace(map, false, log));
                log.AppendLine("生成アセットは削除していません。");
            }
            catch (Exception e) { log.AppendLine("中断: " + e.Message); }
            report = log.ToString(); Debug.Log(report);
        }

        private int Replace(Dictionary<Material, Material> map, bool applying, StringBuilder log)
        {
            if (!CanEditAvatar()) return 0;
            var changes = new List<KeyValuePair<Renderer, Material[]>>();
            int slots = 0;
            foreach (var renderer in avatar.GetComponentsInChildren<Renderer>(true))
            {
                var mats = renderer.sharedMaterials;
                if (applying && renderer.HasPropertyBlock() && mats.Any(m => m && map.ContainsKey(m)))
                { log.AppendLine("KEEP RENDERER: " + renderer.name + " / MaterialPropertyBlock"); continue; }
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && map.TryGetValue(mats[i], out var next) && next && next != mats[i])
                    { mats[i] = next; changed = true; slots++; }
                if (changed) changes.Add(new KeyValuePair<Renderer, Material[]>(renderer, mats));
            }
            if (changes.Count == 0) return 0;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            string title = applying ? "NN Material Convert Apply" : "NN Material Convert Restore";
            Undo.SetCurrentGroupName(title);
            try
            {
                foreach (var change in changes)
                {
                    Undo.RecordObject(change.Key, title);
                    change.Key.sharedMaterials = change.Value;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(change.Key);
                    EditorUtility.SetDirty(change.Key);
                }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(avatar.scene);
                Undo.CollapseUndoOperations(group);
                return slots;
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
    }
}
#endif
