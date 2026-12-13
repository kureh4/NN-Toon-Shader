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
    // Deliberately separate from the existing NN migration tool.
    // Opaque partial comparison: base, selected render-state values and primary normal data; never modifies renderer or source.
    internal sealed class NNCrossShaderPreview : EditorWindow
    {
        private const string Root = "Assets/NN_CrossShaderPreview";
        private const string Lil = "lilToon";
        private const string Poi = ".poiyomi/Poiyomi Toon";
        private const string PoiSecondEmissionKeyword = "POI_EMISSION_1";
        private const string NN = "NN/NNToon Shader";
        private static readonly string[] Names = { "lilToon", "Poiyomi", "NN - Toon Shader" };
        private static readonly string[] Shaders = { Lil, Poi, NN };
        private GameObject avatar;
        private Material material;
        private int destination;
        private bool confirmed;
        private string report = "";
        private Vector2 scroll;
        private bool runningValidationSuite;

        [MenuItem("ねこねこツール/NN - Toon Shader/双方向変換（比較用）")]
        private static void Open()
        {
            var w = GetWindow<NNCrossShaderPreview>("NN Cross Converter");
            w.avatar = Selection.activeGameObject;
            w.material = Selection.activeObject as Material;
            w.confirmed = false;
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("独立した試験機能です。Opaqueの基本色・メインテクスチャ・UV・選択した描画設定・主ノーマル・発光・MatCapの一部データをコピーします。描画一致・各機能の有効状態は未認証。アバターへの自動適用は行いません。既存のNN変換ツールは別メニューです。", MessageType.Warning);
            EditorGUI.BeginChangeCheck();
            avatar = (GameObject)EditorGUILayout.ObjectField("アバター", avatar, typeof(GameObject), true);
            material = (Material)EditorGUILayout.ObjectField("個別マテリアル", material, typeof(Material), false);
            destination = EditorGUILayout.Popup("変換先", destination, Names);
            if (EditorGUI.EndChangeCheck()) confirmed = false;
            confirmed = EditorGUILayout.ToggleLeft("不完全な比較用コピーであることを確認", confirmed);
            using (new EditorGUI.DisabledScope(!confirmed || (!avatar && !material)))
                if (GUILayout.Button("双方向変換コピーを生成（Opaque）")) Generate();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("検証ツール", EditorStyles.boldLabel);
            if (GUILayout.Button("最新機能の検証（復旧診断のみ）")) RecoveryAudit();
            using (new EditorGUI.DisabledScope(true))
            {
                GUILayout.Button("全機能の一括検証");
                GUILayout.Button("選択素材の最適化・描画比較");
            }
            EditorGUILayout.HelpBox("alpha.95 復旧版：深度リム描画と比較レンダリング検証を停止中。最新機能の検証は選択アバターの情報を読み取るだけです。マテリアル・Renderer・シーンを変更しません。",MessageType.Warning);
            using (new EditorGUI.DisabledScope(!confirmed || !material))
                if (GUILayout.Button("選択マテリアルの描画比較Prefabを生成")) ComparisonPrefab();
            if (string.IsNullOrEmpty(report)) return;
            if (GUILayout.Button("結果をコピー")) EditorGUIUtility.systemCopyBuffer = report;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void RecoveryAudit()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / read-only recovery audit\n");
            log.AppendLine("DEPTH RIM SUSPENDED / no rendering performed; not a PASS");
            var materials=new HashSet<Material>();
            int renderers=0,disabled=0,missing=0;
            if(material)materials.Add(material);
            if(avatar)
                foreach(var renderer in avatar.GetComponentsInChildren<Renderer>(true))
                {
                    renderers++;
                    if(!renderer.enabled||!renderer.gameObject.activeInHierarchy)disabled++;
                    foreach(var m in renderer.sharedMaterials)
                    {
                        if(m)materials.Add(m);else missing++;
                    }
                }
            log.AppendLine("RENDERERS="+renderers+" / disabled or inactive="+disabled+" / empty material slots="+missing+" / unique materials="+materials.Count);
            foreach(var m in materials.OrderBy(x=>x.name))
            {
                var shader=m.shader;
                log.AppendLine("MATERIAL "+m.name+" / shader="+(shader?shader.name:"MISSING")+" / queue="+m.renderQueue+
                    " / visibility enabled="+(m.HasProperty("_NNVisibilityEnabled")?m.GetFloat("_NNVisibilityEnabled").ToString():"n/a")+
                    " / visibility normal="+(m.HasProperty("_NNVisibilityNormal")?m.GetFloat("_NNVisibilityNormal").ToString():"n/a")+
                    " / cutoff="+(m.HasProperty("_Cutoff")?m.GetFloat("_Cutoff").ToString():"n/a")+
                    " / main alpha="+(m.HasProperty("_Color")?m.GetColor("_Color").a.ToString():"n/a"));
            }
            log.AppendLine("No material changes, shader switching, preview rendering, or asset refresh performed.");
            Finish(log);
        }

        // One registry for routine validation; add future fixtures here, not to OnGUI.
        private sealed class ValidationStep
        {
            internal readonly string Name;
            internal readonly Action Run;
            internal readonly string Expected;
            internal ValidationStep(string name,Action run,string expected=null)
            {Name=name;Run=run;Expected=expected;}
        }
        private ValidationStep[] LatestValidationSteps()
        {
            return new[]{
                new ValidationStep("深度リム",DepthRimFixture,"DEPTH RIM PASS 16/16"),
                new ValidationStep("深度リム 最適化安全性",DepthRimOptimizerFixture,"DEPTH OPTIMIZER PASS 6/6")
            };
        }
        private ValidationStep[] RegressionValidationSteps()
        {
            // Conversion diagnostics deliberately retain their original limited claims.
            // SemanticFixture must precede the two diagnostics which read its NormalTest.png.
            return new[]{
                new ValidationStep("6経路のデータ検証",SelfTest),
                new ValidationStep("実ノーマル・加算発光",SemanticFixture),
                new ValidationStep("HDR機能別比較",RenderLatestFixture),
                new ValidationStep("同期コンパイル診断",FeatureToggleDiagnostics),
                new ValidationStep("多層影データ",ShadowFixture),
                new ValidationStep("第1・第2発光 双方向",DualEmissionFixture),
                new ValidationStep("HDR発光強度・最適化",NativeGainAndOptimizerTest),
                new ValidationStep("発光強度・描画モード",NativeGainVariantFixture,"GAIN VARIANTS PASS 9/9"),
                new ValidationStep("発光マスクチャンネル",EmissionMaskChannelFixture,"MASK CHANNEL PASS 36/36"),
                new ValidationStep("発光・Global Mask",GlobalEmissionFixture,"GLOBAL EMISSION PASS 20/20"),
                new ValidationStep("明るさ連動発光",LightEmissionFixture,"LIGHT EMISSION PASS 12/12"),
                new ValidationStep("第3・第4発光",ExtraEmissionFixture,"EXTRA EMISSION PASS 19/19"),
                new ValidationStep("第3・第4発光 配列",ExtraEmissionArrayFixture,"EXTRA ARRAY PAIRS PASS 22/22"),
                new ValidationStep("4層発光",()=>EmissionCompositionFixture(false),"FOUR EMISSION PASS 8/8"),
                new ValidationStep("第3・第4発光 点滅",ExtraEmissionBlinkFixture,"EXTRA BLINK PASS 16/16"),
                new ValidationStep("Pathing",PathingFixture,"PATHING PASS 12/12 / UV spatial 2/2"),
                new ValidationStep("4層発光とPathing",()=>EmissionCompositionFixture(true),"PATH COMPOSITION PASS 8/8"),
                new ValidationStep("Flipbook",FlipbookFixture,"FLIPBOOK PASS 32/32"),
                new ValidationStep("Global Mask配列・最適化",GlobalEmissionArrayFixture,"GLOBAL ARRAY PAIRS PASS 11/11"),
                new ValidationStep("RGBA法線・発光共有",RGBANormalEmissionFixture,"RGBA CACHE PASS 4/4"),
                new ValidationStep("逆光・厚みマスク",BacklightThicknessFixture,"BACKLIGHT THICKNESS PASS 16/16"),
                new ValidationStep("逆光・厚みマスク 空間",BacklightSpatialFixture,"BACKLIGHT SPATIAL PASS 12/12")
            }.Concat(LatestValidationSteps()).ToArray();
        }
        private void RunValidationSuite(string label,ValidationStep[] steps)
        {
            if(runningValidationSuite)return;
            var summary=new StringBuilder("NN Toon / alpha.95 / "+label+" validation suite\n");
            var details=new StringBuilder();
            int completed=0,passed=0,held=0,diagnostics=0;
            bool cancelled=false;
            string folder=null;
            runningValidationSuite=true;
            try
            {
                folder=NewFolder("Validation_"+label);
                for(int i=0;i<steps.Length;i++)
                {
                    var step=steps[i];
                    if(EditorUtility.DisplayCancelableProgressBar("NN 検証 / "+label,step.Name+" ("+(i+1)+"/"+steps.Length+")",(float)i/steps.Length))
                    {cancelled=true;break;}
                    report="";
                    try{step.Run();}
                    catch(Exception e){report+=(report.Length==0?"":"\n")+"BLOCK: "+e;}
                    if(string.IsNullOrEmpty(report))report="BLOCK: No fixture report was produced";
                    string[] lines=report.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
                    bool blocked=lines.Any(l=>l.TrimStart().StartsWith("BLOCK:",StringComparison.Ordinal));
                    bool hold=lines.Any(l=>System.Text.RegularExpressions.Regex.IsMatch(l,@"\bHOLD\b"));
                    bool exact=step.Expected!=null&&lines.Any(l=>l.Equals(step.Expected,StringComparison.Ordinal)||l.StartsWith(step.Expected+" /",StringComparison.Ordinal));
                    string state;
                    if(blocked||(step.Expected!=null&&(!exact||hold))){state="HOLD";held++;}
                    else if(step.Expected==null){state=hold?"DIAGNOSTIC (HOLDあり)":"DIAGNOSTIC";diagnostics++;}
                    else{state="PASS";passed++;}
                    completed++;
                    summary.AppendLine(state+" / "+step.Name);
                    details.AppendLine("\n===== "+step.Name+" =====").AppendLine(report);
                }
            }
            catch(Exception e){summary.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                runningValidationSuite=false;
                EditorUtility.ClearProgressBar();
                summary.AppendLine("SUITE COMPLETED "+completed+"/"+steps.Length+" / PASS="+passed+" / HOLD="+held+" / DIAGNOSTIC="+diagnostics+" / cancelled="+cancelled);
                summary.AppendLine("Only explicit fixture gates are counted as PASS; diagnostic results require review. No GPU timing or full shader parity certification.");
                if(folder!=null)summary.AppendLine("Full report: "+folder+"/Report.txt");
                report=summary.ToString()+details.ToString();
                if(folder!=null)
                {
                    try{System.IO.File.WriteAllText(folder+"/Report.txt",report);AssetDatabase.Refresh();}
                    catch(Exception e){report+="\nREPORT SAVE HOLD: "+e.Message;summary.AppendLine("REPORT SAVE HOLD: "+e.Message);}
                }
                Debug.Log(summary.ToString());
                Repaint();
            }
        }

        private static Shader Resolve(string name)
        {
            var shader = Shader.Find(name);
            if (!shader || !shader.isSupported) throw new InvalidOperationException("シェーダー未導入または非対応: " + name);
            return shader;
        }

        private static void RequireOpaque(Material m)
        {
            if (!m || !m.shader || !Shaders.Contains(m.shader.name))
                throw new InvalidOperationException("登録済みの通常Opaqueのみ対応（Locked・特殊・最適化版は保留）");
            if (m.shader.name == Poi)
            {
                int i = m.shader.FindPropertyIndex("_Mode");
                if (i < 0) throw new InvalidOperationException("Poiyomi _Modeなし");
                var t = m.shader.GetPropertyType(i);
                if (t != ShaderPropertyType.Int && t != ShaderPropertyType.Float && t != ShaderPropertyType.Range)
                    throw new InvalidOperationException("Poiyomi _Mode型不一致");
                float mode = t == ShaderPropertyType.Int ? m.GetInteger("_Mode") : m.GetFloat("_Mode");
                if (mode != 0) throw new InvalidOperationException("Poiyomi Opaque以外は保留");
            }
            if (m.GetTag("RenderType", false) != "Opaque" || m.renderQueue > (int)RenderQueue.GeometryLast)
                throw new InvalidOperationException("Opaqueの描画設定ではありません");
            int ci = m.shader.FindPropertyIndex("_Color"), ti = m.shader.FindPropertyIndex("_MainTex");
            if (ci < 0 || ti < 0 || m.shader.GetPropertyType(ci) != ShaderPropertyType.Color ||
                m.shader.GetPropertyType(ti) != ShaderPropertyType.Texture ||
                m.shader.GetPropertyTextureDimension(ti) != TextureDimension.Tex2D)
                throw new InvalidOperationException("基本プロパティ型不一致");
        }

        private static Material ConvertBase(Material source, Shader target, List<string> notes = null, bool shadowProbe = false)
        {
            RequireOpaque(source);
            // The subset converter has no mapping for extra layers, including same-family copies.
            if(source.HasProperty("_NNDepthRimEnabled")&&Number(source,"_NNDepthRimEnabled")!=0)
                throw new InvalidOperationException("NN Depth Rimは比較用相互変換未対応");
            if(source.HasProperty("_NNGlobalMaskBacklightChannel")&&Number(source,"_NNGlobalMaskBacklightChannel")!=0)
                throw new InvalidOperationException("NN逆光厚みマスクは比較用相互変換未対応");
            if(source.HasProperty("_NNFlipbookEnabled")&&Number(source,"_NNFlipbookEnabled")!=0)
                throw new InvalidOperationException("NN Flipbookは比較用相互変換未対応");
            if(source.HasProperty("_NNPathEnabled")&&Number(source,"_NNPathEnabled")!=0)
                throw new InvalidOperationException("NN Pathingは比較用相互変換未対応");
            foreach(string extraSlot in new[]{"3rd","4th"})
            {
                string enabled="_NNEmission"+extraSlot+"Enabled";
                if(source.HasProperty(enabled)&&Number(source,enabled)!=0)
                    throw new InvalidOperationException("NN追加発光は比較用相互変換未対応: "+enabled);
            }
            // Do not silently discard an opt-in mask operator in a cross-family copy.
            if(source.shader.name!=target.name)
                foreach(string slot in new[]{"","2nd"})
                {
                    string lightMode="_NNEmission"+slot+"LightMode";
                    if(source.HasProperty(lightMode)&&Number(source,lightMode)!=0)
                        throw new InvalidOperationException("NN明るさ連動発光は相互変換未対応: "+lightMode);
                    string global="_NNGlobalMaskEmission"+slot+"Channel";
                    if(source.HasProperty(global)&&Number(source,global)!=0)
                        throw new InvalidOperationException("NN発光Global Maskは相互変換未対応: "+global);
                    string p="_NNEmission"+slot+"MaskChannel";
                    if(source.HasProperty(p)&&Number(source,p)!=0)
                        throw new InvalidOperationException("NN発光マスクの選択チャンネルは相互変換未対応: "+p);
                }
            if(notes==null)notes=new List<string>();
            var copy = new Material(target);
            try
            {
                RequireOpaque(copy); // Do not fake a Poiyomi preset by only setting _Mode.
                copy.SetColor("_Color", source.GetColor("_Color"));
                copy.SetTexture("_MainTex", source.GetTexture("_MainTex"));
                copy.SetTextureScale("_MainTex", source.GetTextureScale("_MainTex"));
                copy.SetTextureOffset("_MainTex", source.GetTextureOffset("_MainTex"));
                if (copy.GetColor("_Color") != source.GetColor("_Color") ||
                    copy.GetTexture("_MainTex") != source.GetTexture("_MainTex") ||
                    copy.GetTextureScale("_MainTex") != source.GetTextureScale("_MainTex") ||
                    copy.GetTextureOffset("_MainTex") != source.GetTextureOffset("_MainTex"))
                    throw new InvalidOperationException("基本値の読み戻し不一致");
                CopyState(source, copy, notes);
                CopyNormal(source, copy, notes);
                CopyFeatureData(source, copy, notes);
                CopyAdditiveEmissionCandidate(source, copy, notes);
                CopySecondEmissionCandidate(source,copy,notes);
                ValidateNativeGainConversion(source,copy,notes);
                CopyMatcapBlendCandidate(source, copy, notes);
                if (shadowProbe && copy.shader.name == Poi && source.shader.name != Poi && Number(source,"_UseShadow")==1)
                {
                    SetProbeFeature(copy,"Shadow",null);
                    notes?.Add("SHADOW TEST PRESET: explicit multilayer mode for diagnostic only");
                }
                CopyShadowData(source, copy, notes);
                CopyLightingDataCandidate(source,copy,notes);
                RequireOpaque(copy);
                return copy;
            }
            catch { DestroyImmediate(copy); throw; }
        }


        // Explicit value mappings from the existing Poiyomi/lilToon declaration audit.
        // Pass topology and effective shader equations are not certified.
        private static readonly string[] IntegerStates = {
            "_Cull", "_ZWrite", "_ZTest", "_SrcBlend", "_DstBlend", "_SrcBlendAlpha",
            "_DstBlendAlpha", "_BlendOp", "_BlendOpAlpha", "_ColorMask",
            "_StencilRef", "_StencilReadMask", "_StencilWriteMask"
        };
        private static readonly string[] OffsetStates = { "_OffsetFactor", "_OffsetUnits" };
        private static bool Numeric(ShaderPropertyType t)
        {
            return t == ShaderPropertyType.Int || t == ShaderPropertyType.Float || t == ShaderPropertyType.Range;
        }
        private static float Number(Material m, string p)
        {
            int i = m.shader.FindPropertyIndex(p);
            if (i < 0 || !Numeric(m.shader.GetPropertyType(i))) throw new InvalidOperationException("数値宣言なし: " + p);
            return m.shader.GetPropertyType(i) == ShaderPropertyType.Int ? m.GetInteger(p) : m.GetFloat(p);
        }
        private static void SetNumber(Material m, string p, float v, bool integral)
        {
            int i = m.shader.FindPropertyIndex(p);
            if (i < 0 || !Numeric(m.shader.GetPropertyType(i)) || float.IsNaN(v) || float.IsInfinity(v))
                throw new InvalidOperationException("数値型または値が無効: " + p);
            var t = m.shader.GetPropertyType(i);
            if ((integral || t == ShaderPropertyType.Int) && (v != Mathf.Floor(v) || v < -16777216f || v > 16777216f))
                throw new InvalidOperationException("整数値不一致: " + p);
            if (t == ShaderPropertyType.Range)
            {
                var limits = m.shader.GetPropertyRangeLimits(i);
                if (v < limits.x || v > limits.y) throw new InvalidOperationException("範囲外: " + p);
            }
            if (t == ShaderPropertyType.Int) m.SetInteger(p, (int)v);
            else m.SetFloat(p, v);
            float readback=Number(m,p);
            if (readback != v) throw new InvalidOperationException("読み戻し不一致: " + p +
                " / expected="+v.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+
                " / actual="+readback.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+
                " / flags="+m.shader.GetPropertyFlags(i)+" / color space="+QualitySettings.activeColorSpace);
        }
        private static bool ValidState(string p, float v)
        {
            if (v != Mathf.Floor(v)) return false;
            if (p == "_Cull") return v >= 0 && v <= 2;
            if (p == "_ZWrite") return v == 0 || v == 1;
            if (p == "_ZTest") return v >= 1 && v <= 8;
            if (p == "_ColorMask") return v >= 0 && v <= 15;
            if (p.StartsWith("_Stencil", StringComparison.Ordinal)) return v >= 0 && v <= 255;
            if (p.StartsWith("_BlendOp", StringComparison.Ordinal)) return v >= 0 && v <= 4;
            return v >= 0 && v <= 10; // Unity BlendMode enumerants
        }
        private static void CopyState(Material source, Material copy, List<string> notes)
        {
            foreach (string p in IntegerStates.Concat(OffsetStates))
            {
                float v = Number(source, p);
                bool integral = IntegerStates.Contains(p);
                if (integral && !ValidState(p, v)) throw new InvalidOperationException("未対応描画設定: " + p + "=" + v);
                SetNumber(copy, p, v, integral);
            }
            copy.renderQueue = source.renderQueue;
            if (copy.renderQueue != source.renderQueue) throw new InvalidOperationException("RenderQueue読み戻し不一致");
            notes?.Add("STATE DATA PASS: " + (IntegerStates.Length + OffsetStates.Length) + " properties + queue; pass/keyword equivalence not certified");
        }
        private static void RequireNormalTexture(Material m)
        {
            int i = m.shader.FindPropertyIndex("_BumpMap");
            if (i < 0 || m.shader.GetPropertyType(i) != ShaderPropertyType.Texture ||
                m.shader.GetPropertyTextureDimension(i) != TextureDimension.Tex2D)
                throw new InvalidOperationException("主ノーマルテクスチャ型不一致");
        }
        private static void CopyNormal(Material source, Material copy, List<string> notes)
        {
            RequireNormalTexture(source);
            RequireNormalTexture(copy);
            float strength = Number(source, "_BumpScale");
            SetNumber(copy, "_BumpScale", strength, false);
            copy.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
            copy.SetTextureScale("_BumpMap", source.GetTextureScale("_BumpMap"));
            copy.SetTextureOffset("_BumpMap", source.GetTextureOffset("_BumpMap"));
            if (copy.GetTexture("_BumpMap") != source.GetTexture("_BumpMap") ||
                copy.GetTextureScale("_BumpMap") != source.GetTextureScale("_BumpMap") ||
                copy.GetTextureOffset("_BumpMap") != source.GetTextureOffset("_BumpMap"))
                throw new InvalidOperationException("ノーマルデータ読み戻し不一致");
            notes?.Add("NORMAL DATA PASS: texture/ST/strength");
            if (source.shader.name != Poi && copy.shader.name != Poi)
            {
                float enabled = Number(source, "_UseBumpMap");
                if (enabled != 0 && enabled != 1) throw new InvalidOperationException("ノーマル有効値が不明");
                SetNumber(copy, "_UseBumpMap", enabled, true);
                notes?.Add("NORMAL SWITCH DATA PASS: " + enabled);
            }
            else
            {
                Material poi = source.shader.name == Poi ? source : copy;
                int label = poi.shader.FindPropertyIndex("shader_master_label");
                bool version = label >= 0 && poi.shader.GetPropertyDescription(label).Contains("Poiyomi 10.0.31");
                bool standard = poi.HasProperty("_BumpMapUV") && poi.HasProperty("_BumpMapPan") && poi.HasProperty("_BumpMapStochastic") &&
                    Number(poi, "_BumpMapUV") == 0 && poi.GetVector("_BumpMapPan") == Vector4.zero &&
                    Number(poi, "_BumpMapStochastic") == 0;
                var tex = source.GetTexture("_BumpMap");
                var importer = tex ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter : null;
                bool importedNormal = importer != null && importer.textureType == TextureImporterType.NormalMap;
                // 10.0.31 unlocked shader applyMainNormal samples the map without a primary enable property.
                // Limit candidates to explicitly imported normal textures and standard mapping.
                // Disabled lilToon -> Poi is not equivalent merely by copying a texture.
                if (version && standard && importedNormal && source.shader.name == Poi)
                {
                    SetNumber(copy, "_UseBumpMap", 1, true);
                    notes?.Add("NORMAL SWITCH CANDIDATE: Poiyomi 10.0.31 unlocked explicit imported map -> enabled; pixel parity pending");
                }
                else if (version && standard && importedNormal && copy.shader.name == Poi && Number(source, "_UseBumpMap") == 1)
                    notes?.Add("NORMAL SWITCH CANDIDATE: enabled source -> Poiyomi 10.0.31 unconditional primary sampling; pixel parity pending");
                else notes?.Add("NORMAL ACTIVATION HOLD: version/UV/pan/stochastic/imported normal/enable conditions not met");
            }
        }


        private static void CopyColorData(Material source, Material copy, string a, string b)
        {
            int i = source.shader.FindPropertyIndex(a), j = copy.shader.FindPropertyIndex(b);
            if (i < 0 || j < 0 || source.shader.GetPropertyType(i) != ShaderPropertyType.Color ||
                copy.shader.GetPropertyType(j) != ShaderPropertyType.Color) throw new InvalidOperationException("Color declaration: " + a + " -> " + b);
            copy.SetColor(b, source.GetColor(a));
            if (copy.GetColor(b) != source.GetColor(a)) throw new InvalidOperationException("Color readback: " + b);
        }
        private static void CopyTextureData(Material source, Material copy, string a, string b)
        {
            int i = source.shader.FindPropertyIndex(a), j = copy.shader.FindPropertyIndex(b);
            if (i < 0 || j < 0 || source.shader.GetPropertyType(i) != ShaderPropertyType.Texture ||
                copy.shader.GetPropertyType(j) != ShaderPropertyType.Texture ||
                source.shader.GetPropertyTextureDimension(i) != TextureDimension.Tex2D ||
                copy.shader.GetPropertyTextureDimension(j) != TextureDimension.Tex2D) throw new InvalidOperationException("Texture declaration: " + a + " -> " + b);
            copy.SetTexture(b, source.GetTexture(a));
            copy.SetTextureScale(b, source.GetTextureScale(a));
            copy.SetTextureOffset(b, source.GetTextureOffset(a));
            if (copy.GetTexture(b) != source.GetTexture(a) || copy.GetTextureScale(b) != source.GetTextureScale(a) ||
                copy.GetTextureOffset(b) != source.GetTextureOffset(a)) throw new InvalidOperationException("Texture readback: " + b);
        }
        private static void CopyFeatureData(Material source, Material copy, List<string> notes)
        {
            bool sp = source.shader.name == Poi, dp = copy.shader.name == Poi;
            CopyColorData(source, copy, "_EmissionColor", "_EmissionColor");
            CopyTextureData(source, copy, "_EmissionMap", "_EmissionMap");
            CopyColorData(source, copy, sp ? "_MatcapColor" : "_MatCapColor", dp ? "_MatcapColor" : "_MatCapColor");
            CopyTextureData(source, copy, sp ? "_Matcap" : "_MatCapTex", dp ? "_Matcap" : "_MatCapTex");
            notes?.Add("EMISSION/MATCAP DATA PASS: color + texture/ST only");
            if (!sp && !dp)
            {
                foreach (string p in new[] { "_UseEmission", "_EmissionBlendMode", "_UseMatCap", "_MatCapBlendMode" })
                    SetNumber(copy, p, Number(source, p), true);
                CopyTextureData(source,copy,"_EmissionBlendMask","_EmissionBlendMask");
                foreach (string p in new[] { "_EmissionBlend", "_MatCapBlend" })
                    SetNumber(copy, p, Number(source, p), false);
                notes?.Add("EMISSION/MATCAP SWITCH/BLEND DATA PASS: lilToon-family only");
            }
            else notes?.Add("EMISSION/MATCAP GENERAL SEMANTICS HOLD: Poiyomi masks, UV, blend and keyword equations not certified; restricted emission candidate evaluated separately");
        }

        private void ComparisonPrefab()
        {
            var log = new StringBuilder("NN Cross Converter / alpha.95 / comparison prefab\n");
            Material copy = null; GameObject root = null; string folder = null;
            try
            {
                if (!material || !confirmed || !EditorUtility.IsPersistent(material) || EditorUtility.IsDirty(material))
                    throw new InvalidOperationException("保存済みの個別マテリアルを選択してください");
                var dst = Resolve(Shaders[destination]);
                if (dst == material.shader) throw new InvalidOperationException("異なる変換先を選択してください");
                var notes = new List<string>();
                copy = ConvertBase(material, dst, notes);
                folder = NewFolder("VisualComparison");
                AssetDatabase.CreateAsset(copy, folder + "/Converted_PARTIAL.mat");
                AssetDatabase.SaveAssetIfDirty(copy);
                // Preview scene isolates temporary GameObjects from the user's active scene.
                var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                try
                {
                    root = new GameObject("NN_Comparison_Left_Source_Right_Partial");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                    for (int i = 0; i < 2; i++)
                    {
                        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sphere, scene);
                        sphere.name = i == 0 ? "LEFT_SOURCE" : "RIGHT_PARTIAL";
                        sphere.transform.SetParent(root.transform, false);
                        sphere.transform.localPosition = new Vector3(i == 0 ? -.7f : .7f, 0, 0);
                        sphere.GetComponent<Renderer>().sharedMaterial = i == 0 ? material : copy;
                        var collider = sphere.GetComponent<Collider>();
                        if (collider) DestroyImmediate(collider);
                    }
                    string path = folder + "/VisualComparison.prefab";
                    var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                    if (!prefab) throw new InvalidOperationException("Prefab保存失敗");
                    Selection.activeObject = prefab;
                    log.AppendLine("GENERATED: " + path);
                    foreach (var note in notes) log.AppendLine(note);
                    log.AppendLine("Prefabをシーンにドラッグ。左=元、右=比較コピー。ピクセル比較は未実施。");
                }
                finally
                {
                    if (root) DestroyImmediate(root);
                    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            catch (Exception e) { if (folder != null) AssetDatabase.DeleteAsset(folder); log.AppendLine("BLOCK: " + e.Message); }
            finally { if (copy && !EditorUtility.IsPersistent(copy)) DestroyImmediate(copy); }
            Finish(log);
        }


        private static bool IsAuditedPoi(Material m)
        {
            int i = m.shader.FindPropertyIndex("shader_master_label");
            return m.shader.name == Poi && i >= 0 && m.shader.GetPropertyDescription(i).Contains("Poiyomi 10.0.31");
        }
        private static bool Zero(Material m, params string[] names)
        {
            foreach (string p in names)
                if (!m.HasProperty(p) || Number(m, p) != 0) return false;
            return true;
        }
        private static bool WhiteOrDefault(Material m, string p)
        {
            if (!m.HasProperty(p)) return false;
            var t = m.GetTexture(p);
            return !t || t == Texture2D.whiteTexture;
        }
        private static bool PlainEmission(Material m, bool poi)
        {
            // Conservative subset: no masks, animation, base-color modulation, theme or secondary emission.
            if (poi)
            {
                if (!IsAuditedPoi(m) || !Zero(m, "_EmissionMapUV", "_EmissionColorThemeIndex",
                    "_EmissionBaseColorAsMap", "_EmissionReplace0", "_EmissionFluorescence",
                    "_EmissionCenterOutEnabled", "_ScrollingEmission", "_EmissionBlinkingEnabled",
                    "_EmissionHueShiftEnabled", "_EmissionAL0Enabled", "_EnableGITDEmission",
                    "_EmissionMaskInvert", "_EmissionMask0GlobalMask",
                    "_EnableEmission2", "_EnableEmission3") || m.IsKeywordEnabled("POI_DISSOLVE") ||
                    !WhiteOrDefault(m, "_EmissionMask")) return false;
                return m.HasProperty("_EmissionMapPan") && m.GetVector("_EmissionMapPan") == Vector4.zero;
            }
            return Zero(m, "_EmissionMap_UVMode", "_EmissionMainStrength", "_EmissionFluorescence",
                "_EmissionUseGrad", "_EmissionParallaxDepth", "_AudioLink2Emission") &&
                Number(m, "_EmissionBlendMode") == 1 &&
                WhiteOrDefault(m, "_EmissionBlendMask") &&
                m.GetVector("_EmissionMap_ScrollRotate") == Vector4.zero &&
                m.GetVector("_EmissionBlendMask_ScrollRotate") == Vector4.zero &&
                m.GetVector("_EmissionBlink").x == 0 && m.GetVector("_EmissionBlink").y == 0;
        }
        private static void CopyAdditiveEmissionCandidate(Material source, Material copy, List<string> notes)
        {
            bool sp = source.shader.name == Poi, dp = copy.shader.name == Poi;
            if (sp == dp)
            {
                if(source.HasProperty("_NNEmissionGain"))
                {
                    float gain=Number(source,"_NNEmissionGain");
                    if(gain!=1)
                    {
                        if(!PlainEmission(source,false))throw new InvalidOperationException("NN first gain: nonplain emission");
                        FoldGain(source,copy,"_EmissionColor",gain);
                        notes?.Add("NATIVE FIRST GAIN FOLDED");
                    }
                }
                return;
            }
            // Only evaluate enabled plain additive emission; no mutation on unsupported subset.
            float enabled = Number(source, sp ? "_EnableEmission" : "_UseEmission");
            if (enabled != 1 || (sp && !source.IsKeywordEnabled("_EMISSION")) || !PlainEmission(source, sp) || !PlainEmission(copy, dp))
            {
                notes?.Add("ADDITIVE EMISSION HOLD: disabled or non-plain/version conditions");
                return;
            }
            var color = source.GetColor("_EmissionColor");
            float strength = Number(source, sp ? "_EmissionStrength" : "_EmissionBlend");
            if (!Finite(color) || !Finite(color.a) || strength < 0 || strength > (sp ? 20 : 1) || color.r < 0 || color.g < 0 || color.b < 0 ||
                color.a < 0 || color.a > 1 || float.IsNaN(strength) || float.IsInfinity(strength))
            { notes?.Add("ADDITIVE EMISSION HOLD: unsupported strength/color"); return; }
            // RGB * alpha * map RGB/alpha * scalar, for the restricted additive term.
            if (dp)
            {
                float gain=source.HasProperty("_NNEmissionGain")?Number(source,"_NNEmissionGain"):1;
                if(!Finite(gain)||gain<0||gain>20)throw new InvalidOperationException("Native gain range");
                SetNumber(copy, "_EmissionStrength", strength*gain, false);
                if(source.HasProperty("_NNEmissionGain"))notes?.Add("NATIVE FIRST GAIN FOLDED");
                SetNumber(copy, "_EnableEmission", 1, true);
                copy.EnableKeyword("_EMISSION");
                if (!copy.IsKeywordEnabled("_EMISSION")) throw new InvalidOperationException("Emission keyword readback");
            }
            else
            {
                // Keep alpha and encode gain >1 into HDR RGB, never clamp it to blend range.
                float blend = Mathf.Min(1, strength);
                float gain = Mathf.Max(1, strength);
                if(copy.HasProperty("_NNEmissionGain")) { SetNumber(copy,"_NNEmissionGain",gain,false); gain=1; }
                color.r *= gain; color.g *= gain; color.b *= gain;
                copy.SetColor("_EmissionColor", color);
                if (copy.GetColor("_EmissionColor") != color) throw new InvalidOperationException("HDR readback");
                SetNumber(copy, "_EmissionBlendMode", 1, true);
                SetNumber(copy, "_EmissionBlend", blend, false);
                SetNumber(copy, "_UseEmission", 1, true);
            }
            notes?.Add("ADDITIVE EMISSION CANDIDATE: restricted additive term; pass/lighting/sampler/pixel parity pending");
        }

        private static void FoldGain(Material source,Material copy,string prop,float gain)
        {
            var color=source.GetColor(prop);
            if(!Finite(color)||!Finite(color.a)||!Finite(gain)||gain<0||gain>20)
                throw new InvalidOperationException("Native gain/color invalid");
            color=new Color(color.r*gain,color.g*gain,color.b*gain,color.a);
            if(!Finite(color))throw new InvalidOperationException("HDR overflow");
            copy.SetColor(prop,color);
            if(copy.GetColor(prop)!=color)throw new InvalidOperationException("HDR readback");
        }
        // The Poiyomi emission template declares a separate local variant per additional slot.
        // Verify against the installed shader rather than silently creating an unknown global keyword.
        private static bool HasPoiSecondEmissionKeyword(Material m)
        {
            return m.shader.name==Poi && m.shader.keywordSpace.FindKeyword(PoiSecondEmissionKeyword).isValid;
        }
        private static void EnablePoiSecondEmission(Material m)
        {
            if(!HasPoiSecondEmissionKeyword(m))
                throw new InvalidOperationException("POI SECOND EMISSION HOLD: installed shader does not declare "+PoiSecondEmissionKeyword);
            SetNumber(m,"_EnableEmission1",1,true);
            m.EnableKeyword(PoiSecondEmissionKeyword);
            if(!m.IsKeywordEnabled(PoiSecondEmissionKeyword))
                throw new InvalidOperationException("POI SECOND EMISSION HOLD: keyword readback");
        }

        private static bool PlainSecond(Material m)
        {
            return Zero(m,"_Emission2ndMap_UVMode","_Emission2ndMainStrength","_Emission2ndFluorescence",
                "_Emission2ndUseGrad","_Emission2ndParallaxDepth","_AudioLink2Emission2nd") &&
                Number(m,"_Emission2ndBlendMode")==1 &&
                m.GetVector("_Emission2ndMap_ScrollRotate")==Vector4.zero &&
                m.GetVector("_Emission2ndBlendMask_ScrollRotate")==Vector4.zero &&
                m.GetVector("_Emission2ndBlink").x==0 && m.GetVector("_Emission2ndBlink").y==0;
        }
        private static void CopySecondEmissionCandidate(Material source,Material copy,List<string> notes)
        {
            bool sp=source.shader.name==Poi,dp=copy.shader.name==Poi;
            if(!sp&&!dp)
            {
                if(Number(source,"_UseEmission2nd")!=1)return;
                if(!PlainSecond(source)){notes?.Add("SECOND EMISSION HOLD: nonplain lil-family");return;}
                CopyColorData(source,copy,"_Emission2ndColor","_Emission2ndColor");
                CopyTextureData(source,copy,"_Emission2ndMap","_Emission2ndMap");
                CopyTextureData(source,copy,"_Emission2ndBlendMask","_Emission2ndBlendMask");
                SetNumber(copy,"_Emission2ndBlend",Number(source,"_Emission2ndBlend"),false);
                SetNumber(copy,"_Emission2ndBlendMode",1,true);
                SetNumber(copy,"_UseEmission2nd",1,true);
                if(source.HasProperty("_NNEmission2ndGain"))
                {
                    FoldGain(source,copy,"_Emission2ndColor",Number(source,"_NNEmission2ndGain"));
                    notes?.Add("NATIVE SECOND GAIN FOLDED");
                }
                notes?.Add("SECOND EMISSION DATA CANDIDATE: lil-family additive, map and mask/ST");
                return;
            }
            var poi=sp?source:copy;
            if(!IsAuditedPoi(poi)){notes?.Add("SECOND EMISSION HOLD: Poi version");return;}
            if(Number(source,sp?"_EnableEmission1":"_UseEmission2nd")!=1)return;
            if(!HasPoiSecondEmissionKeyword(poi)){notes?.Add("SECOND EMISSION HOLD: installed shader missing "+PoiSecondEmissionKeyword);return;}
            if(sp)
            {
                if(!source.IsKeywordEnabled(PoiSecondEmissionKeyword)||
                   !Zero(source,"_EmissionMap1UV","_EmissionColor1ThemeIndex","_EmissionBaseColorAsMap1",
                   "_EmissionReplace1","_EmissionFluorescence1","_EmissionCenterOutEnabled1","_ScrollingEmission1",
                   "_EmissionBlinkingEnabled1","_EmissionHueShiftEnabled1","_EmissionAL1Enabled","_EnableGITDEmission1",
                   "_EmissionMaskInvert1","_EmissionMask1GlobalMask","_EnableEmission2","_EnableEmission3")||
                   !WhiteOrDefault(source,"_EmissionMask1")||source.GetVector("_EmissionMap1Pan")!=Vector4.zero||
                   source.IsKeywordEnabled("POI_DISSOLVE")||!PlainSecond(copy))
                {notes?.Add("SECOND EMISSION HOLD: Poi modifiers");return;}
                float strength=Number(source,"_EmissionStrength1");
                var color=source.GetColor("_EmissionColor1");
                if(!Finite(color)||!Finite(color.a)||!Finite(strength)||strength<0||strength>20||
                   color.r<0||color.g<0||color.b<0||color.a<0||color.a>1)
                {notes?.Add("SECOND EMISSION HOLD: strength/color");return;}
                float gain=Mathf.Max(1,strength);
                if(copy.HasProperty("_NNEmission2ndGain")) {SetNumber(copy,"_NNEmission2ndGain",gain,false);gain=1;}
                copy.SetColor("_Emission2ndColor",new Color(color.r*gain,color.g*gain,color.b*gain,color.a));
                CopyTextureData(source,copy,"_EmissionMap1","_Emission2ndMap");
                SetNumber(copy,"_Emission2ndBlend",Mathf.Min(1,strength),false);
                SetNumber(copy,"_Emission2ndBlendMode",1,true);
                SetNumber(copy,"_UseEmission2nd",1,true);
            }
            else
            {
                if(!PlainSecond(source)||!WhiteOrDefault(source,"_Emission2ndBlendMask"))
                {notes?.Add("SECOND EMISSION HOLD: lil modifiers/mask");return;}
                var color=source.GetColor("_Emission2ndColor");
                float gain=source.HasProperty("_NNEmission2ndGain")?Number(source,"_NNEmission2ndGain"):1;
                float strength=Number(source,"_Emission2ndBlend")*gain;
                if(!Finite(color)||!Finite(color.a)||!Finite(strength)||strength<0||strength>20||
                   color.r<0||color.g<0||color.b<0||color.a<0||color.a>1)
                {notes?.Add("SECOND EMISSION HOLD: strength/color");return;}
                CopyColorData(source,copy,"_Emission2ndColor","_EmissionColor1");
                CopyTextureData(source,copy,"_Emission2ndMap","_EmissionMap1");
                SetNumber(copy,"_EmissionStrength1",strength,false);
                EnablePoiSecondEmission(copy);
                notes?.Add("SECOND EMISSION KEYWORD: "+PoiSecondEmissionKeyword+" enabled/readback");
                if(source.HasProperty("_NNEmission2ndGain"))notes?.Add("NATIVE SECOND GAIN FOLDED");
            }
            notes?.Add("SECOND EMISSION CANDIDATE: restricted additive, white mask; actual parity pending");
        }
        private static void ValidateNativeGainConversion(Material source,Material copy,List<string> notes)
        {
            foreach(var pair in new[]{new[]{"_NNEmissionGain","NATIVE FIRST GAIN FOLDED"},new[]{"_NNEmission2ndGain","NATIVE SECOND GAIN FOLDED"}})
                if(source.HasProperty(pair[0])&&Number(source,pair[0])!=1&&(notes==null||!notes.Contains(pair[1])))
                    throw new InvalidOperationException("Unsupported native gain conversion: "+pair[0]);
        }

        private static void CopyShadowData(Material source, Material copy, List<string> notes)
        {
            bool sp = source.shader.name == Poi, dp = copy.shader.name == Poi;
            // Mode 1 is the audited Poi multilayer shading mode; do not switch presets.
            if ((sp && (!IsAuditedPoi(source) || Number(source, "_LightingMode") != 1)) ||
                (dp && (!IsAuditedPoi(copy) || Number(copy, "_LightingMode") != 1)))
            { notes?.Add("SHADOW DATA HOLD: Poiyomi multilayer mode/version required"); return; }
            foreach (string prefix in new[] { "_Shadow", "_Shadow2nd", "_Shadow3rd" })
            {
                CopyColorData(source, copy, prefix + "Color", prefix + "Color");
                CopyTextureData(source, copy, prefix + "ColorTex", prefix + "ColorTex");
                foreach (string suffix in new[] { "Border", "Blur" })
                    SetNumber(copy, prefix + suffix, Number(source, prefix + suffix), false);
            }
            if(!sp&&!dp)
            {
                float enabled=Number(source,"_UseShadow");
                if(enabled!=0&&enabled!=1)throw new InvalidOperationException("Shadow switch invalid");
                SetNumber(copy,"_UseShadow",enabled,true);
                SetNumber(copy,"_ShadowStrength",Number(source,"_ShadowStrength"),false);
                notes?.Add("SHADOW SWITCH DATA PASS: "+enabled+" / strength");
            }
            else if(sp&&!dp&&source.IsKeywordEnabled("_LIGHTINGMODE_MULTILAYER_MATH"))
            {
                SetNumber(copy,"_UseShadow",1,true);
                notes?.Add("SHADOW ENABLE CANDIDATE: audited multilayer source -> lil family; equation parity pending");
            }
            notes?.Add("SHADOW DATA PASS: three layer colors/textures/ST/borders/blur; cross-family enable and lighting equations not certified");
        }
        private void SemanticFixture()
        {
            var log = new StringBuilder("NN Cross Converter / alpha.95 / semantic fixture\n");
            string folder = null;
            Texture2D scratch = null;
            try
            {
                folder = NewFolder("SemanticFixture");
                scratch = new Texture2D(16, 16, TextureFormat.RGB24, false, true);
                var pixels = new Color[256];
                for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                {
                    float nx = (x < 8 ? -.35f : .35f), ny = (y < 8 ? -.25f : .25f);
                    pixels[y*16+x] = new Color(nx*.5f+.5f, ny*.5f+.5f, Mathf.Sqrt(1-nx*nx-ny*ny)*.5f+.5f);
                }
                scratch.SetPixels(pixels); scratch.Apply();
                string path = folder + "/NormalTest.png";
                System.IO.File.WriteAllBytes(path, scratch.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Normal importer unavailable");
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (!normal) throw new InvalidOperationException("Normal import failed");
                int normalCandidates = 0, emissionCandidates = 0, routes = 0;
                foreach (string src in Shaders)
                    foreach (string dst in Shaders)
                    {
                        if (src == dst) continue;
                        Material source = null, copy = null;
                        try
                        {
                            source = new Material(Resolve(src));
                            RequireOpaque(source);
                            source.SetTexture("_BumpMap", normal);
                            SetNumber(source, "_BumpScale", .8f, false);
                            if (src != Poi) SetNumber(source, "_UseBumpMap", 1, true);
                            source.SetColor("_EmissionColor", new Color(.2f,.4f,.8f,.75f));
                            if (src == Poi)
                            {
                                SetNumber(source, "_EnableEmission", 1, true);
                                SetNumber(source, "_EmissionStrength", 2.5f, false);
                                source.EnableKeyword("_EMISSION");
                            }
                            else
                            {
                                SetNumber(source, "_UseEmission", 1, true);
                                SetNumber(source, "_EmissionBlendMode", 1, true);
                                SetNumber(source, "_EmissionBlend", .65f, false);
                            }
                            var notes = new List<string>();
                            copy = ConvertBase(source, Resolve(dst), notes);
                            string id = Array.IndexOf(Shaders, src) + "_to_" + Array.IndexOf(Shaders, dst);
                            AssetDatabase.CreateAsset(source, folder + "/" + id + "_Source.mat");
                            AssetDatabase.CreateAsset(copy, folder + "/" + id + "_PARTIAL.mat");
                            AssetDatabase.SaveAssetIfDirty(source); AssetDatabase.SaveAssetIfDirty(copy);
                            routes++;
                            log.AppendLine("DATA PASS: " + src + " -> " + dst);
                            foreach (var note in notes) log.AppendLine("  " + note);
                            if (notes.Any(n => n.StartsWith("NORMAL SWITCH CANDIDATE"))) normalCandidates++;
                            if (notes.Any(n => n.StartsWith("ADDITIVE EMISSION CANDIDATE"))) emissionCandidates++;
                        }
                        catch (Exception e) { log.AppendLine("HOLD: " + src + " -> " + dst + " / " + e.Message); }
                        finally
                        {
                            if (source && !EditorUtility.IsPersistent(source)) DestroyImmediate(source);
                            if (copy && !EditorUtility.IsPersistent(copy)) DestroyImmediate(copy);
                        }
                    }
                log.AppendLine("DATA ROUTES: " + routes + "/6; Poi normal candidates: " + normalCandidates + "/4; additive emission candidates: " + emissionCandidates + "/4");
                log.AppendLine("Assets: " + folder + " / no avatar changes; rendering still unverified.");
            }
            catch (Exception e) { log.AppendLine("BLOCK: " + e.Message); }
            finally { if (scratch) DestroyImmediate(scratch); }
            Finish(log);
        }



        private const int CaptureSize = 256;
        internal static Texture2D CaptureMaterial(Material m, Quaternion rotation, float mainIntensity=.8f, float fillIntensity=.05f, bool depthFixture=false, bool depthEnabled=false, bool perspective=false)
        {
            if(!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat) ||
               !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))
                throw new InvalidOperationException("Float HDR formats unavailable");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            RenderTexture rt = null;
            Texture2D result = null;
            var previous = RenderTexture.active;
            try
            {
                var cameraGO = new GameObject("NN_HDR_Camera",typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraGO,scene);
                var camera = cameraGO.GetComponent<Camera>();
                camera.scene=scene;
                camera.enabled=false;
                camera.transform.position=new Vector3(0,0,-3);
                camera.transform.rotation=Quaternion.identity;
                camera.orthographic=!perspective;
                camera.fieldOfView=26f;
                if(depthFixture)camera.depthTextureMode=depthEnabled?DepthTextureMode.Depth:DepthTextureMode.None;
                camera.orthographicSize=.7f;
                camera.aspect=1;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.04f,.04f,.04f,1);
                camera.allowHDR=true;
                camera.allowMSAA=false;
                camera.nearClipPlane=.1f;
                camera.farClipPlane=10;
                camera.renderingPath=RenderingPath.Forward;
                for(int k=0;k<2;k++)
                {
                    float intensity=k==0?mainIntensity:fillIntensity;
                    if(intensity<=0)continue;
                    var go=new GameObject("NN_HDR_Light_"+k,typeof(Light));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                    var light=go.GetComponent<Light>();
                    light.type=LightType.Directional;light.color=Color.white;
                    light.intensity=intensity;
                    light.renderMode=LightRenderMode.ForcePixel;
                    light.shadows=LightShadows.None;
                    go.transform.rotation=k==0?rotation:Quaternion.Euler(15,150,0);
                }
                var sphere=GameObject.CreatePrimitive(depthFixture?PrimitiveType.Cube:PrimitiveType.Sphere);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sphere,scene);
                sphere.transform.position=Vector3.zero;
                if(depthFixture)sphere.transform.localScale=new Vector3(.8f,.8f,.1f);
                var renderer=sphere.GetComponent<Renderer>();
                renderer.sharedMaterial=m;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                rt=new RenderTexture(CaptureSize,CaptureSize,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
                rt.antiAliasing=1;rt.useMipMap=false;
                if(!rt.Create())throw new InvalidOperationException("HDR RT creation failed");
                camera.targetTexture=rt;
                bool oldAsync = ShaderUtil.allowAsyncCompilation;
                try
                {
                    ShaderUtil.allowAsyncCompilation = false;
                    camera.Render();
                }
                finally { ShaderUtil.allowAsyncCompilation = oldAsync; }
                RenderTexture.active=rt;
                result=new Texture2D(CaptureSize,CaptureSize,TextureFormat.RGBAFloat,false,true);
                result.ReadPixels(new Rect(0,0,CaptureSize,CaptureSize),0,0);
                result.Apply(false,false);
                camera.targetTexture=null;
                return result;
            }
            catch{if(result)DestroyImmediate(result);throw;}
            finally
            {
                RenderTexture.active=previous;
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                if(rt){rt.Release();DestroyImmediate(rt);}
            }
        }
        private static bool IsCyan(Color c){return Mathf.Abs(c.r)<.005f&&Mathf.Abs(c.g-1)<.005f&&Mathf.Abs(c.b-1)<.005f;}
        private static bool Finite(float v){return !float.IsNaN(v)&&!float.IsInfinity(v);}
        private static bool Finite(Color c){return Finite(c.r)&&Finite(c.g)&&Finite(c.b);}
        private static float Delta(Color a,Color b)
        {
            return Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Max(Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b)));
        }
        private static bool Inner(int i)
        {
            float dx=(i%CaptureSize+.5f-CaptureSize*.5f)/CaptureSize,dy=(i/CaptureSize+.5f-CaptureSize*.5f)/CaptureSize;
            return dx*dx+dy*dy<=.30f*.30f;
        }
        private static string F(double v){return v.ToString("F5",System.Globalization.CultureInfo.InvariantCulture);}
        private static Color Visualize(Color c)
        {
            if(!Finite(c))return Color.magenta;
            // Fixed Reinhard mapping for PNG viewing only; metrics use original floats.
            return new Color(Mathf.LinearToGammaSpace(Mathf.Max(0,c.r)/(1+Mathf.Max(0,c.r))),
                Mathf.LinearToGammaSpace(Mathf.Max(0,c.g)/(1+Mathf.Max(0,c.g))),
                Mathf.LinearToGammaSpace(Mathf.Max(0,c.b)/(1+Mathf.Max(0,c.b))),1);
        }
        private static bool CompareCapture(Texture2D a,Texture2D repeat,Texture2D b,string path,StringBuilder log,bool expectFlat=false)
        {
            var aa=a.GetPixels();var rr=repeat.GetPixels();var bb=b.GetPixels();
            int cyan=0;
            int count=0,valid=0,changed=0,unstable=0,pink=0,visibleA=0,visibleB=0,invalid=0,clippedA=0,clippedB=0,blackA=0,blackB=0;
            double sum=0,square=0,max=0;
            Color minA=new Color(float.MaxValue,float.MaxValue,float.MaxValue,1),minB=minA;
            Color maxA=new Color(float.MinValue,float.MinValue,float.MinValue,1),maxB=maxA;
            var sheet=new Texture2D(CaptureSize*3,CaptureSize,TextureFormat.RGBA32,false,true);
            try
            {
                var left=new Color[aa.Length];var right=new Color[aa.Length];var diff=new Color[aa.Length];
                for(int i=0;i<aa.Length;i++)
                {
                    left[i]=Visualize(aa[i]);right[i]=Visualize(bb[i]);
                    bool finite=Finite(aa[i])&&Finite(bb[i])&&Finite(rr[i]);
                    float d=finite?Delta(aa[i],bb[i]):0;
                    diff[i]=finite?new Color(Mathf.Clamp01(d*4),0,0,1):Color.magenta;
                    if(!Inner(i))continue;
                    count++;
                    if(!finite){invalid++;continue;}
                    valid++;sum+=d;square+=(double)d*d;max=Math.Max(max,d);
                    if(d>.008f)changed++;
                    if(Delta(aa[i],rr[i])>.008f)unstable++;
                    if(Delta(aa[i],aa[0])>.025f)visibleA++;
                    if(Delta(bb[i],bb[0])>.025f)visibleB++;
                    if((aa[i].r>.9f&&aa[i].b>.9f&&aa[i].g<.03f)||(bb[i].r>.9f&&bb[i].b>.9f&&bb[i].g<.03f))pink++;
                    if(IsCyan(aa[i])||IsCyan(bb[i]))cyan++;
                    if(aa[i].r>=.999f&&aa[i].g>=.999f&&aa[i].b>=.999f)clippedA++;
                    if(bb[i].r>=.999f&&bb[i].g>=.999f&&bb[i].b>=.999f)clippedB++;
                    if(aa[i].maxColorComponent<.005f)blackA++;
                    if(bb[i].maxColorComponent<.005f)blackB++;
                    minA=new Color(Mathf.Min(minA.r,aa[i].r),Mathf.Min(minA.g,aa[i].g),Mathf.Min(minA.b,aa[i].b));
                    minB=new Color(Mathf.Min(minB.r,bb[i].r),Mathf.Min(minB.g,bb[i].g),Mathf.Min(minB.b,bb[i].b));
                    maxA=new Color(Mathf.Max(maxA.r,aa[i].r),Mathf.Max(maxA.g,aa[i].g),Mathf.Max(maxA.b,aa[i].b));
                    maxB=new Color(Mathf.Max(maxB.r,bb[i].r),Mathf.Max(maxB.g,bb[i].g),Mathf.Max(maxB.b,bb[i].b));
                }
                sheet.SetPixels(0,0,CaptureSize,CaptureSize,left);
                sheet.SetPixels(CaptureSize,0,CaptureSize,CaptureSize,right);
                sheet.SetPixels(CaptureSize*2,0,CaptureSize,CaptureSize,diff);sheet.Apply();
                System.IO.File.WriteAllBytes(path,sheet.EncodeToPNG());
                string stem=path.Substring(0,path.Length-4);
                System.IO.File.WriteAllBytes(stem+"_Source.exr",a.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat|Texture2D.EXRFlags.CompressZIP));
                System.IO.File.WriteAllBytes(stem+"_Target.exr",b.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat|Texture2D.EXRFlags.CompressZIP));
                bool flatA=Delta(minA,maxA)<.003f,flatB=Delta(minB,maxB)<.003f;
                bool suspiciousSaturationA=(minA.r>.995f&&maxA.r<1.005f)||(minA.g>.995f&&maxA.g<1.005f)||(minA.b>.995f&&maxA.b<1.005f);
                bool suspiciousSaturationB=(minB.r>.995f&&maxB.r<1.005f)||(minB.g>.995f&&maxB.g<1.005f)||(minB.b>.995f&&maxB.b<1.005f);
                bool usable=invalid==0&&visibleA>count/2&&visibleB>count/2&&pink<count/10&&cyan<count/100&&unstable<count/100&&
                    ((!flatA&&!flatB)||(expectFlat&&flatA&&flatB))&&!suspiciousSaturationA&&!suspiciousSaturationB&&blackA<count*9/10&&blackB<count*9/10;
                int denom=Math.Max(1,valid);
                log.AppendLine((usable?(flatA&&flatB?"HDR FLAT MEASURED":"HDR MEASURED"):"CAPTURE HOLD")+": mean="+F(sum/denom)+" / RMS="+F(Math.Sqrt(square/denom))+
                    " / max="+F(max)+" / changed >.008="+F(100.0*changed/denom)+"% / repeat changed="+unstable+
                    " / invalid="+invalid+" / visible="+visibleA+","+visibleB+" / flat="+flatA+","+flatB+
                    " / pinned channel="+suspiciousSaturationA+","+suspiciousSaturationB+" / all channels >=1="+clippedA+","+clippedB+
                    " / black="+blackA+","+blackB+" / pink="+pink+" / cyan="+cyan+" / RGB min/max A="+minA+"/"+maxA+" B="+minB+"/"+maxB);
                return usable;
            }
            finally{DestroyImmediate(sheet);}
        }
        private static bool CaptureControl(StringBuilder log)
        {
            Material control=null,standard=null;Texture2D a=null,b=null,x=null,y=null;
            try
            {
                control=new Material(Resolve("Hidden/NNToon/RenderProbeControl"));
                var value=new Vector4(.125f,.375f,2f,1);
                control.SetVector("_ProbeValue",value);
                a=CaptureMaterial(control,Quaternion.Euler(35,-35,0));
                b=CaptureMaterial(control,Quaternion.Euler(65,70,0));
                var expected=new Color(value.x,value.y,value.z,1);
                var aa=a.GetPixels();var bb=b.GetPixels();float error=0,repeat=0;
                for(int i=0;i<aa.Length;i++)if(Inner(i))
                {
                    if(!Finite(aa[i])||!Finite(bb[i]))throw new InvalidOperationException("Control nonfinite");
                    error=Mathf.Max(error,Delta(aa[i],expected));repeat=Mathf.Max(repeat,Delta(aa[i],bb[i]));
                }
                standard=new Material(Resolve("Standard"));
                standard.SetColor("_Color",new Color(.25f,.45f,.65f,1));
                standard.SetFloat("_Metallic",0);standard.SetFloat("_Glossiness",0);
                x=CaptureMaterial(standard,Quaternion.Euler(35,-35,0));
                y=CaptureMaterial(standard,Quaternion.Euler(65,70,0));
                var xx=x.GetPixels();var yy=y.GetPixels();double light=0;int n=0;
                for(int i=0;i<xx.Length;i++)if(Inner(i))
                {
                    if(!Finite(xx[i])||!Finite(yy[i]))throw new InvalidOperationException("Standard control nonfinite");
                    light+=Delta(xx[i],yy[i]);n++;
                }
                bool ok=error<.025f&&repeat<.005f&&light/n>.01;
                log.AppendLine((ok?"CONTROL PASS":"CONTROL HOLD")+": known HDR RGB .125,.375,2 error="+F(error)+" / repeat="+F(repeat)+" / Standard light response="+F(light/n));
                return ok;
            }
            finally{if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(x)DestroyImmediate(x);if(y)DestroyImmediate(y);if(control)DestroyImmediate(control);if(standard)DestroyImmediate(standard);}
        }
        private static void SetProbeFeature(Material m,string feature,Texture normal)
        {
            bool poi=m.shader.name==Poi;
            m.SetColor("_Color",new Color(.25f,.45f,.65f,1));
            if(feature=="Normal")
            {
                m.SetTexture("_BumpMap",normal);
                SetNumber(m,"_BumpScale",.8f,false);
                if(!poi)SetNumber(m,"_UseBumpMap",1,true);
            }
            if(feature=="Emission"||feature=="EmissionHDR")
            {
                bool hdr=feature=="EmissionHDR";
                m.SetColor("_EmissionColor",hdr&&!poi?new Color(.5f,1f,2f,.75f):new Color(.2f,.4f,.8f,.75f));
                if(poi){SetNumber(m,"_EnableEmission",1,true);SetNumber(m,"_EmissionStrength",hdr?2.5f:.65f,false);m.EnableKeyword("_EMISSION");}
                else{SetNumber(m,"_UseEmission",1,true);SetNumber(m,"_EmissionBlendMode",1,true);SetNumber(m,"_EmissionBlend",hdr?1f:.65f,false);}
            }
            if(feature=="Shadow")
            {
                if(poi)
                {
                    if(!IsAuditedPoi(m))throw new InvalidOperationException("Poiyomi version");
                    SetNumber(m,"_LightingMode",1,true);
                    foreach(string kw in m.shaderKeywords.Where(k=>k.StartsWith("_LIGHTINGMODE_",StringComparison.Ordinal)).ToArray())m.DisableKeyword(kw);
                    m.EnableKeyword("_LIGHTINGMODE_MULTILAYER_MATH");
                }
                else SetNumber(m,"_UseShadow",1,true);
                m.SetColor("_ShadowColor",new Color(.3f,.5f,.8f,1));SetNumber(m,"_ShadowBorder",.42f,false);
            }
        }

        private static void CopyLightingDataCandidate(Material source,Material copy,List<string> notes)
        {
            bool sp=source.shader.name==Poi,dp=copy.shader.name==Poi;
            if(!sp&&!dp)
            {
                foreach(string p in new[]{"_LightMinLimit","_LightMaxLimit","_MonochromeLighting","_AsUnlit"})
                    SetNumber(copy,p,Number(source,p),false);
                notes?.Add("LIGHTING DATA PASS: lil-family min/max/monochrome/unlit");
                return;
            }
            if(!IsAuditedPoi(sp?source:copy)) {notes?.Add("LIGHTING HOLD: Poi version");return;}
            // These sliders have different luminance/lighting-stage implementations.
            // Log values, not a semantic conversion. Never force a brightness cap.
            notes?.Add("LIGHTING SEMANTICS HOLD: source min/max="+
                Number(source,sp?"_LightingMinLightBrightness":"_LightMinLimit")+"/"+
                Number(source,sp?"_LightingCap":"_LightMaxLimit")+
                " target min/max="+Number(copy,dp?"_LightingMinLightBrightness":"_LightMinLimit")+"/"+
                Number(copy,dp?"_LightingCap":"_LightMaxLimit")+
                "; cap enable, monochrome and light equations differ");
        }
        private static void MatcapProbe(Material m)
        {
            bool poi=m.shader.name==Poi;
            m.SetColor(poi?"_MatcapColor":"_MatCapColor",new Color(.3f,.6f,.2f,.75f));
            if(poi)
            {
                if(!IsAuditedPoi(m))throw new InvalidOperationException("Poi version");
                foreach(string p in new[]{"_MatcapReplace","_MatcapMultiply","_MatcapMixed","_MatcapScreen","_MatcapAddToLight","_MatcapEmissionStrength"})SetNumber(m,p,0,false);
                SetNumber(m,"_MatcapAdd",.5f,false);
                SetNumber(m,"_MatcapIntensity",1,false);
                SetNumber(m,"_MatcapEnable",1,true);m.EnableKeyword("POI_MATCAP0");
            }
            else
            {
                SetNumber(m,"_UseMatCap",1,true);
                SetNumber(m,"_MatCapBlendMode",1,true);
                SetNumber(m,"_MatCapBlend",.5f,false);
            }
        }
        private static void DisableProbeFeature(Material m,string feature)
        {
            bool poi=m.shader.name==Poi;
            if(feature=="RGBANormal")SetNumber(m,"_NNPoiRGBANormalEnabled",0,true);
            if(feature=="RGBAEmission")SetNumber(m,"_NNPoiRGBAEmissionEnabled",0,true);
            if(feature=="ExtraEmission3rd")SetNumber(m,"_NNEmission3rdEnabled",0,true);
            if(feature=="ExtraEmission4th")SetNumber(m,"_NNEmission4thEnabled",0,true);
            if(feature=="Pathing")SetNumber(m,"_NNPathEnabled",0,true);
            if(feature=="RGBAPBR")SetNumber(m,"_NNPoiRGBAPBREnabled",0,true);
            if(feature=="RGBATexture")SetNumber(m,"_NNPoiRGBATextureEnabled",0,true);
            if(feature=="RGBAColor")
                foreach(char channel in "RGBA")
                {
                    string p="_NNPoiRGBA"+channel+"Color";
                    var color=m.GetColor(p);color.a=0;m.SetColor(p,color);
                }
            if(feature=="Normal")
            {
                if(poi)m.SetTexture("_BumpMap",null);
                else SetNumber(m,"_UseBumpMap",0,true);
            }
            if(feature=="Emission"||feature=="EmissionHDR")
            {
                SetNumber(m,poi?"_EnableEmission":"_UseEmission",0,true);
                if(poi){SetNumber(m,"_EmissionStrength",0,false);if(Number(m,"_EnableEmission1")==1){SetNumber(m,"_EnableEmission",1,true);m.EnableKeyword("_EMISSION");}else m.DisableKeyword("_EMISSION");}
            }
            if(feature=="Emission2nd")
            {
                SetNumber(m,poi?"_EnableEmission1":"_UseEmission2nd",0,true);
                if(poi){SetNumber(m,"_EmissionStrength1",0,false);if(HasPoiSecondEmissionKeyword(m))m.DisableKeyword(PoiSecondEmissionKeyword);}
            }
            if(feature=="MatCap")
            {
                SetNumber(m,poi?"_MatcapEnable":"_UseMatCap",0,true);
                if(poi)m.DisableKeyword("POI_MATCAP0");
            }
        }
        private static bool FeatureDelta(Material a,Material b,Texture2D onA,Texture2D onB,string feature,Quaternion rot,StringBuilder log)
        {
            Material offA=null,offB=null;Texture2D x=null,y=null;
            try
            {
                offA=new Material(a);offB=new Material(b);
                DisableProbeFeature(offA,feature);DisableProbeFeature(offB,feature);
                x=CaptureMaterial(offA,rot);y=CaptureMaterial(offB,rot);
                var aa=onA.GetPixels();var bb=onB.GetPixels();var xx=x.GetPixels();var yy=y.GetPixels();
                double sum=0,respA=0,respB=0,max=0;int count=0,invalid=0;
                for(int i=0;i<aa.Length;i++)if(Inner(i))
                {
                    if(!Finite(aa[i])||!Finite(bb[i])||!Finite(xx[i])||!Finite(yy[i])||
                       IsCyan(aa[i])||IsCyan(bb[i])||IsCyan(xx[i])||IsCyan(yy[i])){invalid++;continue;}
                    var da=aa[i]-xx[i];var db=bb[i]-yy[i];
                    double err=Delta(da,db);sum+=err;max=Math.Max(max,err);respA+=Delta(aa[i],xx[i]);respB+=Delta(bb[i],yy[i]);count++;
                }
                int n=Math.Max(1,count);
                bool good=count>0&&invalid==0&&respA/n>.002&&respB/n>.002;
                log.AppendLine((good?"FEATURE DELTA MEASURED":"FEATURE DELTA HOLD")+
                    ": "+feature+" / source="+F(respA/n)+" / target="+F(respB/n)+" / signed RGB delta error="+F(sum/n)+" / max="+F(max)+" / invalid="+invalid);
                return good&&max<=.008;
            }
            finally{if(x)DestroyImmediate(x);if(y)DestroyImmediate(y);if(offA)DestroyImmediate(offA);if(offB)DestroyImmediate(offB);}
        }



        // Preserve the shared emission gate while isolating each slot by its strength.
        // Compare all four states before inferring a transfer equation.
        private static void PoiyomiEmissionIsolation(StringBuilder log)
        {
            Material m=null;
            var images=new Texture2D[4];
            try
            {
                m=new Material(Resolve(Poi));
                if(!IsAuditedPoi(m)){log.AppendLine("POI ISOLATION HOLD: unaudited version");return;}
                SetProbeFeature(m,"Shadow",null);
                SetProbeFeature(m,"Emission",null);
                m.SetColor("_EmissionColor1",new Color(.4f,.2f,.1f,.8f));
                SetNumber(m,"_EnableEmission",1,true);
                SetNumber(m,"_EnableEmission1",1,true);
                m.EnableKeyword("_EMISSION");
                var rot=Quaternion.Euler(35,-35,0);
                log.AppendLine("POI SECOND KEYWORD DECLARED: "+HasPoiSecondEmissionKeyword(m));
                for(int white=0;white<3;white++)
                {
                    if(white==2)EnablePoiSecondEmission(m);
                    else if(HasPoiSecondEmissionKeyword(m))m.DisableKeyword(PoiSecondEmissionKeyword);
                    if(white==1)
                        foreach(string p in new[]{"_EmissionMap","_EmissionMap1","_EmissionMask","_EmissionMask1"})
                            if(m.HasProperty(p))m.SetTexture(p,Texture2D.whiteTexture);
                    for(int state=0;state<4;state++)
                    {
                        SetNumber(m,"_EmissionStrength",(state&1)!=0?.65f:0,false);
                        SetNumber(m,"_EmissionStrength1",(state&2)!=0?1.8f:0,false);
                        images[state]=CaptureMaterial(m,rot);
                    }
                    var a=images[0].GetPixels();var b=images[1].GetPixels();
                    var c=images[2].GetPixels();var d=images[3].GetPixels();
                    double first=0,second=0,firstBoth=0,secondBoth=0,interaction=0;
                    int n=0,invalid=0;
                    for(int i=0;i<a.Length;i++)if(Inner(i))
                    {
                        if(!Finite(a[i])||!Finite(b[i])||!Finite(c[i])||!Finite(d[i])||
                           IsCyan(a[i])||IsCyan(b[i])||IsCyan(c[i])||IsCyan(d[i])){invalid++;continue;}
                        first+=Delta(b[i],a[i]);second+=Delta(c[i],a[i]);
                        firstBoth+=Delta(d[i],c[i]);secondBoth+=Delta(d[i],b[i]);
                        interaction+=Delta(d[i]-b[i],c[i]-a[i]);n++;
                    }
                    int denom=Math.Max(1,n);
                    log.AppendLine("POI ISOLATION "+(white==0?"default textures / second keyword OFF":white==1?"explicit white textures / second keyword OFF":"explicit white textures / second keyword ON")+
                        " / first alone="+F(first/denom)+" / second alone="+F(second/denom)+
                        " / first with second="+F(firstBoth/denom)+" / second with first="+F(secondBoth/denom)+
                        " / additive interaction="+F(interaction/denom)+" / invalid="+invalid+" / pixels="+n);
                    log.AppendLine("POI GATES / first="+Number(m,"_EnableEmission")+" / second="+Number(m,"_EnableEmission1")+
                        " / keywords="+string.Join(",",m.shaderKeywords));
                    for(int k=0;k<4;k++){DestroyImmediate(images[k]);images[k]=null;}
                }
            }
            catch(Exception e){log.AppendLine("POI ISOLATION HOLD: "+e.Message);}
            finally{foreach(var t in images)if(t)DestroyImmediate(t);if(m)DestroyImmediate(m);}
        }

        private static bool DualPixelParity(Texture2D a,Texture2D b)
        {
            var x=a.GetPixels();var y=b.GetPixels();int count=0;
            if(x.Length!=y.Length)return false;
            for(int i=0;i<x.Length;i++)if(Inner(i))
            {
                if(!Finite(x[i])||!Finite(y[i])||IsCyan(x[i])||IsCyan(y[i])||Delta(x[i],y[i])>.008f)return false;
                count++;
            }
            return count>0;
        }

        // Residual decomposition is diagnostic only: operate on transient material copies.
        // No lighting transfer formula is assumed or applied to converted materials.
        private static void MeasureDualResidual(Material a,Material b,Texture2D fullA,Texture2D fullB,Quaternion rot,StringBuilder log,bool extended)
        {
            Material ma=null,mb=null;
            Texture2D x=null,y=null;
            try
            {
                ma=new Material(a);mb=new Material(b);
                foreach(var m in new[]{ma,mb})
                {
                    DisableProbeFeature(m,"Emission2nd");
                    DisableProbeFeature(m,"Emission");
                }
                x=CaptureMaterial(ma,rot);y=CaptureMaterial(mb,rot);
                var aa=x.GetPixels();var bb=y.GetPixels();
                var fa=fullA.GetPixels();var fb=fullB.GetPixels();
                double mean=0,max=0,drift=0,driftMax=0;
                int n=0,invalid=0;
                for(int i=0;i<aa.Length;i++)if(Inner(i))
                {
                    if(!Finite(aa[i])||!Finite(bb[i])||!Finite(fa[i])||!Finite(fb[i])||
                        IsCyan(aa[i])||IsCyan(bb[i])||IsCyan(fa[i])||IsCyan(fb[i])){invalid++;continue;}
                    double d=Delta(aa[i],bb[i]);
                    double e=Delta(fa[i]-fb[i],aa[i]-bb[i]);
                    mean+=d;max=Math.Max(max,d);drift+=e;driftMax=Math.Max(driftMax,e);n++;
                }
                log.AppendLine("BASE RESIDUAL (both emissions OFF): mean="+F(mean/Math.Max(1,n))+
                    " / max="+F(max)+" / full-minus-base signed residual mean="+F(drift/Math.Max(1,n))+
                    " / max="+F(driftMax)+" / invalid="+invalid+" / pixels="+n);
                DestroyImmediate(x);x=null;DestroyImmediate(y);y=null;
                if(!extended)return;
                ProbeLightPasses(ma,mb,rot,log);
                // Sweep minimum light with both emission layers disabled; do not force lighting caps.
                foreach(float min in new[]{0f,.05f,.2f})
                {
                    foreach(var m in new[]{ma,mb})
                        SetNumber(m,m.shader.name==Poi?"_LightingMinLightBrightness":"_LightMinLimit",min,false);
                    x=CaptureMaterial(ma,rot);y=CaptureMaterial(mb,rot);
                    LogLightingResidual(x,y,"MATCHED MIN LIGHT "+F(min),log);
                    DestroyImmediate(x);x=null;DestroyImmediate(y);y=null;
                }
                // Neutralize the color of the three shadow layers for a second, independent probe.
                foreach(var m in new[]{ma,mb})
                {
                    SetNumber(m,m.shader.name==Poi?"_LightingMinLightBrightness":"_LightMinLimit",0,false);
                    foreach(string p in new[]{"_ShadowColor","_Shadow2ndColor","_Shadow3rdColor"})
                    {
                        if(!m.HasProperty(p))throw new InvalidOperationException("Missing "+p);
                        var col=m.GetColor(p);m.SetColor(p,new Color(1,1,1,col.a));
                    }
                }
                x=CaptureMaterial(ma,rot);y=CaptureMaterial(mb,rot);
                LogLightingResidual(x,y,"MATCHED MIN 0 + NEUTRAL SHADOW RGB",log);
            }
            catch(Exception e){log.AppendLine("BASE RESIDUAL HOLD: "+e.Message);}
            finally{if(x)DestroyImmediate(x);if(y)DestroyImmediate(y);if(ma)DestroyImmediate(ma);if(mb)DestroyImmediate(mb);}
        }

        // Test the native light-color mode independently of the multilayer shadow mode.
        // Only scratch materials are altered; no conversion rule is promoted by this probe.
        private static void ProbeLightPasses(Material a,Material b,Quaternion rot,StringBuilder log)
        {
            Material ma=null,mb=null;
            try
            {
                ma=new Material(a);mb=new Material(b);
                var poi=ma.shader.name==Poi?ma:mb;
                if(!IsAuditedPoi(poi))throw new InvalidOperationException("Poiyomi version");
                foreach(string p in new[]{"_LightingColorMode","_LightingAdditiveEnable","_DisableDirectionalInAdd","_LightingCapEnabled","_LightingCap","_LightingAdditiveLimited","_LightingAdditiveLimit"})
                    if(poi.HasProperty(p))log.AppendLine("POI LIGHT SETTING "+p+"="+F(Number(poi,p)));
                float oldMode=Number(poi,"_LightingColorMode");
                foreach(var state in new[]{new[]{0f,0f},new[]{.8f,0f},new[]{0f,.05f},new[]{.8f,.05f},new[]{.8f,.2f},new[]{1.6f,0f}})
                    ProbeLightPair(ma,mb,rot,state[0],state[1],"native mode "+F(oldMode),log);
                SetNumber(poi,"_LightingColorMode",3,true);
                foreach(var state in new[]{new[]{.8f,0f},new[]{.8f,.05f},new[]{.8f,.2f},new[]{1.6f,0f}})
                {
                    ProbeLightPair(ma,mb,rot,state[0],state[1],"OpenLit color mode candidate",log);
                    ProbeLightPair(ma,mb,Quaternion.Euler(65,70,0),state[0],state[1],"OpenLit alternate direction",log);
                }
                ProbeLowLightAndDirection(ma,mb,rot,log);
                SetNumber(poi,"_LightingColorMode",oldMode,true);
                if(poi.HasProperty("_LightingAdditiveEnable"))
                {
                    SetNumber(poi,"_LightingAdditiveEnable",0,true);
                    ProbeLightPair(ma,mb,rot,.8f,.05f,"Poiyomi additive disabled (diagnostic only)",log);
                }
            }
            catch(Exception e){log.AppendLine("LIGHT PASS PROBE HOLD: "+e.Message);}
            finally{if(ma)DestroyImmediate(ma);if(mb)DestroyImmediate(mb);}
        }

        // Compare shadow operators without modifying the conversion or the original fixture.
        private static void ProbeOpenLitShadow(Material a,Material b,Quaternion rot,StringBuilder log)
        {
            Material ma=null,mb=null;
            try
            {
                ma=new Material(a);mb=new Material(b);
                var poi=ma.shader.name==Poi?ma:mb;
                foreach(var m in new[]{ma,mb})
                {
                    foreach(string p in new[]{"_ShadowStrength","_ShadowMainStrength","_ShadowEnvStrength","_ShadowBorderRange","_ShadowBorder","_ShadowBlur","_Shadow2ndBorder","_Shadow2ndBlur","_Shadow3rdBorder","_Shadow3rdBlur","_LightingMulitlayerNonLinear","_LightingIgnoreAmbientColor","_LightingMapMode"})
                        if(m.HasProperty(p))log.AppendLine("SHADOW SETTING "+m.shader.name+" "+p+"="+F(Number(m,p)));
                    if(m.HasProperty("_ShadowBorderColor"))log.AppendLine("SHADOW SETTING "+m.shader.name+" border color="+m.GetColor("_ShadowBorderColor"));
                }
                SetNumber(poi,"_LightingColorMode",3,true);
                // Preserve the original source/target shadow configuration for each independent probe.
                foreach(string test in new[]{"matched minimum","border effect off","linear edge","nonlinear edge","shadow strength zero","first layer only","neutral shadow RGB"})
                {
                    Material x=null,y=null;
                    try
                    {
                        x=new Material(ma);y=new Material(mb);
                        var p=x.shader.name==Poi?x:y;
                        var l=x.shader.name==Poi?y:x;
                        SetNumber(p,"_LightingMinLightBrightness",Number(l,"_LightMinLimit"),false);
                        if(test=="border effect off")
                        {
                            foreach(var m in new[]{x,y})
                            {
                                SetNumber(m,"_ShadowBorderRange",0,false);
                                var col=m.GetColor("_ShadowBorderColor");m.SetColor("_ShadowBorderColor",new Color(col.r,col.g,col.b,0));
                            }
                        }
                        if(test=="linear edge"||test=="nonlinear edge")
                            SetNumber(p,"_LightingMulitlayerNonLinear",test=="nonlinear edge"?1:0,true);
                        if(test=="shadow strength zero")
                            foreach(var m in new[]{x,y})SetNumber(m,"_ShadowStrength",0,false);
                        if(test=="first layer only"||test=="neutral shadow RGB")
                            foreach(var m in new[]{x,y})
                            {
                                foreach(string prop in new[]{"_ShadowColor","_Shadow2ndColor","_Shadow3rdColor"})
                                {
                                    var col=m.GetColor(prop);
                                    if(test=="first layer only"&&prop!="_ShadowColor")m.SetColor(prop,new Color(col.r,col.g,col.b,0));
                                    if(test=="neutral shadow RGB")m.SetColor(prop,new Color(1,1,1,col.a));
                                }
                            }
                        foreach(float intensity in new[]{.2f,.8f,1.6f})
                            ProbeLightPair(x,y,rot,intensity,0,"OpenLit shadow "+test,log);
                        ProbeLightPair(x,y,Quaternion.Euler(65,70,0),.8f,0,"OpenLit shadow alternate "+test,log);
                        if(test=="matched minimum")ProbeLightPair(x,y,rot,0,0,"OpenLit shadow darkness",log);
                    }
                    catch(Exception e){log.AppendLine("OPENLIT SHADOW HOLD "+test+": "+e.Message);}
                    finally{if(x)DestroyImmediate(x);if(y)DestroyImmediate(y);}
                }
            }
            catch(Exception e){log.AppendLine("OPENLIT SHADOW HOLD: "+e.Message);}
            finally{if(ma)DestroyImmediate(ma);if(mb)DestroyImmediate(mb);}
        }

        // OpenLit light direction is a separate setting from OpenLit light color.
        // Separate the low-light baseline from the shadow edge before proposing a conversion.
        private static void ProbeLowLightAndDirection(Material a,Material b,Quaternion rot,StringBuilder log)
        {
            Material ma=null,mb=null;
            try
            {
                ma=new Material(a);mb=new Material(b);
                var p=ma.shader.name==Poi?ma:mb;
                var l=ma.shader.name==Poi?mb:ma;
                foreach(var m in new[]{ma,mb})
                {
                    foreach(string prop in new[]{"_LightingDirectionMode","_LightingColorMode","_LightingMinLightBrightness","_LightingCapEnabled","_LightingCap","_LightingCapLuminance","_LightingForceColorEnabled","_LightMinLimit","_LightMaxLimit","_AsUnlit","_MonochromeLighting","_ShadowStrength"})
                        if(m.HasProperty(prop))log.AppendLine("LOW LIGHT SETTING "+m.shader.name+" "+prop+"="+F(Number(m,prop)));
                }
                SetNumber(p,"_LightingColorMode",3,true);
                SetNumber(p,"_LightingMinLightBrightness",Number(l,"_LightMinLimit"),false);
                SetNumber(p,"_LightingMulitlayerNonLinear",0,true);
                foreach(int direction in new[]{0,4})
                {
                    SetNumber(p,"_LightingDirectionMode",direction,true);
                    foreach(float strength in new[]{0f,1f})
                    {
                        SetNumber(p,"_ShadowStrength",strength,false);SetNumber(l,"_ShadowStrength",strength,false);
                        foreach(float intensity in new[]{0f,.05f,.2f,.4f,.8f,1.6f})
                            ProbeLightPair(ma,mb,rot,intensity,0,"OpenLit direction "+direction+" shadow "+F(strength),log);
                        if(strength==1)ProbeLightPair(ma,mb,Quaternion.Euler(65,70,0),.8f,0,"OpenLit alternate direction "+direction,log);
                    }
                }
                SetNumber(p,"_ShadowStrength",0,false);SetNumber(l,"_ShadowStrength",0,false);
                foreach(float min in new[]{0f,.05f,.2f})
                {
                    SetNumber(p,"_LightingMinLightBrightness",min,false);SetNumber(l,"_LightMinLimit",min,false);
                    foreach(float intensity in new[]{0f,.05f,.2f,.8f})
                        ProbeLightPair(ma,mb,rot,intensity,0,"OpenLit no shadow matched min "+F(min),log);
                }
            }
            catch(Exception e){log.AppendLine("LOW LIGHT HOLD: "+e.Message);}
            finally{if(ma)DestroyImmediate(ma);if(mb)DestroyImmediate(mb);}
        }

        private static void ProbeLightPair(Material a,Material b,Quaternion rot,float main,float fill,string label,StringBuilder log)
        {
            Texture2D x=null,y=null;
            try
            {
                x=CaptureMaterial(a,rot,main,fill);y=CaptureMaterial(b,rot,main,fill);
                LogLightingResidual(x,y,label+" / main="+F(main)+" / fill="+F(fill),log);
            }
            finally{if(x)DestroyImmediate(x);if(y)DestroyImmediate(y);}
        }

        private static void LogLightingResidual(Texture2D a,Texture2D b,string label,StringBuilder log)
        {
            var aa=a.GetPixels();var bb=b.GetPixels();
            double sum=0,max=0,ar=0,ag=0,ab=0,br=0,bg=0,bbv=0;int n=0,invalid=0;
            for(int i=0;i<aa.Length;i++)if(Inner(i))
            {
                if(!Finite(aa[i])||!Finite(bb[i])||IsCyan(aa[i])||IsCyan(bb[i])){invalid++;continue;}
                double d=Delta(aa[i],bb[i]);sum+=d;max=Math.Max(max,d);n++;
                ar+=aa[i].r;ag+=aa[i].g;ab+=aa[i].b;br+=bb[i].r;bg+=bb[i].g;bbv+=bb[i].b;
            }
            int den=Math.Max(1,n);
            log.AppendLine("LIGHTING PROBE "+label+" / mean="+F(sum/den)+
                " / max="+F(max)+" / invalid="+invalid+" / pixels="+n+
                " / A RGB="+F(ar/den)+","+F(ag/den)+","+F(ab/den)+
                " / B RGB="+F(br/den)+","+F(bg/den)+","+F(bbv/den));
        }

        private void DualEmissionFixture()
        {
            var log=new StringBuilder("NN Cross Converter / alpha.95 / dual additive emission fixture\n");
            string folder=null;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("Built-in GPU required");
                folder=NewFolder("DualEmissionFixture");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                PoiyomiEmissionIsolation(log);
                int completed=0,valid=0,parity=0,emissionParity=0;
                for(int i=0;i<Shaders.Length;i++)for(int j=0;j<Shaders.Length;j++)
                {
                    if(i==j)continue;
                    Material a=null,b=null;Texture2D x=null,y=null,z=null;
                    try
                    {
                        a=new Material(Resolve(Shaders[i]));
                        SetProbeFeature(a,"Shadow",null);SetProbeFeature(a,"Emission",null);
                        bool poi=Shaders[i]==Poi;
                        if(poi)
                        {
                            a.SetColor("_EmissionColor1",new Color(.4f,.2f,.1f,.8f));
                            SetNumber(a,"_EmissionStrength1",1.8f,false);EnablePoiSecondEmission(a);
                        }
                        else
                        {
                            a.SetColor("_Emission2ndColor",Shaders[i]==NN?new Color(.4f,.2f,.1f,.8f):new Color(.72f,.36f,.18f,.8f));
                            SetNumber(a,"_UseEmission2nd",1,true);SetNumber(a,"_Emission2ndBlendMode",1,true);
                            SetNumber(a,"_Emission2ndBlend",Shaders[i]==NN?.6f:1f,false);
                            if(Shaders[i]==NN){SetNumber(a,"_NNEmissionGain",2.5f,false);SetNumber(a,"_NNEmission2ndGain",3f,false);}
                        }
                        var notes=new List<string>();b=ConvertBase(a,Resolve(Shaders[j]),notes,true);
                        log.AppendLine(Shaders[i]+" -> "+Shaders[j]+" / "+string.Join(" | ",notes));
                        var rot=Quaternion.Euler(35,-35,0);
                        x=CaptureMaterial(a,rot);y=CaptureMaterial(a,rot);z=CaptureMaterial(b,rot);
                        bool usable=CompareCapture(x,y,z,folder+"/"+i+"_to_"+j+".png",log);
                        if(usable)valid++;
                        bool first=FeatureDelta(a,b,x,z,"Emission",rot,log);
                        bool second=FeatureDelta(a,b,x,z,"Emission2nd",rot,log);
                        bool emissionMatch=usable&&first&&second;
                        if(emissionMatch)emissionParity++;
                        log.AppendLine("DUAL EMISSION DELTA PARITY: "+(emissionMatch?"PASS":"HOLD"));
                        bool match=emissionMatch&&DualPixelParity(x,z);
                        if(match)parity++;
                        if(Shaders[i]==Poi||Shaders[j]==Poi)MeasureDualResidual(a,b,x,z,rot,log,Shaders[i]==Lil&&Shaders[j]==Poi);
                        log.AppendLine("DUAL PIXEL PARITY: "+(match?"PASS":"HOLD"));
                        completed++;
                    }
                    catch(Exception e){log.AppendLine("HOLD "+i+" -> "+j+" / "+e.Message);}
                    finally{if(x)DestroyImmediate(x);if(y)DestroyImmediate(y);if(z)DestroyImmediate(z);if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);}
                }
                log.AppendLine("Completed: "+completed+"/6 / usable: "+valid+" / emission parity: "+emissionParity+"/6 / full pixel parity: "+parity+"/6; white-mask additive subset only.");
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally{if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}}
            Finish(log);
        }

        private static Texture2D MakeMaskFixture(Color[] values)
        {
            var tex=new Texture2D(2,2,TextureFormat.RGBAFloat,false,true);
            tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
            tex.SetPixels(values);tex.Apply(false,false);
            return tex;
        }

        private static bool SpatialMaskResponse(Material source,Texture2D on,string feature,Quaternion rot,StringBuilder log)
        {
            Material off=null;Texture2D image=null;
            try
            {
                off=new Material(source);DisableProbeFeature(off,feature);
                image=CaptureMaterial(off,rot);
                var a=on.GetPixels();var b=image.GetPixels();
                float min=float.MaxValue,max=float.MinValue;int count=0,invalid=0;
                for(int i=0;i<a.Length;i++)if(Inner(i))
                {
                    if(!Finite(a[i])||!Finite(b[i])||IsCyan(a[i])||IsCyan(b[i])){invalid++;continue;}
                    float d=Delta(a[i],b[i]);min=Mathf.Min(min,d);max=Mathf.Max(max,d);count++;
                }
                bool ok=count>0&&invalid==0&&max-min>.01f;
                log.AppendLine("SPATIAL RESPONSE "+(ok?"PASS":"HOLD")+" / min="+F(min)+" / max="+F(max)+" / spread="+F(max-min)+" / invalid="+invalid);
                return ok;
            }
            finally{if(image)DestroyImmediate(image);if(off)DestroyImmediate(off);}
        }

        private static float GlobalEmissionReference(float local,float global,int blend)
        {
            switch(blend)
            {
                case 0:return global;
                case 1:return Mathf.Clamp01(local-global);
                case 2:return local*global;
                case 3:return global>.00001f?Mathf.Clamp01(local/global):local;
                case 4:return Mathf.Min(local,global);
                case 5:return Mathf.Max(local,global);
                case 6:return (local+global)*.5f;
                case 7:return Mathf.Clamp01(local+global);
                default:return local;
            }
        }

        // Independent single-layer captures reset the fragment cache for each render.
        // For additive emissions, both-on RGB must equal first-only + second-only - both-off.
        private static bool SharedEmissionComposition(Material source,Texture2D both,Quaternion rot,StringBuilder log,string firstFeature="Emission",string secondFeature="Emission2nd")
        {
            Material first=null,second=null,off=null;
            Texture2D firstImage=null,secondImage=null,baseImage=null;
            try
            {
                first=new Material(source);second=new Material(source);off=new Material(source);
                DisableProbeFeature(first,secondFeature);DisableProbeFeature(second,firstFeature);
                DisableProbeFeature(off,secondFeature);DisableProbeFeature(off,firstFeature);
                firstImage=CaptureMaterial(first,rot);secondImage=CaptureMaterial(second,rot);baseImage=CaptureMaterial(off,rot);
                var full=both.GetPixels();var f=firstImage.GetPixels();var s=secondImage.GetPixels();var baseline=baseImage.GetPixels();
                double max=0,sum=0,firstResponse=0,secondResponse=0;int valid=0,invalid=0;
                for(int i=0;i<full.Length;i++)if(Inner(i))
                {
                    if(!Finite(full[i])||!Finite(f[i])||!Finite(s[i])||!Finite(baseline[i])||
                        IsCyan(full[i])||IsCyan(f[i])||IsCyan(s[i])||IsCyan(baseline[i])){invalid++;continue;}
                    float error=Delta(full[i],f[i]+s[i]-baseline[i]);
                    max=Math.Max(max,error);sum+=error;
                    firstResponse+=Delta(f[i],baseline[i]);secondResponse+=Delta(s[i],baseline[i]);valid++;
                }
                int n=Math.Max(1,valid);
                bool ok=valid>0&&invalid==0&&max<=.008&&firstResponse/n>.002&&secondResponse/n>.002;
                log.AppendLine("SHARED CACHE COMPOSITION "+(ok?"PASS":"HOLD")+" / mean="+F(sum/n)+" / max="+F(max)+
                    " / first response="+F(firstResponse/n)+" / second response="+F(secondResponse/n)+" / invalid="+invalid);
                return ok;
            }
            finally
            {
                if(firstImage)DestroyImmediate(firstImage);if(secondImage)DestroyImmediate(secondImage);if(baseImage)DestroyImmediate(baseImage);
                if(first)DestroyImmediate(first);if(second)DestroyImmediate(second);if(off)DestroyImmediate(off);
            }
        }

        private void RGBANormalEmissionFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / RGBA normal and emission cache fixture\n");
            string folder=null;int passed=0;
            Texture2D mask=null,normal=null;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("RGBANormalEmissionFixture");
                normal=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                // Strong oblique normal, alpha=1 also preserves X on RG/AG unpack paths.
                var tilt=new Color(.85f,.15f,.57f,1f);
                normal.SetPixels(new[]{tilt,tilt,tilt,tilt});
                normal.Apply(false,false);
                foreach(bool extended in new[]{false,true})
                foreach(bool spatial in new[]{false,true})
                {
                    Material source=null,reference=null;Texture2D full=null,repeat=null,referenceImage=null;
                    try
                    {
                        var value=new Color(.75f,.4f,.6f,.8f);
                        mask=MakeMaskFixture(spatial?new[]{new Color(.1f,.2f,.7f,.8f),new Color(.8f,.4f,.3f,.2f),
                            new Color(.3f,.8f,.1f,.6f),new Color(.6f,.1f,.8f,.4f)}:new[]{value,value,value,value});
                        source=new Material(Resolve(NN));
                        SetProbeFeature(source,"Shadow",null);
                        // Increase fixture contrast rather than relax the response threshold.
                        source.SetColor("_Color",new Color(.65f,.72f,.8f,1));
                        source.SetColor("_ShadowColor",new Color(.08f,.12f,.18f,1));
                        SetNumber(source,"_ShadowStrength",1f,false);
                        SetNumber(source,"_ShadowNormalStrength",1f,false);
                        SetNumber(source,"_ShadowBorder",.5f,false);
                        SetNumber(source,"_ShadowBlur",.18f,false);
                        SetNumber(source,"_ShadowBorderRange",0f,false);
                        SetNumber(source,"_NNPoiRGBAEnabled",1,true);
                        SetNumber(source,"_NNPoiRGBANormalEnabled",1,true);
                        SetNumber(source,"_NNPoiRGBAEmissionEnabled",1,true);
                        source.SetTexture("_NNPoiRGBAMask",mask);
                        source.SetTexture("_NNPoiRGBARNormalMap",normal);
                        SetNumber(source,"_NNPoiRGBARNormalStrength",2f,false);
                        source.SetColor("_NNPoiRGBAREmissionColor",new Color(.4f,.2f,.1f,1));
                        source.SetColor("_NNPoiRGBAGEmissionColor",new Color(.1f,.3f,.5f,1));
                        source.SetColor("_NNPoiRGBABEmissionColor",new Color(.3f,.1f,.2f,1));
                        source.SetColor("_NNPoiRGBAAEmissionColor",new Color(.15f,.25f,.1f,1));
                        foreach(char channel in "RGBA")SetNumber(source,"_NNPoiRGBA"+channel+"EmissionStrength",.5f,false);
                        if(extended)
                        {
                            source.SetColor("_NNPoiRGBARColor",new Color(.8f,.25f,.15f,.8f));
                            source.SetColor("_NNPoiRGBAGColor",new Color(.2f,.75f,.35f,.6f));
                            SetNumber(source,"_NNPoiRGBARBlend",0,true);
                            SetNumber(source,"_NNPoiRGBAGBlend",2,true);
                            SetNumber(source,"_NNPoiRGBATextureEnabled",1,true);
                            source.SetTexture("_NNPoiRGBARAlbedoTex",mask);
                            SetNumber(source,"_NNPoiRGBARTextureWeight",.8f,false);
                            SetNumber(source,"_UseReflection",1,true);
                            SetNumber(source,"_ApplySpecular",1,true);
                            SetNumber(source,"_Smoothness",.25f,false);
                            // _Metallic has ShaderLab [Gamma]. A non-endpoint can fail exact readback
                            // on some Unity/color-space paths. Use the exact neutral endpoint and retain
                            // nonzero RGBA metallic/smoothness overrides to exercise the PBR response.
                            SetNumber(source,"_Metallic",0f,false);
                            log.AppendLine("PBR FIXTURE: base metallic="+F(Number(source,"_Metallic"))+" / Gamma-tagged neutral endpoint / RGBA metallic=.85");
                            SetNumber(source,"_NNPoiRGBAPBREnabled",1,true);
                            SetNumber(source,"_NNPoiRGBARMetallic",.85f,false);
                            SetNumber(source,"_NNPoiRGBARMetallicWeight",1f,false);
                            SetNumber(source,"_NNPoiRGBARSmoothness",.85f,false);
                            SetNumber(source,"_NNPoiRGBARSmoothnessWeight",1f,false);
                        }
                        var rot=Quaternion.Euler(35,-35,0);
                        if(Number(source,"_NNRGBAForceSeparateMask")!=0)throw new InvalidOperationException("Unexpected cache bypass default");
                        reference=new Material(source);
                        SetNumber(reference,"_NNRGBAForceSeparateMask",1,true);
                        full=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);referenceImage=CaptureMaterial(reference,rot);
                        log.AppendLine("RGBA CACHE "+(extended?"color/texture/normal/PBR/emission":"normal/emission")+" / "+(spatial?"spatial":"uniform")+" / stronger normal fixture, R strength="+Number(source,"_NNPoiRGBARNormalStrength")+" / shadow normal strength="+Number(source,"_ShadowNormalStrength")+" / response threshold unchanged >.002");
                        log.AppendLine("DIRECT PARITY: cache enabled vs forced separate sampling");
                        bool usable=CompareCapture(full,repeat,referenceImage,folder+"/"+extended+"_"+spatial+".png",log);
                        bool equal=DualPixelParity(full,referenceImage);
                        bool normalResponse=FeatureDelta(source,reference,full,referenceImage,"RGBANormal",rot,log);
                        bool emissionResponse=FeatureDelta(source,reference,full,referenceImage,"RGBAEmission",rot,log);
                        bool response=!spatial||SpatialMaskResponse(source,full,"RGBAEmission",rot,log);
                        bool colorResponse=!extended||FeatureDelta(source,reference,full,referenceImage,"RGBAColor",rot,log);
                        bool textureResponse=!extended||FeatureDelta(source,reference,full,referenceImage,"RGBATexture",rot,log);
                        bool pbrResponse=!extended||FeatureDelta(source,reference,full,referenceImage,"RGBAPBR",rot,log);
                        bool ok=usable&&equal&&normalResponse&&emissionResponse&&response&&colorResponse&&textureResponse&&pbrResponse;
                        log.AppendLine("RGBA CACHE "+(ok?"PASS":"HOLD"));if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("RGBA CACHE HOLD: "+e.Message);}
                    finally
                    {
                        if(full)DestroyImmediate(full);if(repeat)DestroyImmediate(repeat);if(referenceImage)DestroyImmediate(referenceImage);
                        if(reference)DestroyImmediate(reference);if(source)DestroyImmediate(source);if(mask)DestroyImmediate(mask);mask=null;
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(normal)DestroyImmediate(normal);
                log.AppendLine("RGBA CACHE PASS "+passed+"/4 / opaque native, direct shared vs separate sampling, color/texture/normal/PBR/emission response checks; no GPU timing.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        // Actual production array builder: RGBA32 linear, distinct spatial patterns and ST per slot.
        private void GlobalEmissionArrayFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / global emission array fixture\n");
            string folder=null;
            var masks=new Texture2D[4];
            Texture2DArray array=null;
            Material source=null;
            int passed=0,attempted=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("GlobalEmissionArrayFixture");
                source=new Material(Resolve(NN));
                SetProbeFeature(source,"Shadow",null);
                source.SetTexture("_MainTex",Texture2D.whiteTexture);
                for(int i=0;i<4;i++)
                {
                    var tex=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                    masks[i]=tex;
                    tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Repeat;
                    var pixels=new Color32[16];
                    for(int y=0;y<4;y++)for(int x=0;x<4;x++)
                    {
                        pixels[y*4+x]=new Color32((byte)(28+24*x+9*y+11*i),
                            (byte)(36+11*x+29*y+13*i),(byte)(42+23*(3-x)+13*y+17*i),
                            (byte)(55+10*x+27*(3-y)+19*i));
                    }
                    tex.SetPixels32(pixels);tex.Apply(false,false);
                    string p="_NNGlobalMask"+i;
                    source.SetTexture(p,tex);
                    source.SetTextureScale(p,new Vector2(1f+.12f*i,1f-.08f*i));
                    source.SetTextureOffset(p,new Vector2(.07f*i,.05f*i));
                }
                foreach(string slot in new[]{"","2nd"})
                {
                    string p="_Emission"+slot,n="_NNEmission"+slot;
                    SetNumber(source,"_UseEmission"+slot,1,true);
                    SetNumber(source,p+"BlendMode",1,true);
                    SetNumber(source,p+"Blend",slot==""?.7f:.6f,false);
                    SetNumber(source,n+"Gain",slot==""?2f:3f,false);
                    source.SetColor(p+"Color",slot==""?new Color(.25f,.45f,.75f,.8f):new Color(.7f,.2f,.3f,.7f));
                    source.SetTexture(p+"Map",Texture2D.whiteTexture);
                    source.SetTexture(p+"BlendMask",Texture2D.whiteTexture);
                    SetNumber(source,n+"MaskChannel",1,true);
                }
                SetNumber(source,"_NNGlobalMaskEnabled",1,true);
                array=NNGlobalMaskArrayBuilder.BuildArray(source);
                var rot=Quaternion.Euler(35,-35,0);
                // Two simultaneous layers with all 16 selector values; last four use independent slot remapping.
                var pairs=Enumerable.Range(0,8).Select(i=>new[]{i*2+1,i*2+2}).Concat(
                    new[]{new[]{1,11},new[]{8,3},new[]{4,14}}).ToArray();
                for(int pair=0;pair<pairs.Length;pair++)
                {
                    attempted++;
                    Material native=null,packed=null;
                    Texture2D a=null,repeat=null,b=null;
                    try
                    {
                        int first=pairs[pair][0],second=pairs[pair][1];
                        SetNumber(source,"_NNGlobalMaskEmissionChannel",first,true);
                        SetNumber(source,"_NNGlobalMaskEmission2ndChannel",second,true);
                        // Replace and multiply with local white preserve the spatial mask exactly.
                        SetNumber(source,"_NNGlobalMaskEmissionBlend",0,true);
                        SetNumber(source,"_NNGlobalMaskEmission2ndBlend",2,true);
                        packed=NNGlobalMaskArrayBuilder.BuildMaterial(source,array);
                        native=new Material(source);
                        if(first>12||second>12)
                        {
                            // Slot 3 is unused by the non-slot-4 selector in these test pairs.
                            if((first>=9&&first<=12)||(second>=9&&second<=12))
                                throw new InvalidOperationException("Reference remap collision");
                            CopyTextureData(source,native,"_NNGlobalMask3","_NNGlobalMask2");
                            if(first>12)SetNumber(native,"_NNGlobalMaskEmissionChannel",first-4,true);
                            if(second>12)SetNumber(native,"_NNGlobalMaskEmission2ndChannel",second-4,true);
                        }
                        if(Number(packed,"_NNGlobalMaskEmissionChannel")!=first||Number(packed,"_NNGlobalMaskEmission2ndChannel")!=second||
                           Number(packed,"_NNGlobalMaskEmissionBlend")!=0||Number(packed,"_NNGlobalMaskEmission2ndBlend")!=2||
                           packed.GetTexture(NNGlobalMaskArrayBuilder.ArrayProperty)!=array)
                            throw new InvalidOperationException("Array selector/texture readback mismatch");
                        a=CaptureMaterial(packed,rot);repeat=CaptureMaterial(packed,rot);b=CaptureMaterial(native,rot);
                        log.AppendLine("ARRAY SELECTORS "+first+","+second+" / native slot remap="+(first>12||second>12));
                        bool usable=CompareCapture(a,repeat,b,folder+"/Array"+pair+".png",log);
                        bool firstOk=FeatureDelta(packed,native,a,b,"Emission",rot,log);
                        bool secondOk=FeatureDelta(packed,native,a,b,"Emission2nd",rot,log);
                        bool firstSpatial=SpatialMaskResponse(packed,a,"Emission",rot,log);
                        bool secondSpatial=SpatialMaskResponse(packed,a,"Emission2nd",rot,log);
                        bool arrayComposition=SharedEmissionComposition(packed,a,rot,log);
                        bool nativeComposition=SharedEmissionComposition(native,b,rot,log);
                        bool ok=usable&&firstOk&&secondOk&&firstSpatial&&secondSpatial&&arrayComposition&&nativeComposition&&DualPixelParity(a,b);
                        log.AppendLine("ARRAY PAIR "+(ok?"PASS":"HOLD"));if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("ARRAY HOLD: "+e.Message);}
                    finally
                    {
                        if(a)DestroyImmediate(a);if(repeat)DestroyImmediate(repeat);if(b)DestroyImmediate(b);
                        if(native)DestroyImmediate(native);if(packed)DestroyImmediate(packed);
                    }
                }
                // Native slot 4 fallback must be equivalent to selector off.
                Material off=null;Texture2D fallbackImage=null,offImage=null,fallbackRepeat=null;
                try
                {
                    SetNumber(source,"_NNGlobalMaskEmissionChannel",13,true);
                    SetNumber(source,"_NNGlobalMaskEmission2ndChannel",16,true);
                    off=new Material(source);
                    SetNumber(off,"_NNGlobalMaskEmissionChannel",0,true);
                    SetNumber(off,"_NNGlobalMaskEmission2ndChannel",0,true);
                    fallbackImage=CaptureMaterial(source,rot);fallbackRepeat=CaptureMaterial(source,rot);offImage=CaptureMaterial(off,rot);
                    bool usable=CompareCapture(fallbackImage,fallbackRepeat,offImage,folder+"/NativeSlot4Off.png",log);
                    log.AppendLine("NATIVE SLOT4 FALLBACK "+(usable&&DualPixelParity(fallbackImage,offImage)?"PASS":"HOLD"));
                }
                finally{if(fallbackImage)DestroyImmediate(fallbackImage);if(offImage)DestroyImmediate(offImage);if(fallbackRepeat)DestroyImmediate(fallbackRepeat);if(off)DestroyImmediate(off);}
                SetNumber(source,"_NNGlobalMaskEmissionChannel",2,true);
                SetNumber(source,"_NNGlobalMaskEmission2ndChannel",11,true);
                foreach(bool profile in new[]{false,true})
                {
                    Material copy=null;Texture2D a=null,b=null,repeat=null;
                    try
                    {
                        SetNumber(source,"_NNGlobalMaskEnabled",profile?0:1,true);
                        if(!NNOptimizerPlanner.CanStrip(source,NNOptimizerPlanner.ProjectClips(),profile))
                        {log.AppendLine("OPTIMIZER "+profile+" HOLD: state or animation risk");continue;}
                        copy=NNGlobalMaskArrayBuilder.CopyTyped(source,Resolve(NNOptimizerPlanner.TargetShader(profile)));
                        if(Number(copy,"_NNGlobalMaskEmissionChannel")!=2||Number(copy,"_NNGlobalMaskEmission2ndChannel")!=11)
                            throw new InvalidOperationException("Optimizer selector readback mismatch");
                        a=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);b=CaptureMaterial(copy,rot);
                        bool usable=CompareCapture(a,repeat,b,folder+"/Optimizer"+profile+".png",log);
                        log.AppendLine("OPTIMIZER "+(profile?"UnusedProfile":"NoRGBANormal")+" "+(usable&&DualPixelParity(a,b)?"PASS":"HOLD"));
                    }
                    catch(Exception e){log.AppendLine("OPTIMIZER HOLD: "+e.Message);}
                    finally{if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(copy)DestroyImmediate(copy);}
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(source)DestroyImmediate(source);if(array)DestroyImmediate(array);
                foreach(var tex in masks)if(tex)DestroyImmediate(tex);
                log.AppendLine("GLOBAL ARRAY PAIRS PASS "+passed+"/11 / attempted="+attempted+" / 16 selectors, same and different slots, two simultaneous emission layers, spatial RGBA32; no GPU timing.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void DepthRimFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / depth rim fixture\n");
            string folder=null;
            Material source=null;
            Texture2DArray array=null,albedo=null;
            int passed=0,attempted=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("DepthRimFixture");
                source=new Material(Resolve(NN));
                SetProbeFeature(source,"Shadow",null);
                source.SetTexture("_MainTex",Texture2D.whiteTexture);
                SetNumber(source,"_UseRim",0,true);
                array=NNGlobalMaskArrayBuilder.BuildArray(source);
                albedo=NNGlobalMaskArrayBuilder.BuildAlbedoArray(source);
                var rot=Quaternion.Euler(35,-35,0);
                SetNumber(source,"_NNPoiRGBANormalEnabled",0,true);
                for(int profile=0;profile<4;profile++)
                for(int mode=0;mode<4;mode++)
                {
                    attempted++;
                    Material actual=null,off=null;
                    Texture2D a=null,b=null,repeat=null,expected=null;
                    try
                    {
                        bool perspective=mode==3;
                        bool depth=mode!=0;
                        bool active=mode!=1;
                        int width=mode==3?6:3;
                        actual=profile==0?new Material(source):profile==1?NNGlobalMaskArrayBuilder.BuildMaterial(source,array):
                            profile==2?NNGlobalMaskArrayBuilder.CopyTyped(source,Resolve(NNOptimizerPlanner.StaticShader)):
                            NNGlobalMaskArrayBuilder.BuildMaterial(source,array,albedo,null,true);
                        off=new Material(actual);
                        if(Number(actual,"_NNDepthRimEnabled")!=0)throw new InvalidOperationException("Depth rim default mismatch");
                        SetNumber(actual,"_NNDepthRimEnabled",active?1:0,true);
                        SetNumber(actual,"_NNDepthRimWidth",width,true);
                        SetNumber(actual,"_NNDepthRimThreshold",.05f,false);
                        SetNumber(actual,"_NNDepthRimSoftness",.05f,false);
                        SetNumber(actual,"_NNDepthRimGain",1f,false);
                        var tint=new Color(.25f,.5f,.125f,.8f);
                        actual.SetColor("_NNDepthRimColor",tint);
                        b=CaptureMaterial(off,rot,.8f,.05f,true,depth,perspective);
                        a=CaptureMaterial(actual,rot,.8f,.05f,true,depth,perspective);
                        repeat=CaptureMaterial(actual,rot,.8f,.05f,true,depth,perspective);
                        var baseline=b.GetPixels();var pixels=a.GetPixels();var repeated=repeat.GetPixels();
                        Color background=baseline[0];
                        bool[] covered=baseline.Select(p=>Delta(p,background)>.02f).ToArray();
                        var reference=(Color[])baseline.Clone();
                        float maxError=0,maxRepeat=0;int invalid=0,edge=0,interior=0,backgroundCount=0;
                        for(int y=0;y<CaptureSize;y++)for(int x=0;x<CaptureSize;x++)
                        {
                            int i=y*CaptureSize+x;
                            if(!Finite(pixels[i])||!Finite(baseline[i])||!Finite(repeated[i])||IsCyan(pixels[i])){invalid++;continue;}
                            bool rim=covered[i]&&x>=width&&y>=width&&x<CaptureSize-width&&y<CaptureSize-width&&
                                (!covered[i-width]||!covered[i+width]||!covered[i-width*CaptureSize]||!covered[i+width*CaptureSize]);
                            if(rim)edge++;else if(covered[i])interior++;else backgroundCount++;
                            if(rim&&active&&depth)reference[i]+=new Color(tint.r*tint.a,tint.g*tint.a,tint.b*tint.a,0);
                            maxError=Mathf.Max(maxError,Delta(pixels[i],reference[i]));
                            maxRepeat=Mathf.Max(maxRepeat,Delta(pixels[i],repeated[i]));
                        }
                        expected=new Texture2D(CaptureSize,CaptureSize,TextureFormat.RGBAFloat,false,true);
                        expected.SetPixels(reference);expected.Apply(false,false);
                        CompareCapture(a,repeat,expected,folder+"/DepthRim"+profile+"_"+mode+".png",log);
                        bool ok=edge>0&&interior>0&&backgroundCount>0&&invalid==0&&maxError<=.008f&&maxRepeat<=.008f;
                        log.AppendLine("DEPTH RIM "+(ok?"PASS":"HOLD")+" / profile="+profile+" / depth="+depth+" / enabled="+active+
                            " / perspective="+perspective+" / width="+width+" / edge="+edge+" / interior="+interior+
                            " / max="+F(maxError)+" / repeat="+F(maxRepeat)+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("DEPTH RIM HOLD / case="+mode+" / profile="+profile+": "+e.Message);}
                    finally
                    {
                        if(actual)DestroyImmediate(actual);if(off)DestroyImmediate(off);
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(expected)DestroyImmediate(expected);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(source)DestroyImmediate(source);if(array)DestroyImmediate(array);if(albedo)DestroyImmediate(albedo);
                log.AppendLine("DEPTH RIM PASS "+passed+"/16 / attempted="+attempted+" / independent silhouette coverage reference, camera depth, orthographic and perspective, disabled states, native, array, stripped normals and packed stripped normals; desktop only, no GPU timing or VRChat certification.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void DepthRimOptimizerFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / depth rim optimizer safety\n");
            Material source=null,copy=null;
            Texture2D a=null,b=null;
            AnimationClip clip=null;
            int pass=0,attempted=0;
            try
            {
                source=new Material(Resolve(NN));
                SetProbeFeature(source,"Shadow",null);
                SetNumber(source,"_NNPoiRGBANormalEnabled",0,true);
                foreach(string property in NNOptimizerPlanner.ProfileSwitches)SetNumber(source,property,0,true);
                var none=new AnimationClip[0];
                attempted++;
                bool eligible=NNOptimizerPlanner.CanStrip(source,none,true);
                log.AppendLine("DEPTH OPTIMIZER "+(eligible?"PASS":"HOLD")+" / inactive unused-profile eligibility");
                if(eligible)pass++;
                attempted++;
                SetNumber(source,"_NNDepthRimEnabled",1,true);
                bool activeBlocked=!NNOptimizerPlanner.CanStrip(source,none,true)&&NNOptimizerPlanner.CanStrip(source,none,false);
                log.AppendLine("DEPTH OPTIMIZER "+(activeBlocked?"PASS":"HOLD")+" / active rim blocks unused profile, allows normal-only strip");
                if(activeBlocked)pass++;
                attempted++;
                SetNumber(source,"_NNDepthRimWidth",7,true);
                SetNumber(source,"_NNDepthRimThreshold",.17f,false);
                SetNumber(source,"_NNDepthRimSoftness",.08f,false);
                SetNumber(source,"_NNDepthRimGain",2.3f,false);
                source.SetColor("_NNDepthRimColor",new Color(.3f,.8f,1.4f,.7f));
                copy=NNGlobalMaskArrayBuilder.CopyTyped(source,Resolve(NNOptimizerPlanner.StaticShader));
                bool copied=new[]{"Enabled","Width","Threshold","Softness","Gain"}.All(p=>Number(copy,"_NNDepthRim"+p)==Number(source,"_NNDepthRim"+p))&&
                    copy.GetColor("_NNDepthRimColor")==source.GetColor("_NNDepthRimColor");
                log.AppendLine("DEPTH OPTIMIZER "+(copied?"PASS":"HOLD")+" / all six properties preserved");
                if(copied)pass++;
                DestroyImmediate(copy);copy=null;
                SetNumber(source,"_NNDepthRimEnabled",0,true);
                clip=new AnimationClip();
                attempted++;
                clip.SetCurve("",typeof(MeshRenderer),"material._NNDepthRimEnabled",AnimationCurve.Linear(0,0,1,1));
                bool enabledCurve=!NNOptimizerPlanner.CanStrip(source,new[]{clip},true);
                log.AppendLine("DEPTH OPTIMIZER "+(enabledCurve?"PASS":"HOLD")+" / animated enable blocks unused profile");
                if(enabledCurve)pass++;
                attempted++;
                clip.ClearCurves();
                clip.SetCurve("",typeof(MeshRenderer),"material._NNDepthRimGain",AnimationCurve.Linear(0,0,1,1));
                bool gainCurve=!NNOptimizerPlanner.CanStrip(source,new[]{clip},true);
                log.AppendLine("DEPTH OPTIMIZER "+(gainCurve?"PASS":"HOLD")+" / animated gain blocks unused profile");
                if(gainCurve)pass++;
                attempted++;
                copy=NNGlobalMaskArrayBuilder.CopyTyped(source,Resolve(NNOptimizerPlanner.UnusedShader));
                var rot=Quaternion.Euler(35,-35,0);
                a=CaptureMaterial(source,rot,.8f,.05f,true,true,false);
                // Deliberate test-only activation of the excluded property; no source asset edited.
                SetNumber(copy,"_NNDepthRimEnabled",1,true);
                b=CaptureMaterial(copy,rot,.8f,.05f,true,true,false);
                var ap=a.GetPixels();var bp=b.GetPixels();
                float max=0;int invalid=0,visible=0;
                for(int i=0;i<ap.Length;i++)
                {
                    if(!Finite(ap[i])||!Finite(bp[i])||IsCyan(ap[i])||IsCyan(bp[i])){invalid++;continue;}
                    if(Delta(ap[i],ap[0])>.02f)visible++;
                    max=Mathf.Max(max,Delta(ap[i],bp[i]));
                }
                bool stripped=invalid==0&&visible>0&&max<=.008f;
                log.AppendLine("DEPTH OPTIMIZER "+(stripped?"PASS":"HOLD")+" / unused profile exclusion / max="+F(max)+" / invalid="+invalid+" / visible="+visible);
                if(stripped)pass++;
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(source)DestroyImmediate(source);if(copy)DestroyImmediate(copy);if(clip)DestroyImmediate(clip);
                if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);
                log.AppendLine("DEPTH OPTIMIZER PASS "+pass+"/6 / attempted="+attempted+" / settings, serialized curve guards and excluded-profile rendering; no XR or GPU timing.");
            }
            Finish(log);
        }

        private void BacklightSpatialFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / spatial backlight thickness fixture\n");
            string folder=null;
            var masks=new Texture2D[4];
            Texture2DArray array=null;
            Material source=null;
            int passed=0,attempted=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("BacklightSpatialFixture");
                source=new Material(Resolve(NN));
                SetProbeFeature(source,"Shadow",null);
                SetNumber(source,"_UseBacklight",1,true);
                SetNumber(source,"_BacklightDirectivity",1,false);
                SetNumber(source,"_BacklightBorder",0,false);
                SetNumber(source,"_BacklightBlur",.1f,false);
                SetNumber(source,"_BacklightViewStrength",.25f,false);
                SetNumber(source,"_BacklightReceiveShadow",0,true);
                SetNumber(source,"_BacklightMainStrength",0,false);
                source.SetColor("_BacklightColor",new Color(.85f,.8f,.7f,.8f));
                source.SetTexture("_MainTex",Texture2D.whiteTexture);
                source.SetTexture("_BacklightColorTex",Texture2D.whiteTexture);
                for(int slot=0;slot<4;slot++)
                {
                    var tex=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                    masks[slot]=tex;
                    tex.wrapMode=TextureWrapMode.Repeat;tex.filterMode=FilterMode.Bilinear;
                    var bytes=new Color32[16];
                    for(int y=0;y<4;y++)for(int x=0;x<4;x++)
                        bytes[y*4+x]=new Color32((byte)(48+24*x+9*y+7*slot),
                            (byte)(54+9*x+25*y+6*slot),(byte)(60+21*(3-x)+12*y+8*slot),
                            (byte)(56+12*x+24*(3-y)+5*slot));
                    tex.SetPixels32(bytes);tex.Apply(false,false);
                    string property="_NNGlobalMask"+slot;
                    source.SetTexture(property,tex);
                    source.SetTextureScale(property,new Vector2(1f+.12f*slot,1f-.08f*slot));
                    source.SetTextureOffset(property,new Vector2(.07f*slot,.05f*slot));
                }
                array=NNGlobalMaskArrayBuilder.BuildArray(source);
                var rot=Quaternion.Euler(15,145,0);
                foreach(bool packedMode in new[]{false,true})
                for(int mode=0;mode<6;mode++)
                {
                    attempted++;
                    Material actual=null,reference=null,off=null,full=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null,unmasked=null,referenceMask=null;
                    try
                    {
                        // Native: four channel types across three slots. Array: slot 4 channels.
                        int selector=packedMode?new[]{13,14,15,16,13,16}[mode]:new[]{1,6,11,4,1,4}[mode];
                        int slot=(selector-1)/4,channel=(selector-1)%4;
                        bool invert=mode==1||mode==3;
                        float bias=mode==2?.1f:mode==3?-.1f:0f;
                        float strength=mode==3?.5f:mode==4?0f:1f;
                        bool enabled=mode!=5;
                        actual=packedMode?NNGlobalMaskArrayBuilder.BuildMaterial(source,array):new Material(source);
                        reference=new Material(source);off=new Material(source);full=new Material(source);
                        SetNumber(actual,"_NNGlobalMaskEnabled",enabled?1:0,true);
                        SetNumber(actual,"_NNGlobalMaskBacklightChannel",selector,true);
                        SetNumber(actual,"_NNBacklightInvert",invert?1:0,true);
                        SetNumber(actual,"_NNBacklightBias",bias,false);
                        SetNumber(actual,"_NNBacklightMaskStrength",strength,false);
                        SetNumber(off,"_UseBacklight",0,true);
                        // Independent 2D reference: bake the selected raw UNorm channel into
                        // the alpha of the existing backlight color texture. Bias stays in the
                        // unclamped interval for every texel, so it commutes with bilinear filtering.
                        var bytes=masks[slot].GetPixels32();
                        var expectedPixels=new Color[bytes.Length];
                        for(int pixel=0;pixel<bytes.Length;pixel++)
                        {
                            var p=bytes[pixel];
                            float raw=(channel==0?p.r:channel==1?p.g:channel==2?p.b:p.a)/255f;
                            float adjusted=(invert?1f-raw:raw)+bias;
                            if(adjusted<0f||adjusted>1f)throw new InvalidOperationException("Reference nonlinear clamp interval");
                            float w=enabled?Mathf.Lerp(1f,adjusted,strength):1f;
                            expectedPixels[pixel]=new Color(1,1,1,w);
                        }
                        referenceMask=new Texture2D(4,4,TextureFormat.RGBAFloat,false,true);
                        referenceMask.wrapMode=TextureWrapMode.Repeat;referenceMask.filterMode=FilterMode.Bilinear;
                        referenceMask.SetPixels(expectedPixels);referenceMask.Apply(false,false);
                        var stored=referenceMask.GetPixels();
                        if(stored.Length!=expectedPixels.Length||stored.Where((p,index)=>!Finite(p)||Mathf.Abs(p.a-expectedPixels[index].a)>.00001f).Any())
                            throw new InvalidOperationException("Spatial reference readback mismatch");
                        reference.SetTexture("_BacklightColorTex",referenceMask);
                        string maskProperty="_NNGlobalMask"+slot;
                        reference.SetTextureScale("_BacklightColorTex",source.GetTextureScale(maskProperty));
                        reference.SetTextureOffset("_BacklightColorTex",source.GetTextureOffset(maskProperty));
                        // Keep MainTex UV transform at identity, so uvMain and uv0 agree.
                        a=CaptureMaterial(actual,rot);repeat=CaptureMaterial(actual,rot);
                        b=CaptureMaterial(reference,rot);baseline=CaptureMaterial(off,rot);unmasked=CaptureMaterial(full,rot);
                        log.AppendLine("BACKLIGHT SPATIAL CASE "+mode+" / array="+packedMode+" / selector="+selector+
                            " / invert="+invert+" / bias="+F(bias)+" / strength="+F(strength)+" / global="+enabled);
                        bool usable=CompareCapture(a,repeat,b,folder+"/Spatial"+packedMode+"_"+mode+".png",log);
                        var ap=a.GetPixels();var bp=baseline.GetPixels();var fp=unmasked.GetPixels();
                        float minWeight=float.MaxValue,maxWeight=float.MinValue;
                        int count=0,invalid=0,weighted=0;double sum=0,fullSum=0;
                        for(int pixel=0;pixel<ap.Length;pixel++)if(Inner(pixel))
                        {
                            if(!Finite(ap[pixel])||!Finite(bp[pixel])||!Finite(fp[pixel])||IsCyan(ap[pixel])||IsCyan(bp[pixel])||IsCyan(fp[pixel])){invalid++;continue;}
                            float d=Delta(ap[pixel],bp[pixel]),f=Delta(fp[pixel],bp[pixel]);
                            sum+=d;fullSum+=f;count++;
                            if(f>.02f){float w=d/f;minWeight=Mathf.Min(minWeight,w);maxWeight=Mathf.Max(maxWeight,w);weighted++;}
                        }
                        bool spatial=enabled&&strength>0f;
                        float spread=maxWeight-minWeight;
                        bool ok=usable&&DualPixelParity(a,b)&&count>0&&invalid==0&&weighted>0&&fullSum/count>.002&&
                            (spatial?spread>.01f:Mathf.Abs(minWeight-1)<.008f&&Mathf.Abs(maxWeight-1)<.008f);
                        log.AppendLine("BACKLIGHT SPATIAL "+(ok?"PASS":"HOLD")+" / response="+F(sum/Math.Max(1,count))+
                            " / unmasked="+F(fullSum/Math.Max(1,count))+" / weight spread="+F(spread)+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("BACKLIGHT SPATIAL HOLD / case="+mode+" / array="+packedMode+": "+e.Message);}
                    finally
                    {
                        if(actual)DestroyImmediate(actual);if(reference)DestroyImmediate(reference);if(off)DestroyImmediate(off);if(full)DestroyImmediate(full);
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);if(unmasked)DestroyImmediate(unmasked);
                        if(referenceMask)DestroyImmediate(referenceMask);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(source)DestroyImmediate(source);if(array)DestroyImmediate(array);
                foreach(var mask in masks)if(mask)DestroyImmediate(mask);
                log.AppendLine("BACKLIGHT SPATIAL PASS "+passed+"/12 / attempted="+attempted+" / independent native alpha texture, RGBA channels, spatial UV transforms, invert, bias, strength and neutral fallback; no GPU timing.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void BacklightThicknessFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / backlight thickness fixture\n");
            string folder=null;
            Material source=null;
            Texture2D mask=null;
            Texture2DArray array=null;
            int passed=0,attempted=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("BacklightThicknessFixture");
                // The shared MakeMaskFixture produces RGBAFloat, which is correct
                // for its existing tests but is intentionally rejected by BuildArray.
                // Use explicit linear RGBA32 bytes only for this array fixture.
                var g=new Color32(64,166,242,204);
                mask=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                mask.wrapMode=TextureWrapMode.Clamp;mask.filterMode=FilterMode.Bilinear;
                mask.SetPixels32(new[]{g,g,g,g});mask.Apply(false,false);
                var stored=mask.GetPixels32();
                if(!mask.isReadable||mask.format!=TextureFormat.RGBA32||stored.Length!=4||
                   stored.Any(p=>p.r!=g.r||p.g!=g.g||p.b!=g.b||p.a!=g.a))
                    throw new InvalidOperationException("Backlight RGBA32 fixture readback mismatch");
                log.AppendLine("BACKLIGHT MASK VERIFIED / format="+mask.format+" / graphics format="+mask.graphicsFormat+
                    " / readable="+mask.isReadable+" / R="+g.r+"/255");
                source=new Material(Resolve(NN));
                SetProbeFeature(source,"Shadow",null);
                SetNumber(source,"_UseBacklight",1,true);
                SetNumber(source,"_BacklightDirectivity",1,false);
                SetNumber(source,"_BacklightBorder",0,false);
                SetNumber(source,"_BacklightBlur",.1f,false);
                SetNumber(source,"_BacklightViewStrength",.25f,false);
                SetNumber(source,"_BacklightReceiveShadow",0,true);
                SetNumber(source,"_BacklightMainStrength",0,false);
                source.SetColor("_BacklightColor",new Color(.85f,.8f,.7f,.8f));
                source.SetTexture("_BacklightColorTex",Texture2D.whiteTexture);
                for(int slot=0;slot<4;slot++)source.SetTexture("_NNGlobalMask"+slot,mask);
                array=NNGlobalMaskArrayBuilder.BuildArray(source);
                log.AppendLine("BACKLIGHT ARRAY VERIFIED / depth="+array.depth+" / format="+array.format);
                var rot=Quaternion.Euler(15,145,0);
                // Independent expected weights from the authored UNorm byte (not measured shader output).
                const float red=64f/255f;
                float[] weights={1,red,1-red,red+.2f,0,(1+red)*.5f,1,1};
                foreach(bool packedMode in new[]{false,true})
                for(int mode=0;mode<weights.Length;mode++)
                {
                    attempted++;
                    Material actual=null,reference=null,off=null,full=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null,unmasked=null;
                    try
                    {
                        actual=packedMode?NNGlobalMaskArrayBuilder.BuildMaterial(source,array):new Material(source);
                        reference=new Material(source);off=new Material(source);full=new Material(source);
                        if(Number(actual,"_NNGlobalMaskBacklightChannel")!=0||Number(actual,"_NNBacklightMaskStrength")!=1f)
                            throw new InvalidOperationException("Backlight extension default mismatch");
                        SetNumber(actual,"_NNGlobalMaskEnabled",mode==7?0:1,true);
                        SetNumber(actual,"_NNGlobalMaskBacklightChannel",mode==0?0:packedMode?13:1,true);
                        SetNumber(actual,"_NNBacklightInvert",mode==2?1:0,true);
                        SetNumber(actual,"_NNBacklightBias",mode==3?.2f:mode==4?-.5f:0,false);
                        SetNumber(actual,"_NNBacklightMaskStrength",mode==5?.5f:mode==6?0f:1f,false);
                        var tint=reference.GetColor("_BacklightColor");
                        tint.a*=weights[mode];reference.SetColor("_BacklightColor",tint);
                        SetNumber(off,"_UseBacklight",0,true);
                        a=CaptureMaterial(actual,rot);repeat=CaptureMaterial(actual,rot);
                        b=CaptureMaterial(reference,rot);baseline=CaptureMaterial(off,rot);unmasked=CaptureMaterial(full,rot);
                        log.AppendLine("BACKLIGHT THICKNESS CASE "+mode+" / array="+packedMode+" / expected="+F(weights[mode]));
                        bool usable=CompareCapture(a,repeat,b,folder+"/Backlight"+packedMode+"_"+mode+".png",log);
                        var ap=a.GetPixels();var bp=baseline.GetPixels();var fp=unmasked.GetPixels();
                        double response=0,fullResponse=0,maxResidual=0;int count=0,invalid=0;
                        for(int pixel=0;pixel<ap.Length;pixel++)if(Inner(pixel))
                        {
                            if(!Finite(ap[pixel])||!Finite(bp[pixel])||!Finite(fp[pixel])||IsCyan(ap[pixel])||IsCyan(bp[pixel])||IsCyan(fp[pixel])){invalid++;continue;}
                            response+=Delta(ap[pixel],bp[pixel]);fullResponse+=Delta(fp[pixel],bp[pixel]);
                            maxResidual=Math.Max(maxResidual,Delta(ap[pixel],bp[pixel]+(fp[pixel]-bp[pixel])*weights[mode]));
                            count++;
                        }
                        double mean=response/Math.Max(1,count),fullMean=fullResponse/Math.Max(1,count);
                        bool ok=usable&&DualPixelParity(a,b)&&count>0&&invalid==0&&fullMean>.002&&maxResidual<=.008;
                        log.AppendLine("BACKLIGHT THICKNESS "+(ok?"PASS":"HOLD")+" / response="+F(mean)+" / unmasked="+F(fullMean)+" / max residual="+F(maxResidual)+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("BACKLIGHT THICKNESS HOLD / case="+mode+": "+e.Message);}
                    finally
                    {
                        if(actual)DestroyImmediate(actual);if(reference)DestroyImmediate(reference);if(off)DestroyImmediate(off);if(full)DestroyImmediate(full);
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);if(unmasked)DestroyImmediate(unmasked);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(source)DestroyImmediate(source);if(mask)DestroyImmediate(mask);if(array)DestroyImmediate(array);
                log.AppendLine("BACKLIGHT THICKNESS PASS "+passed+"/16 / attempted="+attempted+" / independent alpha-scaled backlight and pixel delta; native and array; uniform mask, inversion, bias, strength, disabled fallback; no independent SSS or GPU timing.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void FlipbookFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / Flipbook array fixture\n");
            string folder=null;
            var frames=new Texture2D[4];
            Texture2DArray animation=null,maskArray=null;
            Material source=null;
            int passed=0,attempted=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("FlipbookFixture");
                for(int frame=0;frame<frames.Length;frame++)
                {
                    var tex=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                    frames[frame]=tex;tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Repeat;
                    var data=new Color32[16];
                    for(int y=0;y<4;y++)for(int x=0;x<4;x++)
                        data[y*4+x]=new Color32((byte)(30+frame*35+x*10),(byte)(60+frame*21+y*12),
                            (byte)(70+frame*20+x*8+y*6),(byte)(100+frame*22+x*9));
                    tex.SetPixels32(data);tex.Apply(false,false);
                }
                animation=NNFlipbookBuilder.Build(frames);
                source=new Material(Resolve(NN));SetProbeFeature(source,"Shadow",null);
                SetNumber(source,"_UseEmission",0,true);SetNumber(source,"_UseEmission2nd",0,true);
                source.SetTexture("_MainTex",Texture2D.whiteTexture);
                maskArray=NNGlobalMaskArrayBuilder.BuildArray(source);
                var rot=Quaternion.Euler(35,-35,0);
                float[] inputs={0,0,1,2,3,9,-2,5,-1,2,1,2,0,1,2,3,1,2,3,2,.25f,1.5f,2.75f,3.75f,3.5f,4.25f,-.25f,-.5f,1.75f,.5f,3.5f,3.5f};
                int[] selected={-1,0,1,2,3,3,0,1,3,-1,1,2,0,1,2,3,1,-1,3,2,0,1,2,3,3,0,3,0,1,0,3,0};
                // Independently authored adjacent slices and weights for cases 20–31.
                int[] adjacent={1,2,3,3,0,1,0,0,1,1,0,0};
                float[] fractions={.25f,.5f,.75f,0,.5f,.25f,.75f,0,0,.5f,.5f,0};
                for(int mode=0;mode<inputs.Length;mode++)
                {
                    attempted++;
                    Material packed=null,reference=null,off=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null,linearReference=null,interpolatedReference=null;
                    try
                    {
                        packed=NNGlobalMaskArrayBuilder.BuildMaterial(source,maskArray);
                        if(Number(packed,"_NNFlipbookEnabled")!=0||Number(packed,"_NNFlipbookFrameCount")!=0||Number(packed,"_NNFlipbookBlendMode")!=0||Number(packed,"_NNFlipbookInterpolate")!=0)
                            throw new InvalidOperationException("Flipbook default mismatch");
                        reference=new Material(source);off=new Material(source);
                        bool decal=(mode>=12&&mode<20)||mode==29||mode==30;
                        bool interpolate=mode>=20&&mode!=28;
                        bool loop=mode==7||mode==8||mode==24||mode==25||mode==26||mode==30||mode==31;
                        var color=new Color(.4f,.65f,.8f,mode==17?0f:.7f);
                        var st=mode==10||mode==16||mode==29?new Vector4(.7f,1.2f,.13f,.2f):new Vector4(1,1,0,0);
                        packed.SetTexture("_NNFlipbookArray",animation);
                        SetNumber(packed,"_NNFlipbookEnabled",mode==0?0:1,true);
                        SetNumber(packed,"_NNFlipbookFrameCount",mode==9?0:mode==31?1:4,true);
                        SetNumber(packed,"_NNFlipbookMode",loop?1:0,true);
                        SetNumber(packed,"_NNFlipbookInterpolate",interpolate?1:0,true);
                        // Negative frames intentionally exercise shader-side clamping and wrapping.
                        // Keep normal range validation intact; only inject these explicit negative
                        // fixture values into a transient material, with exact readback.
                        if(mode==6||mode==8||mode==26||mode==27)
                        {
                            const string frameProperty="_NNFlipbookFrame";
                            int frameIndex=packed.shader.FindPropertyIndex(frameProperty);
                            if(frameIndex<0||packed.shader.GetPropertyType(frameIndex)!=ShaderPropertyType.Range||
                               inputs[mode]>=0f||float.IsNaN(inputs[mode])||float.IsInfinity(inputs[mode]))
                                throw new InvalidOperationException("Invalid negative frame fixture");
                            packed.SetFloat(frameProperty,inputs[mode]);
                            if(Number(packed,frameProperty)!=inputs[mode])
                                throw new InvalidOperationException("Negative frame readback mismatch");
                            log.AppendLine("FLIPBOOK NEGATIVE INPUT VERIFIED / case="+mode+" / frame="+F(Number(packed,frameProperty)));
                        }
                        else SetNumber(packed,"_NNFlipbookFrame",inputs[mode],false);
                        SetNumber(packed,"_NNFlipbookFPS",0,false);
                        SetNumber(packed,"_NNFlipbookGain",2,false);
                        SetNumber(packed,"_NNFlipbookBlendMode",decal?1:0,true);
                        packed.SetColor("_NNFlipbookColor",color);packed.SetVector("_NNFlipbookUV",st);
                        Texture2D frameTexture=selected[mode]>=0?frames[selected[mode]]:null;
                        if(mode>=20&&fractions[mode-20]>0)
                        {
                            // Build expected fractional RGBA from known source bytes, not captured output.
                            var left=frameTexture.GetPixels32();var right=frames[adjacent[mode-20]].GetPixels32();
                            float w=fractions[mode-20];
                            var blended=new Color[left.Length];
                            for(int pixel=0;pixel<left.Length;pixel++)
                            {
                                var l=left[pixel];var r=right[pixel];
                                blended[pixel]=new Color((l.r*(1-w)+r.r*w)/255f,(l.g*(1-w)+r.g*w)/255f,
                                    (l.b*(1-w)+r.b*w)/255f,(l.a*(1-w)+r.a*w)/255f);
                            }
                            interpolatedReference=new Texture2D(frameTexture.width,frameTexture.height,TextureFormat.RGBAFloat,false,true);
                            interpolatedReference.filterMode=frameTexture.filterMode;
                            interpolatedReference.wrapModeU=frameTexture.wrapModeU;interpolatedReference.wrapModeV=frameTexture.wrapModeV;
                            interpolatedReference.SetPixels(blended);interpolatedReference.Apply(false,false);
                            var storedBlend=interpolatedReference.GetPixels();
                            if(storedBlend.Length!=blended.Length||storedBlend.Where((p,index)=>!Finite(p)||Delta(p,blended[index])>.00001f||Mathf.Abs(p.a-blended[index].a)>.00001f).Any())
                                throw new InvalidOperationException("Interpolated reference readback mismatch");
                            frameTexture=interpolatedReference;
                        }
                        if(mode>=20)log.AppendLine("FLIPBOOK INTERPOLATION / case="+mode+" / first="+selected[mode]+" / next="+adjacent[mode-20]+" / weight="+F(fractions[mode-20])+" / enabled="+interpolate+" / loop="+loop);
                        if(decal&&selected[mode]>=0)
                        {
                            // Independent lit reference: the existing third color layer.
                            SetNumber(reference,"_UseMain3rdTex",1,true);
                            SetNumber(reference,"_Main3rdEnableLighting",1,false);
                            SetNumber(reference,"_Main3rdTexBlendMode",0,true);
                            // Color3rd is not an HDR-flagged ShaderLab property, unlike FlipbookColor.
                            // Bake the authored linear RGBA32 samples, HDR tint and gain into
                            // an independent float texture. White is invariant across color spaces.
                            // This does not use measured output or change the parity threshold.
                            linearReference=new Texture2D(frameTexture.width,frameTexture.height,TextureFormat.RGBAFloat,false,true);
                            linearReference.filterMode=frameTexture.filterMode;
                            linearReference.wrapModeU=frameTexture.wrapModeU;
                            linearReference.wrapModeV=frameTexture.wrapModeV;
                            var framePixels=frameTexture.GetPixels();
                            var expectedPixels=new Color[framePixels.Length];
                            for(int pixel=0;pixel<framePixels.Length;pixel++)
                            {
                                var p=framePixels[pixel];
                                expectedPixels[pixel]=new Color(p.r*color.r*2f,p.g*color.g*2f,p.b*color.b*2f,p.a*color.a);
                            }
                            linearReference.SetPixels(expectedPixels);linearReference.Apply(false,false);
                            var stored=linearReference.GetPixels();
                            if(stored.Length!=expectedPixels.Length||stored.Where((p,index)=>!Finite(p)||Delta(p,expectedPixels[index])>.00001f||Mathf.Abs(p.a-expectedPixels[index].a)>.00001f).Any())
                                throw new InvalidOperationException("Linear reference texture readback mismatch");
                            reference.SetColor("_Color3rd",Color.white);
                            reference.SetTexture("_Main3rdTex",linearReference);
                            log.AppendLine("FLIPBOOK LINEAR REFERENCE / case="+mode+" / color space="+QualitySettings.activeColorSpace+
                                " / flip flags="+packed.shader.GetPropertyFlags(packed.shader.FindPropertyIndex("_NNFlipbookColor"))+
                                " / native flags="+reference.shader.GetPropertyFlags(reference.shader.FindPropertyIndex("_Color3rd"))+
                                " / authored texture RGBAFloat readback verified");
                            reference.SetTextureScale("_Main3rdTex",new Vector2(st.x,st.y));
                            reference.SetTextureOffset("_Main3rdTex",new Vector2(st.z,st.w));
                            reference.SetTexture("_Main3rdBlendMask",Texture2D.whiteTexture);
                        }
                        else if(selected[mode]>=0)
                        {
                            SetNumber(reference,"_UseEmission",1,true);
                            SetNumber(reference,"_EmissionBlendMode",1,true);
                            SetNumber(reference,"_EmissionBlend",1,false);
                            SetNumber(reference,"_NNEmissionGain",2,false);
                            reference.SetColor("_EmissionColor",color);
                            reference.SetTexture("_EmissionMap",frameTexture);
                            reference.SetTextureScale("_EmissionMap",new Vector2(st.x,st.y));
                            reference.SetTextureOffset("_EmissionMap",new Vector2(st.z,st.w));
                            reference.SetTexture("_EmissionBlendMask",Texture2D.whiteTexture);
                        }
                        // Optional coexistence: add the same known HDR fourth emission to both.
                        if(mode==11||mode==19)
                        {
                            foreach(var m in new[]{packed,reference,off})
                            {
                                SetNumber(m,"_NNEmission4thEnabled",1,true);
                                m.SetColor("_NNEmission4thColor",new Color(.18f,.3f,.4f,.8f));
                                SetNumber(m,"_NNEmission4thGain",1.5f,false);
                            }
                        }
                        float light=mode==18||mode==30?.25f:.8f,fill=mode==18||mode==30?0f:.05f;
                        a=CaptureMaterial(packed,rot,light,fill);repeat=CaptureMaterial(packed,rot,light,fill);
                        b=CaptureMaterial(reference,rot,light,fill);baseline=CaptureMaterial(off,rot,light,fill);
                        log.AppendLine("FLIPBOOK CASE "+mode+" / input="+F(inputs[mode])+" / reference slice="+selected[mode]+" / lit decal="+decal+" / light="+F(light));
                        bool usable=CompareCapture(a,repeat,b,folder+"/Flipbook"+mode+".png",log);
                        var pixels=a.GetPixels();var basePixels=baseline.GetPixels();
                        double sum=0;int count=0,invalid=0;float min=float.MaxValue,max=0;
                        for(int pixel=0;pixel<pixels.Length;pixel++)if(Inner(pixel))
                        {
                            if(!Finite(pixels[pixel])||!Finite(basePixels[pixel])||IsCyan(pixels[pixel])||IsCyan(basePixels[pixel])){invalid++;continue;}
                            float delta=Delta(pixels[pixel],basePixels[pixel]);sum+=delta;count++;
                            min=Mathf.Min(min,delta);max=Mathf.Max(max,delta);
                        }
                        double response=sum/Math.Max(1,count);
                        bool ok=usable&&DualPixelParity(a,b)&&count>0&&invalid==0&&
                            (selected[mode]<0?response<=.008:response>.002&&max-min>.01f);
                        log.AppendLine("FLIPBOOK "+(ok?"PASS":"HOLD")+" / response="+F(response)+" / spatial spread="+F(max-min)+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("FLIPBOOK HOLD / case="+mode+": "+e.Message);}
                    finally
                    {
                        if(packed)DestroyImmediate(packed);if(reference)DestroyImmediate(reference);if(off)DestroyImmediate(off);
                        if(linearReference)DestroyImmediate(linearReference);if(interpolatedReference)DestroyImmediate(interpolatedReference);
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(source)DestroyImmediate(source);if(animation)DestroyImmediate(animation);if(maskArray)DestroyImmediate(maskArray);
                foreach(var tex in frames)if(tex)DestroyImmediate(tex);
                log.AppendLine("FLIPBOOK PASS "+passed+"/32 / attempted="+attempted+" / additive and lit decal vs native emission/third color layer with independently authored linear HDR reference, RGBA spatial, fixed slice, clamping, zero-FPS wrap, UV transform, low light, fourth emission, fractional RGBA, loop seam, negative positions, interpolation-off and single-frame selection; fixed time, live FPS and GPU timing not measured.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void PathingFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / Pathing pilot fixture\n");
            string folder=null;
            Texture2D mask=null;
            int passed=0,spatialPassed=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("PathingFixture");
                var g=new Color(.25f,.65f,.95f,.8f);
                mask=MakeMaskFixture(new[]{g,g,g,g});
                var rot=Quaternion.Euler(35,-35,0);
                // Fixed speed 0: expected weights independently specified.
                float[] phases={.25f,.25f,.75f,.325f,.02f,.2f,.25f,.25f,.25f,.75f,.5f,.5f};
                float[] weights={0,1,0,.5f,1,0,0,0,.65f,0,1,1};
                for(int mode=0;mode<phases.Length;mode++)
                {
                    Material source=null,reference=null,off=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null;
                    try
                    {
                        source=new Material(Resolve(NN));
                        SetProbeFeature(source,"Shadow",null);
                        SetNumber(source,"_UseEmission",0,true);
                        SetNumber(source,"_UseEmission2nd",0,true);
                        if(Number(source,"_NNPathEnabled")!=0)throw new InvalidOperationException("Path default mismatch");
                        off=new Material(source);reference=new Material(source);
                        var color=new Color(.25f,.45f,.75f,.8f);
                        SetNumber(source,"_NNPathEnabled",mode==0?0:1,true);
                        SetNumber(source,"_NNPathSource",mode==10?0:mode==11?1:2,true);
                        SetNumber(source,"_NNGlobalMaskEnabled",mode==7?0:1,true);
                        source.SetTexture("_NNGlobalMask0",mask);
                        SetNumber(source,"_NNGlobalMaskPathGradient",mode==6?13:mode==4||mode==5?3:1,true);
                        SetNumber(source,"_NNGlobalMaskPathMask",mode==8?2:0,true);
                        SetNumber(source,"_NNPathGain",2,false);
                        source.SetColor("_NNPathColor",color);
                        SetNumber(source,"_NNPathSpeed",0,false);
                        SetNumber(source,"_NNPathPhase",phases[mode],false);
                        SetNumber(source,"_NNPathWidth",mode==9?0:mode>=10?1:.2f,false);
                        SetNumber(source,"_NNPathSoftness",mode==3?.5f:0,false);
                        SetNumber(reference,"_UseEmission",1,true);
                        SetNumber(reference,"_EmissionBlendMode",1,true);
                        SetNumber(reference,"_EmissionBlend",weights[mode],false);
                        SetNumber(reference,"_NNEmissionGain",2,false);
                        reference.SetColor("_EmissionColor",color);
                        reference.SetTexture("_EmissionMap",Texture2D.whiteTexture);
                        reference.SetTexture("_EmissionBlendMask",Texture2D.whiteTexture);
                        a=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);
                        b=CaptureMaterial(reference,rot);baseline=CaptureMaterial(off,rot);
                        log.AppendLine("PATH CASE "+mode+" / phase="+F(phases[mode])+" / expected weight="+F(weights[mode]));
                        bool usable=CompareCapture(a,repeat,b,folder+"/Path"+mode+".png",log);
                        var pixels=a.GetPixels();var basePixels=baseline.GetPixels();double sum=0;int count=0,invalid=0;
                        for(int pixel=0;pixel<pixels.Length;pixel++)if(Inner(pixel))
                        {
                            if(!Finite(pixels[pixel])||!Finite(basePixels[pixel])||IsCyan(pixels[pixel])||IsCyan(basePixels[pixel])){invalid++;continue;}
                            sum+=Delta(pixels[pixel],basePixels[pixel]);count++;
                        }
                        double response=sum/Math.Max(1,count);
                        bool ok=usable&&DualPixelParity(a,b)&&count>0&&invalid==0&&Math.Abs(response-1.2*weights[mode])<=.008;
                        log.AppendLine("PATH "+(ok?"PASS":"HOLD")+" / response="+F(response)+" / expected="+F(1.2*weights[mode])+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("PATH HOLD: "+e.Message);}
                    finally
                    {
                        if(source)DestroyImmediate(source);if(reference)DestroyImmediate(reference);if(off)DestroyImmediate(off);
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);
                    }
                }
                // Spatial smoke test: distinct phases must move the UV band on the sphere.
                // This is not a full per-pixel independent UV reference.
                foreach(int axis in new[]{0,1})
                {
                    Material source=null,off=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null;
                    try
                    {
                        source=new Material(Resolve(NN));
                        SetProbeFeature(source,"Shadow",null);
                        SetNumber(source,"_UseEmission",0,true);SetNumber(source,"_UseEmission2nd",0,true);
                        off=new Material(source);
                        SetNumber(source,"_NNPathEnabled",1,true);SetNumber(source,"_NNPathSource",axis,true);
                        source.SetColor("_NNPathColor",new Color(.25f,.45f,.75f,.8f));
                        SetNumber(source,"_NNPathGain",2,false);SetNumber(source,"_NNPathSpeed",0,false);
                        SetNumber(source,"_NNPathWidth",.4f,false);SetNumber(source,"_NNPathSoftness",.25f,false);
                        SetNumber(source,"_NNPathPhase",.25f,false);
                        a=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);
                        SetNumber(source,"_NNPathPhase",.75f,false);b=CaptureMaterial(source,rot);
                        baseline=CaptureMaterial(off,rot);
                        var aa=a.GetPixels();var bb=b.GetPixels();var basePixels=baseline.GetPixels();
                        float minA=float.MaxValue,maxA=0,minB=float.MaxValue,maxB=0;
                        int count=0,invalid=0;double moved=0;
                        for(int pixel=0;pixel<aa.Length;pixel++)if(Inner(pixel))
                        {
                            if(!Finite(aa[pixel])||!Finite(bb[pixel])||!Finite(basePixels[pixel])||IsCyan(aa[pixel])||IsCyan(bb[pixel])||IsCyan(basePixels[pixel])){invalid++;continue;}
                            float da=Delta(aa[pixel],basePixels[pixel]),db=Delta(bb[pixel],basePixels[pixel]);
                            minA=Mathf.Min(minA,da);maxA=Mathf.Max(maxA,da);minB=Mathf.Min(minB,db);maxB=Mathf.Max(maxB,db);
                            moved+=Delta(aa[pixel],bb[pixel]);count++;
                        }
                        // A visible hemisphere may not contain both bands; require one spatial band and phase movement.
                        bool ok=DualPixelParity(a,repeat)&&count>0&&invalid==0&&Mathf.Max(maxA-minA,maxB-minB)>.01f&&moved/Math.Max(1,count)>.002;
                        log.AppendLine("PATH SPATIAL UV"+(axis==0?"X":"Y")+" "+(ok?"PASS":"HOLD")+" / spread A="+F(maxA-minA)+" / spread B="+F(maxB-minB)+" / movement="+F(moved/Math.Max(1,count))+" / invalid="+invalid);
                        if(ok)spatialPassed++;
                    }
                    catch(Exception e){log.AppendLine("PATH SPATIAL HOLD: "+e.Message);}
                    finally
                    {
                        if(source)DestroyImmediate(source);if(off)DestroyImmediate(off);
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(mask)DestroyImmediate(mask);
                log.AppendLine("PATHING PASS "+passed+"/12 / UV spatial "+spatialPassed+"/2 / fixed phase, opaque additive pilot, no array/live timing/GPU timing validation.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void ExtraEmissionBlinkFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / extra emission blink fixture\n");
            int passed=0,attempted=0;
            string folder=null;
            Texture2D mask=null;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("ExtraEmissionBlinkFixture");
                var g=new Color(.25f,.65f,.4f,.8f);
                mask=MakeMaskFixture(new[]{g,g,g,g});
                var rot=Quaternion.Euler(35,-35,0);
                // Fixed phases (speed zero) avoid wall-clock differences between captures.
                var settings=new[]{
                    new Vector4(0,0,0,-Mathf.PI*.5f),
                    new Vector4(1,0,0,-Mathf.PI*.5f),
                    new Vector4(1,0,0,0),
                    new Vector4(1,0,0,Mathf.PI*.5f),
                    new Vector4(1,1,0,-Mathf.PI*.5f),
                    new Vector4(1,1,0,Mathf.PI*.5f),
                    new Vector4(.4f,0,0,-Mathf.PI*.5f),
                    new Vector4(.6f,1,0,-Mathf.PI*.5f)
                };
                float[] weights={1,0,.5f,1,0,1,.6f,.4f};
                foreach(string slot in new[]{"3rd","4th"})
                for(int mode=0;mode<settings.Length;mode++)
                {
                    attempted++;
                    Material source=null,reference=null,off=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null;
                    try
                    {
                        source=new Material(Resolve(NN));
                        SetProbeFeature(source,"Shadow",null);
                        SetNumber(source,"_UseEmission",0,true);
                        SetNumber(source,"_UseEmission2nd",0,true);
                        string n="_NNEmission"+slot,gp="_NNGlobalMaskEmission"+slot;
                        if(!source.HasProperty(n+"Blink")||source.GetVector(n+"Blink").x!=0)
                            throw new InvalidOperationException("Blink default mismatch");
                        bool useMask=mode>=6;
                        SetNumber(source,"_NNGlobalMaskEnabled",useMask?1:0,true);
                        source.SetTexture("_NNGlobalMask0",mask);
                        SetNumber(source,gp+"Channel",slot=="3rd"?1:2,true);
                        SetNumber(source,gp+"Invert",useMask?1:0,true);
                        SetNumber(source,gp+"Strength",.5f,false);
                        float expectedMask=useMask?Mathf.Lerp(1f,1f-(slot=="3rd"?g.r:g.g),.5f):1f;
                        var color=new Color(.25f,.45f,.75f,.8f);
                        reference=new Material(source);off=new Material(source);
                        SetNumber(source,n+"Enabled",1,true);
                        SetNumber(source,n+"Gain",2f,false);
                        source.SetColor(n+"Color",color);
                        source.SetVector(n+"Blink",settings[mode]);
                        if(source.GetVector(n+"Blink")!=settings[mode])throw new InvalidOperationException("Blink vector readback mismatch");
                        SetNumber(reference,"_UseEmission",1,true);
                        SetNumber(reference,"_EmissionBlendMode",1,true);
                        SetNumber(reference,"_EmissionBlend",weights[mode]*expectedMask,false);
                        SetNumber(reference,"_NNEmissionGain",2f,false);
                        reference.SetColor("_EmissionColor",color);
                        reference.SetTexture("_EmissionMap",Texture2D.whiteTexture);
                        reference.SetTexture("_EmissionBlendMask",Texture2D.whiteTexture);
                        a=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);
                        b=CaptureMaterial(reference,rot);baseline=CaptureMaterial(off,rot);
                        log.AppendLine("EXTRA BLINK "+slot+" / case="+mode+" / depth="+F(settings[mode].x)+" / hard="+(settings[mode].y>.5f)+" / phase="+F(settings[mode].w)+" / expected="+F(weights[mode])+" / mask="+useMask);
                        bool valid=CompareCapture(a,repeat,b,folder+"/Blink"+slot+"_"+mode+".png",log);
                        var pixels=a.GetPixels();var basePixels=baseline.GetPixels();double sum=0;int count=0,invalid=0;
                        for(int pixel=0;pixel<pixels.Length;pixel++)if(Inner(pixel))
                        {
                            if(!Finite(pixels[pixel])||!Finite(basePixels[pixel])||IsCyan(pixels[pixel])||IsCyan(basePixels[pixel])){invalid++;continue;}
                            sum+=Delta(pixels[pixel],basePixels[pixel]);count++;
                        }
                        double response=sum/Math.Max(1,count);
                        bool ok=valid&&DualPixelParity(a,b)&&count>0&&invalid==0&&
                            Math.Abs(response-1.2*weights[mode]*expectedMask)<=.008;
                        log.AppendLine("EXTRA BLINK "+(ok?"PASS":"HOLD")+" / response="+F(response)+" / expected response="+F(1.2*weights[mode]*expectedMask)+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("EXTRA BLINK HOLD: "+e.Message);}
                    finally
                    {
                        if(source)DestroyImmediate(source);if(reference)DestroyImmediate(reference);if(off)DestroyImmediate(off);
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(mask)DestroyImmediate(mask);
                log.AppendLine("EXTRA BLINK PASS "+passed+"/16 / attempted="+attempted+" / fixed phase, smooth and hard blink, neutral default, partial depth and inverted mask; live time progression and GPU timing not measured.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void EmissionCompositionFixture(bool includePathing)
        {
            var log=new StringBuilder("NN Toon / alpha.95 / "+(includePathing?"Pathing and four emission":"four layer emission")+" composition fixture\n");
            string compositionLabel=includePathing?"PATH COMPOSITION":"FOUR COMPOSITION";
            string folder=null;
            var masks=new Texture2D[4];
            Texture2DArray array=null;
            Material source=null;
            int passed=0,attempted=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder(includePathing?"PathingCompositionFixture":"FourEmissionFixture");
                source=new Material(Resolve(NN));
                SetProbeFeature(source,"Shadow",null);
                source.SetTexture("_MainTex",Texture2D.whiteTexture);
                for(int i=0;i<4;i++)
                {
                    var tex=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                    masks[i]=tex;
                    tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Repeat;
                    var pixels=new Color32[16];
                    for(int y=0;y<4;y++)for(int x=0;x<4;x++)
                    {
                        pixels[y*4+x]=new Color32((byte)(28+24*x+9*y+11*i),
                            (byte)(36+11*x+29*y+13*i),(byte)(42+23*(3-x)+13*y+17*i),
                            (byte)(55+10*x+27*(3-y)+19*i));
                    }
                    tex.SetPixels32(pixels);tex.Apply(false,false);
                    string p="_NNGlobalMask"+i;
                    source.SetTexture(p,tex);
                    source.SetTextureScale(p,new Vector2(1f+.12f*i,1f-.08f*i));
                    source.SetTextureOffset(p,new Vector2(.07f*i,.05f*i));
                }
                string[] slots={"","2nd","3rd","4th"};
                string[] features=includePathing?new[]{"Emission","Emission2nd","ExtraEmission3rd","ExtraEmission4th","Pathing"}:new[]{"Emission","Emission2nd","ExtraEmission3rd","ExtraEmission4th"};
                int effectCount=features.Length;
                for(int layer=0;layer<4;layer++)
                {
                    string slot=slots[layer],p="_Emission"+slot,n="_NNEmission"+slot;
                    var color=new Color(.20f+.12f*layer,.65f-.12f*layer,.35f+.10f*layer,.7f);
                    SetNumber(source,n+"Gain",1f+.5f*layer,false);
                    if(layer<2)
                    {
                        SetNumber(source,"_UseEmission"+slot,1,true);
                        SetNumber(source,p+"BlendMode",1,true);
                        SetNumber(source,p+"Blend",.8f,false);
                        SetNumber(source,n+"MaskChannel",1,true);
                        SetNumber(source,"_NNGlobalMaskEmission"+slot+"Blend",2,true);
                        source.SetColor(p+"Color",color);
                        source.SetTexture(p+"Map",Texture2D.whiteTexture);
                        source.SetTexture(p+"BlendMask",Texture2D.whiteTexture);
                    }
                    else
                    {
                        SetNumber(source,n+"Enabled",1,true);
                        source.SetColor(n+"Color",color);
                    }
                }
                SetNumber(source,"_NNGlobalMaskEnabled",1,true);
                SetNumber(source,"_NNPathEnabled",includePathing?1:0,true);
                if(includePathing)
                {
                    source.SetColor("_NNPathColor",new Color(.35f,.25f,.65f,.8f));
                    SetNumber(source,"_NNPathGain",2f,false);
                    SetNumber(source,"_NNPathSpeed",0f,false);
                    SetNumber(source,"_NNPathWidth",.6f,false);
                    SetNumber(source,"_NNPathSoftness",.5f,false);
                }
                array=NNGlobalMaskArrayBuilder.BuildArray(source);
                var rot=Quaternion.Euler(35,-35,0);
                foreach(bool packedMode in new[]{false,true})
                for(int mode=0;mode<4;mode++)
                {
                    attempted++;
                    Material full=null,off=null;
                    Texture2D on=null,repeat=null,baseline=null,expected=null;
                    var singles=new Texture2D[effectCount];
                    var omitted=new Texture2D[effectCount];
                    try
                    {
                        int[] selectors=mode==0?(packedMode?new[]{13,14,15,16}:new[]{1,2,3,4}):
                            mode==1?(packedMode?new[]{1,6,11,16}:new[]{1,6,11,4}):
                            mode==2?Enumerable.Repeat(packedMode?14:2,4).ToArray():
                            new[]{1,6,11,4};
                        bool maskEnabled=mode!=3;
                        SetNumber(source,"_NNGlobalMaskEnabled",maskEnabled?1:0,true);
                        for(int layer=0;layer<4;layer++)
                        {
                            string g="_NNGlobalMaskEmission"+slots[layer];
                            SetNumber(source,g+"Channel",selectors[layer],true);
                            if(layer>=2)
                            {
                                SetNumber(source,g+"Invert",mode==1||mode==2?1:0,true);
                                SetNumber(source,g+"Strength",mode==1||mode==2?(layer==2?.25f:.75f):1f,false);
                            }
                        }
                        // Case 0: gradient and area in the same slot (including slot 4).
                        // Case 1: different slots. Case 2: reuse emission's selector.
                        // Case 3: UV Y, with Global Mask disabled.
                        int gradient=mode==0?(packedMode?13:1):mode==1?(packedMode?16:8):mode==2?selectors[0]:0;
                        int area=mode==0?(packedMode?14:2):mode==1?1:mode==2?selectors[0]:0;
                        if(includePathing)
                        {
                            SetNumber(source,"_NNPathSource",mode==3?1:2,true);
                            SetNumber(source,"_NNGlobalMaskPathGradient",gradient,true);
                            SetNumber(source,"_NNGlobalMaskPathMask",area,true);
                            SetNumber(source,"_NNPathPhase",mode==1?.6f:mode==3?.5f:.4f,false);
                        }
                        full=packedMode?NNGlobalMaskArrayBuilder.BuildMaterial(source,array):new Material(source);
                        if(includePathing&&(Number(full,"_NNGlobalMaskPathGradient")!=gradient||Number(full,"_NNGlobalMaskPathMask")!=area||
                           Number(full,"_NNPathEnabled")!=1||Number(full,"_NNPathPhase")!=Number(source,"_NNPathPhase")))
                            throw new InvalidOperationException("Pathing typed copy mismatch");
                        for(int layer=0;layer<4;layer++)
                            if(Number(full,"_NNGlobalMaskEmission"+slots[layer]+"Channel")!=selectors[layer])
                                throw new InvalidOperationException("Four-layer selector readback mismatch");
                        on=CaptureMaterial(full,rot);repeat=CaptureMaterial(full,rot);
                        off=new Material(source);
                        foreach(string feature in features)DisableProbeFeature(off,feature);
                        baseline=CaptureMaterial(off,rot);
                        for(int layer=0;layer<effectCount;layer++)
                        {
                            Material isolated=null,without=null;
                            try
                            {
                                isolated=new Material(source);
                                for(int other=0;other<effectCount;other++)
                                    if(other!=layer)DisableProbeFeature(isolated,features[other]);
                                // Independent native reference: only one layer samples at a time.
                                // Move slot 4 to native slot 3 including its UV transform.
                                if(layer<4 && selectors[layer]>12)
                                {
                                    CopyTextureData(source,isolated,"_NNGlobalMask3","_NNGlobalMask2");
                                    SetNumber(isolated,"_NNGlobalMaskEmission"+slots[layer]+"Channel",selectors[layer]-4,true);
                                }
                                if(layer==4&&(gradient>12||area>12))
                                {
                                    if((gradient>=9&&gradient<=12)||(area>=9&&area<=12))
                                        throw new InvalidOperationException("Path native slot remap collision");
                                    CopyTextureData(source,isolated,"_NNGlobalMask3","_NNGlobalMask2");
                                    if(gradient>12)SetNumber(isolated,"_NNGlobalMaskPathGradient",gradient-4,true);
                                    if(area>12)SetNumber(isolated,"_NNGlobalMaskPathMask",area-4,true);
                                }
                                singles[layer]=CaptureMaterial(isolated,rot);
                                without=new Material(full);
                                DisableProbeFeature(without,features[layer]);
                                omitted[layer]=CaptureMaterial(without,rot);
                            }
                            finally{if(isolated)DestroyImmediate(isolated);if(without)DestroyImmediate(without);}
                        }
                        var basePixels=baseline.GetPixels();var actual=on.GetPixels();
                        var singlePixels=singles.Select(t=>t.GetPixels()).ToArray();
                        var omittedPixels=omitted.Select(t=>t.GetPixels()).ToArray();
                        var referencePixels=(Color[])basePixels.Clone();
                        var responses=new double[effectCount];var maxDelta=new double[effectCount];
                        var mins=Enumerable.Repeat(float.MaxValue,effectCount).ToArray();
                        var maxs=Enumerable.Repeat(float.MinValue,effectCount).ToArray();
                        int count=0,invalid=0;
                        for(int pixel=0;pixel<actual.Length;pixel++)
                        {
                            Color value=basePixels[pixel];
                            for(int layer=0;layer<effectCount;layer++)value+=singlePixels[layer][pixel]-basePixels[pixel];
                            referencePixels[pixel]=value;
                            if(!Inner(pixel))continue;
                            if(!Finite(value)||!Finite(actual[pixel])||!Finite(basePixels[pixel])||
                               IsCyan(actual[pixel])||IsCyan(basePixels[pixel])||
                               singlePixels.Any(p=>!Finite(p[pixel])||IsCyan(p[pixel]))||
                               omittedPixels.Any(p=>!Finite(p[pixel])||IsCyan(p[pixel])))
                            {invalid++;continue;}
                            for(int layer=0;layer<effectCount;layer++)
                            {
                                Color independent=singlePixels[layer][pixel]-basePixels[pixel];
                                Color marginal=actual[pixel]-omittedPixels[layer][pixel];
                                maxDelta[layer]=Math.Max(maxDelta[layer],Delta(independent,marginal));
                                float response=Delta(singlePixels[layer][pixel],basePixels[pixel]);
                                responses[layer]+=response;
                                mins[layer]=Mathf.Min(mins[layer],response);maxs[layer]=Mathf.Max(maxs[layer],response);
                            }
                            count++;
                        }
                        expected=new Texture2D(CaptureSize,CaptureSize,TextureFormat.RGBAFloat,false,true);
                        expected.SetPixels(referencePixels);expected.Apply(false,false);
                        log.AppendLine((includePathing?"FIVE EFFECTS":"FOUR LAYERS")+" / array="+packedMode+" / case="+mode+" / selectors="+string.Join(",",selectors.Select(v=>v.ToString()).ToArray())+" / mask="+maskEnabled+(includePathing?" / path gradient="+gradient+" / path area="+area:""));
                        bool usable=CompareCapture(on,repeat,expected,folder+(includePathing?"/PathComposition":"/Four")+packedMode+"_"+mode+".png",log);
                        bool isolatedOk=count>0&&invalid==0;
                        for(int layer=0;layer<effectCount;layer++)
                        {
                            double responseMean=responses[layer]/Math.Max(1,count);
                            float spread=maxs[layer]-mins[layer];
                            bool layerOk=count>0&&responseMean>.002&&maxDelta[layer]<=.008&&((!maskEnabled&&layer<4)||spread>.01f);
                            isolatedOk &= layerOk;
                            log.AppendLine((includePathing?"FIVE EFFECT DELTA ":"FOUR LAYER DELTA ")+features[layer]+" / response="+F(responseMean)+" / max="+F(maxDelta[layer])+" / spread="+F(spread)+" / "+(layerOk?"PASS":"HOLD"));
                        }
                        bool ok=usable&&isolatedOk&&DualPixelParity(on,expected);
                        log.AppendLine(compositionLabel+" "+(ok?"PASS":"HOLD")+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine(compositionLabel+" HOLD: "+e.Message);}
                    finally
                    {
                        if(full)DestroyImmediate(full);if(off)DestroyImmediate(off);
                        if(on)DestroyImmediate(on);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);if(expected)DestroyImmediate(expected);
                        foreach(var img in singles)if(img)DestroyImmediate(img);
                        foreach(var img in omitted)if(img)DestroyImmediate(img);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(source)DestroyImmediate(source);if(array)DestroyImmediate(array);
                foreach(var tex in masks)if(tex)DestroyImmediate(tex);
                log.AppendLine(includePathing?"PATH COMPOSITION PASS "+passed+"/8 / attempted="+attempted+" / native and array, four emissions plus Pathing, isolated native remap and leave-one-out deltas, shared/different gradient and area slots, UV fallback; fixed phase only; no GPU timing.":"FOUR EMISSION PASS "+passed+"/8 / attempted="+attempted+" / native and array, independent single-layer reference, leave-one-out deltas, same/different slots, inversion/strength and mask-off; no GPU timing.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void ExtraEmissionArrayFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / extra emission spatial array fixture\n");
            string folder=null;
            var masks=new Texture2D[4];
            Texture2DArray array=null;
            Material source=null;
            int passed=0,attempted=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("ExtraEmissionArrayFixture");
                source=new Material(Resolve(NN));
                SetProbeFeature(source,"Shadow",null);
                source.SetTexture("_MainTex",Texture2D.whiteTexture);
                for(int i=0;i<4;i++)
                {
                    var tex=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                    masks[i]=tex;
                    tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Repeat;
                    var pixels=new Color32[16];
                    for(int y=0;y<4;y++)for(int x=0;x<4;x++)
                    {
                        pixels[y*4+x]=new Color32((byte)(28+24*x+9*y+11*i),
                            (byte)(36+11*x+29*y+13*i),(byte)(42+23*(3-x)+13*y+17*i),
                            (byte)(55+10*x+27*(3-y)+19*i));
                    }
                    tex.SetPixels32(pixels);tex.Apply(false,false);
                    string p="_NNGlobalMask"+i;
                    source.SetTexture(p,tex);
                    source.SetTextureScale(p,new Vector2(1f+.12f*i,1f-.08f*i));
                    source.SetTextureOffset(p,new Vector2(.07f*i,.05f*i));
                }
                SetNumber(source,"_UseEmission",0,true);
                SetNumber(source,"_UseEmission2nd",0,true);
                foreach(string slot in new[]{"3rd","4th"})
                {
                    string n="_NNEmission"+slot;
                    SetNumber(source,n+"Enabled",1,true);
                    SetNumber(source,n+"Gain",slot=="3rd"?2f:3f,false);
                    source.SetColor(n+"Color",slot=="3rd"?new Color(.25f,.45f,.75f,.8f):new Color(.7f,.2f,.3f,.7f));
                }
                SetNumber(source,"_NNGlobalMaskEnabled",1,true);
                array=NNGlobalMaskArrayBuilder.BuildArray(source);
                var rot=Quaternion.Euler(35,-35,0);
                // Two simultaneous layers with all 16 selector values; last four use independent slot remapping.
                var pairs=Enumerable.Range(0,8).Select(i=>new[]{i*2+1,i*2+2}).Concat(
                    new[]{new[]{1,11},new[]{8,3},new[]{4,14}}).ToArray();
                foreach(bool mixed in new[]{false,true})
                for(int pair=0;pair<pairs.Length;pair++)
                {
                    attempted++;
                    Material native=null,packed=null;
                    Texture2D a=null,repeat=null,b=null;
                    try
                    {
                        int first=pairs[pair][0],second=pairs[pair][1];
                        SetNumber(source,"_NNGlobalMaskEmission3rdChannel",first,true);
                        SetNumber(source,"_NNGlobalMaskEmission4thChannel",second,true);
                        SetNumber(source,"_NNGlobalMaskEmission3rdInvert",mixed?1:0,true);
                        SetNumber(source,"_NNGlobalMaskEmission4thInvert",mixed?1:0,true);
                        SetNumber(source,"_NNGlobalMaskEmission3rdStrength",mixed?.25f:1f,false);
                        SetNumber(source,"_NNGlobalMaskEmission4thStrength",mixed?.75f:1f,false);
                        packed=NNGlobalMaskArrayBuilder.BuildMaterial(source,array);
                        native=new Material(source);
                        if(first>12||second>12)
                        {
                            // Slot 3 is unused by the non-slot-4 selector in these test pairs.
                            if((first>=9&&first<=12)||(second>=9&&second<=12))
                                throw new InvalidOperationException("Reference remap collision");
                            CopyTextureData(source,native,"_NNGlobalMask3","_NNGlobalMask2");
                            if(first>12)SetNumber(native,"_NNGlobalMaskEmission3rdChannel",first-4,true);
                            if(second>12)SetNumber(native,"_NNGlobalMaskEmission4thChannel",second-4,true);
                        }
                        if(Number(packed,"_NNGlobalMaskEmission3rdChannel")!=first||Number(packed,"_NNGlobalMaskEmission4thChannel")!=second||
                           Number(packed,"_NNGlobalMaskEmission3rdInvert")!=(mixed?1:0)||
                           Number(packed,"_NNGlobalMaskEmission4thInvert")!=(mixed?1:0)||
                           Number(packed,"_NNGlobalMaskEmission3rdStrength")!=(mixed?.25f:1f)||
                           Number(packed,"_NNGlobalMaskEmission4thStrength")!=(mixed?.75f:1f)||
                           packed.GetTexture(NNGlobalMaskArrayBuilder.ArrayProperty)!=array)
                            throw new InvalidOperationException("Array selector/texture readback mismatch");
                        a=CaptureMaterial(packed,rot);repeat=CaptureMaterial(packed,rot);b=CaptureMaterial(native,rot);
                        log.AppendLine("EXTRA ARRAY SELECTORS "+first+","+second+" / inverted partial strength="+mixed+" / native slot remap="+(first>12||second>12));
                        bool usable=CompareCapture(a,repeat,b,folder+"/Array"+mixed+"_"+pair+".png",log);
                        bool firstOk=FeatureDelta(packed,native,a,b,"ExtraEmission3rd",rot,log);
                        bool secondOk=FeatureDelta(packed,native,a,b,"ExtraEmission4th",rot,log);
                        bool firstSpatial=SpatialMaskResponse(packed,a,"ExtraEmission3rd",rot,log);
                        bool secondSpatial=SpatialMaskResponse(packed,a,"ExtraEmission4th",rot,log);
                        bool arrayComposition=SharedEmissionComposition(packed,a,rot,log,"ExtraEmission3rd","ExtraEmission4th");
                        bool nativeComposition=SharedEmissionComposition(native,b,rot,log,"ExtraEmission3rd","ExtraEmission4th");
                        bool ok=usable&&firstOk&&secondOk&&firstSpatial&&secondSpatial&&arrayComposition&&nativeComposition&&DualPixelParity(a,b);
                        log.AppendLine("ARRAY PAIR "+(ok?"PASS":"HOLD"));if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("ARRAY HOLD: "+e.Message);}
                    finally
                    {
                        if(a)DestroyImmediate(a);if(repeat)DestroyImmediate(repeat);if(b)DestroyImmediate(b);
                        if(native)DestroyImmediate(native);if(packed)DestroyImmediate(packed);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(source)DestroyImmediate(source);if(array)DestroyImmediate(array);
                foreach(var tex in masks)if(tex)DestroyImmediate(tex);
                log.AppendLine("EXTRA ARRAY PAIRS PASS "+passed+"/22 / attempted="+attempted+" / 16 selectors, third/fourth simultaneous, spatial RGBA32, normal and inverted partial strengths; native remap reference; no GPU timing.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void ExtraEmissionFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / third and fourth additive emission fixture\n");
            string folder=null;Texture2D mask=null;int passed=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("ExtraEmissionFixture");
                var g=new Color(.25f,.65f,.4f,.8f);
                mask=MakeMaskFixture(new[]{g,g,g,g});
                var rot=Quaternion.Euler(35,-35,0);
                for(int mode=0;mode<19;mode++)
                {
                    Material source=null,reference=null,off=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null;
                    try
                    {
                        source=new Material(Resolve(NN));
                        SetProbeFeature(source,"Shadow",null);
                        SetNumber(source,"_UseEmission",0,true);
                        SetNumber(source,"_UseEmission2nd",0,true);
                        source.SetTexture("_NNGlobalMask0",mask);
                        bool extraMaskEnabled=mode==2||mode==3||mode>=5&&mode!=8&&mode!=16;
                        SetNumber(source,"_NNGlobalMaskEnabled",extraMaskEnabled?1:0,true);
                        foreach(string slot in new[]{"3rd","4th"})
                            if(Number(source,"_NNEmission"+slot+"Enabled")!=0||
                               Number(source,"_NNGlobalMaskEmission"+slot+"Channel")!=0||
                               Number(source,"_NNGlobalMaskEmission"+slot+"Invert")!=0||
                               Number(source,"_NNGlobalMaskEmission"+slot+"Strength")!=1||
                               Number(source,"_NNEmission"+slot+"Gain")!=1)
                                throw new InvalidOperationException("Extra emission defaults mismatch");
                        bool third=mode==1||mode==3||mode==4||mode>=5;
                        bool fourth=mode==2||mode==3||mode==4||mode>=5;
                        var color3=new Color(.25f,.45f,.75f,.8f);
                        var color4=new Color(.6f,.2f,.35f,.7f);
                        reference=new Material(source);
                        off=new Material(source);
                        foreach(string slot in new[]{"3rd","4th"})
                        {
                            bool first=slot=="3rd";
                            bool active=first?third:fourth;
                            string native=first?"":"2nd";
                            string e="_NNEmission"+slot,p="_Emission"+native,n="_NNEmission"+native;
                            var color=first?color3:color4;
                            float gain=first?2f:3f;
                            int selector=mode==9?0:(mode==10||mode==17)?(first?13:16):mode>=2?(first?1:2):0;
                            bool invert=(mode>=7&&mode<=11&&(mode!=11||first))||mode==14||mode==15||mode==18;
                            bool validMask=extraMaskEnabled&&selector>=1&&selector<=12;
                            float expected=validMask?(first?g.r:g.g):1f;
                            if(validMask&&invert)expected=1f-expected;
                            float strength=mode==12?0f:mode==13||mode==14||mode==16||mode==17||mode==18?.5f:mode==15?(first?.25f:.75f):1f;
                            expected=Mathf.Lerp(1f,expected,Mathf.Clamp01(strength));
                            SetNumber(source,"_NNGlobalMaskEmission"+slot+"Strength",strength,false);
                            SetNumber(source,"_NNGlobalMaskEmission"+slot+"Invert",invert?1:0,true);
                            log.AppendLine("EXTRA MASK "+slot+" / mode="+mode+" / selector="+selector+" / invert="+invert+" / strength="+F(strength)+" / expected="+F(expected));
                            SetNumber(source,e+"Enabled",active?1:0,true);
                            source.SetColor(e+"Color",color);
                            SetNumber(source,e+"Gain",gain,false);
                            SetNumber(source,"_NNGlobalMaskEmission"+slot+"Channel",selector,true);
                            SetNumber(reference,"_UseEmission"+native,active?1:0,true);
                            reference.SetColor(p+"Color",color);
                            SetNumber(reference,n+"Gain",gain,false);
                            int lightMode=mode==5||mode==6||mode==18?(first?1:2):0;
                            SetNumber(source,e+"LightMode",lightMode,true);
                            SetNumber(reference,n+"LightMode",lightMode,true);
                            SetNumber(source,e+"LightStart",.4f,false);
                            SetNumber(reference,n+"LightStart",.4f,false);
                            SetNumber(reference,p+"BlendMode",1,true);
                            SetNumber(reference,p+"Blend",expected,false);
                            reference.SetTexture(p+"Map",Texture2D.whiteTexture);
                            reference.SetTexture(p+"BlendMask",Texture2D.whiteTexture);
                        }
                        float intensity=mode==5||mode==18?.05f:mode==6?1.6f:.8f;
                        float fill=mode==5||mode==6||mode==18?0f:.05f;
                        a=CaptureMaterial(source,rot,intensity,fill);repeat=CaptureMaterial(source,rot,intensity,fill);
                        b=CaptureMaterial(reference,rot,intensity,fill);baseline=CaptureMaterial(off,rot,intensity,fill);
                        log.AppendLine("EXTRA EMISSION CASE "+mode+" / third="+third+" / fourth="+fourth+" / mask enabled="+extraMaskEnabled);
                        bool valid=CompareCapture(a,repeat,b,folder+"/Case"+mode+".png",log);
                        var pixels=a.GetPixels();var basePixels=baseline.GetPixels();double sum=0;int count=0,invalid=0;
                        for(int i=0;i<pixels.Length;i++)if(Inner(i))
                        {
                            if(!Finite(pixels[i])||!Finite(basePixels[i])||IsCyan(pixels[i])||IsCyan(basePixels[i])){invalid++;continue;}
                            sum+=Delta(pixels[i],basePixels[i]);count++;
                        }
                        double response=sum/Math.Max(1,count);
                        bool ok=valid&&DualPixelParity(a,b)&&count>0&&invalid==0&&(mode==0?response<=.008:response>.002);
                        log.AppendLine("EXTRA EMISSION "+(ok?"PASS":"HOLD")+" / response="+F(response)+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("EXTRA EMISSION HOLD: "+e.Message);}
                    finally
                    {
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);
                        if(source)DestroyImmediate(source);if(reference)DestroyImmediate(reference);if(off)DestroyImmediate(off);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(mask)DestroyImmediate(mask);
                log.AppendLine("EXTRA EMISSION PASS "+passed+"/19 / opaque native / default off, individual layers, simultaneous masks, light-dependent masks, inversion, mask strength and invalid/off fallbacks / no GPU timing.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void LightEmissionFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / light dependent emission fixture\n");
            int passed=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                foreach(float start in new[]{0f,.4f,1.5f})
                foreach(string slot in new[]{"","2nd","3rd","4th"})
                {
                    Material source=null;
                    try
                    {
                        source=new Material(Resolve(NN));
                        string p="_Emission"+slot,n="_NNEmission"+slot;
                        bool extra=slot=="3rd"||slot=="4th";
                        string layerSwitch=extra?n+"Enabled":"_UseEmission"+slot;
                        if(Number(source,n+"LightMode")!=0||Number(source,n+"LightThreshold")!=1||Number(source,n+"LightStart")!=0)
                            throw new InvalidOperationException("Light mode default mismatch");
                        SetProbeFeature(source,"Shadow",null);
                        SetNumber(source,"_LightMinLimit",0f,false);
                        SetNumber(source,"_LightMaxLimit",1f,false);
                        SetNumber(source,"_AsUnlit",0f,false);
                        SetNumber(source,"_UseEmission",slot==""?1:0,true);
                        SetNumber(source,"_UseEmission2nd",slot=="2nd"?1:0,true);
                        SetNumber(source,n+"Gain",2f,false);
                        if(extra)
                        {
                            SetNumber(source,layerSwitch,1,true);
                            source.SetColor(n+"Color",new Color(.25f,.45f,.75f,.8f));
                        }
                        else
                        {
                            SetNumber(source,p+"BlendMode",1,true);
                            SetNumber(source,p+"Blend",.6f,false);
                            source.SetColor(p+"Color",new Color(.25f,.45f,.75f,.8f));
                            source.SetTexture(p+"Map",Texture2D.whiteTexture);
                            source.SetTexture(p+"BlendMask",Texture2D.whiteTexture);
                        }
                        SetNumber(source,n+"LightThreshold",1f,false);
                        SetNumber(source,n+"LightStart",start,false);
                        var rot=Quaternion.Euler(35,-35,0);
                        double[] darkFraction=new double[2],brightFraction=new double[2];
                        bool valid=true;
                        for(int light=0;light<2;light++)
                        {
                            var images=new Texture2D[4];
                            try
                            {
                                float intensity=light==0?.05f:1.6f;
                                SetNumber(source,layerSwitch,0,true);
                                images[0]=CaptureMaterial(source,rot,intensity,0);
                                SetNumber(source,layerSwitch,1,true);
                                for(int mode=0;mode<3;mode++)
                                {
                                    SetNumber(source,n+"LightMode",mode,true);
                                    images[mode+1]=CaptureMaterial(source,rot,intensity,0);
                                }
                                var basePixels=images[0].GetPixels();var regular=images[1].GetPixels();
                                var dark=images[2].GetPixels();var bright=images[3].GetPixels();
                                double full=0,down=0,up=0,max=0;int count=0,invalid=0;
                                for(int i=0;i<regular.Length;i++)if(Inner(i))
                                {
                                    if(!Finite(basePixels[i])||!Finite(regular[i])||!Finite(dark[i])||!Finite(bright[i])||
                                       IsCyan(basePixels[i])||IsCyan(regular[i])||IsCyan(dark[i])||IsCyan(bright[i])){invalid++;continue;}
                                    full+=Delta(regular[i],basePixels[i]);
                                    down+=Delta(dark[i],basePixels[i]);
                                    up+=Delta(bright[i],basePixels[i]);
                                    max=Math.Max(max,Delta(regular[i],dark[i]+bright[i]-basePixels[i]));
                                    count++;
                                }
                                darkFraction[light]=down/Math.Max(full,1e-8);
                                brightFraction[light]=up/Math.Max(full,1e-8);
                                bool ok=count>0&&invalid==0&&full/Math.Max(1,count)>.002&&max<=.008;
                                valid &= ok;
                                log.AppendLine("LIGHT EMISSION "+(slot==""?"first":slot=="2nd"?"second":slot)+" / start="+F(start)+" / upper=1 / intensity="+F(intensity)+
                                    " / full response="+F(full/Math.Max(1,count))+" / dark ratio="+F(darkFraction[light])+
                                    " / bright ratio="+F(brightFraction[light])+" / complement max="+F(max)+" / invalid="+invalid+" / "+(ok?"PASS":"HOLD"));
                            }
                            finally{foreach(var img in images)if(img)DestroyImmediate(img);}
                        }
                        bool directional=darkFraction[0]>darkFraction[1]+.05&&brightFraction[1]>brightFraction[0]+.05;
                        // At low intensity the previously measured effective light was ~.3014.
                        // A .4 lower endpoint and a reversed range must suppress Bright there.
                        bool endpoints=start==0f
                            ? brightFraction[0]>.05&&brightFraction[0]<.95&&brightFraction[1]>.99
                            : brightFraction[0]<.01&&darkFraction[0]>.99&&brightFraction[1]>.99;
                        bool result=valid&&directional&&endpoints;
                        log.AppendLine("LIGHT RESPONSE "+(slot==""?"first":slot=="2nd"?"second":slot)+" "+(result?"PASS":"HOLD")+" / start="+F(start)+" / directional="+directional+" / endpoints="+endpoints);
                        if(result)passed++;
                    }
                    catch(Exception e){log.AppendLine("LIGHT EMISSION HOLD: "+e.Message);}
                    finally{if(source)DestroyImmediate(source);}
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            log.AppendLine("LIGHT EMISSION PASS "+passed+"/12 / four layers, opaque additive, legacy, custom and reversed ranges, complementary response; Poiyomi equivalence not tested.");
            Finish(log);
        }

        private void GlobalEmissionFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / global emission mask fixture\n");
            string folder=null;
            Texture2D globalMask=null,localMask=null;
            int passed=0,total=0;
            try
            {
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("GlobalEmissionFixture");
                Color g=new Color(.2f,.3f,.4f,.5f),l=new Color(.6f,.6f,.6f,.6f);
                globalMask=MakeMaskFixture(new[]{g,g,g,g});localMask=MakeMaskFixture(new[]{l,l,l,l});
                var rot=Quaternion.Euler(35,-35,0);
                foreach(string slot in new[]{"","2nd"})
                // -2: master disabled, -1: selector off, 0..7: all blend operators.
                for(int mode=-2;mode<8;mode++)
                {
                    total++;
                    Material source=null,reference=null;
                    Texture2D a=null,b=null,repeat=null;
                    try
                    {
                        source=new Material(Resolve(NN));
                        string p="_Emission"+slot,n="_NNEmission"+slot,gp="_NNGlobalMaskEmission"+slot;
                        if(Number(source,gp+"Channel")!=0||Number(source,gp+"Blend")!=2)throw new InvalidOperationException("Global mask default mismatch");
                        SetProbeFeature(source,"Shadow",null);
                        SetNumber(source,"_UseEmission",slot==""?1:0,true);
                        SetNumber(source,"_UseEmission2nd",slot==""?0:1,true);
                        SetNumber(source,p+"BlendMode",1,true);SetNumber(source,p+"Blend",.7f,false);
                        SetNumber(source,n+"Gain",2f,false);
                        source.SetColor(p+"Color",new Color(.25f,.45f,.75f,.8f));
                        source.SetTexture(p+"Map",Texture2D.whiteTexture);
                        source.SetTexture(p+"BlendMask",localMask);
                        SetNumber(source,n+"MaskChannel",1,true);
                        source.SetTexture("_NNGlobalMask0",globalMask);
                        SetNumber(source,"_NNGlobalMaskEnabled",mode==-2?0:1,true);
                        SetNumber(source,gp+"Channel",mode==-1?0:2,true);
                        SetNumber(source,gp+"Blend",mode<0?2:mode,true);
                        reference=new Material(source);
                        SetNumber(reference,gp+"Channel",0,true);
                        reference.SetTexture(p+"BlendMask",Texture2D.whiteTexture);
                        float weight=mode<0?.6f:GlobalEmissionReference(.6f,.3f,mode);
                        SetNumber(reference,p+"Blend",.7f*weight,false);
                        a=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);b=CaptureMaterial(reference,rot);
                        log.AppendLine("GLOBAL MASK "+(slot==""?"first":"second")+" mode="+mode+" / expected="+F(weight));
                        bool usable=CompareCapture(a,repeat,b,folder+"/"+total+".png",log);
                        bool effect=FeatureDelta(source,reference,a,b,slot==""?"Emission":"Emission2nd",rot,log);
                        bool ok=usable&&effect&&DualPixelParity(a,b);
                        log.AppendLine("GLOBAL MASK "+(ok?"PASS":"HOLD"));if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("GLOBAL MASK HOLD: "+e.Message);}
                    finally
                    {
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);
                        if(source)DestroyImmediate(source);if(reference)DestroyImmediate(reference);
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(globalMask)DestroyImmediate(globalMask);if(localMask)DestroyImmediate(localMask);
                log.AppendLine("GLOBAL EMISSION PASS "+passed+"/20 / attempted="+total+" / opaque additive, uniform masks; array and spatial tests pending.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void EmissionMaskChannelFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / emission mask channel fixture\n");
            string folder=null;
            int uniformPassed=0,spatialPassed=0,total=0;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("Built-in GPU required");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                folder=NewFolder("EmissionMaskChannelFixture");
                var value=new Color(.2f,.4f,.6f,.8f);
                var uniform=new[]{value,value,value,value};
                var spatial=new[]{new Color(.12f,.38f,.71f,.86f),new Color(.77f,.22f,.43f,.31f),
                    new Color(.29f,.83f,.18f,.64f),new Color(.91f,.55f,.89f,.17f)};
                var rot=Quaternion.Euler(35,-35,0);
                foreach(bool varied in new[]{false,true})
                foreach(string slot in new[]{"","2nd"})
                {
                    string p="_Emission"+slot,n="_NNEmission"+slot;
                    var values=varied?spatial:uniform;
                    for(int mode=0;mode<=4;mode++)
                    for(int inv=0;inv<=(mode==0?0:1);inv++)
                    {
                        total++;
                        Material source=null,reference=null;
                        Texture2D a=null,b=null,repeat=null,mask=null,referenceMask=null;
                        try
                        {
                            source=new Material(Resolve(NN));
                            if(Number(source,n+"MaskChannel")!=0||Number(source,n+"MaskInvert")!=0)throw new InvalidOperationException("Legacy default mismatch");
                            // Keep the standard non-flat capture gate: a real shaded sphere, not a flat color patch.
                            SetProbeFeature(source,"Shadow",null);
                            SetNumber(source,"_UseEmission",slot==""?1:0,true);
                            SetNumber(source,"_UseEmission2nd",slot==""?0:1,true);
                            SetNumber(source,p+"BlendMode",1,true);
                            SetNumber(source,p+"Blend",.7f,false);
                            SetNumber(source,n+"Gain",2f,false);
                            source.SetColor(p+"Color",new Color(.25f,.45f,.75f,.8f));
                            source.SetTexture(p+"Map",Texture2D.whiteTexture);
                            source.SetTextureScale(p+"Map",Vector2.one);source.SetTextureOffset(p+"Map",Vector2.zero);
                            mask=MakeMaskFixture(values);
                            source.SetTexture(p+"BlendMask",mask);
                            source.SetTextureScale(p+"BlendMask",Vector2.one);source.SetTextureOffset(p+"BlendMask",Vector2.zero);
                            SetNumber(source,n+"MaskChannel",mode,true);
                            SetNumber(source,n+"MaskInvert",inv,true);
                            reference=new Material(source);
                            SetNumber(reference,n+"MaskChannel",0,true);SetNumber(reference,n+"MaskInvert",0,true);
                            if(!varied)
                            {
                                reference.SetTexture(p+"BlendMask",Texture2D.whiteTexture);
                                var col=source.GetColor(p+"Color");
                                float weight=mode==0?value.a:value[mode-1];
                                if(inv==1)weight=1-weight;
                                if(mode==0)reference.SetColor(p+"Color",new Color(col.r*value.r,col.g*value.g,col.b*value.b,col.a));
                                SetNumber(reference,p+"Blend",.7f*weight,false);
                            }
                            else if(mode==0)
                            {
                                // Keep the mask on its original UV and sampler path. Use an independent lilToon shader.
                                // Do not compare emission-map UV against blend-mask UV.
                                DestroyImmediate(reference);reference=null;
                                reference=new Material(Resolve(Lil));
                                SetProbeFeature(reference,"Shadow",null);
                                SetNumber(reference,"_UseEmission",slot==""?1:0,true);
                                SetNumber(reference,"_UseEmission2nd",slot==""?0:1,true);
                                SetNumber(reference,p+"BlendMode",1,true);
                                SetNumber(reference,p+"Blend",.7f,false);
                                var col=source.GetColor(p+"Color");
                                float gain=Number(source,n+"Gain");
                                reference.SetColor(p+"Color",new Color(col.r*gain,col.g*gain,col.b*gain,col.a));
                                CopyTextureData(source,reference,p+"Map",p+"Map");
                                CopyTextureData(source,reference,p+"BlendMask",p+"BlendMask");
                                log.AppendLine("LEGACY REFERENCE: independent lilToon, same blend mask and ST, HDR gain folded into RGB");
                            }
                            else
                            {
                                // Independent CPU swizzle into alpha. Legacy shader then uses white RGB and this alpha.
                                var converted=values.Select(v=>new Color(1,1,1,inv==1?1-v[mode-1]:v[mode-1])).ToArray();
                                referenceMask=MakeMaskFixture(converted);
                                reference.SetTexture(p+"BlendMask",referenceMask);
                            }
                            a=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);b=CaptureMaterial(reference,rot);
                            log.AppendLine("MASK "+(varied?"spatial":"uniform")+" "+(slot==""?"first":"second")+" mode="+mode+" invert="+inv);
                            bool usable=CompareCapture(a,repeat,b,folder+"/"+total+".png",log);
                            string feature=slot==""?"Emission":"Emission2nd";
                            bool effect=FeatureDelta(source,reference,a,b,feature,rot,log);
                            bool spatialOk=!varied||SpatialMaskResponse(source,a,feature,rot,log);
                            bool ok=usable&&effect&&spatialOk&&DualPixelParity(a,b);
                            log.AppendLine("MASK CHANNEL "+(ok?"PASS":"HOLD"));
                            if(ok){if(varied)spatialPassed++;else uniformPassed++;}
                        }
                        catch(Exception e){log.AppendLine("MASK HOLD: "+e.Message);}
                        finally
                        {
                            if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);
                            if(source)DestroyImmediate(source);if(reference)DestroyImmediate(reference);
                            if(mask)DestroyImmediate(mask);if(referenceMask)DestroyImmediate(referenceMask);
                        }
                    }
                }
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                log.AppendLine("Legacy spatial reference uses installed lilToon. Selected-channel reference remains CPU-swizzled alpha on the same blend-mask sampler.");
                log.AppendLine("UNIFORM MASK PASS "+uniformPassed+"/18 / SPATIAL MASK PASS "+spatialPassed+"/18");
                log.AppendLine("MASK CHANNEL PASS "+(uniformPassed+spatialPassed)+"/36 / attempted="+total+" / opaque additive; other variants and operators not certified.");
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void NativeGainVariantFixture()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / native HDR gain render-mode fixture\n");
            string folder=null;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("Built-in GPU required");
                folder=NewFolder("GainVariantFixture");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                var names=new[]{NN,"Hidden/NNToonOutline","Hidden/NNToonCutout","Hidden/NNToonCutoutOutline",
                    "Hidden/NNToonTransparent","Hidden/NNToonTransparentOutline","Hidden/NNToonGlobalMaskArrayPilot",
                    "Hidden/NNToonRGBANormalArrayPilot","Hidden/NNToonRGBAAlbedoArrayPilot"};
                int passed=0;
                var rot=Quaternion.Euler(35,-35,0);
                foreach(string name in names)
                {
                    Material source=null,folded=null,neutral=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null;
                    try
                    {
                        source=new Material(Resolve(name));
                        if(Number(source,"_NNEmissionGain")!=1||Number(source,"_NNEmission2ndGain")!=1)
                            throw new InvalidOperationException("Non-neutral default");
                        SetProbeFeature(source,"Shadow",null);SetProbeFeature(source,"Emission",null);
                        SetNumber(source,"_UseEmission2nd",1,true);SetNumber(source,"_Emission2ndBlendMode",1,true);
                        SetNumber(source,"_Emission2ndBlend",.6f,false);
                        source.SetColor("_Emission2ndColor",new Color(.4f,.2f,.1f,.8f));
                        neutral=new Material(source);
                        SetNumber(source,"_NNEmissionGain",2.5f,false);SetNumber(source,"_NNEmission2ndGain",3f,false);
                        folded=new Material(neutral);
                        foreach(string p in new[]{"_EmissionColor","_Emission2ndColor"})
                        {
                            var col=neutral.GetColor(p);float gain=p=="_EmissionColor"?2.5f:3f;
                            folded.SetColor(p,new Color(col.r*gain,col.g*gain,col.b*gain,col.a));
                        }
                        a=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);b=CaptureMaterial(folded,rot);
                        baseline=CaptureMaterial(neutral,rot);
                        log.AppendLine("VARIANT "+name+" / default gain 1,1");
                        bool usable=CompareCapture(a,repeat,b,folder+"/"+Array.IndexOf(names,name)+".png",log);
                        bool first=FeatureDelta(source,folded,a,b,"Emission",rot,log);
                        bool second=FeatureDelta(source,folded,a,b,"Emission2nd",rot,log);
                        var aa=a.GetPixels();var bb=baseline.GetPixels();
                        double response=0;int n=0,invalid=0;
                        for(int i=0;i<aa.Length;i++)if(Inner(i))
                        {
                            if(!Finite(aa[i])||!Finite(bb[i])){invalid++;continue;}
                            response+=Delta(aa[i],bb[i]);n++;
                        }
                        double mean=response/Math.Max(1,n);
                        bool ok=usable&&first&&second&&DualPixelParity(a,b)&&n>0&&invalid==0&&mean>.002;
                        log.AppendLine("VARIANT GAIN "+(ok?"PASS":"HOLD")+" / gain vs neutral response="+F(mean)+" / invalid="+invalid);
                        if(ok)passed++;
                    }
                    catch(Exception e){log.AppendLine("VARIANT HOLD "+name+" / "+e.Message);}
                    finally
                    {
                        if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);
                        if(source)DestroyImmediate(source);if(folded)DestroyImmediate(folded);if(neutral)DestroyImmediate(neutral);
                    }
                }
                log.AppendLine("GAIN VARIANTS PASS "+passed+"/"+names.Length+" / default opaque-alpha fixture; array features disabled, transparency/outline edge semantics not certified.");
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally{if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}}
            Finish(log);
        }

        private void NativeGainAndOptimizerTest()
        {
            var log=new StringBuilder("NN Toon / alpha.95 / native HDR gain and optimizer fixture\n");
            string folder=null;
            Material source=null,folded=null,copy=null;
            Texture2D a=null,b=null,repeat=null;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("Built-in GPU required");
                folder=NewFolder("GainOptimizerFixture");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                source=new Material(Resolve(NN));
                SetProbeFeature(source,"Shadow",null);
                SetProbeFeature(source,"Emission",null);
                SetNumber(source,"_NNEmissionGain",2.5f,false);
                SetNumber(source,"_UseEmission2nd",1,true);
                SetNumber(source,"_Emission2ndBlendMode",1,true);
                SetNumber(source,"_Emission2ndBlend",.6f,false);
                source.SetColor("_Emission2ndColor",new Color(.4f,.2f,.1f,.8f));
                SetNumber(source,"_NNEmission2ndGain",3f,false);
                folded=new Material(source);
                SetNumber(folded,"_NNEmissionGain",1,false);
                var color=source.GetColor("_EmissionColor");
                folded.SetColor("_EmissionColor",new Color(color.r*2.5f,color.g*2.5f,color.b*2.5f,color.a));
                SetNumber(folded,"_NNEmission2ndGain",1,false);
                var color2=source.GetColor("_Emission2ndColor");
                folded.SetColor("_Emission2ndColor",new Color(color2.r*3,color2.g*3,color2.b*3,color2.a));
                var rot=Quaternion.Euler(35,-35,0);
                a=CaptureMaterial(source,rot);repeat=CaptureMaterial(source,rot);b=CaptureMaterial(folded,rot);
                log.AppendLine("DUAL NATIVE GAIN vs RGB-folded reference (2.5 and 3)");
                bool good=CompareCapture(a,repeat,b,folder+"/NativeGain.png",log);
                log.AppendLine("Native gain capture valid="+good);
                DestroyImmediate(b);b=null;
                var clips=NNOptimizerPlanner.ProjectClips();
                foreach(bool profile in new[]{false,true})
                {
                    string tag=profile?"UnusedProfile":"NoRGBANormal";
                    try
                    {
                        if(!NNOptimizerPlanner.CanStrip(source,clips,profile))
                        {log.AppendLine("OPTIMIZER HOLD: "+tag+" / state or project animation risk");continue;}
                        copy=NNGlobalMaskArrayBuilder.CopyTyped(source,Resolve(NNOptimizerPlanner.TargetShader(profile)));
                        if(!copy.HasProperty("_NNEmissionGain")||Number(copy,"_NNEmissionGain")!=2.5f||!copy.HasProperty("_NNEmission2ndGain")||Number(copy,"_NNEmission2ndGain")!=3f||
                           copy.renderQueue!=source.renderQueue||!new HashSet<string>(copy.shaderKeywords).SetEquals(source.shaderKeywords))
                            throw new InvalidOperationException("Gain/queue/keyword readback mismatch");
                        b=CaptureMaterial(copy,rot);
                        log.AppendLine("OPTIMIZER: "+tag+" / gain retained");
                        bool valid=CompareCapture(a,repeat,b,folder+"/"+tag+".png",log);
                        log.AppendLine("Optimizer capture valid="+valid);
                    }
                    catch(Exception e){log.AppendLine("OPTIMIZER HOLD: "+tag+" / "+e.Message);}
                    finally{if(b)DestroyImmediate(b);b=null;if(copy)DestroyImmediate(copy);copy=null;}
                }
                log.AppendLine("Transient test only. No avatar, material asset or build mutation; no GPU timing.");
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);
                if(copy)DestroyImmediate(copy);if(source)DestroyImmediate(source);if(folded)DestroyImmediate(folded);
                if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }

        private void RenderLatestFixture()
        {
            var log=new StringBuilder("NN Cross Converter / alpha.95 / HDR isolated measurement\n");
            string output=null;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("Built-in GPU required");
                output=NewFolder("HDRComparison");
                log.AppendLine("Output: "+output+" / color space="+QualitySettings.activeColorSpace+" / GPU="+SystemInfo.graphicsDeviceType);
                log.AppendLine("Direct camera -> ARGBFloat -> RGBAFloat; synchronous compilation for each capture. PNG tone mapped; EXR float raw.");
                if(!CaptureControl(log))throw new InvalidOperationException("Capture control failed; no shader parity measurement");
                var dirs=AssetDatabase.GetSubFolders(Root).Where(x=>x.Contains("/SemanticFixture_")).OrderByDescending(x=>System.IO.Directory.GetLastWriteTimeUtc(x)).ToArray();
                Texture2D normal=dirs.Length==0?null:AssetDatabase.LoadAssetAtPath<Texture2D>(dirs[0]+"/NormalTest.png");
                if(!normal)log.AppendLine("Normal fixture missing; normal case held. Run semantic fixture if needed.");
                int count=0,usable=0;
                foreach(string feature in new[]{"Base","Normal","Emission","EmissionHDR","Shadow","MatCap"})
                    for(int i=0;i<Shaders.Length;i++)
                        for(int j=0;j<Shaders.Length;j++)
                        {
                            if(i==j)continue;
                            if(feature=="Normal"&&!normal)continue;
                            Material a=null,b=null;Texture2D x=null,y=null,z=null,w=null;
                            string id=feature+"_"+i+"_to_"+j;
                            try
                            {
                                a=new Material(Resolve(Shaders[i]));
                                bool lit=feature!="Base";
                                if(lit)SetProbeFeature(a,"Shadow",normal);
                                SetProbeFeature(a,feature,normal);
                                if(feature=="MatCap")MatcapProbe(a);
                                var notes=new List<string>();b=ConvertBase(a,Resolve(Shaders[j]),notes,lit);
                                if(feature=="MatCap"&&notes.Any(n=>n.StartsWith("MATCAP BLEND DATA CANDIDATE")))
                                {
                                    bool dp=b.shader.name==Poi;
                                    SetNumber(b,dp?"_MatcapEnable":"_UseMatCap",1,true);
                                    if(dp)b.EnableKeyword("POI_MATCAP0");
                                    notes.Add("MATCAP TEST ACTIVATION: transient diagnostic only");
                                }
                                log.AppendLine(id+" / "+string.Join(" | ",notes));
                                // Keep identical paired lighting. Source response recorded separately.
                                var rot=Quaternion.Euler(35,-35,0);
                                x=CaptureMaterial(a,rot);y=CaptureMaterial(a,rot);z=CaptureMaterial(b,rot);
                                w=CaptureMaterial(a,Quaternion.Euler(65,70,0));
                                var xx=x.GetPixels();var ww=w.GetPixels();double d=0;int n=0;
                                for(int k=0;k<xx.Length;k++)if(Inner(k)&&Finite(xx[k])&&Finite(ww[k])){d+=Delta(xx[k],ww[k]);n++;}
                                log.AppendLine("Source light response: "+F(d/Math.Max(1,n)));
                                bool good=CompareCapture(x,y,z,output+"/"+id+".png",log,feature=="Base");
                                if(feature=="Normal"||feature=="Emission"||feature=="EmissionHDR"||feature=="MatCap")FeatureDelta(a,b,x,z,feature,rot,log);
                                count++;if(good)usable++;
                            }
                            catch(Exception e){log.AppendLine("HOLD: "+id+" / "+e.Message);}
                            finally{if(x)DestroyImmediate(x);if(y)DestroyImmediate(y);if(z)DestroyImmediate(z);if(w)DestroyImmediate(w);if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);}
                        }
                log.AppendLine("Completed: "+count+"/36 / usable diagnostics: "+usable+" / no parity certification.");
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally
            {
                if(output!=null){System.IO.File.WriteAllText(output+"/Report.txt",log.ToString());AssetDatabase.Refresh();}
            }
            Finish(log);
        }


        private static string DescribeProbe(Material m)
        {
            var s=new StringBuilder(m.shader.name+" / queue="+m.renderQueue+" / passes="+m.passCount);
            foreach(string p in new[]{"_lilToonVersion","_Mode","_LightingMode","_AsUnlit","_UseShadow","_UseBumpMap","_UseEmission","_EnableEmission","_LightMinLimit","_LightMaxLimit","_LightingCapEnabled","_LightingCap","_LightingMinLightBrightness","_Cull","_ZWrite"})
                if(m.HasProperty(p))s.Append(" / "+p+"="+Number(m,p));
            s.Append(" / keywords="+string.Join(",",m.shaderKeywords));
            for(int i=0;i<m.passCount;i++)s.Append(" / pass["+i+"]="+m.GetPassName(i));
            return s.ToString();
        }
        private void FeatureToggleDiagnostics()
        {
            var log=new StringBuilder("NN Cross Converter / alpha.95 / synchronous feature diagnostics\n");
            string folder=null;
            try
            {
                if(GraphicsSettings.currentRenderPipeline!=null||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("Built-in GPU required");
                folder=NewFolder("FeatureToggleDiagnostics");
                log.AppendLine("Sync capture: ShaderUtil.allowAsyncCompilation=false during Camera.Render; restored after each capture.");
                if(!CaptureControl(log))throw new InvalidOperationException("Control failed");
                var dirs=AssetDatabase.GetSubFolders(Root).Where(x=>x.Contains("/SemanticFixture_")).OrderByDescending(x=>System.IO.Directory.GetLastWriteTimeUtc(x)).ToArray();
                Texture2D normal=dirs.Length==0?null:AssetDatabase.LoadAssetAtPath<Texture2D>(dirs[0]+"/NormalTest.png");
                int completed=0;
                foreach(string name in Shaders)
                {
                    Material baseline=null;
                    Texture2D baseImage=null,repeat=null;
                    try
                    {
                        baseline=new Material(Resolve(name));
                        SetProbeFeature(baseline,"Base",normal);
                        // Deliberately enable shadows for lit normal response in the diagnostic.
                        SetProbeFeature(baseline,"Shadow",normal);
                        log.AppendLine("BASELINE: "+DescribeProbe(baseline));
                        var rot=Quaternion.Euler(35,-35,0);
                        baseImage=CaptureMaterial(baseline,rot);repeat=CaptureMaterial(baseline,rot);
                        foreach(string feature in new[]{"Normal","Emission","Shadow"})
                        {
                            Material variant=null;
                            Texture2D image=null;
                            try
                            {
                                if(feature=="Normal"&&!normal){log.AppendLine("HOLD normal fixture missing");continue;}
                                variant=new Material(baseline);
                                if(feature=="Shadow")
                                {
                                    if(name==Poi)
                                    {
                                        SetNumber(variant,"_LightingMode",5,true);
                                        foreach(string kw in variant.shaderKeywords.Where(k=>k.StartsWith("_LIGHTINGMODE_",StringComparison.Ordinal)).ToArray())variant.DisableKeyword(kw);
                                        variant.EnableKeyword("_LIGHTINGMODE_FLAT");
                                    }
                                    else SetNumber(variant,"_UseShadow",0,true);
                                }
                                else SetProbeFeature(variant,feature,normal);
                                log.AppendLine(feature+" / "+DescribeProbe(variant));
                                image=CaptureMaterial(variant,rot);
                                var aa=baseImage.GetPixels();var bb=image.GetPixels();
                                double sum=0;int n=0,cyan=0,invalid=0;
                                for(int i=0;i<aa.Length;i++)if(Inner(i))
                                {
                                    if(!Finite(aa[i])||!Finite(bb[i])){invalid++;continue;}
                                    if(IsCyan(aa[i])||IsCyan(bb[i]))cyan++;
                                    sum+=Delta(aa[i],bb[i]);n++;
                                }
                                log.AppendLine((cyan>0||invalid>0?"TOGGLE HOLD":sum/Math.Max(1,n)>.002?"TOGGLE RESPONSE":"TOGGLE NO RESPONSE")+
                                    ": "+name+" / "+feature+" / mean="+F(sum/Math.Max(1,n))+" / cyan="+cyan+" / invalid="+invalid);
                                CompareCapture(baseImage,repeat,image,folder+"/"+Array.IndexOf(Shaders,name)+"_"+feature+".png",log);
                                completed++;
                            }
                            catch(Exception e){log.AppendLine("HOLD "+name+" "+feature+" / "+e.Message);}
                            finally{if(image)DestroyImmediate(image);if(variant)DestroyImmediate(variant);}
                        }
                    }
                    catch(Exception e){log.AppendLine("HOLD "+name+" / "+e.Message);}
                    finally{if(baseImage)DestroyImmediate(baseImage);if(repeat)DestroyImmediate(repeat);if(baseline)DestroyImmediate(baseline);}
                }
                log.AppendLine("Completed feature toggles: "+completed+"/9. Shadow uses different lighting presets for Poi; not isolated boolean equivalence.");
            }
            catch(Exception e){log.AppendLine("BLOCK: "+e.Message);}
            finally{if(folder!=null){System.IO.File.WriteAllText(folder+"/Report.txt",log.ToString());AssetDatabase.Refresh();}}
            Finish(log);
        }

        private static void CopyMatcapBlendCandidate(Material source,Material copy,List<string> notes)
        {
            bool sp=source.shader.name==Poi,dp=copy.shader.name==Poi;
            if(sp==dp)return;
            var poi=sp?source:copy;
            if(!IsAuditedPoi(poi)){notes?.Add("MATCAP BLEND HOLD: version");return;}
            // A single operator only; preserve destination enable/keyword. The lighting
            // stage, view-space sampling and masks differ, so this is not a render mapping.
            string[] factors={"_MatcapReplace","_MatcapAdd","_MatcapScreen","_MatcapMultiply"};
            if(sp)
            {
                if(Number(source,"_MatcapEnable")!=1 || Number(source,"_MatcapIntensity")!=1 ||
                   !Zero(source,"_MatcapMixed","_MatcapAddToLight","_MatcapEmissionStrength"))
                {notes?.Add("MATCAP BLEND HOLD: disabled or mixed/intensity/emission");return;}
                var active=Enumerable.Range(0,4).Where(i=>Number(source,factors[i])!=0).ToArray();
                if(active.Length!=1){notes?.Add("MATCAP BLEND HOLD: multiple/no operators");return;}
                float v=Number(source,factors[active[0]]);
                if(v<0||v>1){notes?.Add("MATCAP BLEND HOLD: factor range");return;}
                SetNumber(copy,"_MatCapBlendMode",active[0],true);
                SetNumber(copy,"_MatCapBlend",v,false);
            }
            else
            {
                float mode=Number(source,"_MatCapBlendMode"),v=Number(source,"_MatCapBlend");
                if(Number(source,"_UseMatCap")!=1||mode!=Mathf.Floor(mode)||mode<0||mode>3||v<0||v>1)
                {notes?.Add("MATCAP BLEND HOLD: disabled or unsupported operator");return;}
                for(int i=0;i<4;i++)SetNumber(copy,factors[i],i==(int)mode?v:0,false);
                SetNumber(copy,"_MatcapIntensity",1,false);
            }
            notes?.Add("MATCAP BLEND DATA CANDIDATE: single operator weight; activation unchanged, UV/light stage/masks not certified");
        }

        private void ShadowFixture()
        {
            var log = new StringBuilder("NN Cross Converter / alpha.95 / multilayer shadow fixture\n");
            int passed=0;
            foreach(string dst in new[]{Lil,NN})
            {
                Material source=null,copy=null;
                try
                {
                    source=new Material(Resolve(Poi));
                    if(!IsAuditedPoi(source)) throw new InvalidOperationException("Poiyomi version not audited");
                    SetNumber(source,"_LightingMode",1,true);
                    foreach(string kw in source.shaderKeywords.Where(k=>k.StartsWith("_LIGHTINGMODE_",StringComparison.Ordinal)).ToArray()) source.DisableKeyword(kw);
                    source.EnableKeyword("_LIGHTINGMODE_MULTILAYER_MATH");
                    if(!source.IsKeywordEnabled("_LIGHTINGMODE_MULTILAYER_MATH")) throw new InvalidOperationException("Multilayer keyword readback");
                    source.SetColor("_ShadowColor",new Color(.3f,.5f,.8f,1));
                    SetNumber(source,"_ShadowBorder",.42f,false);
                    SetNumber(source,"_ShadowBlur",.17f,false);
                    var notes=new List<string>();
                    copy=ConvertBase(source,Resolve(dst),notes);
                    if(!notes.Any(n=>n.StartsWith("SHADOW DATA PASS"))) throw new InvalidOperationException("Shadow data not copied");
                    passed++;log.AppendLine("DATA PASS: "+Poi+" -> "+dst);
                    foreach(var note in notes)log.AppendLine("  "+note);
                }
                catch(Exception e){log.AppendLine("HOLD: "+dst+" / "+e.Message);}
                finally{if(copy)DestroyImmediate(copy);if(source)DestroyImmediate(source);}
            }
            log.AppendLine("Multilayer source: "+passed+"/2; destination Poi preset changes remain disabled. Shadow equations and actual rendering unverified.");
            Finish(log);
        }

        private void OptimizerRenderProbe()
        {
            var log=new StringBuilder("NN Optimizer / alpha.95 / isolated comparison\n");
            Material copy=null;Texture2D a=null,b=null,repeat=null;
            try
            {
                if(!material||!confirmed||!EditorUtility.IsPersistent(material)||EditorUtility.IsDirty(material)) throw new InvalidOperationException("Select a saved NN material");
                if(GraphicsSettings.currentRenderPipeline!=null || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) throw new InvalidOperationException("Built-in GPU preview required");
                var clips=NNOptimizerPlanner.ProjectClips();
                bool profile=NNOptimizerPlanner.CanStrip(material,clips,true);
                if(!profile&&!NNOptimizerPlanner.CanStrip(material,clips,false)) throw new InvalidOperationException("Optimizer eligibility/animation checks held");
                copy=NNGlobalMaskArrayBuilder.CopyTyped(material,Resolve(NNOptimizerPlanner.TargetShader(profile)));
                if(!copy||copy.GetColor("_Color")!=material.GetColor("_Color")||copy.renderQueue!=material.renderQueue||
                    !new HashSet<string>(copy.shaderKeywords).SetEquals(material.shaderKeywords)) throw new InvalidOperationException("Copy state check failed");
                string folder=NewFolder("OptimizerRenderComparison");
                if(!CaptureControl(log))throw new InvalidOperationException("Capture control failed");
                var rot=Quaternion.Euler(35,-35,0);
                a=CaptureMaterial(material,rot);repeat=CaptureMaterial(material,rot);b=CaptureMaterial(copy,rot);
                bool valid=CompareCapture(a,repeat,b,folder+"/Comparison.png",log);
                log.AppendLine("Optimizer capture valid: "+valid+"; flat material held unless independently established expected.");
                log.AppendLine("Profile: "+(profile?"unused features":"RGBA normal")+" / "+folder+" / no original asset or renderer writes.");
                log.AppendLine("Image comparison only; not GPU timing or isolated VRChat build proof.");
                AssetDatabase.Refresh();
            }
            catch(Exception e){log.AppendLine("HOLD: "+e.Message);}
            finally{if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);if(repeat)DestroyImmediate(repeat);if(copy)DestroyImmediate(copy);}
            Finish(log);
        }

        private static string NewFolder(string label)
        {
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "NN_CrossShaderPreview");
            string guid = AssetDatabase.CreateFolder(Root, label + "_" + Guid.NewGuid().ToString("N"));
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("保存フォルダ作成失敗");
            return AssetDatabase.GUIDToAssetPath(guid);
        }
        private static string Safe(string name)
        {
            string result = string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_'));
            return result.Length > 60 ? result.Substring(0, 60) : result;
        }
        private void Finish(StringBuilder log) { report = log.ToString(); if(!runningValidationSuite) Debug.Log(report); }

        private void Generate()
        {
            var log = new StringBuilder("NN Cross Converter / alpha.95 / PARTIAL ONLY\n");
            int generated = 0, held = 0, same = 0;
            try
            {
                var dst = Resolve(Shaders[destination]);
                var sources = new HashSet<Material>();
                if (material) sources.Add(material);
                if (avatar)
                    foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials) if (m) sources.Add(m);
                string folder = null;
                foreach (var source in sources.OrderBy(m => m.name))
                {
                    Material copy = null; string saved = null;
                    try
                    {
                        if (source.shader == dst) { same++; log.AppendLine("SAME: " + source.name); continue; }
                        if (!EditorUtility.IsPersistent(source) || EditorUtility.IsDirty(source))
                            throw new InvalidOperationException("元マテリアルを保存してください");
                        var notes = new List<string>();
                        copy = ConvertBase(source, dst, notes);
                        if (folder == null) folder = NewFolder("Partial_NotForApply");
                        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + Safe(source.name) + "_PARTIAL.mat");
                        AssetDatabase.CreateAsset(copy, path); saved = path;
                        AssetDatabase.SaveAssetIfDirty(copy);
                        generated++;
                        log.AppendLine("PARTIAL: " + source.name + " / " + source.shader.name + " -> " + dst.name + " / " + path);
                        foreach (var note in notes) log.AppendLine("  " + note);
                        log.AppendLine("  Other source declarations not certified (includes conditional normal activation): " +
                            Enumerable.Range(0, source.shader.GetPropertyCount()).Select(i => source.shader.GetPropertyName(i))
                            .Distinct().Count(p => p != "_Color" && p != "_MainTex" && p != "_BumpMap" && p != "_BumpScale" && p != "_EmissionColor" && p != "_EmissionMap" && p != (source.shader.name == Poi ? "_MatcapColor" : "_MatCapColor") && p != (source.shader.name == Poi ? "_Matcap" : "_MatCapTex") && !IntegerStates.Contains(p) && !OffsetStates.Contains(p)));
                    }
                    catch (Exception e) { if (saved != null) AssetDatabase.DeleteAsset(saved); held++; log.AppendLine("KEEP: " + source.name + " / " + e.Message); }
                    finally { if (copy && !EditorUtility.IsPersistent(copy)) DestroyImmediate(copy); }
                }
            }
            catch (Exception e) { log.AppendLine("BLOCK: " + e.Message); }
            log.AppendLine("Partial copies: " + generated + " / Held: " + held + " / Same: " + same);
            log.AppendLine("元マテリアル・Renderer・AnimationClip未変更。全機能変換・描画一致・自動適用は未対応。");
            Finish(log);
        }


        private void SelfTest()
        {
            var log = new StringBuilder("NN Cross Converter / alpha.95 / self-test\n");
            int passed = 0, held = 0, switchHeld = 0, switchPassed = 0;
            var tex = new Texture2D(2, 2);
            try
            {
                foreach (string src in Shaders)
                    foreach (string dst in Shaders)
                    {
                        if (src == dst) continue;
                        Material source = null, copy = null;
                        try
                        {
                            source = new Material(Resolve(src)); RequireOpaque(source);
                            source.SetColor("_Color", new Color(.3f, .6f, .9f, 1));
                            source.SetTexture("_MainTex", tex);
                            source.SetTextureScale("_MainTex", new Vector2(2, 3));
                            source.SetTextureOffset("_MainTex", new Vector2(.2f, .4f));
                            SetNumber(source, "_Cull", 0, true);
                            SetNumber(source, "_ZWrite", 1, true);
                            SetNumber(source, "_ZTest", 3, true);
                            SetNumber(source, "_StencilRef", 7, true);
                            SetNumber(source, "_OffsetFactor", 1.25f, false);
                            source.renderQueue = 2017;
                            RequireNormalTexture(source);
                            source.SetTexture("_BumpMap", tex);
                            source.SetTextureScale("_BumpMap", new Vector2(1.5f, 2.5f));
                            source.SetTextureOffset("_BumpMap", new Vector2(.1f, .3f));
                            SetNumber(source, "_BumpScale", .75f, false);
                            if (src != Poi) SetNumber(source, "_UseBumpMap", 1, true);
                            source.SetColor("_EmissionColor", new Color(.2f,.4f,.8f,1));
                            source.SetTexture("_EmissionMap", tex);
                            source.SetTextureScale("_EmissionMap", new Vector2(1.2f, .8f));
                            source.SetColor(src == Poi ? "_MatcapColor" : "_MatCapColor", new Color(.7f,.3f,.2f,1));
                            source.SetTexture(src == Poi ? "_Matcap" : "_MatCapTex", tex);
                            var notes = new List<string>();
                            copy = ConvertBase(source, Resolve(dst), notes);
                            passed++; log.AppendLine("PASS: " + src + " -> " + dst);
                            foreach (var note in notes) log.AppendLine("  " + note);
                            if (src == Poi || dst == Poi) switchHeld++; else switchPassed++;
                        }
                        catch (Exception e) { held++; log.AppendLine("HOLD: " + src + " -> " + dst + " / " + e.Message); }
                        finally { if (copy) DestroyImmediate(copy); if (source) DestroyImmediate(source); }
                    }
            }
            finally { DestroyImmediate(tex); }
            log.AppendLine("PASS: " + passed + " / HOLD: " + held + " / Total: 6");
            // A negative range test should reject unsupported negative normal strength on Poiyomi.
            Material negative = null, negativeCopy = null;
            try
            {
                negative = new Material(Resolve(NN));
                SetNumber(negative, "_BumpScale", -1f, false);
                try
                {
                    negativeCopy = ConvertBase(negative, Resolve(Poi));
                    log.AppendLine("NEGATIVE CASE HOLD: negative normal strength accepted; check Poiyomi version/range");
                }
                catch (InvalidOperationException e)
                {
                    log.AppendLine((e.Message == "範囲外: _BumpScale" ? "NEGATIVE CASE PASS: " : "NEGATIVE CASE HOLD: ") + e.Message);
                }
            }
            catch (Exception e) { log.AppendLine("NEGATIVE CASE HOLD: " + e.Message); }
            finally { if (negativeCopy) DestroyImmediate(negativeCopy); if (negative) DestroyImmediate(negative); }
            log.AppendLine("Normal activation switch data: PASS " + switchPassed + " / HOLD " + switchHeld + " (only on successful data routes)");
            log.AppendLine("値の保持テストのみ。描画、機能全体、アニメーションの等価性は未検証。");
            Finish(log);
        }
    }
}
#endif
