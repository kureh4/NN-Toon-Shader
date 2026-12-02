#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NekoNeko.NNToon
{
    internal static class NNGlobalMaskGUI
    {
        private static readonly string[] Channels = new[]{"Off","1R","1G","1B","1A","2R","2G","2B","2A","3R","3G","3B","3A"};
        private static readonly string[] Blends = new[]{"Replace / 置換","Subtract / 減算","Multiply / 乗算","Divide / 除算","Min / 最小","Max / 最大","Average / 平均","Add / 加算"};
        private static void Popup(MaterialEditor editor, string name, string label, string[] choices)
        {
            var prop = MaterialEditor.GetMaterialProperty(editor.targets,name);
            var prev=EditorGUI.showMixedValue;
            EditorGUI.showMixedValue=prop.hasMixedValue;
            int current = prop.floatValue >= 0 && prop.floatValue < choices.Length && prop.floatValue == Mathf.Floor(prop.floatValue) ? (int)prop.floatValue : -1;
            EditorGUI.BeginChangeCheck();
            int next=EditorGUILayout.Popup(label,current,choices);
            if(EditorGUI.EndChangeCheck() && next>=0 && next<choices.Length)
            {
                editor.RegisterPropertyChangeUndo(label);
                prop.floatValue=next;
            }
            EditorGUI.showMixedValue=prev;
        }
        internal static void Draw(MaterialEditor editor)
        {
            var names=new[]{"_NNGlobalMaskEnabled","_NNGlobalMask0","_NNGlobalMask1","_NNGlobalMask2","_NNGlobalMask3","_NNGlobalMaskChromaChannel","_NNGlobalMaskChromaBlend","_NNGlobalMaskChromaLocal","_NNGlobalMaskHueChannel","_NNGlobalMaskHueBlend","_NNGlobalMaskHueLocal"};
            if(editor.targets.Length==0 || !editor.targets.All(t=>t is Material m && names.All(m.HasProperty))) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("NN Global Mask (試験版)",EditorStyles.boldLabel);
            var enabled=MaterialEditor.GetMaterialProperty(editor.targets,"_NNGlobalMaskEnabled");
            editor.ShaderProperty(enabled,"有効");
            if(!enabled.hasMixedValue && enabled.floatValue<=0.5f) return;
            EditorGUILayout.HelpBox("通常Opaqueの本体色のみ。UV0 / 静的UV / 色度・色相の効果強度に適用。輪郭線・Baker・特殊パスの対応は今後追加。Poiyomiと同じ描画結果は未確認です。",MessageType.Info);
            for(int i=0;i<3;i++)
            {
                var tex=MaterialEditor.GetMaterialProperty(editor.targets,"_NNGlobalMask"+i);
                editor.TexturePropertySingleLine(new GUIContent("Mask "+(i+1)),tex);
                editor.TextureScaleOffsetProperty(tex);
            }
            EditorGUILayout.HelpBox("Unityのテクスチャ上限対策：Mask 4は一時停止中。元のテクスチャ・選択値は保持します。4R〜4Aが設定済みの場合、その効果はマスクなしになります。",MessageType.Warning);
            foreach(var group in new[]{"Chroma","Hue"})
            {
                string prefix="_NNGlobalMask"+group;
                string label=group=="Chroma"?"色度":"色相";
                if(editor.targets.Any(t=>t is Material m && m.GetFloat(prefix+"Channel")>12f))
                    EditorGUILayout.HelpBox(label+": Mask 4の保存値があります。変更するまで元の選択値を保持します。",MessageType.Warning);
                Popup(editor,prefix+"Channel",label+" マスク",Channels);
                Popup(editor,prefix+"Blend",label+" 合成",Blends);
                editor.ShaderProperty(MaterialEditor.GetMaterialProperty(editor.targets,prefix+"Local"),label+" ローカル強度");
            }
        }
    }
}
#endif
