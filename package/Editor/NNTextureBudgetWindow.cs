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
    // Read-only optimizer preflight. No asset creation, shader changes or keyword changes.
    internal sealed class NNTextureBudgetWindow : EditorWindow
    {
        private Vector2 scroll;
        private string report = "";
        private static readonly string[][] Groups = {
            new[]{"_NNGlobalMask0","_NNGlobalMask1","_NNGlobalMask2","_NNGlobalMask3"},
            new[]{"_NNPoiRGBARAlbedoTex","_NNPoiRGBAGAlbedoTex","_NNPoiRGBABAlbedoTex","_NNPoiRGBAAAlbedoTex"},
            new[]{"_NNPoiRGBARNormalMap","_NNPoiRGBAGNormalMap","_NNPoiRGBABNormalMap","_NNPoiRGBAANormalMap"}
        };
        private static readonly string[] GroupNames = {"Global Mask","RGBA Albedo","RGBA Normal"};
        [MenuItem("ねこねこツール/NN - Toon Shader/テクスチャ最適化事前検査")]
        private static void Open() => GetWindow<NNTextureBudgetWindow>("NN Texture Budget");

        private static bool IsNN(Material m) => m && m.shader &&
            (m.shader.name.StartsWith("NN/",StringComparison.Ordinal) || m.shader.name.StartsWith("Hidden/NNToon",StringComparison.Ordinal));

        private static Material[] Collect()
        {
            var materials = new HashSet<Material>();
            foreach (var obj in Selection.objects)
            {
                if(obj is Material m && IsNN(m)) materials.Add(m);
                if(obj is GameObject root)
                    foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                        foreach(var mat in renderer.sharedMaterials)
                            if(IsNN(mat)) materials.Add(mat);
            }
            return materials.OrderBy(m=>m.name,StringComparer.Ordinal).ToArray();
        }

        private static string Analyze(Material mat)
        {
            var b=new StringBuilder();
            var shader=mat.shader;
            int slots=0,assigned=0;
            var unique=new HashSet<Texture>();
            for(int i=0;i<shader.GetPropertyCount();i++)
            {
                if(shader.GetPropertyType(i)!=ShaderPropertyType.Texture) continue;
                slots++;
                var t=mat.GetTexture(shader.GetPropertyName(i));
                if(t){assigned++;unique.Add(t);}
            }
            b.AppendLine(mat.name+" / "+shader.name);
            b.AppendLine("ShaderLabテクスチャプロパティ="+slots+" / 設定済み="+assigned+" / 異なる参照="+unique.Count);
            b.AppendLine("※ 上記はGPUバインディング数ではありません。未設定でも既定値が参照される場合があります。");
            for(int g=0;g<Groups.Length;g++)
            {
                var props=Groups[g];
                var valid=props.Where(p=>shader.FindPropertyIndex(p)>=0 &&
                    shader.GetPropertyType(shader.FindPropertyIndex(p))==ShaderPropertyType.Texture &&
                    shader.GetPropertyTextureDimension(shader.FindPropertyIndex(p))==TextureDimension.Tex2D).ToArray();
                if(valid.Length==0) continue;
                b.AppendLine("  "+GroupNames[g]+": "+valid.Length+"/"+props.Length+" プロパティ");
                var tex=new List<Texture2D>();
                bool incompatible=false;
                foreach(string p in valid)
                {
                    var raw=mat.GetTexture(p);
                    if(!raw){b.AppendLine("    "+p+" : 未設定（既定値の扱いは要検証）");incompatible=true;continue;}
                    if(!(raw is Texture2D t)){b.AppendLine("    "+p+" : Texture2D以外");incompatible=true;continue;}
                    tex.Add(t);
                    b.AppendLine("    "+p+" : "+t.width+"x"+t.height+" / "+t.graphicsFormat+" / mip="+t.mipmapCount);
                }
                if(tex.Count>1)
                {
                    var first=tex[0];
                    incompatible|=tex.Any(t=>t.width!=first.width || t.height!=first.height ||
                        t.graphicsFormat!=first.graphicsFormat || t.mipmapCount!=first.mipmapCount ||
                        t.filterMode!=first.filterMode || t.wrapModeU!=first.wrapModeU ||
                        t.wrapModeV!=first.wrapModeV || t.anisoLevel!=first.anisoLevel);
                }
                if(!SystemInfo.supports2DArrayTextures || valid.Length!=props.Length || incompatible || tex.Count!=valid.Length)
                    b.AppendLine("    配列化: 保留（形式・既定値・環境の互換性を確認）");
                else
                    b.AppendLine("    配列化候補: 形式一致。生成・サンプリング・アニメーション・ビルド互換性は未確認。");
            }
            if(shader.name==NNGlobalMaskArrayBuilder.OriginalShader)
            {
                var error=NNGlobalMaskArrayBuilder.Validate(mat);
                b.AppendLine("  Global Mask生成条件: "+(error??"形式適合（保存済みアセット・静的用途の確認は別途必要）"));
                b.AppendLine("  Global Mask + RGBAカラー: "+(NNGlobalMaskArrayBuilder.Validate(mat,true)??"形式適合"));
                b.AppendLine("  3配列生成条件: "+(NNGlobalMaskArrayBuilder.Validate(mat,true,true)??"形式適合（現在のインポート形式）"));
                b.AppendLine("  2配列 + RGBA法線除外: "+(NNGlobalMaskArrayBuilder.Validate(mat,true,false,true)??"形式適合（AnimationClip検査が別途必要）"));
            }
            b.AppendLine("  自動最適化: 未実行。マテリアル交換・テクスチャアニメーションの検査が必要。");
            return b.ToString();
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("マテリアルまたはアバターを選択。設定・画像形式・配列化候補を読み取り専用で確認します。GPU実測値や軽量化の保証ではありません。",MessageType.Info);
            if(GUILayout.Button("選択対象を検査"))
            {
                var mats=Collect();
                report="NN Texture Budget / "+Application.unityVersion+" / "+SystemInfo.graphicsDeviceType+"\n"+
                    "対象マテリアル: "+mats.Length+"\n\n"+string.Join("\n",mats.Select(Analyze));
            }
            if(GUILayout.Button("Shader Optimizerを開く"))NNOptimizerWindow.Open();
            if(Selection.activeObject is Material selected && selected.shader && selected.shader.name==NNGlobalMaskArrayBuilder.OriginalShader)
                if(GUILayout.Button("選択マテリアルの配列生成へ"))NNGlobalMaskArrayWindow.OpenFor(selected);
            using(new EditorGUI.DisabledScope(string.IsNullOrEmpty(report)))
                if(GUILayout.Button("結果をコピー")) EditorGUIUtility.systemCopyBuffer=report;
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.SelectableLabel(report,EditorStyles.wordWrappedLabel,GUILayout.MinHeight(Mathf.Max(100,report.Split('\n').Length*18)));
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
