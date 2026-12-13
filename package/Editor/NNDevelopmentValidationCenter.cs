#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System;
namespace NekoNeko.NNToon
{
    internal sealed class NNDevelopmentValidationCenter : EditorWindow
    {
        int tab=0;
        Vector2 scroll;
        static readonly string[] Tabs={"Optimizer","マスク統合","テクスチャ調査"};
        [MenuItem("ねこねこツール/NN - Toon Shader/開発専用/検証センター")]
        static void Open()
        {
            var w=GetWindow<NNDevelopmentValidationCenter>("NN 検証センター");
            w.minSize=new Vector2(400,300);
        }
        static void Run(string label,Action action,bool enabled=true)
        {
            using(new EditorGUI.DisabledScope(!enabled))
                if(GUILayout.Button(label,GUILayout.Height(30)))
                    EditorApplication.delayCall+=()=>{try{action();}catch(Exception e){Debug.LogException(e);}};
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("NN Toon / 開発検証センター",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("検証専用。元マテリアルやアバターを置換しません。結果は Console / Editor.log に出力します。GPU負荷測定は専用ウィンドウで実行してください。",MessageType.Info);
            bool edit=!EditorApplication.isPlayingOrWillChangePlaymode;
            bool selected=Selection.activeGameObject!=null;
            EditorGUILayout.LabelField("選択中",selected?Selection.activeGameObject.name:"なし");
            tab=GUILayout.Toolbar(tab,Tabs);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(tab==0)
            {
                EditorGUILayout.LabelField("GPU負荷（今回の検証）",EditorStyles.boldLabel);
                Run("実アバター GPU負荷比較",NNAvatarOptimizerGPU.Open);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("保存・復元",EditorStyles.boldLabel);
                Run("保存・再読み込み・Undo検証",NNOptimizerPersistenceFixture.Run,edit&&selected);
                Run("再起動後の保存データ確認",NNOptimizerPersistenceFixture.VerifyRestart,edit);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("実アバター比較",EditorStyles.boldLabel);
                Run("影あり実アバター描画比較",NNAvatarOptimizerParity.RunShadow,edit&&selected);
                Run("実アバター描画比較",NNAvatarOptimizerParity.Run,edit&&selected);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("透明描画",EditorStyles.boldLabel);
                Run("透明描画検証",NNTransparentOptimizerCandidate.Validate,edit);
                Run("透明描画適合性調査",NNTransparentOptimizerCandidate.Audit,edit&&selected);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("アウトライン付き Opaque",EditorStyles.boldLabel);
                Run("アウトライン検証",NNOutlineOptimizerCandidate.Validate,edit);
                Run("アウトライン適合性調査",NNOutlineOptimizerCandidate.Audit,edit&&selected);
            }
            else if(tab==1)
            {
                Run("データ検証",NNScalarMaskPackingCandidate.Test,edit);
                Run("描画検証",NNScalarMaskPackingCandidate.RenderTest,edit);
                Run("参照枠検証",NNScalarMaskPerformanceWindow.BindingAudit,edit);
                Run("GPU負荷検証",NNScalarMaskPerformanceWindow.Open);
                Run("アバター適合性調査",NNScalarMaskAvatarAudit.Audit,edit&&selected);
            }
            else
            {
                Run("テクスチャ統合候補調査",NNScalarMaskAvatarAudit.Inventory,edit&&selected);
                Run("未使用機能・重複参照調査",NNResourceOpportunityAudit.Audit,edit&&selected);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("適合性・テクスチャ調査は Hierarchy でアバターのルートを選択してください。",MessageType.None);
        }
        void OnSelectionChange(){Repaint();}
    }
}
#endif
