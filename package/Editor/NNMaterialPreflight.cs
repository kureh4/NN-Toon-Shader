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
        [Serializable] private sealed class Variant { public string sourceShader, targetShader; public string[] matching; }
        [Serializable] private sealed class Property { public string name, type; }
        [Serializable] private sealed class Rule { public Property[] source, target; public string status, condition; }
        [Serializable] private sealed class Schema { public int schemaVersion; public Variant[] lilVariants; public Rule[] poiRules; }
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
        private static Schema Load()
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
        private static void InspectPoi(Material m, Shader src, Schema schema, StringBuilder log)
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
            int unknown=a.Keys.Count(k=>!known.Contains(k)&&k!="_Mode");
            log.AppendLine("Target: "+dst.name+" / rule declarations "+pass+" / blocked "+blocked+" / unclassified "+unknown);
            log.AppendLine("BLOCK: 未分類機能の有効状態・変換条件・バージョン未確認。Poiyomi変換はまだ実行しません。");
        }
    }
}
#endif
