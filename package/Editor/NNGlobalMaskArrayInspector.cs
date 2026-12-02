#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NekoNeko.NNToon
{
    // Packed copies are intentionally not routed through the generic render-mode,
    // preset, conversion or bake commands, which can replace their shader.
    public sealed class NNGlobalMaskArrayInspector : ShaderGUI
    {
        private Material cachedTarget;
        private NNGlobalMaskArrayAsset cachedInfo;
        private string infoError;
        internal static bool HasUsableArray(Material m)
        {
            return m && m.shader && NNGlobalMaskArrayBuilder.IsGeneratedShader(m.shader) &&
                m.HasProperty(NNGlobalMaskArrayBuilder.ArrayProperty) &&
                m.GetTexture(NNGlobalMaskArrayBuilder.ArrayProperty) is Texture2DArray a && a.depth==4 &&
                (m.shader.name==NNGlobalMaskArrayBuilder.ArrayShader || (m.GetTexture(NNGlobalMaskArrayBuilder.AlbedoArrayProperty) is Texture2DArray b && b.depth==4)) &&
                (m.shader.name!=NNGlobalMaskArrayBuilder.NormalShader || (m.GetTexture(NNGlobalMaskArrayBuilder.NormalArrayProperty) is Texture2DArray n && n.depth==4));
        }
        internal static NNGlobalMaskArrayAsset FindInfo(Material m,out string error)
        {
            error=null;
            if(!m){error="マテリアルなし";return null;}
            var matches=AssetDatabase.FindAssets("t:NNGlobalMaskArrayAsset",new[]{"Assets"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<NNGlobalMaskArrayAsset>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a=>a && a.generatedMaterial==m).Take(2).ToArray();
            if(matches.Length!=1)
            {
                error=matches.Length==0?"生成管理データが見つかりません。":"複数の生成管理データが一致しています。";
                return null;
            }
            return matches[0];
        }
        internal static bool CanEdit(Material m,NNGlobalMaskArrayAsset info)
        {
            return HasUsableArray(m) && info && info.generatedMaterial==m &&
                info.generatedArray==m.GetTexture(NNGlobalMaskArrayBuilder.ArrayProperty) && info.IsCurrent();
        }
        private void Refresh(Material m)
        {
            cachedTarget=m;cachedInfo=FindInfo(m,out infoError);
        }
        private static void DrawProperty(MaterialEditor editor,Material m,string name,string label)
        {
            if(m.HasProperty(name)) editor.ShaderProperty(MaterialEditor.GetMaterialProperty(editor.targets,name),label);
        }
        public override void OnGUI(MaterialEditor editor,MaterialProperty[] properties)
        {
            EditorGUILayout.LabelField("NN - Toon Shader / Global Mask 配列版",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Opaque専用の生成コピーです。元の通常NN Inspectorで全機能を編集できます。この画面では配列の参照と色度・色相・マスクの安全な設定だけを扱います。描画モード変更・Preset・Baker・他シェーダーへの変換は対象外です。",MessageType.Info);
            if(editor.targets.Length!=1 || !(editor.target is Material m))
            {
                EditorGUILayout.HelpBox("配列マテリアルは1個ずつ選択してください。",MessageType.Warning);return;
            }
            if(cachedTarget!=m)Refresh(m);
            if(GUILayout.Button("管理情報を再確認"))Refresh(m);
            using(new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField("配列",m.GetTexture(NNGlobalMaskArrayBuilder.ArrayProperty),typeof(Texture2DArray),false);
                if(m.shader.name!=NNGlobalMaskArrayBuilder.ArrayShader)EditorGUILayout.ObjectField("RGBAカラー配列",m.GetTexture(NNGlobalMaskArrayBuilder.AlbedoArrayProperty),typeof(Texture2DArray),false);
                if(m.shader.name==NNGlobalMaskArrayBuilder.NormalShader)EditorGUILayout.ObjectField("RGBAノーマル配列",m.GetTexture(NNGlobalMaskArrayBuilder.NormalArrayProperty),typeof(Texture2DArray),false);
                EditorGUILayout.ObjectField("元マテリアル",cachedInfo?cachedInfo.source:null,typeof(Material),false);
                EditorGUILayout.ObjectField("管理情報",cachedInfo,typeof(NNGlobalMaskArrayAsset),false);
            }
            if(cachedInfo && cachedInfo.source)
            {
                if(GUILayout.Button("元マテリアルを通常NN Inspectorで編集"))
                {
                    Selection.activeObject=cachedInfo.source;EditorGUIUtility.PingObject(cachedInfo.source);
                }
                if(GUILayout.Button("元マテリアルから別コピーを再生成"))
                    NNGlobalMaskArrayWindow.OpenFor(cachedInfo.source,cachedInfo);
            }
            bool editable=CanEdit(m,cachedInfo);
            if(!editable)
            {
                EditorGUILayout.HelpBox(infoError??"元データの更新・配列参照の不一致・未保存変更があります。元データから再生成してください。",MessageType.Warning);
                return;
            }
            EditorGUILayout.HelpBox("このコピーで変更した値は元マテリアルに反映されません。再生成時は元の値が使用されます。画像の差し替えは元マテリアルで行ってください。",MessageType.Info);
            DrawProperty(editor,m,"_NNPoiChromatize","OKLab 色度補正");
            DrawProperty(editor,m,"_NNPoiHueEnabled","OKLab 色相 有効");
            if(m.GetFloat("_NNPoiHueEnabled")>.5f)
            {
                DrawProperty(editor,m,"_NNPoiHueMode","色相モード");
                DrawProperty(editor,m,"_NNPoiHue","色相");
                DrawProperty(editor,m,"_NNPoiHueSpeed","回転速度（周/秒）");
            }
            if(m.shader.name==NNGlobalMaskArrayBuilder.PackedStripShader)
                EditorGUILayout.HelpBox("RGBA法線はコンパイル時に除外されています。復元は元マテリアルから再生成してください。",MessageType.Info);
            NNGlobalMaskGUI.Draw(editor,true);
            if(m.shader.name==NNGlobalMaskArrayBuilder.NormalShader)
            {
                DrawProperty(editor,m,"_NNPoiRGBANormalEnabled","RGBA 法線 有効");
                foreach(char channel in "RGBA")DrawProperty(editor,m,"_NNPoiRGBA"+channel+"NormalStrength",channel+" 法線強度");
            }
        }
    }
}
#endif
