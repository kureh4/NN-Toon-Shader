#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;

using Object = UnityEngine.Object;

namespace NNToon
{
    public partial class NNToonInspector
    {
        // alpha.34 visibility pilot: only expose controls on explicitly supported variants.
        private void DrawNNVisibilityGUI()
        {
            var targets = m_MaterialEditor.targets;
            if(targets.Length>0 && targets.All(t => t is Material mt && mt.HasProperty("_NNEmissionGain")))
            {
                EditorGUILayout.BeginVertical(boxOuter);
                EditorGUILayout.LabelField("発光拡張（BRP・対応描画モード）", customToggleFont);
                EditorGUILayout.HelpBox("マスクチャンネルは既存の発光ブレンドマスクを使用します。Legacy RGBA は従来の合成、R/G/B/A は選択成分だけで強度を制御します。", MessageType.Info);
                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,"_NNEmissionGain"),"第1発光 HDR強度");
                if(targets.All(t => t is Material mt && mt.HasProperty("_NNEmission2ndGain")))
                    m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,"_NNEmission2ndGain"),"第2発光 HDR強度");
                foreach(string slot in new[]{"","2nd"})
                {
                    string channel="_NNEmission"+slot+"MaskChannel", invert="_NNEmission"+slot+"MaskInvert";
                    if(!targets.All(t => t is Material mt && mt.HasProperty(channel) && mt.HasProperty(invert)))continue;
                    string label=slot==""?"第1発光":"第2発光";
                    var prop=MaterialEditor.GetMaterialProperty(targets,channel);
                    m_MaterialEditor.ShaderProperty(prop,label+" マスクチャンネル");
                    if(prop.hasMixedValue||prop.floatValue>0.5f)
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,invert),label+" マスク反転");
                    string lightMode="_NNEmission"+slot+"LightMode", lightThreshold="_NNEmission"+slot+"LightThreshold";
                    if(targets.All(t=>t is Material mt && mt.HasProperty(lightMode) && mt.HasProperty(lightThreshold)))
                    {
                        var mode=MaterialEditor.GetMaterialProperty(targets,lightMode);
                        m_MaterialEditor.ShaderProperty(mode,label+" 明るさ連動発光");
                        if(mode.hasMixedValue||mode.floatValue>0.5f)
                        {
                            string start="_NNEmission"+slot+"LightStart";
                            if(targets.All(t=>t is Material mt && mt.HasProperty(start)))
                            {
                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,start),label+" 明るさ範囲・下限");
                                if(targets.Any(t=>t is Material mt && mt.GetFloat(start)>mt.GetFloat(lightThreshold)-.01f))
                                    EditorGUILayout.HelpBox("下限は上限より0.01以上低くなるよう描画時に補正します。",MessageType.Warning);
                            }
                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,lightThreshold),label+" 明るさ範囲・上限");
                            EditorGUILayout.HelpBox("Dark: 下限以下で最大、上限以上で消灯。Bright: 下限以下で消灯、上限以上で最大。範囲内は線形補間。lilToonの有効照明値を参照します。",MessageType.Info);
                        }
                    }
                }
                EditorGUILayout.EndVertical();
            }
            if(targets.Length>0 && targets.All(t=>t is Material mt && mt.shader.name!="Hidden/NNToonOptimizerUnusedProfile" && mt.HasProperty("_NNEmission3rdEnabled") && mt.HasProperty("_NNEmission4thEnabled")))
            {
                EditorGUILayout.BeginVertical(boxOuter);
                EditorGUILayout.LabelField("追加発光（Opaque本体・加算）",customToggleFont);
                EditorGUILayout.HelpBox("第3・第4発光は既存のGlobal Maskを再利用します。マスクOFFまたはGlobal Mask無効時は全体に発光します。輪郭線・透明系は対象外。",MessageType.Info);
                foreach(string slot in new[]{"3rd","4th"})
                {
                    string prefix="_NNEmission"+slot, label=slot=="3rd"?"第3発光":"第4発光";
                    var extraLayerEnabled=MaterialEditor.GetMaterialProperty(targets,prefix+"Enabled");
                    bool previous=EditorGUI.showMixedValue;
                    EditorGUI.showMixedValue=extraLayerEnabled.hasMixedValue;
                    EditorGUI.BeginChangeCheck();
                    bool next=EditorGUILayout.Toggle(label,extraLayerEnabled.floatValue>0.5f);
                    if(EditorGUI.EndChangeCheck())
                    {
                        m_MaterialEditor.RegisterPropertyChangeUndo(label);
                        extraLayerEnabled.floatValue=next?1f:0f;
                    }
                    EditorGUI.showMixedValue=previous;
                    if(!extraLayerEnabled.hasMixedValue&&extraLayerEnabled.floatValue<=0.5f)continue;
                    m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,prefix+"Color"),label+" HDRカラー");
                    m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,prefix+"Gain"),label+" 強度");
                    if(targets.All(t=>t is Material mt && mt.HasProperty(prefix+"Blink")))
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,prefix+"Blink"),label+" 点滅・脈動");
                    if(targets.All(t=>t is Material mt && mt.HasProperty(prefix+"LightMode") && mt.HasProperty(prefix+"LightStart") && mt.HasProperty(prefix+"LightThreshold")))
                    {
                        var extraLightMode=MaterialEditor.GetMaterialProperty(targets,prefix+"LightMode");
                        m_MaterialEditor.ShaderProperty(extraLightMode,label+" 明るさ連動発光");
                        if(extraLightMode.hasMixedValue||extraLightMode.floatValue>0.5f)
                        {
                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,prefix+"LightStart"),label+" 明るさ範囲・下限");
                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,prefix+"LightThreshold"),label+" 明るさ範囲・上限");
                            if(targets.Any(t=>t is Material mt && mt.GetFloat(prefix+"LightStart")>mt.GetFloat(prefix+"LightThreshold")-.01f))
                                EditorGUILayout.HelpBox("下限は上限より0.01以上低くなるよう描画時に補正します。",MessageType.Warning);
                        }
                    }
                    var channel=MaterialEditor.GetMaterialProperty(targets,"_NNGlobalMaskEmission"+slot+"Channel");
                    string[] choices={"Off","1R","1G","1B","1A","2R","2G","2B","2A","3R","3G","3B","3A","4R","4G","4B","4A"};
                    EditorGUI.showMixedValue=channel.hasMixedValue;
                    EditorGUI.BeginChangeCheck();
                    int index=EditorGUILayout.Popup(label+" グローバルマスク",Mathf.Clamp(Mathf.RoundToInt(channel.floatValue),0,16),choices);
                    if(EditorGUI.EndChangeCheck()&&index>=0)
                    {
                        m_MaterialEditor.RegisterPropertyChangeUndo(label+" マスク");
                        channel.floatValue=index;
                    }
                    EditorGUI.showMixedValue=previous;
                    string extraInvertProperty="_NNGlobalMaskEmission"+slot+"Invert";
                    if(targets.All(t=>t is Material mt && mt.HasProperty(extraInvertProperty)) &&
                       (channel.hasMixedValue||channel.floatValue>0f))
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,extraInvertProperty),label+" マスク反転");
                    string extraStrengthProperty="_NNGlobalMaskEmission"+slot+"Strength";
                    if(targets.All(t=>t is Material mt && mt.HasProperty(extraStrengthProperty)) &&
                       (channel.hasMixedValue||channel.floatValue>0f))
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,extraStrengthProperty),label+" マスク強度");
                    if(channel.floatValue>12f||channel.hasMixedValue)
                        EditorGUILayout.HelpBox("Mask 4はGlobal Mask配列対応版のみ。通常版ではマスクなしになります。",MessageType.Warning);
                }
                EditorGUILayout.EndVertical();
            }
            string[] depthRimProperties={"_NNDepthRimEnabled","_NNDepthRimColor","_NNDepthRimWidth","_NNDepthRimThreshold","_NNDepthRimSoftness","_NNDepthRimGain"};
            if(targets.Length>0&&targets.All(t=>t is Material mt&&mt.shader.name!="Hidden/NNToonOptimizerUnusedProfile"&&depthRimProperties.All(p=>mt.HasProperty(p))))
            {
                EditorGUILayout.BeginVertical(boxOuter);
                EditorGUILayout.LabelField("Depth Rim / 深度リム（試験版）",customToggleFont);
                var depthRimEnabled=MaterialEditor.GetMaterialProperty(targets,depthRimProperties[0]);
                using(new EditorGUI.DisabledScope(true)) m_MaterialEditor.ShaderProperty(depthRimEnabled,"深度リム（描画停止中）");
                if(depthRimEnabled.hasMixedValue||depthRimEnabled.floatValue>.5f)
                {
                    string[] depthRimLabels={"HDRカラー","幅（px）","深度差（m）","柔らかさ（m）","強度"};
                    for(int depthRimIndex=1;depthRimIndex<depthRimProperties.Length;depthRimIndex++)
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,depthRimProperties[depthRimIndex]),depthRimLabels[depthRimIndex-1]);
                    EditorGUILayout.HelpBox("alpha.95 復旧版：テクスチャ参照上限超過のため深度リム描画を一時停止中。設定値は保持されます。",MessageType.Warning);
                }
                EditorGUILayout.EndVertical();
            }
            string[] backlightProperties={"_NNGlobalMaskBacklightChannel","_NNBacklightInvert","_NNBacklightBias","_NNBacklightMaskStrength"};
            if(targets.Length>0 && targets.All(t=>t is Material mt && mt.shader.name!="Hidden/NNToonOptimizerUnusedProfile" && backlightProperties.All(p=>mt.HasProperty(p)) && mt.HasProperty("_UseBacklight")))
            {
                var backlightEnabled=MaterialEditor.GetMaterialProperty(targets,"_UseBacklight");
                if(backlightEnabled.hasMixedValue||backlightEnabled.floatValue>0.5f)
                {
                    EditorGUILayout.BeginVertical(boxOuter);
                    EditorGUILayout.LabelField("逆光拡張 / 厚みマスク（Opaque本体）",customToggleFont);
                    var transmissionChannel=MaterialEditor.GetMaterialProperty(targets,backlightProperties[0]);
                    string[] transmissionChoices={"Off","1R","1G","1B","1A","2R","2G","2B","2A","3R","3G","3B","3A","4R","4G","4B","4A"};
                    bool previousMixed=EditorGUI.showMixedValue;
                    EditorGUI.showMixedValue=transmissionChannel.hasMixedValue;
                    EditorGUI.BeginChangeCheck();
                    int transmissionChoice=EditorGUILayout.Popup("透過マスク",Mathf.Clamp(Mathf.RoundToInt(transmissionChannel.floatValue),0,16),transmissionChoices);
                    if(EditorGUI.EndChangeCheck()&&transmissionChoice>=0)
                    {
                        m_MaterialEditor.RegisterPropertyChangeUndo("逆光透過マスク");
                        transmissionChannel.floatValue=transmissionChoice;
                    }
                    EditorGUI.showMixedValue=previousMixed;
                    if(transmissionChannel.hasMixedValue||transmissionChannel.floatValue>0)
                    {
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,backlightProperties[1]),"マスク反転");
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,backlightProperties[2]),"透過量補正");
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,backlightProperties[3]),"マスク強度");
                    }
                    EditorGUILayout.HelpBox("Global Maskの白い部分ほど逆光を通します。厚い部分が白いマップは反転してください。Global Maskが無効、またはOffの場合は従来の逆光になります。Mask 4は配列版のみ。独立したSSSではありません。",MessageType.Info);
                    EditorGUILayout.EndVertical();
                }
            }
            string[] pathProperties={"_NNPathEnabled","_NNPathSource","_NNGlobalMaskPathGradient","_NNGlobalMaskPathMask","_NNPathColor","_NNPathGain","_NNPathWidth","_NNPathSoftness","_NNPathSpeed","_NNPathPhase"};
            if(targets.Length>0 && targets.All(t=>t is Material mt && mt.shader.name!="Hidden/NNToonOptimizerUnusedProfile" && pathProperties.All(p=>mt.HasProperty(p))))
            {
                EditorGUILayout.BeginVertical(boxOuter);
                EditorGUILayout.LabelField("Pathing / 流れる発光（Opaque本体）",customToggleFont);
                var pathEnabled=MaterialEditor.GetMaterialProperty(targets,pathProperties[0]);
                m_MaterialEditor.ShaderProperty(pathEnabled,"Pathing");
                if(pathEnabled.hasMixedValue||pathEnabled.floatValue>0.5f)
                {
                    var pathSource=MaterialEditor.GetMaterialProperty(targets,pathProperties[1]);
                    m_MaterialEditor.ShaderProperty(pathSource,"経路入力");
                    string[] pathChoices={"Off","1R","1G","1B","1A","2R","2G","2B","2A","3R","3G","3B","3A","4R","4G","4B","4A"};
                    for(int pathIndex=2;pathIndex<=3;pathIndex++)
                    {
                        if(pathIndex==2&&!pathSource.hasMixedValue&&pathSource.floatValue!=2f)continue;
                        var pathChannel=MaterialEditor.GetMaterialProperty(targets,pathProperties[pathIndex]);
                        string pathLabel=pathIndex==2?"経路グラデーション":"表示範囲マスク";
                        bool oldMixed=EditorGUI.showMixedValue;
                        EditorGUI.showMixedValue=pathChannel.hasMixedValue;
                        EditorGUI.BeginChangeCheck();
                        int pathChoice=EditorGUILayout.Popup(pathLabel,Mathf.Clamp(Mathf.RoundToInt(pathChannel.floatValue),0,16),pathChoices);
                        if(EditorGUI.EndChangeCheck()&&pathChoice>=0)
                        {
                            m_MaterialEditor.RegisterPropertyChangeUndo(pathLabel);
                            pathChannel.floatValue=pathChoice;
                        }
                        EditorGUI.showMixedValue=oldMixed;
                        if(pathChannel.floatValue>12f||pathChannel.hasMixedValue)
                            EditorGUILayout.HelpBox("Mask 4は配列版のみ対応。無効な経路グラデーションは発光しません。",MessageType.Warning);
                    }
                    string[] pathLabels={"HDRカラー","発光強度","幅","境界の柔らかさ","速度（周/秒）","位相"};
                    for(int pathIndex=4;pathIndex<pathProperties.Length;pathIndex++)
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,pathProperties[pathIndex]),pathLabels[pathIndex-4]);
                    EditorGUILayout.HelpBox("UV0のX/YまたはGlobal Maskの線形グラデーションでループします。速度0で位相を手動制御。経路用マスクはGlobal Maskを有効にしてください。透明・輪郭線は未対応。",MessageType.Info);
                }
                EditorGUILayout.EndVertical();
            }
            string[] flipProperties={"_NNFlipbookEnabled","_NNFlipbookArray","_NNFlipbookFrameCount","_NNFlipbookMode","_NNFlipbookFrame","_NNFlipbookFPS","_NNFlipbookColor","_NNFlipbookGain","_NNFlipbookUV","_NNFlipbookBlendMode","_NNFlipbookInterpolate"};
            if(targets.Length>0&&targets.All(t=>t is Material mt&&flipProperties.All(p=>mt.HasProperty(p))))
            {
                EditorGUILayout.BeginVertical(boxOuter);
                EditorGUILayout.LabelField("Flipbook / 連番画像（配列版）",customToggleFont);
                var flipEnabled=MaterialEditor.GetMaterialProperty(targets,flipProperties[0]);
                m_MaterialEditor.ShaderProperty(flipEnabled,"Flipbook");
                if(flipEnabled.hasMixedValue||flipEnabled.floatValue>0.5f)
                {
                    var flipTexture=MaterialEditor.GetMaterialProperty(targets,flipProperties[1]);
                    EditorGUI.BeginChangeCheck();
                    m_MaterialEditor.ShaderProperty(flipTexture,"連番画像配列");
                    bool textureChanged=EditorGUI.EndChangeCheck();
                    bool mismatch=targets.Any(t=>t is Material mt&&mt.GetFloat(flipProperties[2])!=((mt.GetTexture(flipProperties[1]) is Texture2DArray a&&a.depth<=128)?a.depth:0));
                    if(textureChanged || (mismatch&&GUILayout.Button("配列のフレーム数を同期")))
                    {
                        m_MaterialEditor.RegisterPropertyChangeUndo("Flipbook フレーム数");
                        foreach(var t in targets)
                        {
                            var mt=(Material)t;
                            mt.SetFloat(flipProperties[2],mt.GetTexture(flipProperties[1]) is Texture2DArray a&&a.depth<=128?a.depth:0);
                            EditorUtility.SetDirty(mt);
                        }
                    }
                    var flipCount=MaterialEditor.GetMaterialProperty(targets,flipProperties[2]);
                    EditorGUILayout.LabelField("フレーム数",flipCount.hasMixedValue?"複数":flipCount.floatValue.ToString("0"));
                    if(mismatch)EditorGUILayout.HelpBox("配列変更後はフレーム数を同期してください。",MessageType.Warning);
                    string[] flipLabels={"再生モード","開始／手動フレーム（0始まり）","FPS（負数で逆再生）","HDRカラー","強度","UV Scale XY / Offset ZW","合成方式","フレーム補間"};
                    for(int flipIndex=3;flipIndex<flipProperties.Length;flipIndex++)
                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets,flipProperties[flipIndex]),flipLabels[flipIndex-3]);
                    EditorGUILayout.HelpBox("通常OpaqueからGlobal Mask配列マテリアルを生成して使用します。連番画像はねこねこツールから配列化。MainTexのサンプラーを共有。加算発光または照明を受けるRGBデカールを選択できます。補間ON時は隣接フレームをRGBAで混合します（通常1サンプル、補間中2サンプル）。透明シェーダーは未対応。",MessageType.Info);
                }
                EditorGUILayout.EndVertical();
            }
            string[] names = { "_NNVisibilityEnabled", "_NNVisibilityNormal", "_NNVisibilityMirrorVR",
                "_NNVisibilityMirrorDesktop", "_NNVisibilityCameraVR", "_NNVisibilityCameraDesktop", "_NNVisibilityScreenshot" };
            if(targets.Length == 0 || !targets.All(t => t is Material mt && names.All(p => mt.HasProperty(p)))) return;
            EditorGUILayout.BeginVertical(boxOuter);
            EditorGUILayout.LabelField("ミラー・カメラ表示制御", customToggleFont);
            EditorGUILayout.BeginVertical(boxInnerHalf);
            var enabled = MaterialEditor.GetMaterialProperty(targets, names[0]);
            m_MaterialEditor.ShaderProperty(enabled, "表示制御");
            if(enabled.hasMixedValue || enabled.floatValue > 0.5f)
            {
                string[] labels = { "通常表示", "VRミラー", "デスクトップミラー", "VRカメラ", "デスクトップカメラ", "スクリーンショット" };
                for(int i = 1; i < names.Length; i++)
                    m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(targets, names[i]), labels[i-1]);
                EditorGUILayout.HelpBox("試験機能：描画のみ制御します。配列・Optimizerコピーは設定を保持する設計です。影・特殊シェーダー・通常の変換は未検証です。", MessageType.Info);
            }
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndVertical();
        }

        private void DrawAdvancedGUI(Material material)
        {
            #if UNITY_2019_1_OR_NEWER
            edSet.searchKeyWord = EditorGUILayout.TextField(edSet.searchKeyWord, EditorStyles.toolbarSearchField);
            #else
            edSet.searchKeyWord = EditorGUILayout.TextField(edSet.searchKeyWord);
            #endif
            if(isLite)
            {
                //------------------------------------------------------------------------------------------------------------------------------
                // Base Setting
                DrawBaseSettings(material, sTransparentMode, sRenderingModeList, sRenderingModeListLite, sTransparentModeList);

                //------------------------------------------------------------------------------------------------------------------------------
                // Lighting
                DrawLightingSettings();

                //------------------------------------------------------------------------------------------------------------------------------
                // UV
                if(ShouldDrawBlock(PropertyBlock.UV))
                {
                    edSet.isShowMainUV = lilEditorGUI.Foldout(GetLoc("sMainUV"), edSet.isShowMainUV);
                    DrawMenuButton(GetLoc("sAnchorUVSetting"), PropertyBlock.UV);
                    if(edSet.isShowMainUV)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sMainUV"), customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorUVSetting"), PropertyBlock.UV);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        UVSettingGUI(mainTex, mainTex_ScrollRotate);
                        LocalizedProperty(shiftBackfaceUV);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // VRChat
                DrawVRCFallbackGUI(material);
                DrawNNVisibilityGUI();

                //------------------------------------------------------------------------------------------------------------------------------
                // Custom Properties
                if(isCustomShader)
                {
                    EditorGUILayout.Space();
                    GUILayout.Label(GetLoc("sCustomProperties"), boldLabel);
                    DrawCustomProperties(material);
                }

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Colors
                GUILayout.Label(GetLoc("sColors"), boldLabel);

                //------------------------------------------------------------------------------------------------------------------------------
                // Main Color
                if(ShouldDrawBlock(PropertyBlock.MainColor1st))
                {
                    edSet.isShowMain = lilEditorGUI.Foldout(GetLoc("sMainColorSetting"), edSet.isShowMain);
                    DrawMenuButton(GetLoc("sAnchorMainColor"), PropertyBlock.MainColor1st);
                    if(edSet.isShowMain)
                    {
                        //------------------------------------------------------------------------------------------------------------------------------
                        // Main
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(sMainColorBranch, customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorMainColor1"), PropertyBlock.MainColor1st);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        LocalizedPropertyTexture(mainColorRGBAContent, mainTex, mainColor);
                        if(isUseAlpha) lilEditorGUI.SetAlphaIsTransparencyGUI(mainTex);
                        if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiChromatize")))
                        {
                            var nnChroma = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiChromatize");
                            lilEditorGUI.DrawLine();
                            m_MaterialEditor.ShaderProperty(nnChroma, "Poiyomi / OKLab 色度補正");
                            if(nnChroma.hasMixedValue || nnChroma.floatValue != 0)
                                EditorGUILayout.HelpBox("追加の色度補正は描画時に適用されます。lilToon標準の焼き込みには含まれません。", MessageType.Info);
                        }
                        // NN extensions use native MaterialEditor controls; do not switch shader assets.
                        if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiHueEnabled")))
                        {
                            lilEditorGUI.DrawLine();
                            EditorGUILayout.LabelField("Poiyomi / OKLab 色相アニメーション", boldLabel);
                            var nnHueEnabled = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueEnabled");
                            m_MaterialEditor.ShaderProperty(nnHueEnabled, "有効");
                            if(nnHueEnabled.hasMixedValue || nnHueEnabled.floatValue > 0.5f)
                            {
                                EditorGUI.indentLevel++;
                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueMode"), "色相モード");
                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHue"), "色相");
                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueSpeed"), "回転速度（周/秒）");
                                EditorGUI.indentLevel--;
                            }
                            lilEditorGUI.DrawLine();
                            EditorGUILayout.LabelField("Poiyomi / RGBA カラーマスク", boldLabel);
                            var nnRGBA = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAEnabled");
                            m_MaterialEditor.ShaderProperty(nnRGBA, "有効");
                            if(nnRGBA.hasMixedValue || nnRGBA.floatValue > 0.5f)
                            {
                                EditorGUI.indentLevel++;
                                m_MaterialEditor.TexturePropertySingleLine(new GUIContent("RGBA マスク"), MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAMask"));
                                foreach(string channel in new[]{"R","G","B","A"})
                                {
                                    m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Color"), channel+" 色（Alpha = 強度）");
                                    var blendProperty = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Blend");
                                    var blendNames = new[]{"Normal / 通常", "Darken / 比較（暗）", "Multiply / 乗算", "Lighten / 比較（明）", "Screen / スクリーン", "Subtract / 減算", "Add / 加算", "Overlay / オーバーレイ", "Mixed / 混合"};
                                    var blendValues = new[]{0,1,2,5,6,7,8,9,20};
                                    int selectedBlend = System.Array.IndexOf(blendValues, (int)blendProperty.floatValue);
                                    bool oldMixed = EditorGUI.showMixedValue;
                                    EditorGUI.showMixedValue = blendProperty.hasMixedValue;
                                    EditorGUI.BeginChangeCheck();
                                    int nextBlend = EditorGUILayout.Popup(channel+" 合成方式", selectedBlend, blendNames);
                                    if(EditorGUI.EndChangeCheck() && nextBlend >= 0 && nextBlend < blendValues.Length)
                                    {
                                        m_MaterialEditor.RegisterPropertyChangeUndo(channel+" 合成方式");
                                        blendProperty.floatValue = blendValues[nextBlend];
                                    }
                                    EditorGUI.showMixedValue = oldMixed;
                                }
                                if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAEmissionEnabled")))
                                {
                                    lilEditorGUI.DrawLine();
                                    EditorGUILayout.LabelField("RGBA チャンネル別発光 / Emission", boldLabel);
                                    var nnEmission = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAEmissionEnabled");
                                    m_MaterialEditor.ShaderProperty(nnEmission, "発光を有効");
                                    if(nnEmission.hasMixedValue || nnEmission.floatValue > 0.5f)
                                    {
                                        EditorGUI.indentLevel++;
                                        foreach(string channel in new[]{"R","G","B","A"})
                                        {
                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"EmissionColor"), channel+" 発光色 (HDR)");
                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"EmissionStrength"), channel+" 発光強度");
                                        }
                                        EditorGUI.indentLevel--;
                                    }
                                }
                                EditorGUI.indentLevel--;
                            }
                            if(nnRGBA.hasMixedValue || nnRGBA.floatValue > 0.5f || nnHueEnabled.hasMixedValue || nnHueEnabled.floatValue > 0.5f)
                                EditorGUILayout.HelpBox("追加機能は描画時に適用されます。標準テクスチャ焼き込みには含まれません。", MessageType.Info);
                        }
                        EditorGUILayout.HelpBox("Lite追加機能は色・発光のみ。RGBAマスクを1回共有します。輪郭線・個別テクスチャ・法線・PBRは対象外です。", MessageType.Info);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Shadow
                DrawShadowSettings();

                //------------------------------------------------------------------------------------------------------------------------------
                // Emission
                if(ShouldDrawBlock(PropertyBlock.Emission1st))
                {
                    edSet.isShowEmission = lilEditorGUI.Foldout(GetLoc("sEmissionSetting"), edSet.isShowEmission);
                    DrawMenuButton(GetLoc("sAnchorEmission"), PropertyBlock.Emission1st);
                    if(edSet.isShowEmission)
                    {
                        // Emission
                        EditorGUILayout.BeginVertical(boxOuter);
                        LocalizedProperty(useEmission, false);
                        DrawMenuButton(GetLoc("sAnchorEmission"), PropertyBlock.Emission1st);
                        if(useEmission.floatValue == 1)
                        {
                            EditorGUILayout.BeginVertical(boxInnerHalf);
                            TextureGUI(ref edSet.isShowEmissionMap, colorMaskRGBAContent, emissionMap, emissionColor, emissionMap_ScrollRotate, emissionMap_UVMode, true, true);
                            lilEditorGUI.DrawLine();
                            LocalizedProperty(emissionBlink);
                            EditorGUILayout.EndVertical();
                        }
                        EditorGUILayout.EndVertical();
                    }
                }

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Normal & Reflection
                GUILayout.Label(GetLoc("sNormalMapReflection"), boldLabel);

                //------------------------------------------------------------------------------------------------------------------------------
                // MatCap
                DrawMatCapSettings();

                //------------------------------------------------------------------------------------------------------------------------------
                // Rim
                DrawRimSettings();

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Advanced
                GUILayout.Label(GetLoc("sAdvanced"), boldLabel);

                //------------------------------------------------------------------------------------------------------------------------------
                // Outline
                DrawOutlineSettings(material);

                //------------------------------------------------------------------------------------------------------------------------------
                // Stencil
                DrawStencilSettings(material);

                //------------------------------------------------------------------------------------------------------------------------------
                // Rendering
                if(ShouldDrawBlock(PropertyBlock.Rendering))
                {
                    edSet.isShowRendering = lilEditorGUI.Foldout(GetLoc("sRenderingSetting"), edSet.isShowRendering);
                    DrawMenuButton(GetLoc("sAnchorRendering"), PropertyBlock.Rendering);
                    if(edSet.isShowRendering && ShouldDrawBlock(PropertyBlock.Rendering))
                    {
                        //------------------------------------------------------------------------------------------------------------------------------
                        // Reset Button
                        if(lilEditorGUI.Button(GetLoc("sRenderingReset")))
                        {
                            material.enableInstancing = false;
                            SetupMaterialWithRenderingMode(renderingModeBuf, transparentModeBuf);
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Base
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            EditorGUILayout.LabelField(GetLoc("sRenderingSetting"), customToggleFont);
                            EditorGUILayout.BeginVertical(boxInner);
                            //------------------------------------------------------------------------------------------------------------------------------
                            // Shader
                            int shaderType = 1;
                            int shaderTypeBuf = shaderType;
                            shaderType = lilEditorGUI.Popup(GetLoc("sShaderType"),shaderType,new string[]{GetLoc("sShaderTypeNormal"),GetLoc("sShaderTypeLite")});
                            if(shaderTypeBuf != shaderType)
                            {
                                if(shaderType==0) isLite = false;
                                if(shaderType==1) isLite = true;
                                SetupMaterialWithRenderingMode(renderingModeBuf, transparentModeBuf);
                            }

                            //------------------------------------------------------------------------------------------------------------------------------
                            // Rendering
                            if(renderingModeBuf == RenderingMode.Transparent || renderingModeBuf == RenderingMode.Fur || renderingModeBuf == RenderingMode.FurTwoPass)
                            {
                                LocalizedProperty(subpassCutoff);
                            }
                            LocalizedProperty(cull);
                            LocalizedProperty(zclip);
                            LocalizedProperty(zwrite);
                            LocalizedProperty(ztest);
                            LocalizedProperty(offsetFactor);
                            LocalizedProperty(offsetUnits);
                            LocalizedProperty(colorMask);
                            LocalizedProperty(alphaToMask);
                            LocalizedProperty(lilShadowCasterBias);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlend, GetLoc("sForward"), srcBlend, dstBlend, srcBlendAlpha, dstBlendAlpha, blendOp, blendOpAlpha);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendAdd, GetLoc("sForwardAdd"), srcBlendFA, dstBlendFA, srcBlendAlphaFA, dstBlendAlphaFA, blendOpFA, blendOpAlphaFA);
                            lilEditorGUI.DrawLine();
                            EnableInstancingField();
                            RenderQueueField();
                            LocalizedProperty(beforeExposureLimit);
                            LocalizedProperty(lilDirectionalLightStrength);
                            EditorGUILayout.EndVertical();
                            EditorGUILayout.EndVertical();
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Pre
                        if(transparentModeBuf == TransparentMode.TwoPass)
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            EditorGUILayout.LabelField("PrePass", customToggleFont);
                            EditorGUILayout.BeginVertical(boxInner);
                            LocalizedProperty(preCull);
                            LocalizedProperty(preZclip);
                            LocalizedProperty(preZwrite);
                            LocalizedProperty(preZtest);
                            LocalizedProperty(preOffsetFactor);
                            LocalizedProperty(preOffsetUnits);
                            LocalizedProperty(preColorMask);
                            LocalizedProperty(preAlphaToMask);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendPre, GetLoc("sForward"), preSrcBlend, preDstBlend, preSrcBlendAlpha, preDstBlendAlpha, preBlendOp, preBlendOpAlpha);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendAddPre, GetLoc("sForwardAdd"), preSrcBlendFA, preDstBlendFA, preSrcBlendAlphaFA, preDstBlendAlphaFA, preBlendOpFA, preBlendOpAlphaFA);
                            EditorGUILayout.EndVertical();
                            EditorGUILayout.EndVertical();
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Outline
                        if(isOutl)
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            EditorGUILayout.LabelField(GetLoc("sOutline"), customToggleFont);
                            EditorGUILayout.BeginVertical(boxInner);
                            LocalizedProperty(outlineCull);
                            LocalizedProperty(outlineZclip);
                            LocalizedProperty(outlineZwrite);
                            LocalizedProperty(outlineZtest);
                            LocalizedProperty(outlineOffsetFactor);
                            LocalizedProperty(outlineOffsetUnits);
                            LocalizedProperty(outlineColorMask);
                            LocalizedProperty(outlineAlphaToMask);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendOutline, GetLoc("sForward"), outlineSrcBlend, outlineDstBlend, outlineSrcBlendAlpha, outlineDstBlendAlpha, outlineBlendOp, outlineBlendOpAlpha);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendAddOutline, GetLoc("sForwardAdd"), outlineSrcBlendFA, outlineDstBlendFA, outlineSrcBlendAlphaFA, outlineDstBlendAlphaFA, outlineBlendOpFA, outlineBlendOpAlphaFA);
                            EditorGUILayout.EndVertical();
                            EditorGUILayout.EndVertical();
                        }
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Light Bake
                if(ShouldDrawBlock("Double Sided Global Illumination", "Global Illumination"))
                {
                    edSet.isShowLightBake = lilEditorGUI.Foldout(GetLoc("sLightBakeSetting"), edSet.isShowLightBake);
                    //DrawMenuButton(GetLoc("sAnchorLightBake"), PropertyBlock.LightBake);
                    if(edSet.isShowLightBake)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sLightBakeSetting"), customToggleFont);
                        EditorGUILayout.BeginVertical(boxInner);
                        if(!isCustomEditor) DoubleSidedGIField();
                        if(!isCustomEditor) LightmapEmissionFlagsProperty();
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Optimization
                if(!isMultiVariants && ShouldDrawBlock())
                {
                    GUILayout.Label(GetLoc("sOptimization"), boldLabel);
                    edSet.isShowOptimization = lilEditorGUI.Foldout(GetLoc("sOptimization"), edSet.isShowOptimization);
                    lilEditorGUI.DrawHelpButton(GetLoc("sAnchorOptimization"));
                    if(edSet.isShowOptimization)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sOptimization"), customToggleFont);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        DrawOptimizationButton(material, !(isLite && isMulti));
                        lilEditorGUI.RemoveUnusedPropertiesGUI(material);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }
            }
            else if(isFakeShadow)
            {
                //------------------------------------------------------------------------------------------------------------------------------
                // Base Setting
                if(ShouldDrawBlock(PropertyBlock.Base))
                {
                    GUILayout.Label(GetLoc("sBaseSetting"), boldLabel);
                    edSet.isShowBase = lilEditorGUI.Foldout(GetLoc("sBaseSetting"), edSet.isShowBase);
                    DrawMenuButton(GetLoc("sAnchorBaseSetting"), PropertyBlock.Base);
                    if(edSet.isShowBase)
                    {
                        EditorGUILayout.BeginVertical(customBox);
                            LocalizedProperty(cull);
                            LocalizedProperty(invisible);
                            LocalizedProperty(zwrite);
                            RenderQueueField();
                            lilEditorGUI.DrawLine();
                            GUILayout.Label("FakeShadow", boldLabel);
                            LocalizedProperty(fakeShadowVector);
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // UV
                if(ShouldDrawBlock(PropertyBlock.UV))
                {
                    edSet.isShowMainUV = lilEditorGUI.Foldout(GetLoc("sMainUV"), edSet.isShowMainUV);
                    DrawMenuButton(GetLoc("sAnchorUVSetting"), PropertyBlock.UV);
                    if(edSet.isShowMainUV)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sMainUV"), customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorUVSetting"), PropertyBlock.UV);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        UVSettingGUI(mainTex);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // VRChat
                DrawVRCFallbackGUI(material);
                DrawNNVisibilityGUI();

                //------------------------------------------------------------------------------------------------------------------------------
                // Custom Properties
                if(isCustomShader)
                {
                    EditorGUILayout.Space();
                    GUILayout.Label(GetLoc("sCustomProperties"), boldLabel);
                    DrawCustomProperties(material);
                }

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Colors
                GUILayout.Label(GetLoc("sColors"), boldLabel);

                //------------------------------------------------------------------------------------------------------------------------------
                // Main Color
                if(ShouldDrawBlock(PropertyBlock.MainColor1st))
                {
                    edSet.isShowMain = lilEditorGUI.Foldout(GetLoc("sMainColorSetting"), edSet.isShowMain);
                    DrawMenuButton(GetLoc("sAnchorMainColor"), PropertyBlock.MainColor1st);
                    if(edSet.isShowMain)
                    {
                        //------------------------------------------------------------------------------------------------------------------------------
                        // Main
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(sMainColorBranch, customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorMainColor1"), PropertyBlock.MainColor1st);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        LocalizedPropertyTexture(mainColorRGBAContent, mainTex, mainColor);
                        if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiChromatize")))
                        {
                            var nnChroma = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiChromatize");
                            lilEditorGUI.DrawLine();
                            m_MaterialEditor.ShaderProperty(nnChroma, "Poiyomi / OKLab 色度補正");
                            if(nnChroma.hasMixedValue || nnChroma.floatValue != 0)
                                EditorGUILayout.HelpBox("追加の色度補正は描画時に適用されます。lilToon標準の焼き込みには含まれません。", MessageType.Info);
                        }
                        // NN extensions use native MaterialEditor controls; do not switch shader assets.
                        if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiHueEnabled")))
                        {
                            lilEditorGUI.DrawLine();
                            EditorGUILayout.LabelField("Poiyomi / OKLab 色相アニメーション", boldLabel);
                            var nnHueEnabled = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueEnabled");
                            m_MaterialEditor.ShaderProperty(nnHueEnabled, "有効");
                            if(nnHueEnabled.hasMixedValue || nnHueEnabled.floatValue > 0.5f)
                            {
                                EditorGUI.indentLevel++;
                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueMode"), "色相モード");
                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHue"), "色相");
                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueSpeed"), "回転速度（周/秒）");
                                EditorGUI.indentLevel--;
                            }
                            lilEditorGUI.DrawLine();
                            EditorGUILayout.LabelField("Poiyomi / RGBA カラーマスク", boldLabel);
                            var nnRGBA = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAEnabled");
                            m_MaterialEditor.ShaderProperty(nnRGBA, "有効");
                            if(nnRGBA.hasMixedValue || nnRGBA.floatValue > 0.5f)
                            {
                                EditorGUI.indentLevel++;
                                m_MaterialEditor.TexturePropertySingleLine(new GUIContent("RGBA マスク"), MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAMask"));
                                foreach(string channel in new[]{"R","G","B","A"})
                                {
                                    m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Color"), channel+" 色（Alpha = 強度）");
                                    var blendProperty = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Blend");
                                    var blendNames = new[]{"Normal / 通常", "Darken / 比較（暗）", "Multiply / 乗算", "Lighten / 比較（明）", "Screen / スクリーン", "Subtract / 減算", "Add / 加算", "Overlay / オーバーレイ", "Mixed / 混合"};
                                    var blendValues = new[]{0,1,2,5,6,7,8,9,20};
                                    int selectedBlend = System.Array.IndexOf(blendValues, (int)blendProperty.floatValue);
                                    bool oldMixed = EditorGUI.showMixedValue;
                                    EditorGUI.showMixedValue = blendProperty.hasMixedValue;
                                    EditorGUI.BeginChangeCheck();
                                    int nextBlend = EditorGUILayout.Popup(channel+" 合成方式", selectedBlend, blendNames);
                                    if(EditorGUI.EndChangeCheck() && nextBlend >= 0 && nextBlend < blendValues.Length)
                                    {
                                        m_MaterialEditor.RegisterPropertyChangeUndo(channel+" 合成方式");
                                        blendProperty.floatValue = blendValues[nextBlend];
                                    }
                                    EditorGUI.showMixedValue = oldMixed;
                                }
                                EditorGUI.indentLevel--;
                            }
                            if(nnRGBA.hasMixedValue || nnRGBA.floatValue > 0.5f || nnHueEnabled.hasMixedValue || nnHueEnabled.floatValue > 0.5f)
                                EditorGUILayout.HelpBox("追加機能は描画時に適用されます。標準テクスチャ焼き込みには含まれません。", MessageType.Info);
                        }
                        EditorGUILayout.HelpBox("FakeShadowの乗算色に適用します。発光・法線・反射は対象外です。", MessageType.Info);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Advanced
                GUILayout.Label(GetLoc("sAdvanced"), boldLabel);

                //------------------------------------------------------------------------------------------------------------------------------
                // Stencil
                if(ShouldDrawBlock(PropertyBlock.Stencil))
                {
                    edSet.isShowStencil = lilEditorGUI.Foldout(GetLoc("sStencilSetting"), edSet.isShowStencil);
                    DrawMenuButton(GetLoc("sAnchorStencil"), PropertyBlock.Stencil);
                    if(edSet.isShowStencil)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sStencilSetting"), customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorStencil"), PropertyBlock.Stencil);
                        EditorGUILayout.BeginVertical(boxInner);
                        //------------------------------------------------------------------------------------------------------------------------------
                        // Auto Setting
                        if(lilEditorGUI.Button("Set Writer"))
                        {
                            isStWr = true;
                            stencilRef.floatValue = 51;
                            stencilReadMask.floatValue = 255.0f;
                            stencilWriteMask.floatValue = 255.0f;
                            stencilComp.floatValue = (float)CompareFunction.Equal;
                            stencilPass.floatValue = (float)StencilOp.Replace;
                            stencilFail.floatValue = (float)StencilOp.Keep;
                            stencilZFail.floatValue = (float)StencilOp.Keep;
                            material.renderQueue = material.shader.renderQueue - 1;
                            if(renderingModeBuf == RenderingMode.Opaque) material.renderQueue += 450;
                        }
                        if(lilEditorGUI.Button("Set Reader"))
                        {
                            isStWr = false;
                            stencilRef.floatValue = 51;
                            stencilReadMask.floatValue = 255.0f;
                            stencilWriteMask.floatValue = 255.0f;
                            stencilComp.floatValue = (float)CompareFunction.Equal;
                            stencilPass.floatValue = (float)StencilOp.Keep;
                            stencilFail.floatValue = (float)StencilOp.Keep;
                            stencilZFail.floatValue = (float)StencilOp.Keep;
                            material.renderQueue = -1;
                            if(renderingModeBuf == RenderingMode.Opaque) material.renderQueue += 450;
                        }
                        if(lilEditorGUI.Button("Reset"))
                        {
                            isStWr = false;
                            stencilRef.floatValue = 51;
                            stencilReadMask.floatValue = 255.0f;
                            stencilWriteMask.floatValue = 255.0f;
                            stencilComp.floatValue = (float)CompareFunction.Equal;
                            stencilPass.floatValue = (float)StencilOp.Keep;
                            stencilFail.floatValue = (float)StencilOp.Keep;
                            stencilZFail.floatValue = (float)StencilOp.Keep;
                            material.renderQueue = -1;
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Base
                        {
                            lilEditorGUI.DrawLine();
                            LocalizedProperty(stencilRef);
                            LocalizedProperty(stencilReadMask);
                            LocalizedProperty(stencilWriteMask);
                            LocalizedProperty(stencilComp);
                            LocalizedProperty(stencilPass);
                            LocalizedProperty(stencilFail);
                            LocalizedProperty(stencilZFail);
                        }

                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Rendering
                if(ShouldDrawBlock(PropertyBlock.Rendering))
                {
                    edSet.isShowRendering = lilEditorGUI.Foldout(GetLoc("sRenderingSetting"), edSet.isShowRendering);
                    DrawMenuButton(GetLoc("sAnchorRendering"), PropertyBlock.Rendering);
                    if(edSet.isShowRendering)
                    {
                        //------------------------------------------------------------------------------------------------------------------------------
                        // Reset Button
                        if(lilEditorGUI.Button(GetLoc("sRenderingReset")))
                        {
                            material.enableInstancing = false;
                            material.renderQueue = -1;
                            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.DstColor);
                            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                            material.SetInt("_ZWrite", 1);
                            material.SetInt("_ZTest", 4);
                            material.SetFloat("_OffsetFactor", 0.0f);
                            material.SetFloat("_OffsetUnits", 0.0f);
                            material.SetInt("_ColorMask", 15);
                            material.SetInt("_AlphaToMask", 0);
                            material.SetInt("_SrcBlendAlpha", (int)UnityEngine.Rendering.BlendMode.Zero);
                            material.SetInt("_DstBlendAlpha", (int)UnityEngine.Rendering.BlendMode.One);
                            material.SetInt("_BlendOp", (int)BlendOp.Add);
                            material.SetInt("_BlendOpAlpha", (int)BlendOp.Add);
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Base
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            EditorGUILayout.LabelField(GetLoc("sRenderingSetting"), customToggleFont);
                            EditorGUILayout.BeginVertical(boxInner);
                            LocalizedProperty(cull);
                            LocalizedProperty(zclip);
                            LocalizedProperty(zwrite);
                            LocalizedProperty(ztest);
                            LocalizedProperty(offsetFactor);
                            LocalizedProperty(offsetUnits);
                            LocalizedProperty(colorMask);
                            LocalizedProperty(alphaToMask);
                            LocalizedProperty(lilShadowCasterBias);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlend, GetLoc("sForward"), srcBlend, dstBlend, srcBlendAlpha, dstBlendAlpha, blendOp, blendOpAlpha);
                            lilEditorGUI.DrawLine();
                            EnableInstancingField();
                            RenderQueueField();
                            EditorGUILayout.EndVertical();
                            EditorGUILayout.EndVertical();
                        }
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Light Bake
                if(ShouldDrawBlock("Double Sided Global Illumination", "Global Illumination"))
                {
                    edSet.isShowLightBake = lilEditorGUI.Foldout(GetLoc("sLightBakeSetting"), edSet.isShowLightBake);
                    //DrawMenuButton(GetLoc("sAnchorLightBake"), PropertyBlock.LightBake);
                    if(edSet.isShowLightBake)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sLightBakeSetting"), customToggleFont);
                        EditorGUILayout.BeginVertical(boxInner);
                        if(!isCustomEditor) DoubleSidedGIField();
                        if(!isCustomEditor) LightmapEmissionFlagsProperty();
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Optimization
                if(!isMultiVariants && ShouldDrawBlock())
                {
                    GUILayout.Label(GetLoc("sOptimization"), boldLabel);
                    edSet.isShowOptimization = lilEditorGUI.Foldout(GetLoc("sOptimization"), edSet.isShowOptimization);
                    lilEditorGUI.DrawHelpButton(GetLoc("sAnchorOptimization"));
                    if(edSet.isShowOptimization)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sOptimization"), customToggleFont);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        DrawOptimizationButton(material, !(isLite && isMulti));
                        lilEditorGUI.RemoveUnusedPropertiesGUI(material);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }
            }
            else
            {
                //------------------------------------------------------------------------------------------------------------------------------
                // Base Setting
                DrawBaseSettings(material, sTransparentMode, sRenderingModeList, sRenderingModeListLite, sTransparentModeList);

                //------------------------------------------------------------------------------------------------------------------------------
                // Lighting
                DrawLightingSettings();

                //------------------------------------------------------------------------------------------------------------------------------
                // UV
                if(ShouldDrawBlock(PropertyBlock.UV))
                {
                    edSet.isShowMainUV = lilEditorGUI.Foldout(GetLoc("sMainUV"), edSet.isShowMainUV);
                    DrawMenuButton(GetLoc("sAnchorUVSetting"), PropertyBlock.UV);
                    if(edSet.isShowMainUV)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sMainUV"), customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorUVSetting"), PropertyBlock.UV);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        UVSettingGUI(mainTex, mainTex_ScrollRotate);
                        LocalizedProperty(shiftBackfaceUV);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // VRChat
                DrawVRCFallbackGUI(material);
                DrawNNVisibilityGUI();

                //------------------------------------------------------------------------------------------------------------------------------
                // Custom Properties
                if(isCustomShader)
                {
                    EditorGUILayout.Space();
                    GUILayout.Label(GetLoc("sCustomProperties"), boldLabel);
                    DrawCustomProperties(material);
                }

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Colors
                GUILayout.Label(GetLoc("sColors"), boldLabel);

                //------------------------------------------------------------------------------------------------------------------------------
                // Main Color
                if(ShouldDrawBlock(PropertyBlock.MainColor))
                {
                    edSet.isShowMain = lilEditorGUI.Foldout(GetLoc("sMainColorSetting"), edSet.isShowMain);
                    DrawMenuButton(GetLoc("sAnchorMainColor"), PropertyBlock.MainColor);
                    if(edSet.isShowMain)
                    {
                        if(isGem)
                        {
                            //------------------------------------------------------------------------------------------------------------------------------
                            // Main
                            if(ShouldDrawBlock(PropertyBlock.MainColor1st))
                            {
                                EditorGUILayout.BeginVertical(boxOuter);
                                EditorGUILayout.LabelField(sMainColorBranch, customToggleFont);
                                DrawMenuButton(GetLoc("sAnchorMainColor1"), PropertyBlock.MainColor1st);
                                //LocalizedProperty(useMainTex);
                                //if(useMainTex.floatValue == 1)
                                //{
                                    EditorGUILayout.BeginVertical(boxInnerHalf);
                                    LocalizedPropertyTexture(mainColorRGBAContent, mainTex, mainColor);
                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiChromatize")))
                                    {
                                        var nnChroma = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiChromatize");
                                        lilEditorGUI.DrawLine();
                                        m_MaterialEditor.ShaderProperty(nnChroma, "Poiyomi / OKLab 色度補正");
                                        if(nnChroma.hasMixedValue || nnChroma.floatValue != 0)
                                            EditorGUILayout.HelpBox("追加の色度補正は描画時に適用されます。lilToon標準の焼き込みには含まれません。", MessageType.Info);
                                    }
                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiOutlineEnabled") && mt.shader.name.Contains("Outline")))
                                    {
                                        lilEditorGUI.DrawLine();
                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiOutlineEnabled"), "NN追加機能を輪郭線にも適用");
                                        EditorGUILayout.HelpBox("輪郭線UVを使用して色度・色相・RGBA色合成・テクスチャ・発光を適用します。法線やPBRは輪郭線には適用しません。", MessageType.Info);
                                    }
                                    // NN extensions use native MaterialEditor controls; do not switch shader assets.
                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiHueEnabled")))
                                    {
                                        lilEditorGUI.DrawLine();
                                        EditorGUILayout.LabelField("Poiyomi / OKLab 色相アニメーション", boldLabel);
                                        var nnHueEnabled = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueEnabled");
                                        m_MaterialEditor.ShaderProperty(nnHueEnabled, "有効");
                                        if(nnHueEnabled.hasMixedValue || nnHueEnabled.floatValue > 0.5f)
                                        {
                                            EditorGUI.indentLevel++;
                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueMode"), "色相モード");
                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHue"), "色相");
                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueSpeed"), "回転速度（周/秒）");
                                            EditorGUI.indentLevel--;
                                        }
                                        lilEditorGUI.DrawLine();
                                        EditorGUILayout.LabelField("Poiyomi / RGBA カラーマスク", boldLabel);
                                        var nnRGBA = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAEnabled");
                                        m_MaterialEditor.ShaderProperty(nnRGBA, "有効");
                                        if(nnRGBA.hasMixedValue || nnRGBA.floatValue > 0.5f)
                                        {
                                            EditorGUI.indentLevel++;
                                            m_MaterialEditor.TexturePropertySingleLine(new GUIContent("RGBA マスク"), MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAMask"));
                                            foreach(string channel in new[]{"R","G","B","A"})
                                            {
                                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Color"), channel+" 色（Alpha = 強度）");
                                                var blendProperty = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Blend");
                                                var blendNames = new[]{"Normal / 通常", "Darken / 比較（暗）", "Multiply / 乗算", "Lighten / 比較（明）", "Screen / スクリーン", "Subtract / 減算", "Add / 加算", "Overlay / オーバーレイ", "Mixed / 混合"};
                                                var blendValues = new[]{0,1,2,5,6,7,8,9,20};
                                                int selectedBlend = System.Array.IndexOf(blendValues, (int)blendProperty.floatValue);
                                                bool oldMixed = EditorGUI.showMixedValue;
                                                EditorGUI.showMixedValue = blendProperty.hasMixedValue;
                                                EditorGUI.BeginChangeCheck();
                                                int nextBlend = EditorGUILayout.Popup(channel+" 合成方式", selectedBlend, blendNames);
                                                if(EditorGUI.EndChangeCheck() && nextBlend >= 0 && nextBlend < blendValues.Length)
                                                {
                                                    m_MaterialEditor.RegisterPropertyChangeUndo(channel+" 合成方式");
                                                    blendProperty.floatValue = blendValues[nextBlend];
                                                }
                                                EditorGUI.showMixedValue = oldMixed;
                                            }
                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBATextureEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別テクスチャ / Albedo", boldLabel);
                                                var nnTexEnabled = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBATextureEnabled");
                                                m_MaterialEditor.ShaderProperty(nnTexEnabled, "個別テクスチャを有効");
                                                if(nnTexEnabled.hasMixedValue || nnTexEnabled.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        var tex = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"AlbedoTex");
                                                        m_MaterialEditor.TexturePropertySingleLine(new GUIContent(channel+" カラーテクスチャ"),tex);
                                                        m_MaterialEditor.TextureScaleOffsetProperty(tex);
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"TextureWeight"), channel+" テクスチャ適用率");
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox("上の各チャンネルの色（Alphaは合成強度）とテクスチャRGBAを乗算します。色のAlphaが0なら表示されません。適用率0では従来の単色合成のままです。メインUVに個別のTiling/Offsetを追加します。", MessageType.Info);
                                                }
                                            }
                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAPBREnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField(isGem ? "RGBA 宝石の反射 / Smoothness" : "RGBA チャンネル別反射 / PBR", boldLabel);
                                                var nnPBR = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAPBREnabled");
                                                m_MaterialEditor.ShaderProperty(nnPBR, "反射パラメーターを有効");
                                                if(nnPBR.hasMixedValue || nnPBR.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    if(!isGem && m_MaterialEditor.targets.Any(t => t is Material mt && mt.HasProperty("_UseReflection") && mt.GetInt("_UseReflection") == 0))
                                                        EditorGUILayout.HelpBox("反射への適用には標準の反射設定を有効にしてください。Refraction Blurのぼけには反射OFFでもSmoothnessが適用されます。", MessageType.Warning);
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        EditorGUILayout.LabelField(channel+" チャンネル", boldLabel);
                                                        foreach(string field in new[]{"Metallic","Smoothness"}.Where(f => m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBA"+channel+f))))
                                                        {
                                                            string label = field == "Metallic" ? "金属度" : "滑らかさ";
                                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+field), label);
                                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+field+"Weight"), label+" 合成強度");
                                                        }
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox(isGem ? "宝石専用の環境反射の粗さに適用します。標準の反射トグルは不要です。Metallicは対象外です。" : "標準の反射値・反射マップを基準に、R/G/B/A順でマスク合成します。合成強度0では元の値を維持します。Refraction BlurではSmoothnessが屈折のぼけにも反映されます。", MessageType.Info);
                                                }
                                            }
                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBANormalEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別法線 / Normal", boldLabel);
                                                var nnNormal = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBANormalEnabled");
                                                m_MaterialEditor.ShaderProperty(nnNormal, "法線を有効");
                                                if(nnNormal.hasMixedValue || nnNormal.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        var tex = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"NormalMap");
                                                        var strength = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"NormalStrength");
                                                        m_MaterialEditor.TexturePropertySingleLine(new GUIContent(channel+" ノーマルマップ"), tex);
                                                        m_MaterialEditor.ShaderProperty(strength, channel+" 法線強度");
                                                        if(tex.textureValue != null && !tex.hasMixedValue)
                                                        {
                                                            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex.textureValue)) as TextureImporter;
                                                            if(importer != null && importer.textureType != TextureImporterType.NormalMap)
                                                                EditorGUILayout.HelpBox(channel+" のテクスチャを Normal map としてインポートしてください。", MessageType.Warning);
                                                        }
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox("メインUVを使用し、標準ノーマルにR/G/B/A順で合成します。Multiでは必要な法線キーワードを自動同期します。Furの法線とPBRは土台メッシュのみ対応（毛束自体は対象外）。MultiRefractionにも対応します。", MessageType.Info);
                                                }
                                            }
                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAEmissionEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別発光 / Emission", boldLabel);
                                                var nnEmission = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAEmissionEnabled");
                                                m_MaterialEditor.ShaderProperty(nnEmission, "発光を有効");
                                                if(nnEmission.hasMixedValue || nnEmission.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"EmissionColor"), channel+" 発光色 (HDR)");
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"EmissionStrength"), channel+" 発光強度");
                                                    }
                                                    EditorGUI.indentLevel--;
                                                }
                                            }
                                            EditorGUI.indentLevel--;
                                        }
                                        if(nnRGBA.hasMixedValue || nnRGBA.floatValue > 0.5f || nnHueEnabled.hasMixedValue || nnHueEnabled.floatValue > 0.5f)
                                            EditorGUILayout.HelpBox("追加機能は描画時に適用されます。標準テクスチャ焼き込みには含まれません。", MessageType.Info);
                                    }
                                    EditorGUILayout.EndVertical();
                                //}
                                EditorGUILayout.EndVertical();
                            }
                        }
                        else
                        {
                            //------------------------------------------------------------------------------------------------------------------------------
                            // Main
                            if(ShouldDrawBlock(PropertyBlock.MainColor1st))
                            {
                                EditorGUILayout.BeginVertical(boxOuter);
                                EditorGUILayout.LabelField(sMainColorBranch, customToggleFont);
                                DrawMenuButton(GetLoc("sAnchorMainColor1"), PropertyBlock.MainColor1st);
                                //LocalizedProperty(useMainTex);
                                //if(useMainTex.floatValue == 1)
                                //{
                                    EditorGUILayout.BeginVertical(boxInnerHalf);
                                    LocalizedPropertyTexture(mainColorRGBAContent, mainTex, mainColor);
                                    if(isUseAlpha) lilEditorGUI.SetAlphaIsTransparencyGUI(mainTex);
                                    lilEditorGUI.DrawLine();
                                    DrawMainAdjustSettings(material);
                                    global::NekoNeko.NNToon.NNGlobalMaskGUI.Draw(m_MaterialEditor);
                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiChromatize")))
                                    {
                                        var nnChroma = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiChromatize");
                                        lilEditorGUI.DrawLine();
                                        m_MaterialEditor.ShaderProperty(nnChroma, "Poiyomi / OKLab 色度補正");
                                        if(nnChroma.hasMixedValue || nnChroma.floatValue != 0)
                                            EditorGUILayout.HelpBox("追加の色度補正は描画時に適用されます。lilToon標準の焼き込みには含まれません。", MessageType.Info);
                                    }
                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiOutlineEnabled") && mt.shader.name.Contains("Outline")))
                                    {
                                        lilEditorGUI.DrawLine();
                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiOutlineEnabled"), "NN追加機能を輪郭線にも適用");
                                        EditorGUILayout.HelpBox("輪郭線UVを使用して色度・色相・RGBA色合成・テクスチャ・発光を適用します。法線やPBRは輪郭線には適用しません。", MessageType.Info);
                                    }
                                    // NN extensions use native MaterialEditor controls; do not switch shader assets.
                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiHueEnabled")))
                                    {
                                        lilEditorGUI.DrawLine();
                                        EditorGUILayout.LabelField("Poiyomi / OKLab 色相アニメーション", boldLabel);
                                        var nnHueEnabled = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueEnabled");
                                        m_MaterialEditor.ShaderProperty(nnHueEnabled, "有効");
                                        if(nnHueEnabled.hasMixedValue || nnHueEnabled.floatValue > 0.5f)
                                        {
                                            EditorGUI.indentLevel++;
                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueMode"), "色相モード");
                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHue"), "色相");
                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiHueSpeed"), "回転速度（周/秒）");
                                            EditorGUI.indentLevel--;
                                        }
                                        lilEditorGUI.DrawLine();
                                        EditorGUILayout.LabelField("Poiyomi / RGBA カラーマスク", boldLabel);
                                        var nnRGBA = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAEnabled");
                                        m_MaterialEditor.ShaderProperty(nnRGBA, "有効");
                                        if(nnRGBA.hasMixedValue || nnRGBA.floatValue > 0.5f)
                                        {
                                            EditorGUI.indentLevel++;
                                            m_MaterialEditor.TexturePropertySingleLine(new GUIContent("RGBA マスク"), MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAMask"));
                                            foreach(string channel in new[]{"R","G","B","A"})
                                            {
                                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Color"), channel+" 色（Alpha = 強度）");
                                                var blendProperty = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Blend");
                                                var blendNames = new[]{"Normal / 通常", "Darken / 比較（暗）", "Multiply / 乗算", "Lighten / 比較（明）", "Screen / スクリーン", "Subtract / 減算", "Add / 加算", "Overlay / オーバーレイ", "Mixed / 混合"};
                                                var blendValues = new[]{0,1,2,5,6,7,8,9,20};
                                                int selectedBlend = System.Array.IndexOf(blendValues, (int)blendProperty.floatValue);
                                                bool oldMixed = EditorGUI.showMixedValue;
                                                EditorGUI.showMixedValue = blendProperty.hasMixedValue;
                                                EditorGUI.BeginChangeCheck();
                                                int nextBlend = EditorGUILayout.Popup(channel+" 合成方式", selectedBlend, blendNames);
                                                if(EditorGUI.EndChangeCheck() && nextBlend >= 0 && nextBlend < blendValues.Length)
                                                {
                                                    m_MaterialEditor.RegisterPropertyChangeUndo(channel+" 合成方式");
                                                    blendProperty.floatValue = blendValues[nextBlend];
                                                }
                                                EditorGUI.showMixedValue = oldMixed;
                                            }
                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBATextureEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別テクスチャ / Albedo", boldLabel);
                                                var nnTexEnabled = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBATextureEnabled");
                                                m_MaterialEditor.ShaderProperty(nnTexEnabled, "個別テクスチャを有効");
                                                if(nnTexEnabled.hasMixedValue || nnTexEnabled.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        var tex = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"AlbedoTex");
                                                        m_MaterialEditor.TexturePropertySingleLine(new GUIContent(channel+" カラーテクスチャ"),tex);
                                                        m_MaterialEditor.TextureScaleOffsetProperty(tex);
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"TextureWeight"), channel+" テクスチャ適用率");
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox("上の各チャンネルの色（Alphaは合成強度）とテクスチャRGBAを乗算します。色のAlphaが0なら表示されません。適用率0では従来の単色合成のままです。メインUVに個別のTiling/Offsetを追加します。", MessageType.Info);
                                                }
                                            }
                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAPBREnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField(isGem ? "RGBA 宝石の反射 / Smoothness" : "RGBA チャンネル別反射 / PBR", boldLabel);
                                                var nnPBR = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAPBREnabled");
                                                m_MaterialEditor.ShaderProperty(nnPBR, "反射パラメーターを有効");
                                                if(nnPBR.hasMixedValue || nnPBR.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    if(!isGem && m_MaterialEditor.targets.Any(t => t is Material mt && mt.HasProperty("_UseReflection") && mt.GetInt("_UseReflection") == 0))
                                                        EditorGUILayout.HelpBox("反射への適用には標準の反射設定を有効にしてください。Refraction Blurのぼけには反射OFFでもSmoothnessが適用されます。", MessageType.Warning);
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        EditorGUILayout.LabelField(channel+" チャンネル", boldLabel);
                                                        foreach(string field in new[]{"Metallic","Smoothness"}.Where(f => m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBA"+channel+f))))
                                                        {
                                                            string label = field == "Metallic" ? "金属度" : "滑らかさ";
                                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+field), label);
                                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+field+"Weight"), label+" 合成強度");
                                                        }
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox(isGem ? "宝石専用の環境反射の粗さに適用します。標準の反射トグルは不要です。Metallicは対象外です。" : "標準の反射値・反射マップを基準に、R/G/B/A順でマスク合成します。合成強度0では元の値を維持します。Refraction BlurではSmoothnessが屈折のぼけにも反映されます。", MessageType.Info);
                                                }
                                            }
                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBANormalEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別法線 / Normal", boldLabel);
                                                var nnNormal = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBANormalEnabled");
                                                m_MaterialEditor.ShaderProperty(nnNormal, "法線を有効");
                                                if(nnNormal.hasMixedValue || nnNormal.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        var tex = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"NormalMap");
                                                        var strength = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"NormalStrength");
                                                        m_MaterialEditor.TexturePropertySingleLine(new GUIContent(channel+" ノーマルマップ"), tex);
                                                        m_MaterialEditor.ShaderProperty(strength, channel+" 法線強度");
                                                        if(tex.textureValue != null && !tex.hasMixedValue)
                                                        {
                                                            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex.textureValue)) as TextureImporter;
                                                            if(importer != null && importer.textureType != TextureImporterType.NormalMap)
                                                                EditorGUILayout.HelpBox(channel+" のテクスチャを Normal map としてインポートしてください。", MessageType.Warning);
                                                        }
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox("メインUVを使用し、標準ノーマルにR/G/B/A順で合成します。Multiでは必要な法線キーワードを自動同期します。Furの法線とPBRは土台メッシュのみ対応（毛束自体は対象外）。MultiRefractionにも対応します。", MessageType.Info);
                                                }
                                            }
                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAEmissionEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別発光 / Emission", boldLabel);
                                                var nnEmission = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAEmissionEnabled");
                                                m_MaterialEditor.ShaderProperty(nnEmission, "発光を有効");
                                                if(nnEmission.hasMixedValue || nnEmission.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"EmissionColor"), channel+" 発光色 (HDR)");
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"EmissionStrength"), channel+" 発光強度");
                                                    }
                                                    EditorGUI.indentLevel--;
                                                }
                                            }
                                            EditorGUI.indentLevel--;
                                        }
                                        if(nnRGBA.hasMixedValue || nnRGBA.floatValue > 0.5f || nnHueEnabled.hasMixedValue || nnHueEnabled.floatValue > 0.5f)
                                            EditorGUILayout.HelpBox("追加機能は描画時に適用されます。標準テクスチャ焼き込みには含まれません。", MessageType.Info);
                                    }
                                    EditorGUILayout.EndVertical();
                                //}
                                EditorGUILayout.EndVertical();
                            }

                            //------------------------------------------------------------------------------------------------------------------------------
                            // 2nd
                            if(ShouldDrawBlock(PropertyBlock.MainColor2nd))
                            {
                                EditorGUILayout.BeginVertical(boxOuter);
                                LocalizedProperty(useMain2ndTex, false);
                                DrawMenuButton(GetLoc("sAnchorMainColor2"), PropertyBlock.MainColor2nd);
                                if(useMain2ndTex.floatValue == 1)
                                {
                                    EditorGUILayout.BeginVertical(boxInnerHalf);
                                    LocalizedPropertyTexture(colorRGBAContent, main2ndTex, mainColor2nd);
                                    EditorGUI.indentLevel += 2;
                                    LocalizedPropertyAlpha(mainColor2nd);
                                    LocalizedProperty(main2ndTexIsMSDF);
                                    LocalizedProperty(main2ndTex_Cull);
                                    EditorGUI.indentLevel -= 2;
                                    LocalizedProperty(main2ndEnableLighting);
                                    LocalizedProperty(main2ndTexBlendMode);
                                    LocalizedProperty(main2ndTexAlphaMode);
                                    lilEditorGUI.DrawLine();
                                    UV4Decal(main2ndTexIsDecal, main2ndTexIsLeftOnly, main2ndTexIsRightOnly, main2ndTexShouldCopy, main2ndTexShouldFlipMirror, main2ndTexShouldFlipCopy, main2ndTex, main2ndTex_ScrollRotate, main2ndTexAngle, main2ndTexDecalAnimation, main2ndTexDecalSubParam, main2ndTex_UVMode);
                                    lilEditorGUI.DrawLine();
                                    LocalizedPropertyTexture(maskBlendContent, main2ndBlendMask);
                                    EditorGUILayout.LabelField(GetLoc("sDistanceFade"));
                                    EditorGUI.indentLevel++;
                                    LocalizedProperty(main2ndDistanceFade);
                                    EditorGUI.indentLevel--;
                                    lilEditorGUI.DrawLine();
                                    LocalizedProperty(main2ndDissolveParams);
                                    if(main2ndDissolveParams.vectorValue.x == 1.0f)                                                TextureGUI(ref edSet.isShowMain2ndDissolveMask, maskBlendContent, main2ndDissolveMask);
                                    if(main2ndDissolveParams.vectorValue.x == 2.0f && main2ndDissolveParams.vectorValue.y == 0.0f) LocalizedProperty(main2ndDissolvePos, "sPosition|2");
                                    if(main2ndDissolveParams.vectorValue.x == 2.0f && main2ndDissolveParams.vectorValue.y == 1.0f) LocalizedProperty(main2ndDissolvePos, "sVector|2");
                                    if(main2ndDissolveParams.vectorValue.x == 3.0f && main2ndDissolveParams.vectorValue.y == 0.0f) LocalizedProperty(main2ndDissolvePos, "sPosition|3");
                                    if(main2ndDissolveParams.vectorValue.x == 3.0f && main2ndDissolveParams.vectorValue.y == 1.0f) LocalizedProperty(main2ndDissolvePos, "sVector|3");
                                    if(main2ndDissolveParams.vectorValue.x != 0.0f)
                                    {
                                        TextureGUI(ref edSet.isShowMain2ndDissolveNoiseMask, noiseMaskContent, main2ndDissolveNoiseMask, main2ndDissolveNoiseStrength, main2ndDissolveNoiseMask_ScrollRotate);
                                        LocalizedProperty(main2ndDissolveColor);
                                    }
                                    lilEditorGUI.DrawLine();
                                    TextureBakeGUI(material, 5);
                                    EditorGUILayout.EndVertical();
                                }
                                EditorGUILayout.EndVertical();
                            }

                            //------------------------------------------------------------------------------------------------------------------------------
                            // 3rd
                            if(ShouldDrawBlock(PropertyBlock.MainColor3rd))
                            {
                                EditorGUILayout.BeginVertical(boxOuter);
                                LocalizedProperty(useMain3rdTex, false);
                                DrawMenuButton(GetLoc("sAnchorMainColor2"), PropertyBlock.MainColor3rd);
                                if(useMain3rdTex.floatValue == 1)
                                {
                                    EditorGUILayout.BeginVertical(boxInnerHalf);
                                    LocalizedPropertyTexture(colorRGBAContent, main3rdTex, mainColor3rd);
                                    EditorGUI.indentLevel += 2;
                                    LocalizedPropertyAlpha(mainColor3rd);
                                    LocalizedProperty(main3rdTexIsMSDF);
                                    LocalizedProperty(main3rdTex_Cull);
                                    EditorGUI.indentLevel -= 2;
                                    LocalizedProperty(main3rdEnableLighting);
                                    LocalizedProperty(main3rdTexBlendMode);
                                    LocalizedProperty(main3rdTexAlphaMode);
                                    lilEditorGUI.DrawLine();
                                    UV4Decal(main3rdTexIsDecal, main3rdTexIsLeftOnly, main3rdTexIsRightOnly, main3rdTexShouldCopy, main3rdTexShouldFlipMirror, main3rdTexShouldFlipCopy, main3rdTex, main3rdTex_ScrollRotate, main3rdTexAngle, main3rdTexDecalAnimation, main3rdTexDecalSubParam, main3rdTex_UVMode);
                                    lilEditorGUI.DrawLine();
                                    LocalizedPropertyTexture(maskBlendContent, main3rdBlendMask);
                                    EditorGUILayout.LabelField(GetLoc("sDistanceFade"));
                                    EditorGUI.indentLevel++;
                                    LocalizedProperty(main3rdDistanceFade);
                                    EditorGUI.indentLevel--;
                                    lilEditorGUI.DrawLine();
                                    LocalizedProperty(main3rdDissolveParams);
                                    if(main3rdDissolveParams.vectorValue.x == 1.0f)                                                TextureGUI(ref edSet.isShowMain3rdDissolveMask, maskBlendContent, main3rdDissolveMask);
                                    if(main3rdDissolveParams.vectorValue.x == 2.0f && main3rdDissolveParams.vectorValue.y == 0.0f) LocalizedProperty(main3rdDissolvePos, "sPosition|2");
                                    if(main3rdDissolveParams.vectorValue.x == 2.0f && main3rdDissolveParams.vectorValue.y == 1.0f) LocalizedProperty(main3rdDissolvePos, "sVector|2");
                                    if(main3rdDissolveParams.vectorValue.x == 3.0f && main3rdDissolveParams.vectorValue.y == 0.0f) LocalizedProperty(main3rdDissolvePos, "sPosition|3");
                                    if(main3rdDissolveParams.vectorValue.x == 3.0f && main3rdDissolveParams.vectorValue.y == 1.0f) LocalizedProperty(main3rdDissolvePos, "sVector|3");
                                    if(main3rdDissolveParams.vectorValue.x != 0.0f)
                                    {
                                        TextureGUI(ref edSet.isShowMain3rdDissolveNoiseMask, noiseMaskContent, main3rdDissolveNoiseMask, main3rdDissolveNoiseStrength, main3rdDissolveNoiseMask_ScrollRotate);
                                        LocalizedProperty(main3rdDissolveColor);
                                    }
                                    lilEditorGUI.DrawLine();
                                    TextureBakeGUI(material, 6);
                                    EditorGUILayout.EndVertical();
                                }
                                EditorGUILayout.EndVertical();
                            }

                            //------------------------------------------------------------------------------------------------------------------------------
                            // Alpha Mask
                            DrawAlphaMaskSettings(material);
                        }
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Shadow
                if(!isGem)
                {
                    DrawShadowSettings();
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Rim Shade
                if(!isGem)
                {
                    if(ShouldDrawBlock(PropertyBlock.RimShade))
                    {
                        edSet.isShowRimShade = lilEditorGUI.Foldout(GetLoc("sRimShadeSetting"), edSet.isShowRimShade);
                        DrawMenuButton(GetLoc("sAnchorRimShade"), PropertyBlock.RimShade);
                        if(edSet.isShowRimShade)
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            LocalizedProperty(useRimShade, false);
                            DrawMenuButton(GetLoc("sAnchorRimShade"), PropertyBlock.RimShade);
                            if(useRimShade.floatValue == 1)
                            {
                                EditorGUILayout.BeginVertical(boxInnerHalf);
                                LocalizedPropertyTexture(colorMaskRGBAContent, rimShadeMask, rimShadeColor);
                                LocalizedProperty(rimShadeNormalStrength);
                                LocalizedProperty(rimShadeBorder);
                                LocalizedProperty(rimShadeBlur);
                                LocalizedProperty(rimShadeFresnelPower);
                                EditorGUILayout.EndVertical();
                            }
                            EditorGUILayout.EndVertical();
                        }
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Emission
                if(ShouldDrawBlock(PropertyBlock.Emission))
                {
                    edSet.isShowEmission = lilEditorGUI.Foldout(GetLoc("sEmissionSetting"), edSet.isShowEmission);
                    DrawMenuButton(GetLoc("sAnchorEmission"), PropertyBlock.Emission);
                    if(edSet.isShowEmission)
                    {
                        // Emission
                        if(ShouldDrawBlock(PropertyBlock.Emission1st))
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            LocalizedProperty(useEmission, false);
                            DrawMenuButton(GetLoc("sAnchorEmission"), PropertyBlock.Emission1st);
                            if(useEmission.floatValue == 1)
                            {
                                EditorGUILayout.BeginVertical(boxInnerHalf);
                                TextureGUI(ref edSet.isShowEmissionMap, colorMaskRGBAContent, emissionMap, emissionColor, emissionMap_ScrollRotate, emissionMap_UVMode, true, true);
                                LocalizedPropertyAlpha(emissionColor);
                                LocalizedProperty(emissionMainStrength);
                                lilEditorGUI.DrawLine();
                                TextureGUI(ref edSet.isShowEmissionBlendMask, maskBlendRGBAContent, emissionBlendMask, emissionBlend, emissionBlendMask_ScrollRotate, true, true);
                                LocalizedProperty(emissionBlendMode);
                                lilEditorGUI.DrawLine();
                                LocalizedProperty(emissionBlink);
                                lilEditorGUI.DrawLine();
                                LocalizedProperty(emissionUseGrad);
                                if(emissionUseGrad.floatValue == 1)
                                {
                                    EditorGUI.indentLevel++;
                                    LocalizedPropertyTexture(gradSpeedContent, emissionGradTex, emissionGradSpeed);
                                    if(lilEditorGUI.CheckPropertyToDraw(emissionGradSpeed)) lilTextureUtils.GradientEditor(material, "_eg", emiGrad, emissionGradSpeed);
                                    EditorGUI.indentLevel--;
                                }
                                lilEditorGUI.DrawLine();
                                LocalizedProperty(emissionParallaxDepth);
                                LocalizedProperty(emissionFluorescence);
                                EditorGUILayout.EndVertical();
                            }
                            EditorGUILayout.EndVertical();
                        }

                        // Emission 2nd
                        if(ShouldDrawBlock(PropertyBlock.Emission2nd))
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            LocalizedProperty(useEmission2nd, false);
                            DrawMenuButton(GetLoc("sAnchorEmission"), PropertyBlock.Emission2nd);
                            if(useEmission2nd.floatValue == 1)
                            {
                                EditorGUILayout.BeginVertical(boxInnerHalf);
                                TextureGUI(ref edSet.isShowEmission2ndMap, colorMaskRGBAContent, emission2ndMap, emission2ndColor, emission2ndMap_ScrollRotate, emission2ndMap_UVMode, true, true);
                                LocalizedPropertyAlpha(emission2ndColor);
                                LocalizedProperty(emission2ndMainStrength);
                                lilEditorGUI.DrawLine();
                                TextureGUI(ref edSet.isShowEmission2ndBlendMask, maskBlendRGBAContent, emission2ndBlendMask, emission2ndBlend, emission2ndBlendMask_ScrollRotate, true, true);
                                LocalizedProperty(emission2ndBlendMode);
                                lilEditorGUI.DrawLine();
                                LocalizedProperty(emission2ndBlink);
                                lilEditorGUI.DrawLine();
                                LocalizedProperty(emission2ndUseGrad);
                                if(emission2ndUseGrad.floatValue == 1)
                                {
                                    EditorGUI.indentLevel++;
                                    LocalizedPropertyTexture(gradSpeedContent, emission2ndGradTex, emission2ndGradSpeed);
                                    if(lilEditorGUI.CheckPropertyToDraw(emission2ndGradSpeed)) lilTextureUtils.GradientEditor(material, "_e2g", emi2Grad, emission2ndGradSpeed);
                                    EditorGUI.indentLevel--;
                                }
                                lilEditorGUI.DrawLine();
                                LocalizedProperty(emission2ndParallaxDepth);
                                LocalizedProperty(emission2ndFluorescence);
                                EditorGUILayout.EndVertical();
                            }
                            EditorGUILayout.EndVertical();
                        }
                    }
                }

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Normal / Reflection
                GUILayout.Label(GetLoc("sNormalMapReflection"), boldLabel);

                //------------------------------------------------------------------------------------------------------------------------------
                // Normal
                if(ShouldDrawBlock(PropertyBlock.NormalMap))
                {
                    edSet.isShowBump = lilEditorGUI.Foldout(GetLoc("sNormalMapSetting"), edSet.isShowBump);
                    DrawMenuButton(GetLoc("sAnchorNormalMap"), PropertyBlock.NormalMap);
                    if(edSet.isShowBump)
                    {
                        //------------------------------------------------------------------------------------------------------------------------------
                        // 1st
                        if(ShouldDrawBlock(PropertyBlock.NormalMap1st))
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            LocalizedProperty(useBumpMap, false);
                            DrawMenuButton(GetLoc("sAnchorNormalMap"), PropertyBlock.NormalMap1st);
                            if(useBumpMap.floatValue == 1)
                            {
                                EditorGUILayout.BeginVertical(boxInnerHalf);
                                TextureGUI(ref edSet.isShowBumpMap, normalMapContent, bumpMap, bumpScale);
                                EditorGUILayout.EndVertical();
                            }
                            EditorGUILayout.EndVertical();
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // 2nd
                        if(ShouldDrawBlock(PropertyBlock.NormalMap2nd))
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            LocalizedProperty(useBump2ndMap, false);
                            DrawMenuButton(GetLoc("sAnchorNormalMap"), PropertyBlock.NormalMap2nd);
                            if(useBump2ndMap.floatValue == 1)
                            {
                                EditorGUILayout.BeginVertical(boxInnerHalf);
                                TextureGUI(ref edSet.isShowBump2ndMap, normalMapContent, bump2ndMap, bump2ndScale, bump2ndMap_UVMode, "UV Mode|UV0|UV1|UV2|UV3");
                                lilEditorGUI.DrawLine();
                                TextureGUI(ref edSet.isShowBump2ndScaleMask, maskStrengthContent, bump2ndScaleMask);
                                EditorGUILayout.EndVertical();
                            }
                            EditorGUILayout.EndVertical();
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Anisotropy
                        if(ShouldDrawBlock(PropertyBlock.Anisotropy))
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            LocalizedProperty(useAnisotropy, false);
                            DrawMenuButton(GetLoc("sAnchorAnisotropy"), PropertyBlock.Anisotropy);
                            if(useAnisotropy.floatValue == 1)
                            {
                                EditorGUILayout.BeginVertical(boxInnerHalf);
                                TextureGUI(ref edSet.isShowAnisotropyTangentMap, normalMapContent, anisotropyTangentMap);
                                lilEditorGUI.DrawLine();
                                TextureGUI(ref edSet.isShowAnisotropyScaleMask, maskStrengthContent, anisotropyScaleMask, anisotropyScale);
                                lilEditorGUI.DrawLine();
                                GUILayout.Label(GetLoc("sApplyTo"), boldLabel);
                                EditorGUI.indentLevel++;
                                LocalizedProperty(anisotropy2Reflection);
                                if(anisotropy2Reflection.floatValue != 0.0f)
                                {
                                    EditorGUI.indentLevel++;
                                    EditorGUILayout.LabelField("1st Specular", boldLabel);
                                    LocalizedProperty(anisotropyTangentWidth);
                                    LocalizedProperty(anisotropyBitangentWidth);
                                    LocalizedProperty(anisotropyShift);
                                    LocalizedProperty(anisotropyShiftNoiseScale);
                                    LocalizedProperty(anisotropySpecularStrength);
                                    lilEditorGUI.DrawLine();
                                    EditorGUILayout.LabelField("2nd Specular", boldLabel);
                                    LocalizedProperty(anisotropy2ndTangentWidth);
                                    LocalizedProperty(anisotropy2ndBitangentWidth);
                                    LocalizedProperty(anisotropy2ndShift);
                                    LocalizedProperty(anisotropy2ndShiftNoiseScale);
                                    LocalizedProperty(anisotropy2ndSpecularStrength);
                                    lilEditorGUI.DrawLine();
                                    LocalizedProperty(anisotropyShiftNoiseMask);
                                    EditorGUI.indentLevel--;
                                }
                                LocalizedProperty(anisotropy2MatCap);
                                LocalizedProperty(anisotropy2MatCap2nd);
                                EditorGUI.indentLevel--;
                                EditorGUILayout.EndVertical();
                            }
                            EditorGUILayout.EndVertical();
                        }
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Backlight
                if(!isGem && ShouldDrawBlock(PropertyBlock.Backlight))
                {
                    edSet.isShowBacklight = lilEditorGUI.Foldout(GetLoc("sBacklightSetting"), edSet.isShowBacklight);
                    DrawMenuButton(GetLoc("sAnchorBacklight"), PropertyBlock.Backlight);
                    if(edSet.isShowBacklight)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        LocalizedProperty(useBacklight, false);
                        DrawMenuButton(GetLoc("sAnchorBacklight"), PropertyBlock.Backlight);
                        if(useBacklight.floatValue == 1)
                        {
                            EditorGUILayout.BeginVertical(boxInnerHalf);
                            TextureGUI(ref edSet.isShowBacklightColorTex, colorMaskRGBAContent, backlightColorTex, backlightColor);
                            EditorGUI.indentLevel++;
                            LocalizedPropertyAlpha(backlightColor);
                            LocalizedProperty(backlightMainStrength);
                            LocalizedProperty(backlightReceiveShadow);
                            LocalizedProperty(backlightBackfaceMask);
                            EditorGUI.indentLevel--;
                            lilEditorGUI.DrawLine();
                            LocalizedProperty(backlightNormalStrength);
                            lilEditorGUI.InvBorderGUI(backlightBorder);
                            LocalizedProperty(backlightBlur);
                            LocalizedProperty(backlightDirectivity);
                            LocalizedProperty(backlightViewStrength);
                            EditorGUILayout.EndVertical();
                        }
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Reflection
                if(!isGem && ShouldDrawBlock(PropertyBlock.Reflection))
                {
                    edSet.isShowReflections = lilEditorGUI.Foldout(GetLoc("sReflectionsSetting"), edSet.isShowReflections);
                    DrawMenuButton(GetLoc("sAnchorReflection"), PropertyBlock.Reflection);
                    if(edSet.isShowReflections)
                    {
                        //------------------------------------------------------------------------------------------------------------------------------
                        // Reflection
                        EditorGUILayout.BeginVertical(boxOuter);
                        LocalizedProperty(useReflection, false);
                        DrawMenuButton(GetLoc("sAnchorReflection"), PropertyBlock.Reflection);
                        if(useReflection.floatValue == 1)
                        {
                            EditorGUILayout.BeginVertical(boxInnerHalf);
                            TextureGUI(ref edSet.isShowSmoothnessTex, smoothnessContent, smoothnessTex, smoothness);
                            LocalizedProperty(gsaaStrength, 1);
                            lilEditorGUI.DrawLine();
                            TextureGUI(ref edSet.isShowMetallicGlossMap, metallicContent, metallicGlossMap, metallic);
                            lilEditorGUI.DrawLine();
                            TextureGUI(ref edSet.isShowReflectionColorTex, colorMaskRGBAContent, reflectionColorTex, reflectionColor);
                            EditorGUI.indentLevel++;
                            LocalizedPropertyAlpha(reflectionColor);
                            LocalizedProperty(reflectance);
                            EditorGUI.indentLevel--;
                            lilEditorGUI.DrawLine();
                            DrawSpecularMode();
                            LocalizedProperty(applyReflection);
                            if(applyReflection.floatValue == 1.0f)
                            {
                                EditorGUI.indentLevel++;
                                LocalizedProperty(reflectionNormalStrength);
                                LocalizedPropertyTexture(cubemapContent, reflectionCubeTex, reflectionCubeColor);
                                LocalizedProperty(reflectionCubeOverride);
                                LocalizedProperty(reflectionCubeEnableLighting);
                                EditorGUI.indentLevel--;
                            }
                            if(isTransparent) LocalizedProperty(reflectionApplyTransparency);
                            LocalizedProperty(reflectionBlendMode);
                            EditorGUILayout.EndVertical();
                        }
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // MatCap
                DrawMatCapSettings();

                //------------------------------------------------------------------------------------------------------------------------------
                // Rim
                DrawRimSettings();

                //------------------------------------------------------------------------------------------------------------------------------
                // Glitter
                DrawGlitterSettings();

                //------------------------------------------------------------------------------------------------------------------------------
                // Gem
                if(isGem && ShouldDrawBlock(PropertyBlock.Gem))
                {
                    edSet.isShowGem = lilEditorGUI.Foldout(GetLoc("sGemSetting"), edSet.isShowGem);
                    DrawMenuButton(GetLoc("sAnchorGem"), PropertyBlock.Gem);
                    if(edSet.isShowGem)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sGem"), customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorGem"), PropertyBlock.Gem);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        GUILayout.Label(GetLoc("sRefraction"), boldLabel);
                        EditorGUI.indentLevel++;
                        LocalizedProperty(refractionStrength);
                        LocalizedProperty(refractionFresnelPower);
                        EditorGUI.indentLevel--;
                        lilEditorGUI.DrawLine();
                        GUILayout.Label(GetLoc("sGem"), boldLabel);
                        EditorGUI.indentLevel++;
                        LocalizedProperty(gemChromaticAberration);
                        LocalizedProperty(gemEnvContrast);
                        LocalizedProperty(gemEnvColor);
                        lilEditorGUI.DrawLine();
                        LocalizedProperty(gemParticleLoop);
                        LocalizedProperty(gemParticleColor);
                        EditorGUI.indentLevel--;
                        lilEditorGUI.DrawLine();
                        LocalizedProperty(gemVRParallaxStrength);
                        LocalizedPropertyTexture(smoothnessContent, smoothnessTex, smoothness);
                        LocalizedProperty(reflectance);
                        LocalizedPropertyTexture(cubemapContent, reflectionCubeTex, reflectionCubeColor);
                        LocalizedProperty(reflectionCubeOverride);
                        LocalizedProperty(reflectionCubeEnableLighting);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Advanced
                GUILayout.Label(GetLoc("sAdvanced"), boldLabel);

                //------------------------------------------------------------------------------------------------------------------------------
                // Outline
                DrawOutlineSettings(material);

                //------------------------------------------------------------------------------------------------------------------------------
                // Parallax
                if(ShouldDrawBlock(PropertyBlock.Parallax))
                {
                    edSet.isShowParallax = lilEditorGUI.Foldout(GetLoc("sParallax"), edSet.isShowParallax);
                    DrawMenuButton(GetLoc("sAnchorParallax"), PropertyBlock.Parallax);
                    if(edSet.isShowParallax)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        LocalizedProperty(useParallax, false);
                        DrawMenuButton(GetLoc("sAnchorParallax"), PropertyBlock.Parallax);
                        if(useParallax.floatValue == 1)
                        {
                            EditorGUILayout.BeginVertical(boxInnerHalf);
                            LocalizedPropertyTexture(parallaxContent, parallaxMap, parallax);
                            LocalizedProperty(parallaxOffset);
                            LocalizedProperty(usePOM);
                            EditorGUILayout.EndVertical();
                        }
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Distance Fade
                if(!isGem && ShouldDrawBlock(PropertyBlock.DistanceFade))
                {
                    edSet.isShowDistanceFade = lilEditorGUI.Foldout(GetLoc("sDistanceFade"), edSet.isShowDistanceFade);
                    DrawMenuButton(GetLoc("sAnchorDistanceFade"), PropertyBlock.DistanceFade);
                    if(edSet.isShowDistanceFade)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sDistanceFade"), customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorDistanceFade"), PropertyBlock.DistanceFade);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        LocalizedProperty(distanceFadeColor);
                        EditorGUI.indentLevel++;
                        LocalizedProperty(distanceFade);
                        LocalizedProperty(distanceFadeMode);
                        EditorGUI.indentLevel--;
                        DrawLine();
                        EditorGUILayout.LabelField(GetLoc("sRimLight"));
                        EditorGUI.indentLevel++;
                        LocalizedProperty(distanceFadeRimColor);
                        LocalizedPropertyAlpha(distanceFadeRimColor);
                        LocalizedProperty(distanceFadeRimFresnelPower);
                        EditorGUI.indentLevel--;
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // AudioLink
                if(ShouldDrawBlock(PropertyBlock.AudioLink))
                {
                    edSet.isShowAudioLink = lilEditorGUI.Foldout(GetLoc("sAudioLink"), edSet.isShowAudioLink);
                    DrawMenuButton(GetLoc("sAnchorAudioLink"), PropertyBlock.AudioLink);
                    if(edSet.isShowAudioLink)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        LocalizedProperty(useAudioLink, false);
                        DrawMenuButton(GetLoc("sAnchorAudioLink"), PropertyBlock.AudioLink);
                        if(useAudioLink.floatValue == 1)
                        {
                            string sALParamsNone = BuildParams(GetLoc("sOffset"), GetLoc("sAudioLinkBand"), GetLoc("sAudioLinkBandBass"), GetLoc("sAudioLinkBandLowMid"), GetLoc("sAudioLinkBandHighMid"), GetLoc("sAudioLinkBandTreble"));
                            string sALParamsPos = BuildParams(GetLoc("sScale"), GetLoc("sOffset"), GetLoc("sAudioLinkBand"), GetLoc("sAudioLinkBandBass"), GetLoc("sAudioLinkBandLowMid"), GetLoc("sAudioLinkBandHighMid"), GetLoc("sAudioLinkBandTreble"));
                            string sALParamsUV = BuildParams(GetLoc("sScale"), GetLoc("sOffset"), GetLoc("sAngle"), GetLoc("sAudioLinkBand"), GetLoc("sAudioLinkBandBass"), GetLoc("sAudioLinkBandLowMid"), GetLoc("sAudioLinkBandHighMid"), GetLoc("sAudioLinkBandTreble"));
                            EditorGUILayout.BeginVertical(boxInnerHalf);
                            LocalizedProperty(audioLinkUVMode);
                            if(audioLinkUVMode.floatValue == 0) LocalizedProperty(audioLinkUVParams, sALParamsNone);
                            if(audioLinkUVMode.floatValue == 1) LocalizedProperty(audioLinkUVParams, sALParamsPos);
                            if(audioLinkUVMode.floatValue == 2) LocalizedProperty(audioLinkUVParams, sALParamsUV);
                            if(audioLinkUVMode.floatValue == 3) TextureGUI(ref edSet.isShowAudioLinkMask, audioLinkMaskContent, audioLinkMask, null, audioLinkMask_ScrollRotate, audioLinkMask_UVMode, true, true);
                            if(audioLinkUVMode.floatValue == 4)
                            {
                                TextureGUI(ref edSet.isShowAudioLinkMask, audioLinkMaskSpectrumContent, audioLinkMask, null, audioLinkMask_ScrollRotate, audioLinkMask_UVMode, true, true);
                                lilEditorGUI.DrawVectorAs4Float(audioLinkUVParams, "Volume", "Base Boost", "Treble Boost", "Line Width");
                            }
                            if(audioLinkUVMode.floatValue == 5)
                            {
                                LocalizedProperty(audioLinkUVParams, sALParamsPos);
                                LocalizedProperty(audioLinkStart);
                            }
                            lilEditorGUI.DrawLine();
                            GUILayout.Label(GetLoc("sAudioLinkDefaultValue"), boldLabel);
                            EditorGUI.indentLevel++;
                            if(audioLinkUVMode.floatValue == 4) lilEditorGUI.DrawVectorAs4Float(audioLinkDefaultValue, GetLoc("sStrength"), "Detail", "Speed", GetLoc("sThreshold"));
                            else LocalizedProperty(audioLinkDefaultValue, BuildParams(GetLoc("sStrength"), GetLoc("sBlinkStrength"), GetLoc("sBlinkSpeed"), GetLoc("sThreshold")));
                            EditorGUI.indentLevel--;
                            lilEditorGUI.DrawLine();
                            GUILayout.Label(GetLoc("sApplyTo"), boldLabel);
                            EditorGUI.indentLevel++;
                            LocalizedProperty(audioLink2Main2nd);
                            LocalizedProperty(audioLink2Main3rd);
                            LocalizedProperty(audioLink2Emission);
                            LocalizedProperty(audioLink2EmissionGrad);
                            LocalizedProperty(audioLink2Emission2nd);
                            LocalizedProperty(audioLink2Emission2ndGrad);
                            LocalizedProperty(audioLink2Vertex);
                            if(audioLink2Vertex.floatValue == 1)
                            {
                                EditorGUI.indentLevel++;
                                LocalizedProperty(audioLinkVertexUVMode);
                                if(audioLinkVertexUVMode.floatValue == 0) LocalizedProperty(audioLinkVertexUVParams, sALParamsNone);
                                if(audioLinkVertexUVMode.floatValue == 1) LocalizedProperty(audioLinkVertexUVParams, sALParamsPos);
                                if(audioLinkVertexUVMode.floatValue == 2) LocalizedProperty(audioLinkVertexUVParams, sALParamsUV);
                                if(audioLinkVertexUVMode.floatValue == 3) TextureGUI(ref edSet.isShowAudioLinkMask, audioLinkMaskContent, audioLinkMask, null, audioLinkMask_ScrollRotate, audioLinkMask_UVMode, true, true);
                                if(audioLinkVertexUVMode.floatValue == 1) LocalizedProperty(audioLinkVertexStart);
                                lilEditorGUI.DrawLine();
                                LocalizedProperty(audioLinkVertexStrength);
                                EditorGUI.indentLevel--;
                            }
                            EditorGUI.indentLevel--;
                            lilEditorGUI.DrawLine();
                            LocalizedProperty(audioLinkAsLocal);
                            if(audioLinkAsLocal.floatValue == 1)
                            {
                                LocalizedPropertyTexture(audioLinkLocalMapContent, audioLinkLocalMap);
                                LocalizedProperty(audioLinkLocalMapParams);
                            }
                            EditorGUILayout.EndVertical();
                        }
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Dissolve
                if(ShouldDrawBlock(PropertyBlock.Dissolve))
                {
                    edSet.isShowDissolve = lilEditorGUI.Foldout(GetLoc("sDissolve"), edSet.isShowDissolve);
                    DrawMenuButton(GetLoc("sAnchorDissolve"), PropertyBlock.Dissolve);
                    if(edSet.isShowDissolve && ((renderingModeBuf == RenderingMode.Opaque && !isMulti) || (isMulti && transparentModeMat.floatValue == 0.0f)))
                    {
                        GUILayout.Label(GetLoc("sDissolveWarnOpaque"), wrapLabel);
                    }
                    if(edSet.isShowDissolve && (renderingModeBuf != RenderingMode.Opaque || (isMulti && transparentModeMat.floatValue != 0.0f)))
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        LocalizedProperty(dissolveParams, false);
                        DrawMenuButton(GetLoc("sAnchorDissolve"), PropertyBlock.Dissolve);
                        if(dissolveParams.vectorValue.x != 0)
                        {
                            EditorGUILayout.BeginVertical(boxInnerHalf);
                            LocalizedProperty(dissolveParams, sDissolveParamsOther);
                            float dissolveX = (float) Math.Round(dissolveParams.vectorValue.x);
                            float dissolveY = (float) Math.Round(dissolveParams.vectorValue.y);
                            
                            if(dissolveX == 1.0f)                                         TextureGUI(ref edSet.isShowDissolveMask, maskBlendContent, dissolveMask);
                            if(dissolveX == 2.0f && dissolveY == 0.0f) LocalizedProperty(dissolvePos, "sPosition|2");
                            if(dissolveX == 2.0f && dissolveY == 1.0f) LocalizedProperty(dissolvePos, "sVector|2");
                            if(dissolveX == 3.0f && dissolveY == 0.0f) LocalizedProperty(dissolvePos, "sPosition|3");
                            if(dissolveX == 3.0f && dissolveY == 1.0f) LocalizedProperty(dissolvePos, "sVector|3");
                            TextureGUI(ref edSet.isShowDissolveNoiseMask, noiseMaskContent, dissolveNoiseMask, dissolveNoiseStrength, dissolveNoiseMask_ScrollRotate);
                            LocalizedProperty(dissolveColor);
                            EditorGUILayout.EndVertical();
                        }
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // IDMask
                if(ShouldDrawBlock(PropertyBlock.IDMask))
                {
                    edSet.isShowIDMask = lilEditorGUI.Foldout(GetLoc("sIDMask"), edSet.isShowIDMask);
                    DrawMenuButton(GetLoc("sAnchorIDMask"), PropertyBlock.IDMask);
                    if(edSet.isShowIDMask)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("ID Mask"), customToggleFont);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        EditorGUILayout.HelpBox("It is recommended that these properties be set from scripts.", MessageType.Warning);
                        EditorGUILayout.HelpBox("If you want to mask vertex ids 1000 to 1999, set:\r\n_IDMask1 = 1\r\n_IDMaskIndex1 = 1000\r\n_IDMaskIndex2 = 2000", MessageType.Info);
                        LocalizedProperty(idMaskCompile);
                        LocalizedProperty(idMaskFrom);
                        LocalizedProperty(idMaskIsBitmap);

                        LocalizedProperty(idMask1);
                        LocalizedProperty(idMask2);
                        LocalizedProperty(idMask3);
                        LocalizedProperty(idMask4);
                        LocalizedProperty(idMask5);
                        LocalizedProperty(idMask6);
                        LocalizedProperty(idMask7);
                        LocalizedProperty(idMask8);
                        LocalizedProperty(idMaskIndex1);
                        LocalizedProperty(idMaskIndex2);
                        LocalizedProperty(idMaskIndex3);
                        LocalizedProperty(idMaskIndex4);
                        LocalizedProperty(idMaskIndex5);
                        LocalizedProperty(idMaskIndex6);
                        LocalizedProperty(idMaskIndex7);
                        LocalizedProperty(idMaskIndex8);
                        LocalizedProperty(idMaskControlsDissolve);

                        if(idMaskControlsDissolve.p != null && idMaskControlsDissolve.floatValue > 0.5f)
                        {
                            LocalizedProperty(idMaskPrior1);
                            LocalizedProperty(idMaskPrior2);
                            LocalizedProperty(idMaskPrior3);
                            LocalizedProperty(idMaskPrior4);
                            LocalizedProperty(idMaskPrior5);
                            LocalizedProperty(idMaskPrior6);
                            LocalizedProperty(idMaskPrior7);
                            LocalizedProperty(idMaskPrior8);
                        }

                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // UDIM Discard
                if (ShouldDrawBlock(PropertyBlock.UDIMDiscard))
                {
                    edSet.isShowUDIMDiscard = lilEditorGUI.Foldout(GetLoc("sUDIMDiscard"), edSet.isShowUDIMDiscard);
                    DrawMenuButton(GetLoc("sAnchorUDIMDiscard"), PropertyBlock.UDIMDiscard);
                    if(edSet.isShowUDIMDiscard)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        LocalizedProperty(udimDiscardCompile); 
                        DrawMenuButton(GetLoc("sUDIMDiscard"), PropertyBlock.UDIMDiscard);
                        if (udimDiscardCompile.floatValue == 1)
                        {
                            EditorGUILayout.BeginVertical(boxInnerHalf);
                            EditorGUILayout.HelpBox("Your model needs to be set up for this feature! Place groups of vertexes on different whole number UV tiles.", MessageType.Info);
                            LocalizedProperty(udimDiscardUV);
                            LocalizedProperty(udimDiscardMethod);

                            void UVDIMToggle(Rect position, MaterialProperty prop)
                            {
                                bool value = prop.floatValue != 0.0f;
                                EditorGUI.BeginChangeCheck();
                                EditorGUI.showMixedValue = prop.hasMixedValue;
                                value = EditorGUI.Toggle(position, GUIContent.none, value);
                                EditorGUI.showMixedValue = false;

                                if(EditorGUI.EndChangeCheck())
                                {
                                    prop.floatValue = value ? 1.0f : 0.0f;
                                }
                            }

                            var r0 = EditorGUILayout.GetControlRect(false); r0.width = 16;
                            var r1 = EditorGUILayout.GetControlRect(false); r1.width = 16;
                            var r2 = EditorGUILayout.GetControlRect(false); r2.width = 16;
                            var r3 = EditorGUILayout.GetControlRect(false); r3.width = 16;

                            UVDIMToggle(r0, udimDiscardRow3_0); r0.x += 40;
                            UVDIMToggle(r1, udimDiscardRow2_0); r1.x += 40;
                            UVDIMToggle(r2, udimDiscardRow1_0); r2.x += 40;
                            UVDIMToggle(r3, udimDiscardRow0_0); r3.x += 40;

                            UVDIMToggle(r0, udimDiscardRow3_1); r0.x += 40;
                            UVDIMToggle(r1, udimDiscardRow2_1); r1.x += 40;
                            UVDIMToggle(r2, udimDiscardRow1_1); r2.x += 40;
                            UVDIMToggle(r3, udimDiscardRow0_1); r3.x += 40;

                            UVDIMToggle(r0, udimDiscardRow3_2); r0.x += 40;
                            UVDIMToggle(r1, udimDiscardRow2_2); r1.x += 40;
                            UVDIMToggle(r2, udimDiscardRow1_2); r2.x += 40;
                            UVDIMToggle(r3, udimDiscardRow0_2); r3.x += 40;

                            UVDIMToggle(r0, udimDiscardRow3_3);
                            UVDIMToggle(r1, udimDiscardRow2_3);
                            UVDIMToggle(r2, udimDiscardRow1_3);
                            UVDIMToggle(r3, udimDiscardRow0_3);

                            EditorGUILayout.EndVertical();
                        }

                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Refraction
                if(isRefr && ShouldDrawBlock(PropertyBlock.Refraction))
                {
                    edSet.isShowRefraction = lilEditorGUI.Foldout(GetLoc("sRefractionSetting"), edSet.isShowRefraction);
                    DrawMenuButton(GetLoc("sAnchorRefraction"), PropertyBlock.Refraction);
                    if(edSet.isShowRefraction)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sRefraction"), customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorRefraction"), PropertyBlock.Refraction);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        LocalizedProperty(refractionStrength);
                        LocalizedProperty(refractionFresnelPower);
                        LocalizedProperty(refractionColorFromMain);
                        LocalizedProperty(refractionColor);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Fur
                if(isFur && ShouldDrawBlock(PropertyBlock.Fur))
                {
                    edSet.isShowFur = lilEditorGUI.Foldout(GetLoc("sFurSetting"), edSet.isShowFur);
                    DrawMenuButton(GetLoc("sAnchorFur"), PropertyBlock.Fur);
                    if(edSet.isShowFur)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sFur"), customToggleFont);
                        DrawMenuButton(GetLoc("sAnchorFur"), PropertyBlock.Fur);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        LocalizedPropertyTexture(normalMapContent, furVectorTex, furVectorScale);
                        LocalizedPropertyTexture(lengthMaskContent, furLengthMask);
                        LocalizedProperty(furVector);
                        if(isTwoPass) LocalizedProperty(furCutoutLength);
                        LocalizedProperty(vertexColor2FurVector);
                        LocalizedProperty(furGravity);
                        LocalizedProperty(furRandomize);
                        lilEditorGUI.DrawLine();
                        LocalizedPropertyTexture(noiseMaskContent, furNoiseMask);
                        UVSettingGUI(furNoiseMask);
                        LocalizedPropertyTexture(alphaMaskContent, furMask);
                        LocalizedProperty(furAO);
                        lilEditorGUI.DrawLine();
                        LocalizedProperty(furLayerNum);
                        lilEditorGUI.MinusRangeGUI(furRootOffset, GetLoc("sRootWidth"));
                        LocalizedProperty(furTouchStrength);
                        lilEditorGUI.DrawLine();
                        EditorGUILayout.LabelField(GetLoc("sRimLight"), EditorStyles.boldLabel);
                        EditorGUI.indentLevel++;
                        LocalizedProperty(furRimColor);
                        LocalizedProperty(furRimFresnelPower);
                        LocalizedProperty(furRimAntiLight);
                        EditorGUI.indentLevel--;
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Stencil
                DrawStencilSettings(material);

                //------------------------------------------------------------------------------------------------------------------------------
                // Rendering
                if(ShouldDrawBlock(PropertyBlock.Rendering))
                {
                    edSet.isShowRendering = lilEditorGUI.Foldout(GetLoc("sRenderingSetting"), edSet.isShowRendering);
                    DrawMenuButton(GetLoc("sAnchorRendering"), PropertyBlock.Rendering);
                    if(edSet.isShowRendering)
                    {
                        //------------------------------------------------------------------------------------------------------------------------------
                        // Reset Button
                        if(lilEditorGUI.Button(GetLoc("sRenderingReset")))
                        {
                            material.enableInstancing = false;
                            SetupMaterialWithRenderingMode(renderingModeBuf, transparentModeBuf);
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Base
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            EditorGUILayout.LabelField(GetLoc("sRenderingSetting"), customToggleFont);
                            EditorGUILayout.BeginVertical(boxInner);
                            //------------------------------------------------------------------------------------------------------------------------------
                            // Shader
                            int shaderType = 0;
                            int shaderTypeBuf = shaderType;
                            shaderType = lilEditorGUI.Popup(GetLoc("sShaderType"),shaderType,new string[]{GetLoc("sShaderTypeNormal"),GetLoc("sShaderTypeLite")});
                            if(shaderTypeBuf != shaderType)
                            {
                                if(shaderType==0) isLite = false;
                                if(shaderType==1) isLite = true;
                                SetupMaterialWithRenderingMode(renderingModeBuf, transparentModeBuf);
                            }

                            //------------------------------------------------------------------------------------------------------------------------------
                            // Rendering
                            if(renderingModeBuf == RenderingMode.Transparent || renderingModeBuf == RenderingMode.Fur || renderingModeBuf == RenderingMode.FurTwoPass || (isMulti && (transparentModeMat.floatValue == 2.0f || transparentModeMat.floatValue == 4.0f)))
                            {
                                LocalizedProperty(subpassCutoff);
                            }
                            LocalizedProperty(cull);
                            LocalizedProperty(zclip);
                            LocalizedProperty(zwrite);
                            LocalizedProperty(ztest);
                            LocalizedProperty(offsetFactor);
                            LocalizedProperty(offsetUnits);
                            LocalizedProperty(colorMask);
                            LocalizedProperty(alphaToMask);
                            LocalizedProperty(lilShadowCasterBias);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlend, GetLoc("sForward"), srcBlend, dstBlend, srcBlendAlpha, dstBlendAlpha, blendOp, blendOpAlpha);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendAdd, GetLoc("sForwardAdd"), srcBlendFA, dstBlendFA, srcBlendAlphaFA, dstBlendAlphaFA, blendOpFA, blendOpAlphaFA);
                            lilEditorGUI.DrawLine();
                            if(!isCustomEditor) EnableInstancingField();
                            RenderQueueField();
                            EditorGUILayout.EndVertical();
                            EditorGUILayout.EndVertical();
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Pre
                        if(transparentModeBuf == TransparentMode.TwoPass)
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            EditorGUILayout.LabelField("PrePass", customToggleFont);
                            EditorGUILayout.BeginVertical(boxInner);
                            LocalizedProperty(preCull);
                            LocalizedProperty(preZclip);
                            LocalizedProperty(preZwrite);
                            LocalizedProperty(preZtest);
                            LocalizedProperty(preOffsetFactor);
                            LocalizedProperty(preOffsetUnits);
                            LocalizedProperty(preColorMask);
                            LocalizedProperty(preAlphaToMask);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendPre, GetLoc("sForward"), preSrcBlend, preDstBlend, preSrcBlendAlpha, preDstBlendAlpha, preBlendOp, preBlendOpAlpha);
                            EditorGUILayout.EndVertical();
                            EditorGUILayout.EndVertical();
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Outline
                        if(isOutl)
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            EditorGUILayout.LabelField(GetLoc("sOutline"), customToggleFont);
                            EditorGUILayout.BeginVertical(boxInner);
                            LocalizedProperty(outlineCull);
                            LocalizedProperty(outlineZclip);
                            LocalizedProperty(outlineZwrite);
                            LocalizedProperty(outlineZtest);
                            LocalizedProperty(outlineOffsetFactor);
                            LocalizedProperty(outlineOffsetUnits);
                            LocalizedProperty(outlineColorMask);
                            LocalizedProperty(outlineAlphaToMask);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendOutline, GetLoc("sForward"), outlineSrcBlend, outlineDstBlend, outlineSrcBlendAlpha, outlineDstBlendAlpha, outlineBlendOp, outlineBlendOpAlpha);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendAddOutline, GetLoc("sForwardAdd"), outlineSrcBlendFA, outlineDstBlendFA, outlineSrcBlendAlphaFA, outlineDstBlendAlphaFA, outlineBlendOpFA, outlineBlendOpAlphaFA);
                            EditorGUILayout.EndVertical();
                            EditorGUILayout.EndVertical();
                        }

                        //------------------------------------------------------------------------------------------------------------------------------
                        // Fur
                        if(isFur)
                        {
                            EditorGUILayout.BeginVertical(boxOuter);
                            EditorGUILayout.LabelField(GetLoc("sFur"), customToggleFont);
                            EditorGUILayout.BeginVertical(boxInner);
                            LocalizedProperty(furCull);
                            LocalizedProperty(furZclip);
                            LocalizedProperty(furZwrite);
                            LocalizedProperty(furZtest);
                            LocalizedProperty(furOffsetFactor);
                            LocalizedProperty(furOffsetUnits);
                            LocalizedProperty(furColorMask);
                            LocalizedProperty(furAlphaToMask);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendFur, GetLoc("sForward"), furSrcBlend, furDstBlend, furSrcBlendAlpha, furDstBlendAlpha, furBlendOp, furBlendOpAlpha);
                            lilEditorGUI.DrawLine();
                            BlendSettingGUI(ref edSet.isShowBlendAddFur, GetLoc("sForwardAdd"), furSrcBlendFA, furDstBlendFA, furSrcBlendAlphaFA, furDstBlendAlphaFA, furBlendOpFA, furBlendOpAlphaFA);
                            EditorGUILayout.EndVertical();
                            EditorGUILayout.EndVertical();
                        }
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Light Bake
                if(ShouldDrawBlock("Double Sided Global Illumination", "Global Illumination"))
                {
                    edSet.isShowLightBake = lilEditorGUI.Foldout(GetLoc("sLightBakeSetting"), edSet.isShowLightBake);
                    //DrawMenuButton(GetLoc("sAnchorLightBake"), PropertyBlock.LightBake);
                    if(edSet.isShowLightBake)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sLightBakeSetting"), customToggleFont);
                        EditorGUILayout.BeginVertical(boxInner);
                        if(!isCustomEditor) DoubleSidedGIField();
                        if(!isCustomEditor) LightmapEmissionFlagsProperty();
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }

                //------------------------------------------------------------------------------------------------------------------------------
                // Tessellation
                if(ShouldDrawBlock(PropertyBlock.Tessellation))
                {
                    edSet.isShowTess = lilEditorGUI.Foldout(GetLoc("sTessellationSetting"), edSet.isShowTess);
                    DrawMenuButton(GetLoc("sAnchorTessellation"), PropertyBlock.Tessellation);
                    if(edSet.isShowTess)
                    {
                        EditorGUILayout.BeginVertical(boxOuter);
                        if(isTess != EditorGUILayout.ToggleLeft(GetLoc("sTessellation"), isTess, customToggleFont))
                        {
                            isTess = !isTess;
                            SetupMaterialWithRenderingMode(renderingModeBuf, transparentModeBuf);
                        }
                        if(isTess)
                        {
                            EditorGUILayout.BeginVertical(boxInner);
                            LocalizedProperty(tessEdge);
                            LocalizedProperty(tessStrength);
                            LocalizedProperty(tessShrink);
                            LocalizedProperty(tessFactorMax);
                            EditorGUILayout.EndVertical();
                        }
                        EditorGUILayout.EndVertical();
                    }
                }

                EditorGUILayout.Space();

                //------------------------------------------------------------------------------------------------------------------------------
                // Optimization
                if(!isMultiVariants && ShouldDrawBlock())
                {
                    GUILayout.Label(GetLoc("sOptimization"), boldLabel);
                    edSet.isShowOptimization = lilEditorGUI.Foldout(GetLoc("sOptimization"), edSet.isShowOptimization);
                    lilEditorGUI.DrawHelpButton(GetLoc("sAnchorOptimization"));
                    if(edSet.isShowOptimization)
                    {
                        // Optimization
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sOptimization"), customToggleFont);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        DrawOptimizationButton(material, !(isLite && isMulti));
                        lilEditorGUI.RemoveUnusedPropertiesGUI(material);
                        // Preserve the old controls, but prevent silent loss of active NN color settings.
                        bool nnBakeGuard = materials.Any(global::NekoNeko.NNToon.NNStaticColorBaker.HasActiveNNColor);
                        if(nnBakeGuard)
                            EditorGUILayout.HelpBox("NN色調整が有効なため、従来の色焼き込みは一時無効です。下のNN静的色焼き込みを使用してください。", MessageType.Info);
                        using(new EditorGUI.DisabledScope(nnBakeGuard))
                        {
                            TextureBakeGUI(material, 0);
                            TextureBakeGUI(material, 1);
                            TextureBakeGUI(material, 2);
                            TextureBakeGUI(material, 3);
                        }
                        if(materials.Length == 1 && GUILayout.Button("NN静的色焼き込み (非破壊・試験版)"))
                            global::NekoNeko.NNToon.NNStaticColorBaker.OpenFor(material);
                        if(lilEditorGUI.Button(GetLoc("sConvertLite"))) CreateLiteMaterial(material);
                        if(mtoon != null && lilEditorGUI.Button(GetLoc("sConvertMToon"))) CreateMToonMaterial(material);
                        if(!isMulti && !isFur && !isRefr && !isGem && lilEditorGUI.Button(GetLoc("sConvertMulti"))) CreateMultiMaterial(material);
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();

                        // Bake Textures
                        EditorGUILayout.BeginVertical(boxOuter);
                        EditorGUILayout.LabelField(GetLoc("sBake"), customToggleFont);
                        EditorGUILayout.BeginVertical(boxInnerHalf);
                        if(!isGem && lilEditorGUI.Button(GetLoc("sShadow1stColor")))   AutoBakeColoredMask(material, shadowColorTex,       shadowColor,        "Shadow1stColor");
                        if(!isGem && lilEditorGUI.Button(GetLoc("sShadow2ndColor")))   AutoBakeColoredMask(material, shadow2ndColorTex,    shadow2ndColor,     "Shadow2ndColor");
                        if(!isGem && lilEditorGUI.Button(GetLoc("sShadow3rdColor")))   AutoBakeColoredMask(material, shadow3rdColorTex,    shadow3rdColor,     "Shadow3rdColor");
                        if(!isGem && lilEditorGUI.Button(GetLoc("sReflection")))       AutoBakeColoredMask(material, reflectionColorTex,   reflectionColor,    "ReflectionColor");
                        if(lilEditorGUI.Button(GetLoc("sMatCap")))                     AutoBakeColoredMask(material, matcapBlendMask,      matcapColor,        "MatCapColor");
                        if(lilEditorGUI.Button(GetLoc("sMatCap2nd")))                  AutoBakeColoredMask(material, matcap2ndBlendMask,   matcap2ndColor,     "MatCap2ndColor");
                        if(lilEditorGUI.Button(GetLoc("sRimLight")))                   AutoBakeColoredMask(material, rimColorTex,          rimColor,           "RimColor");
                        if(((!isRefr && !isFur && !isGem && !isCustomShader) || (isCustomShader && isOutl)) && lilEditorGUI.EditorButton(GetLoc("sSettingTexOutlineColor"))) AutoBakeColoredMask(material, outlineColorMask, outlineColor, "OutlineColor");
                        EditorGUILayout.EndVertical();
                        EditorGUILayout.EndVertical();
                    }
                }
            }
        }
    }
}
#endif
