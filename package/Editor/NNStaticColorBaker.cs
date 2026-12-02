#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NekoNeko.NNToon
{
    // Deliberately separate from the legacy destructive bake commands.
    internal sealed class NNStaticColorBaker : EditorWindow
    {
        private Material source;
        private int resolution = 1024;
        private static readonly string[] Channels = {"R","G","B","A"};
        private static readonly string[] Toggles = {"_UseMain2ndTex","_UseMain3rdTex","_UseParallax","_UsePOM","_NNPoiOutlineEnabled","_NNPoiRGBAEmissionEnabled","_NNPoiRGBANormalEnabled","_NNPoiRGBAPBREnabled"};
        [MenuItem("ねこねこツール/NN - Toon Shader/NN静的色焼き込み (試験版)")]
        private static void Open()
        {
            OpenFor(Selection.activeObject as Material);
        }
        internal static void OpenFor(Material material)
        {
            var w = GetWindow<NNStaticColorBaker>("NN 色焼き込み");
            w.source = material;
            w.Show();
        }
        internal static bool HasActiveNNColor(Material m)
        {
            return m && ((m.HasProperty("_NNPoiChromatize") && m.GetFloat("_NNPoiChromatize") != 0f) || On(m,"_NNPoiHueEnabled") || On(m,"_NNPoiRGBAEnabled"));
        }
        private static bool On(Material m, string p) => m.HasProperty(p) && m.GetFloat(p) > 0.5f;
        private static string Validate(Material m)
        {
            if (!m || !m.shader || (m.shader.name != "NN/NNToon Shader" && m.shader.name != "Hidden/NNToonCutout")) return "通常Opaque・CutoutのNNマテリアルのみ対応します。";
            if (QualitySettings.activeColorSpace != ColorSpace.Linear) return "Linear色空間のみ対応します。";
            if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat) || !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat)) return "浮動小数点テクスチャ非対応です。";
            if (!m.HasProperty("_NNPoiRGBAEnabled") || !m.HasProperty("_NNPoiChromatize")) return "NNプロパティがありません。";
            if (m.GetColor("_Color") != Color.white || m.GetVector("_MainTexHSVG") != new Vector4(0,1,1,1) || m.GetFloat("_MainGradationStrength") != 0) return "この試験版では標準色補正・色乗算を初期値にした場合のみ対応します。";
            if (m.GetVector("_MainTex_ScrollRotate") != Vector4.zero || (On(m,"_NNPoiHueEnabled") && m.GetFloat("_NNPoiHueSpeed") != 0)) return "UVまたは色相アニメーションは対象外です。";
            if (On(m,"_UseAudioLink")) return "AudioLink使用中のマテリアルは対象外です。";
            foreach (var p in Toggles) if (On(m,p)) return "併用機能は対象外: " + p;
            if (!HasActiveNNColor(m)) return "焼き込むNN色調整が有効になっていません。";
            var t = m.GetTexture("_MainTex");
            if (t && !(t is Texture2D)) return "メインテクスチャはTexture2Dのみ対応します。";
            return null;
        }
        private void OnGUI()
        {
            source = (Material)EditorGUILayout.ObjectField("元マテリアル", source, typeof(Material), false);
            resolution = EditorGUILayout.IntPopup("出力解像度", resolution, new[]{"256","512","1024","2048"},new[]{256,512,1024,2048});
            EditorGUILayout.HelpBox("静的なメイン色のみ試験対応。元のマテリアル・アバターは変更しません。UV 0〜1を焼き込みます。繰り返しUV、アニメーション、フィルタリングや圧縮の差は個別検証が必要です。",MessageType.Info);
            var error = Validate(source);
            if (error != null) EditorGUILayout.HelpBox(error,MessageType.Warning);
            using (new EditorGUI.DisabledScope(error != null))
                if (GUILayout.Button("別テクスチャ・別マテリアルを生成"))
                {
                    var path = EditorUtility.SaveFilePanelInProject("保存先",source.name+"_NNBaked","mat","生成先を指定してください。");
                    if (!string.IsNullOrEmpty(path))
                    {
                        try { Bake(source,resolution,path); }
                        catch(Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("焼き込み失敗",e.Message,"OK"); }
                    }
                }
        }
        private static void CopyFloat(Material src, Material dst, string p)
        {
            if (src.HasProperty(p) && dst.HasProperty(p)) dst.SetFloat(p,src.GetFloat(p));
        }
        private static void CopyTex(Material src, Material dst, string p)
        {
            if (!src.HasProperty(p) || !dst.HasProperty(p)) return;
            var t = src.GetTexture(p);
            if (t) dst.SetTexture(p,t);
            dst.SetTextureScale(p,src.GetTextureScale(p));
            dst.SetTextureOffset(p,src.GetTextureOffset(p));
        }
        private static void Bake(Material src,int size,string requested)
        {
            var error = Validate(src);
            if (error != null) throw new InvalidOperationException(error);
            var shader = Shader.Find("Hidden/NNToon_ltsother_baker");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("Bakerシェーダーが使用できません。");
            var matPath = AssetDatabase.GenerateUniqueAssetPath(requested);
            var texPath = AssetDatabase.GenerateUniqueAssetPath(System.IO.Path.ChangeExtension(matPath,".asset"));
            var oldRT = RenderTexture.active;
            var oldSRGB = GL.sRGBWrite;
            Material baker = null, output = null;
            Texture2D tex = null;
            RenderTexture rt = null;
            bool texCreated = false, matCreated = false;
            try
            {
                baker = new Material(shader);
                baker.SetFloat("_NNBakeApplyExtensions",1);
                foreach(var p in new[]{"_NNPoiChromatize","_NNPoiHueEnabled","_NNPoiHueMode","_NNPoiHue","_NNPoiHueSpeed","_NNPoiRGBAEnabled","_NNPoiRGBATextureEnabled"}) CopyFloat(src,baker,p);
                CopyTex(src,baker,"_NNPoiRGBAMask");
                foreach(var c in Channels)
                {
                    string p="_NNPoiRGBA"+c;
                    baker.SetColor(p+"Color",src.GetColor(p+"Color"));
                    CopyFloat(src,baker,p+"Blend");
                    CopyFloat(src,baker,p+"TextureWeight");
                    CopyTex(src,baker,p+"AlbedoTex");
                }
                var main=src.GetTexture("_MainTex") as Texture2D;
                if (!main) main=Texture2D.whiteTexture;
                rt=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
                GL.sRGBWrite=false;
                Graphics.Blit(main,rt,baker,0);
                RenderTexture.active=rt;
                tex=new Texture2D(size,size,TextureFormat.RGBAFloat,main.mipmapCount>1,true);
                tex.ReadPixels(new Rect(0,0,size,size),0,0,false);
                tex.Apply(true,false);
                tex.wrapModeU=main.wrapModeU; tex.wrapModeV=main.wrapModeV;
                tex.filterMode=main.filterMode; tex.anisoLevel=main.anisoLevel;
                tex.name=src.name+"_NNBaked";
                output=new Material(src);
                output.name=src.name+"_NNBaked";
                output.SetTexture("_MainTex",tex);
                output.SetTextureScale("_MainTex",src.GetTextureScale("_MainTex"));
                output.SetTextureOffset("_MainTex",src.GetTextureOffset("_MainTex"));
                foreach(var p in new[]{"_BaseMap","_BaseColorMap"}) if(output.HasProperty(p)) output.SetTexture(p,tex);
                // Only the generated copy is reset; source and avatar references are untouched.
                foreach(var p in new[]{"_NNPoiChromatize","_NNPoiHueEnabled","_NNPoiRGBAEnabled","_NNPoiRGBATextureEnabled"}) output.SetFloat(p,0);
                AssetDatabase.CreateAsset(tex,texPath); texCreated=true;
                AssetDatabase.CreateAsset(output,matPath); matCreated=true;
                AssetDatabase.SaveAssets();
                Selection.activeObject=output;
                EditorGUIUtility.PingObject(output);
            }
            catch
            {
                if(matCreated) AssetDatabase.DeleteAsset(matPath);
                if(texCreated) AssetDatabase.DeleteAsset(texPath);
                throw;
            }
            finally
            {
                RenderTexture.active=oldRT; GL.sRGBWrite=oldSRGB;
                if(rt) RenderTexture.ReleaseTemporary(rt);
                if(baker) Object.DestroyImmediate(baker);
                if(output && !AssetDatabase.Contains(output)) Object.DestroyImmediate(output);
                if(tex && !AssetDatabase.Contains(tex)) Object.DestroyImmediate(tex);
            }
        }
    }
}
#endif
