#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System;
using System.Linq;
using System.Text;
using UnityEngine.Rendering;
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
                Run("RGBA配列化・インポート画像と保存検証（alpha.121）",NNRGBAImportedValidation.Run,edit);
                Run("RGBA配列化・実アバター適合性調査（alpha.121）",NNRGBAImportedValidation.Audit,edit&&selected);
                Run("RGBA配列化・参照枠と描画検証（alpha.120）",NNRGBADualCandidate.Run,edit);
                Run("描画方式・DX11参照枠監査（alpha.119）",AuditVariants,edit);
                Run("テクスチャ統合候補調査",NNScalarMaskAvatarAudit.Inventory,edit&&selected);
                Run("未使用機能・重複参照調査",NNResourceOpportunityAudit.Audit,edit&&selected);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("適合性・テクスチャ調査は Hierarchy でアバターのルートを選択してください。",MessageType.None);
        }
        static void AuditVariants()
        {
            var log=new StringBuilder("NN VARIANT AUDIT / alpha.119 / read-only\n");
            string[] features={"_NNPoiRGBAEnabled","_NNPoiRGBATextureEnabled","_NNPoiRGBANormalEnabled","_NNPoiRGBAPBREnabled","_NNPoiRGBAEmissionEnabled","_NNGlobalMaskEnabled","_NNEmission3rdEnabled","_NNEmission4thEnabled","_NNPathEnabled","_NNDepthRimEnabled","_NNBacklightInvert","_NNVisibilityEnabled","_NNFlipbookEnabled"};
            var assets=AssetDatabase.FindAssets("t:Shader",new[]{"Packages/jp.nekoneko.nntoon/Shader"}).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p=>p.EndsWith(".shader",StringComparison.OrdinalIgnoreCase)&&System.IO.Path.GetFileName(p).StartsWith("lts")&&!System.IO.Path.GetFileName(p).StartsWith("ltspass"))
                .Distinct().OrderBy(p=>p).ToArray();
            int found=0,missing=0;
            foreach(string path in assets)
            {
                var s=AssetDatabase.LoadAssetAtPath<Shader>(path);
                if(!s){missing++;log.AppendLine("DECLARATION HOLD / "+path);continue;}
                var props=Enumerable.Range(0,s.GetPropertyCount()).Select(s.GetPropertyName).ToArray();
                log.AppendLine("DECLARATION / "+s.name+" / total="+props.Length+" / NN="+props.Count(p=>p.StartsWith("_NN"))+" / "+string.Join(" / ",features.Select(p=>p+"="+(props.Contains(p)?"Y":"-"))));
                found++;
            }
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||GraphicsSettings.currentRenderPipeline!=null||EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64)
            {log.AppendLine("NN VARIANT AUDIT HOLD / DX11 Built-in Windows64 required / declarations="+found);Debug.Log(log.ToString());return;}
            int tested=0,passed=0;
            foreach(string mode in new[]{"opaque","cutout","transparent"})
            {
                string name="Hidden/NNToon_ltspass_"+mode;
                foreach(string passName in (mode=="transparent"?new[]{"FORWARD_BACK","FORWARD","FORWARD_OUTLINE","FORWARD_ADD","FORWARD_ADD_OUTLINE"}:new[]{"FORWARD","FORWARD_OUTLINE","FORWARD_ADD","FORWARD_ADD_OUTLINE"}))
                {
                    tested++;
                    try
                    {
                        var shader=Shader.Find(name);
                        if(!shader||!shader.isSupported)throw new InvalidOperationException("unsupported shader");
                        var sub=ShaderUtil.GetShaderData(shader).GetSubshader(0);
                        bool matched=false;
                        for(int i=0;i<sub.PassCount;i++)
                        {
                            var p=sub.GetPass(i);if(p.Name!=passName)continue;
                            matched=true;
                            var info=p.CompileVariant(UnityEditor.Rendering.ShaderType.Fragment,new[]{"DIRECTIONAL"},
                                UnityEditor.Rendering.ShaderCompilerPlatform.D3D,BuildTarget.StandaloneWindows64,Graphics.activeTier);
                            if(!info.Success||info.ShaderData==null||info.ShaderData.Length==0||info.TextureBindings==null)
                                throw new InvalidOperationException("compile failed / "+string.Join(" | ",info.Messages==null?Array.Empty<string>():info.Messages.Select(m=>m.message)));
                            int slots=info.TextureBindings.Select(t=>t.Index).Distinct().Count();
                            bool ok=slots>0&&slots<=64;
                            if(ok)passed++;
                            log.AppendLine("DX11 "+(ok?"PASS":"HOLD")+" / "+mode+" / "+passName+" / DIRECTIONAL / fragment binding slots="+slots+" / headroom to project sentinel="+(64-slots)+" / bytecode="+info.ShaderData.Length);
                            log.AppendLine("BINDINGS / "+string.Join(", ",info.TextureBindings.Select(t=>t.Name+"@"+t.Index)));
                            break;
                        }
                        if(!matched)throw new InvalidOperationException("pass missing");
                    }
                    catch(Exception e){log.AppendLine("DX11 HOLD / "+mode+" / "+passName+" / "+e.Message);}
                }
            }
            log.AppendLine("NN VARIANT AUDIT "+(found>0&&missing==0&&passed==tested?"PASS":"HOLD")+" / declarations="+found+" / missing="+missing+" / selected DX11 fragments="+passed+"/"+tested+" / not full keyword, vertex, shadow, meta or visual parity");
            Debug.Log(log.ToString());
        }
        void OnSelectionChange(){Repaint();}
    }
}
#endif
