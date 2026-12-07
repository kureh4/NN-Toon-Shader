#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NekoNeko.NNToon
{
    internal static class NNGlobalMaskGUI
    {
        private static readonly string[] Channels = new[]{"Off","1R","1G","1B","1A","2R","2G","2B","2A","3R","3G","3B","3A","4R","4G","4B","4A"};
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
        internal static void Draw(MaterialEditor editor, bool arrayMode=false)
        {
            var names=new[]{"_NNGlobalMaskEnabled","_NNGlobalMask0","_NNGlobalMask1","_NNGlobalMask2","_NNGlobalMask3","_NNGlobalMaskChromaChannel","_NNGlobalMaskChromaBlend","_NNGlobalMaskChromaLocal","_NNGlobalMaskHueChannel","_NNGlobalMaskHueBlend","_NNGlobalMaskHueLocal"};
            if(editor.targets.Length==0 || !editor.targets.All(t=>t is Material m && names.All(m.HasProperty))) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(arrayMode?"NN Global Mask (配列・16チャンネル)":"NN Global Mask (試験版)",EditorStyles.boldLabel);
            var enabled=MaterialEditor.GetMaterialProperty(editor.targets,"_NNGlobalMaskEnabled");
            editor.ShaderProperty(enabled,"有効");
            if(!enabled.hasMixedValue && enabled.floatValue<=0.5f) return;
            EditorGUILayout.HelpBox("通常Opaqueの本体色のみ。UV0 / 静的UV / 色度・色相と対応シェーダーの発光に適用。輪郭線・Baker・特殊パスの対応は今後追加。Poiyomiと同じ描画結果は未確認です。",MessageType.Info);
            for(int i=0;i<4;i++)
            {
                var tex=MaterialEditor.GetMaterialProperty(editor.targets,"_NNGlobalMask"+i);
                using(new EditorGUI.DisabledScope(arrayMode))
                    editor.TexturePropertySingleLine(new GUIContent("Mask "+(i+1)+(!arrayMode&&i==3?" (配列用・通常版では未描画)":"")),tex);
                editor.TextureScaleOffsetProperty(tex);
            }
            if(arrayMode) EditorGUILayout.HelpBox("4枚・16チャンネル対応。画像は元マテリアルで変更して再生成してください。UVと合成設定はこのコピーで直接編集できます。",MessageType.Info);
            else EditorGUILayout.HelpBox("Mask 4の設定は配列生成用です。通常シェーダーでは4R〜4Aを選んでもマスクなしになります。配列試験版を別マテリアルとして生成してください。",MessageType.Warning);
            foreach(var group in new[]{"Chroma","Hue"})
            {
                string prefix="_NNGlobalMask"+group;
                string label=group=="Chroma"?"色度":"色相";
                if(!arrayMode && editor.targets.Any(t=>t is Material m && m.GetFloat(prefix+"Channel")>12f))
                    EditorGUILayout.HelpBox(label+": 通常版ではMask 4は描画されません。配列コピーで確認してください。",MessageType.Warning);
                Popup(editor,prefix+"Channel",label+" マスク",Channels);
                Popup(editor,prefix+"Blend",label+" 合成",Blends);
                editor.ShaderProperty(MaterialEditor.GetMaterialProperty(editor.targets,prefix+"Local"),label+" ローカル強度");
            }
            if(editor.targets.All(t=>t is Material m && m.shader.name!="Hidden/NNToonOptimizerUnusedProfile"))
            foreach(var slot in new[]{"Emission","Emission2nd"})
            {
                string prefix="_NNGlobalMask"+slot;
                if(!editor.targets.All(t=>t is Material m && m.HasProperty(prefix+"Channel") && m.HasProperty(prefix+"Blend")))continue;
                string label=slot=="Emission"?"第1発光":"第2発光";
                Popup(editor,prefix+"Channel",label+" グローバルマスク",Channels);
                Popup(editor,prefix+"Blend",label+" 合成",Blends);
                if(!arrayMode && editor.targets.Any(t=>t is Material m && m.GetFloat(prefix+"Channel")>12f))
                    EditorGUILayout.HelpBox(label+": Mask 4は配列版のみ対応。通常版では無効になります。",MessageType.Warning);
            }
            if(editor.targets.All(t=>t is Material m && m.shader.name!="Hidden/NNToonOptimizerUnusedProfile" && m.HasProperty("_NNGlobalMaskEmissionChannel")))
                EditorGUILayout.HelpBox("発光への適用は本体のブレンドマスク強度のみ。Legacy RGBAのRGB着色は維持します。UV0・静的UV、Opaque系の対応パスのみ。",MessageType.Info);
            if(!arrayMode && editor.targets.Length==1 && editor.target is Material source && source.shader.name==NNGlobalMaskArrayBuilder.OriginalShader)
                if(GUILayout.Button("Global Mask 配列マテリアル生成 (試験版)"))NNGlobalMaskArrayWindow.OpenFor(source);
        }
    }
}
#endif
