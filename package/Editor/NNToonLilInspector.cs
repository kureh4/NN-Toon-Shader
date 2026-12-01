// lilToon 2.4.1 Inspector presentation port. Original GUI helpers and labels: MIT (lilxyzw).
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace NekoNeko.NNToon {
 public sealed class AlphaInspector : ShaderGUI {
    static bool Japanese { get { return EditorPrefs.GetBool("NNToon.UI.Japanese",true); } set { EditorPrefs.SetBool("NNToon.UI.Japanese",value); } }
    static int tab; static string query=""; static bool styled; static bool skin;
    static readonly Dictionary<string,string[]> Loc = new Dictionary<string,string[]> {
            { "sEditorModeAdvanced", new[]{"詳細設定","Advanced"} },
            { "sEditorModePreset", new[]{"プリセット","Preset"} },
            { "sEditorModeShaderSetting", new[]{"シェーダー設定","Shader Setting"} },
            { "sBaseSetting", new[]{"基本設定","Base Setting"} },
            { "sRenderingMode", new[]{"描画モード","Rendering Mode"} },
            { "sLightingSettings", new[]{"ライティング・明るさ設定","Lighting"} },
            { "sMainUV", new[]{"UV設定","UV Setting"} },
            { "sColors", new[]{"色設定","Color"} },
            { "sMainColorSetting", new[]{"メインカラー / 透過設定","Main Color / Alpha"} },
            { "sMainColorAlpha", new[]{"メインカラー / 透過","Main Color / Alpha"} },
            { "sShadowSetting", new[]{"影設定","Shadow"} },
            { "sBacklightSetting", new[]{"逆光ライト","Backlight"} },
            { "sOutlineSetting", new[]{"輪郭線設定","Outline"} },
            { "sEmissionSetting", new[]{"発光設定","Emission"} },
            { "sParallax", new[]{"視差マップ","Parallax"} },
            { "sAudioLink", new[]{"AudioLink","AudioLink"} },
            { "sDissolve", new[]{"Dissolve","Dissolve"} },
            { "sNormalMapSetting", new[]{"ノーマルマップ設定","Normal Map"} },
            { "sReflectionsSetting", new[]{"光沢設定","Reflections"} },
            { "sMatCapSetting", new[]{"マットキャップ設定","MatCap"} },
            { "sRimLightSetting", new[]{"リムライト設定","Rim Light"} },
            { "sGlitterSetting", new[]{"ラメ設定","Glitter"} },
            { "sStencilSetting", new[]{"ステンシル設定","Stencil"} },
            { "sRenderingSetting", new[]{"レンダリング設定","Rendering"} },
            { "sOptimization", new[]{"最適化","Optimization"} },
    };
    static string L(string key) { return Loc.TryGetValue(key,out var v)?v[Japanese?0:1]:key; }
    static string T(string jp,string en) { return Japanese?jp:en; }
    MaterialEditor editor; Dictionary<string,MaterialProperty> map; Dictionary<string,PropInfo> info; HashSet<string> drawn=new HashSet<string>();
    static readonly string[][] Blocks = {
        new[]{"base","sBaseSetting","","_Cull","_Cutoff","_EnableOutlines"},
        new[]{"light","sLightingSettings","","_LightingColorMode","_LightingDirectionMode","_LightingMinLightBrightness","_LightingCapEnabled","_LightingCap","_LightingMonochromatic","_NNLilLighting","_NNLightMinLimit","_NNLightMaxLimit","_NNMonochromeLighting","_NNAsUnlit"},
        new[]{"uv","sMainUV","","_MainTexUV","_MainTexPan"},
        new[]{"main","sMainColorSetting","","_MainTex+_Color","_MainColorAdjustToggle","_AlphaMask","_MainAlphaMaskMode"},
        new[]{"shadow","sShadowSetting","_ShadingEnabled","_LightingMode","_ShadowColorTex+_ShadowColor","_ShadowBorder","_ShadowBlur","_Shadow2ndColorTex+_Shadow2ndColor","_Shadow2ndBorder","_Shadow2ndBlur","_Shadow3rdColorTex+_Shadow3rdColor","_Shadow3rdBorder","_Shadow3rdBlur"},
        new[]{"emission","sEmissionSetting","","_EnableEmission","_EmissionMap+_EmissionColor","_EmissionStrength","_EmissionMask","_EnableEmission1","_EmissionMap1+_EmissionColor1","_EmissionStrength1","_EnableEmission2","_EmissionMap2+_EmissionColor2","_EmissionStrength2","_EnableEmission3","_EmissionMap3+_EmissionColor3","_EmissionStrength3"},
        new[]{"normal","sNormalMapSetting","","_BumpMap+_BumpScale","_UseBump2ndMap","_Bump2ndMap+_Bump2ndScale"},
        new[]{"backlight","sBacklightSetting","_BacklightEnabled","_BacklightColor"},
        new[]{"reflection","sReflectionsSetting","","_MochieBRDF","_MochieMetallicMap+_MochieMetallicMultiplier","_MochieRoughnessMap+_MochieRoughnessMultiplier","_UseReflection","_EnableAniso","_ClearCoatBRDF","_CubeMapEnabled"},
        new[]{"matcap","sMatCapSetting","","_MatcapEnable","_Matcap+_MatcapColor","_MatcapIntensity","_Matcap2Enable","_Matcap2+_Matcap2Color","_Matcap2Intensity","_Matcap3Enable","_Matcap3+_Matcap3Color","_Matcap3Intensity","_Matcap4Enable","_Matcap4+_Matcap4Color","_Matcap4Intensity"},
        new[]{"rim","sRimLightSetting","","_EnableRimLighting","_RimLightColor","_RimBlendStrength","_RimWidth","_RimBlur","_EnableRim2Lighting","_Rim2LightColor","_Rim2BlendStrength","_EnableDepthRimLighting"},
        new[]{"glitter","sGlitterSetting","_GlitterEnable","_GlitterColor","_GlitterBrightness","_GlitterSize"},
        new[]{"outline","sOutlineSetting","_EnableOutlines","_LineColor","_LineWidth"},
        new[]{"parallax","sParallax","","_PoiParallax","_PoiInternalParallax"},
        new[]{"audio","sAudioLink","_EnableAudioLink"},
        new[]{"dissolve","sDissolve",""},
        new[]{"skin","肌・透過光 / Skin & SSS","","_PoiSkinEnabled","_SubsurfaceScattering"},
        new[]{"backface","裏面設定 / Back face","_BackFaceEnabled"},
        new[]{"mask","カラーマスク / Color masks","_RGBMaskEnabled"},
        new[]{"decal","デカール / Decals",""},
        new[]{"effects","特殊効果 / Effects",""},
        new[]{"vertex","頂点変形 / Vertex",""},
        new[]{"global","共通制御 / Global controls",""},
        new[]{"third","外部連携 / Integrations",""},
        new[]{"stencil","sStencilSetting",""},
        new[]{"render","sRenderingSetting","","_ZWrite","_ZTest","_Cull","_ColorMask"}
    };
    public override void ValidateMaterial(Material m) { if(Alpha.IsNN(m)) Alpha.Sync(m); }
    static bool Open(string key,string title,bool initial=false) {
        string k="NNToon.LilUI."+key; bool old=SessionState.GetBool(k,initial); bool next=LilInspectorGUI.Foldout(title,old); if(next!=old)SessionState.SetBool(k,next); return next;
    }
    static bool Sub(string key,string title,bool initial=false) {
        string k="NNToon.LilUI.sub."+key; bool old=SessionState.GetBool(k,initial); bool next=LilInspectorGUI.ContainedFoldout(title,old); if(next!=old)SessionState.SetBool(k,next); return next;
    }
    static string Title(string k) { if(Loc.ContainsKey(k))return L(k);var parts=k.Split(new[]{" / "},StringSplitOptions.None);return parts.Length==2?parts[Japanese?0:1]:k; }
    string Label(PropInfo p) {
        if(Event.current.alt)return p.name;
        switch(p.name) { case "_Mode":return L("sRenderingMode"); case "_MainTex":case "_Color":return L("sMainColorAlpha");case "_Cull":return T("カリング","Culling");case "_Cutoff":return T("カットオフ","Cutoff");case "_BumpScale":case "_Bump2ndScale":return T("強度","Strength");case "_ShadingEnabled":case "_EnableEmission":case "_EnableOutlines":case "_EnableRimLighting":case "_GlitterEnable":case "_MatcapEnable":return T("使用する","Enable");case "_LightingMode":return T("影の種類","Shadow type");case "_LineWidth":return T("太さ","Width"); }
        return Japanese&&!string.IsNullOrEmpty(p.jp)?p.jp:!string.IsNullOrEmpty(p.label)?p.label:p.name;
    }
    static float Read(MaterialProperty p){return p.type==MaterialProperty.PropType.Int?p.intValue:p.floatValue;}
    static bool On(MaterialProperty p){return p.hasMixedValue||Read(p)>.5f;}
    static void Write(MaterialProperty p,int value){if(p.type==MaterialProperty.PropType.Int)p.intValue=value;else p.floatValue=value;}
    bool Has(string n){return map.ContainsKey(n)&&info.ContainsKey(n);}
    bool Enabled(string n){return !Has(n)||On(map[n]);}
    void Draw(string n) {
        if(!Has(n)||!drawn.Add(n))return; var p=map[n];var i=info[n];string label=Label(i);
        if(n=="_MainTexHSVG"){ DrawHSVG(p); return; }
        if(p.type==MaterialProperty.PropType.Texture) {
            LilInspectorGUI.TexturePropertySingleLine(editor,new GUIContent(label),p);
            if((p.flags&MaterialProperty.PropFlags.NoScaleOffset)==0 && Sub(n+"_st",T("タイリング・オフセット","Tiling & offset"))) editor.TextureScaleOffsetProperty(p);
        } else if(i.toggle||i.options!=null&&i.options.Length>0&&i.values!=null&&i.values.Length==i.options.Length) {
            bool mixed=EditorGUI.showMixedValue;EditorGUI.showMixedValue=p.hasMixedValue;EditorGUI.BeginChangeCheck(); int v;
            if(i.toggle)v=EditorGUILayout.Toggle(label,Read(p)>.5f)?1:0;
            else {var labels=i.options; if(n=="_Mode"&&Japanese&&labels.Length==9)labels=new[]{"不透明","カットアウト","透過クリッピング","フェード","半透明","加算","ソフト加算","乗算","2倍乗算"};int a=Array.IndexOf(i.values,Mathf.RoundToInt(Read(p)));int next=EditorGUILayout.Popup(label,a,labels);v=next>=0&&next<i.values.Length?i.values[next]:Mathf.RoundToInt(Read(p));}
            if(EditorGUI.EndChangeCheck()){editor.RegisterPropertyChangeUndo(label);Write(p,v);foreach(Material m in editor.targets){if(n=="_Mode")Alpha.ApplyPreset(m,v);else Alpha.Sync(m);EditorUtility.SetDirty(m);}}
            EditorGUI.showMixedValue=mixed;
        } else editor.ShaderProperty(p,label);
    }
    // Adaptation of lilToon HSVG UI. Each slider updates only its component,
    // so multi-selection does not overwrite unrelated color settings.
    void DrawHSVG(MaterialProperty p) {
        string[] labels={T("色相","Hue"),T("彩度","Saturation"),T("明度","Value"),T("ガンマ","Gamma")};
        float[] lo={-0.5f,0f,0f,0.01f}, hi={0.5f,2f,2f,3f};
        foreach(int index in new[]{0,1,2,3}){
            var mats=editor.targets.OfType<Material>().ToArray();
            float current=p.vectorValue[index];
            bool mixed=EditorGUI.showMixedValue;
            EditorGUI.showMixedValue=mats.Any(m=>m.GetVector(p.name)[index]!=current);
            EditorGUI.BeginChangeCheck();
            float next=EditorGUILayout.Slider(Event.current.alt?p.name+"."+"xyzw"[index]:labels[index],current,lo[index],hi[index]);
            if(EditorGUI.EndChangeCheck()){
                editor.RegisterPropertyChangeUndo(labels[index]);
                foreach(var m in mats){Vector4 v=m.GetVector(p.name);v[index]=next;m.SetVector(p.name,v);EditorUtility.SetDirty(m);}
            }
            EditorGUI.showMixedValue=mixed;
        }
        if(GUILayout.Button(T("リセット","Reset"))){editor.RegisterPropertyChangeUndo("Reset HSV / Gamma");p.vectorValue=new Vector4(0,1,1,1);GUI.changed=true;}
    }
    void LilTone(){
        EditorGUILayout.BeginVertical(LilInspectorGUI.boxOuter);
        if(Sub("main_lil_tone",T("色調補正","Color adjustment"),true)){
            EditorGUILayout.BeginVertical(LilInspectorGUI.boxInnerHalf);
            Draw("_MainColorAdjustMask");
            EditorGUILayout.LabelField("HSV / Gamma",LilInspectorGUI.boldLabel);
            Draw("_MainTexHSVG");
            LilInspectorGUI.DrawLine();
            Row("_NNLilGradationTex+_NNLilGradationStrength");
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndVertical();
    }
    void Row(string key){var pair=key.Split('+');if(pair.Length!=2){Draw(key);return;}string n=pair[0],c=pair[1];if(!Has(n)||!Has(c)||drawn.Contains(n)||drawn.Contains(c)||map[n].type!=MaterialProperty.PropType.Texture){Draw(n);Draw(c);return;}
        drawn.Add(n);drawn.Add(c);string label=n=="_MainTex"?L("sMainColorAlpha"):Label(info[n]);LilInspectorGUI.TexturePropertySingleLine(editor,new GUIContent(label),map[n],map[c]);
        if((map[n].flags&MaterialProperty.PropFlags.NoScaleOffset)==0&&Sub(n+"_st",T("タイリング・オフセット","Tiling & offset")))editor.TextureScaleOffsetProperty(map[n]);
    }
    static string LayerName(string key){if(key.StartsWith("Emission "))return T("発光 ","Emission ")+key.Substring(9);if(key.StartsWith("Matcap "))return T("マットキャップ ","MatCap ")+key.Substring(7);return key;}
    void Layer(string title,string gate,params string[] fields) {
        EditorGUILayout.BeginVertical(LilInspectorGUI.boxOuter);EditorGUILayout.LabelField(title,LilInspectorGUI.customToggleFont);if(!string.IsNullOrEmpty(gate))Draw(gate);
        if(string.IsNullOrEmpty(gate)||Enabled(gate)){EditorGUILayout.BeginVertical(LilInspectorGUI.boxInnerHalf);foreach(var n in fields)Row(n);EditorGUILayout.EndVertical();}
        EditorGUILayout.EndVertical();
    }
    void Block(string[] b){string id=b[0];var extra=info.Values.Where(p=>p.uiBlock==id).ToArray();if(!Open(id,Title(b[1]),id=="main"||id=="base"))return;
        EditorGUILayout.BeginVertical(LilInspectorGUI.customBox);
        if(id=="emission"){
            for(int k=0;k<4;k++){string x=k==0?"":k.ToString();Layer(T("発光 ","Emission ")+(k+1),"_EnableEmission"+x,"_EmissionMap"+x+"+_EmissionColor"+x,"_EmissionStrength"+x,"_EmissionMask"+x);}
        } else if(id=="matcap"){
            for(int k=0;k<4;k++){string x=k==0?"":(k+1).ToString();Layer(T("マットキャップ ","MatCap ")+(k+1),"_Matcap"+x+"Enable","_Matcap"+x+"+_Matcap"+x+"Color","_Matcap"+x+"Intensity");}
        } else if(id=="rim"){
            Layer(T("リムライト 1","Rim light 1"),"_EnableRimLighting","_RimLightColor","_RimBlendStrength","_RimWidth","_RimBlur");Layer(T("リムライト 2","Rim light 2"),"_EnableRim2Lighting","_Rim2LightColor","_Rim2BlendStrength");Draw("_EnableDepthRimLighting");
        } else if(id=="main"){
            Layer(L("sMainColorAlpha"),"","_MainTex+_Color");LilTone();Layer(T("Poiyomi 色調整","Poiyomi Color Adjust"),"_MainColorAdjustToggle","_MainHueShiftToggle","_MainHueShift","_Saturation","_MainBrightness","_MainGamma","_MainColorAdjustTexture");Layer(T("アルファマスク","Alpha mask"),"","_AlphaMask","_MainAlphaMaskMode");
        } else if(id=="normal"){
            Layer(T("ノーマルマップ","Normal map"),"","_BumpMap+_BumpScale");Layer(T("ノーマルマップ 2nd","Normal map 2nd"),"_UseBump2ndMap","_Bump2ndMap+_Bump2ndScale");
        } else {
            string gate=b[2];EditorGUILayout.BeginVertical(LilInspectorGUI.boxOuter);if(!string.IsNullOrEmpty(gate))Draw(gate);
            if(string.IsNullOrEmpty(gate)||Enabled(gate)){EditorGUILayout.BeginVertical(LilInspectorGUI.boxInnerHalf);foreach(string n in b.Skip(3))Row(n);EditorGUILayout.EndVertical();}EditorGUILayout.EndVertical();
        }
        // Every remaining schema field stays accessible within its own lil-style feature block. Advanced fields are collapsed by default.
        var remaining=extra.Where(p=>!drawn.Contains(p.name)).ToArray();
        if(remaining.Length>0&&Sub(id+"_advanced",T("詳細設定","Advanced settings"))){
            foreach(var g in remaining.GroupBy(p=>p.uiSub??"")){
                string label=string.IsNullOrEmpty(g.Key)?T("追加設定","Additional settings"):LayerName(g.Key);
                if(!Sub(id+"_"+g.Key,label))continue;EditorGUILayout.BeginVertical(LilInspectorGUI.boxInner);foreach(var p in g)Draw(p.name);EditorGUILayout.EndVertical();
            }
        }
        EditorGUILayout.EndVertical();
    }
    public override void OnGUI(MaterialEditor materialEditor,MaterialProperty[] props){
        editor=materialEditor;map=props.GroupBy(p=>p.name).ToDictionary(g=>g.Key,g=>g.First());info=Alpha.Data.properties.Where(p=>map.ContainsKey(p.name)).GroupBy(p=>p.name).ToDictionary(g=>g.Key,g=>g.First());drawn.Clear();
        if(!styled||skin!=EditorGUIUtility.isProSkin){LilInspectorGUI.InitializeGUIStyles();styled=true;skin=EditorGUIUtility.isProSkin;}
        EditorGUILayout.LabelField("NN - Toon Shader (旧版互換)",LilInspectorGUI.boldLabel);
        NNUpdateNotice.Draw(Japanese);
        EditorGUILayout.HelpBox(T("既存マテリアルの互換用シェーダーです。新規マテリアルには NN/NNToon Shader を使用してください。","Compatibility shader for existing materials. Use NN/NNToon Shader for new materials."),MessageType.Info);
        NNUpdateNotice.Draw(Japanese);
        int lang=EditorGUILayout.Popup("Language",Japanese?0:1,new[]{"日本語","English"});if((lang==0)!=Japanese)Japanese=lang==0;
        tab=GUILayout.Toolbar(tab,new[]{L("sEditorModeAdvanced"),L("sEditorModePreset"),L("sEditorModeShaderSetting")});EditorGUILayout.Space();
        EditorGUI.BeginChangeCheck();
        if(tab==0){query=EditorGUILayout.TextField(T("検索","Search"),query);if(!string.IsNullOrWhiteSpace(query)){
                foreach(var p in info.Values.Where(p=>(p.name+" "+p.jp+" "+p.label+" "+p.uiSub).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0))Draw(p.name);
            }else{
                Draw("_Mode");EditorGUILayout.Space();GUILayout.Label(L("sBaseSetting"),LilInspectorGUI.boldLabel);
                foreach(var b in Blocks){if(b[0]=="main"){EditorGUILayout.Space();GUILayout.Label(L("sColors"),LilInspectorGUI.boldLabel);}if(b[0]=="normal"){EditorGUILayout.Space();GUILayout.Label(T("質感設定","Surface settings"),LilInspectorGUI.boldLabel);}if(b[0]=="outline"){EditorGUILayout.Space();GUILayout.Label(T("拡張設定","Extended settings"),LilInspectorGUI.boldLabel);}Block(b);}
                if(Open("optimization",L("sOptimization"))){EditorGUILayout.BeginVertical(LilInspectorGUI.customBox);EditorGUILayout.LabelField(T("共通Shaderを使用（最適化は開発中）","Shared shader (optimizer in development)"),EditorStyles.wordWrappedMiniLabel);EditorGUILayout.EndVertical();}
            }
        }else if(tab==1){EditorGUILayout.LabelField(L("sRenderingMode"),LilInspectorGUI.boldLabel);Draw("_Mode");EditorGUILayout.HelpBox(T("描画モードのプリセット。外観プリセットは未実装です。","Rendering presets only. Appearance presets are not implemented."),MessageType.Info);}
        else {EditorGUILayout.HelpBox(T("開発版：VRChatアップロード、GPU負荷、全機能の動作は未検証です。","Alpha: VRChat upload, GPU cost and full feature behavior are unverified."),MessageType.Info);editor.RenderQueueField();editor.EnableInstancingField();editor.DoubleSidedGIField();if(GUILayout.Button(T("機能キーワードを再同期","Resync feature keywords"))){Undo.RecordObjects(editor.targets,"NN keyword sync");foreach(Material m in editor.targets){Alpha.Sync(m);EditorUtility.SetDirty(m);}}}
        if(EditorGUI.EndChangeCheck())foreach(Material m in editor.targets){Alpha.Sync(m);EditorUtility.SetDirty(m);}
    }
 }
}
#endif
