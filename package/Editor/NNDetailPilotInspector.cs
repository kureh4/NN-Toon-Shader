#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace NekoNeko.NNToon
{
    public sealed class NNDetailPilotInspector : ShaderGUI
    {
        public override void OnGUI(MaterialEditor editor,MaterialProperty[] properties)
        {
            EditorGUILayout.HelpBox("Detail Map独立検証用Opaque。5機能除外プロファイル上で試験中。通常マテリアルへの適用・変換はまだ行わないでください。",MessageType.Warning);
            if(editor.targets.Length!=1)return;
            var enabled=FindProperty("_NNDetailEnabled",properties);
            editor.ShaderProperty(enabled,"Detail Map");
            if(enabled.floatValue<0.5f)return;
            var mask=FindProperty("_NNDetailMask",properties);
            editor.TexturePropertySingleLine(new GUIContent("マスク (R: 色 / G: 法線)"),mask);
            editor.TextureScaleOffsetProperty(mask);
            var albedo=FindProperty("_NNDetailTex",properties);
            editor.TexturePropertySingleLine(new GUIContent("ディテールカラー"),albedo,FindProperty("_NNDetailTint",properties));
            editor.TextureScaleOffsetProperty(albedo);
            editor.ShaderProperty(FindProperty("_NNDetailIntensity",properties),"カラー強度");
            editor.ShaderProperty(FindProperty("_NNDetailBrightness",properties),"明るさ");
            var normal=FindProperty("_NNDetailNormalMap",properties);
            editor.TexturePropertySingleLine(new GUIContent("ディテール法線"),normal);
            editor.TextureScaleOffsetProperty(normal);
            editor.ShaderProperty(FindProperty("_NNDetailNormalScale",properties),"法線強度");
            EditorGUILayout.HelpBox("UV0固定。各画像のTiling/Offsetは独立。Global Mask・Theme・Panning・Stochasticは未対応。",MessageType.Info);
        }
    }
}
#endif
