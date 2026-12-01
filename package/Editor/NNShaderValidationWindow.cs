// NN - Toon Shader automated editor smoke tests. Does not edit existing materials or scenes.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NNToon
{
    internal sealed class NNShaderValidationWindow : EditorWindow
    {
        const string Root = "Packages/jp.nekoneko.nntoon";
        const int Size = 96;
        [Serializable] internal class Row
        {
            public string shader, property, status, detail;
            public float pixelDifference;
        }
        [Serializable] internal class Report
        {
            public string unity, graphics, timestamp;
            public bool cancelled, fullSweep, allVariants;
            public int shaderCount;
            public List<Row> results = new List<Row>();
        }
        sealed class Probe
        {
            public string name;
            public string[] required;
            public Action<Material> setup, off, on;
        }
        Report report;
        Vector2 scroll;
        bool fullSweep = true, allVariants = true, saveImages = true;
        string filter = "要確認", output = "";
        [MenuItem("ねこねこツール/NN - Toon Shader/自動機能検証")]
        static void Open() { GetWindow<NNShaderValidationWindow>("NN 自動機能検証"); }
        void OnGUI()
        {
            EditorGUILayout.HelpBox("テスト用マテリアルをメモリ上に生成し、コンパイル診断・設定の書き戻し・OFF/ONの描画差を検査します。既存マテリアルは変更しません。描画差なしは不合格ではなく要確認。VRChat固有機能は別途検証が必要です。", MessageType.Info);
            fullSweep = EditorGUILayout.ToggleLeft("全プロパティ単独変更テスト（依存機能は要確認）",fullSweep);
            allVariants = EditorGUILayout.ToggleLeft("全公開・描画用シェーダーを対象",allVariants);
            saveImages = EditorGUILayout.ToggleLeft("個別機能の比較画像を保存",saveImages);
            using(new EditorGUI.DisabledScope(EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode))
                if(GUILayout.Button("自動検証を実行",GUILayout.Height(32))) Run();
            if(report==null) return;
            var rows=report.results;
            EditorGUILayout.LabelField("検出シェーダー: "+report.shaderCount+" / 検査結果: "+rows.Count+(report.cancelled?"（中断）":""));
            EditorGUILayout.LabelField("差分あり "+rows.Count(r=>r.status=="差分あり")+" / 検査OK "+rows.Count(r=>r.status=="検査OK")+" / 要確認 "+rows.Count(r=>r.status=="要確認")+" / エラー "+rows.Count(r=>r.status=="エラー"));
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("出力フォルダを開く") && Directory.Exists(output)) EditorUtility.RevealInFinder(output);
            if(GUILayout.Button("レポートをコピー")) EditorGUIUtility.systemCopyBuffer=JsonUtility.ToJson(report,true);
            EditorGUILayout.EndHorizontal();
            string[] filters={"すべて","要確認","エラー","差分あり","検査OK","対象外"};
            filter=filters[Mathf.Max(0,EditorGUILayout.Popup("表示",Array.IndexOf(filters,filter),filters))];
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var r in rows.Where(r=>filter=="すべて"||r.status==filter).Take(500))
            {
                EditorGUILayout.LabelField(r.status+" | "+r.property,EditorStyles.boldLabel);
                EditorGUILayout.LabelField(r.shader,EditorStyles.miniLabel);
                EditorGUILayout.LabelField(r.detail,EditorStyles.wordWrappedMiniLabel);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("画面には先頭500件を表示。全結果は report.json / report.csv に保存。",MessageType.None);
        }
        static void Add(Report r, Shader s,string p,string status,string detail,float diff=0)
        { r.results.Add(new Row{shader=s?s.name:"",property=p,status=status,detail=detail,pixelDifference=diff}); }
        static void F(Material m,string p,float v)
        { if(!m.HasProperty(p)) return; int i=m.shader.FindPropertyIndex(p); if(i>=0&&m.shader.GetPropertyType(i)==ShaderPropertyType.Int) m.SetInt(p,(int)v); else m.SetFloat(p,v); }
        static void C(Material m,string p,Color v) { if(m.HasProperty(p)) m.SetColor(p,v); }
        static void V(Material m,string p,Vector4 v) { if(m.HasProperty(p)) m.SetVector(p,v); }
        static void T(Material m,string p,Texture t) { if(m.HasProperty(p)) m.SetTexture(p,t); }
        static void Sync(Material m)
        {
            if(m.shader.name.Contains("Multi")) lilMaterialUtils.SetupMultiMaterial(m);
        }
        static Texture2D MakeTexture(int kind)
        {
            var t=new Texture2D(32,32,TextureFormat.RGBA32,false,kind!=0){hideFlags=HideFlags.HideAndDontSave};
            var px=new Color[32*32];
            for(int y=0;y<32;y++) for(int x=0;x<32;x++)
            {
                float u=x/31f,v=y/31f; bool b=((x/4+y/4)&1)==0;
                px[y*32+x]=kind==1?new Color(x<16?1:0,x>=16?1:0,y<16?1:0,y>=16?1:0):
                    kind==2?new Color(b?.85f:.15f,.5f,1,b?.85f:.15f):
                    new Color(.15f+.7f*u,.15f+.6f*v,b?.75f:.25f,1);
            }
            t.SetPixels(px);t.Apply();return t;
        }
        static Mesh Sphere()
        {
            const int n=32, h=20;
            var v=new List<Vector3>();var uv=new List<Vector2>();var tang=new List<Vector4>();var idx=new List<int>();
            for(int j=0;j<=h;j++) for(int i=0;i<=n;i++)
            {
                float a=i*2*Mathf.PI/n,b=j*Mathf.PI/h;
                v.Add(new Vector3(Mathf.Sin(b)*Mathf.Cos(a),Mathf.Cos(b),Mathf.Sin(b)*Mathf.Sin(a)));
                uv.Add(new Vector2(i/(float)n,1-j/(float)h));tang.Add(new Vector4(-Mathf.Sin(a),0,Mathf.Cos(a),1));
            }
            for(int j=0;j<h;j++) for(int i=0;i<n;i++){int a=j*(n+1)+i,b=a+n+1;idx.AddRange(new[]{a,a+1,b,a+1,b+1,b});}
            var mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};mesh.SetVertices(v);mesh.SetNormals(v);mesh.SetUVs(0,uv);mesh.SetTangents(tang);mesh.SetTriangles(idx,0);mesh.RecalculateBounds();return mesh;
        }
        static Color32[] Render(PreviewRenderUtility preview,Mesh mesh,Material mat,string png)
        {
            Sync(mat);
            Texture2D tex=null; bool began=false;
            try
            {
                preview.BeginStaticPreview(new Rect(0,0,Size,Size));began=true;
                preview.camera.transform.position=new Vector3(0,0,-4);
                preview.camera.transform.rotation=Quaternion.identity;
                preview.camera.fieldOfView=36;
                preview.camera.clearFlags=CameraClearFlags.SolidColor;
                preview.camera.backgroundColor=new Color(.12f,.14f,.16f,1);
                preview.camera.nearClipPlane=.1f;preview.camera.farClipPlane=20;
                preview.lights[0].intensity=1.2f;preview.lights[0].transform.rotation=Quaternion.Euler(40,35,0);
                preview.lights[1].intensity=.35f;preview.lights[1].transform.rotation=Quaternion.Euler(340,210,0);
                preview.ambientColor=new Color(.3f,.3f,.3f,1);
                preview.DrawMesh(mesh,Matrix4x4.identity,mat,0);
                preview.Render();
                tex=preview.EndStaticPreview();began=false;
                if(!tex) throw new Exception("プレビュー画像を取得できません");
                if(png!=null) File.WriteAllBytes(png,tex.EncodeToPNG());
                return tex.GetPixels32();
            }
            finally
            {
                if(began) { try { var t=preview.EndStaticPreview();if(t) DestroyImmediate(t); }catch{} }
                if(tex) DestroyImmediate(tex);
            }
        }
        static float Difference(Color32[] a,Color32[] b)
        {
            if(a.Length!=b.Length||a.Length==0) throw new Exception("画像サイズ不一致");
            double sum=0;for(int i=0;i<a.Length;i++) sum+=Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b);
            return (float)(sum/(a.Length*765.0));
        }
        static bool Pink(Color32[] a) { return a.Count(p=>p.r>220&&p.b>220&&p.g<45)>a.Length*.03f; }
        static bool HasGeometry(Color32[] a)
        {
            var b=a[0];return a.Count(p=>Math.Abs(p.r-b.r)+Math.Abs(p.g-b.g)+Math.Abs(p.b-b.b)>24)>a.Length*.03f;
        }
        static Probe Toggle(string p,Action<Material> setup=null)
        {return new Probe{name=p,required=new[]{p},setup=setup,off=m=>F(m,p,0),on=m=>F(m,p,1)};}
        static IEnumerable<Probe> Probes(Texture2D rgba,Texture2D normal,Texture2D pattern)
        {
            yield return new Probe{name="HSV/Gamma",required=new[]{"_MainTexHSVG"},off=m=>V(m,"_MainTexHSVG",new Vector4(0,1,1,1)),on=m=>V(m,"_MainTexHSVG",new Vector4(.3f,.4f,.6f,1.5f))};
            yield return Toggle("_UseMain2ndTex",m=>{T(m,"_Main2ndTex",pattern);C(m,"_Color2nd",new Color(0,.8f,.2f,1));});
            yield return Toggle("_UseMain3rdTex",m=>{T(m,"_Main3rdTex",pattern);C(m,"_Color3rd",new Color(.2f,0,.8f,1));});
            yield return Toggle("_UseShadow",m=>C(m,"_ShadowColor",new Color(.08f,.12f,.3f,1)));
            yield return Toggle("_UseBumpMap",m=>{T(m,"_BumpMap",normal);F(m,"_BumpScale",1);});
            yield return Toggle("_UseBump2ndMap",m=>{T(m,"_Bump2ndMap",normal);F(m,"_Bump2ndScale",1);});
            yield return Toggle("_UseAnisotropy",m=>F(m,"_AnisotropyScale",1));
            yield return Toggle("_UseBacklight",m=>C(m,"_BacklightColor",new Color(.8f,.1f,.2f,1)));
            yield return Toggle("_UseRimShade",m=>C(m,"_RimShadeColor",new Color(.1f,.2f,.5f,1)));
            yield return Toggle("_UseReflection",m=>{F(m,"_Smoothness",.85f);F(m,"_Metallic",.7f);});
            yield return Toggle("_UseMatCap",m=>{T(m,"_MatCapTex",pattern);C(m,"_MatCapColor",new Color(.1f,.8f,.3f,1));});
            yield return Toggle("_UseMatCap2nd",m=>{T(m,"_MatCap2ndTex",pattern);C(m,"_MatCap2ndColor",new Color(.8f,.1f,.3f,1));});
            yield return Toggle("_UseRim",m=>C(m,"_RimColor",new Color(.2f,.8f,1,1)));
            yield return Toggle("_UseGlitter",m=>C(m,"_GlitterColor",Color.white));
            yield return Toggle("_UseEmission",m=>{C(m,"_EmissionColor",new Color(.1f,.7f,.2f,1));T(m,"_EmissionMap",pattern);});
            yield return Toggle("_UseEmission2nd",m=>{C(m,"_Emission2ndColor",new Color(.7f,.1f,.2f,1));T(m,"_Emission2ndMap",pattern);});
            yield return Toggle("_UseParallax",m=>{T(m,"_ParallaxMap",pattern);F(m,"_Parallax",.1f);});
            yield return new Probe{name="OKLab 色度補正",required=new[]{"_NNPoiChromatize"},off=m=>F(m,"_NNPoiChromatize",0),on=m=>F(m,"_NNPoiChromatize",2)};
            yield return new Probe{name="OKLab 色相",required=new[]{"_NNPoiHueEnabled","_NNPoiHue","_NNPoiHueMode"},setup=m=>{F(m,"_NNPoiHueMode",1);F(m,"_NNPoiHue",.35f);F(m,"_NNPoiHueSpeed",0);},off=m=>F(m,"_NNPoiHueEnabled",0),on=m=>F(m,"_NNPoiHueEnabled",1)};
            foreach(string ch in new[]{"R","G","B","A"})
            {
                string c=ch;
                foreach(int mode in new[]{0,1,2,6})
                {
                    int b=mode;
                    yield return new Probe{name="RGBA "+c+" blend "+b,required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBA"+c+"Color","_NNPoiRGBA"+c+"Blend"},setup=m=>{T(m,"_NNPoiRGBAMask",rgba);C(m,"_NNPoiRGBA"+c+"Color",new Color(.9f,.12f,.65f,1));F(m,"_NNPoiRGBA"+c+"Blend",b);},off=m=>F(m,"_NNPoiRGBAEnabled",0),on=m=>F(m,"_NNPoiRGBAEnabled",1)};
                }
                yield return new Probe{name="RGBA "+c+" emission",required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBAEmissionEnabled","_NNPoiRGBA"+c+"EmissionColor","_NNPoiRGBA"+c+"EmissionStrength"},setup=m=>{T(m,"_NNPoiRGBAMask",rgba);F(m,"_NNPoiRGBAEnabled",1);C(m,"_NNPoiRGBA"+c+"EmissionColor",new Color(.8f,.15f,.5f,1));F(m,"_NNPoiRGBA"+c+"EmissionStrength",2);},off=m=>F(m,"_NNPoiRGBAEmissionEnabled",0),on=m=>F(m,"_NNPoiRGBAEmissionEnabled",1)};
            }
        }
        static string Safe(string s) { return string.Concat(s.Select(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-'?c:'_')); }
        static bool Internal(Shader s)
        { return s.name.Contains("ltspass")||s.name.Contains("ltsother")||s.name.Contains("lts_pass")||s.name.Contains("Legacy"); }
        static string Messages(Shader s)
        { return string.Join("\n",ShaderUtil.GetShaderMessages(s).Where(x=>x.severity.ToString()=="Error").Select(x=>x.message+" ("+x.file+":"+x.line+")").Distinct()); }
        static bool Alternate(Material m,int i,Texture2D pattern)
        {
            string p=m.shader.GetPropertyName(i);var type=m.shader.GetPropertyType(i);
            switch(type)
            {
                case ShaderPropertyType.Float: {float v=m.GetFloat(p);float w=Mathf.Abs(v)<.001f?1:0;m.SetFloat(p,w);return Mathf.Abs(m.GetFloat(p)-w)<.001f;}
                case ShaderPropertyType.Range: {var limits=m.shader.GetPropertyRangeLimits(i);float v=m.GetFloat(p);float w=Mathf.Abs(v-limits.x)>Mathf.Abs(v-limits.y)?limits.x:limits.y;m.SetFloat(p,w);return Mathf.Abs(m.GetFloat(p)-w)<.001f;}
                case ShaderPropertyType.Int: {int w=m.GetInt(p)==0?1:0;m.SetInt(p,w);return m.GetInt(p)==w;}
                case ShaderPropertyType.Color: {var w=new Color(.18f,.72f,.39f,.7f);m.SetColor(p,w);var d=m.GetColor(p)-w;return Mathf.Max(Mathf.Abs(d.r),Mathf.Abs(d.g),Mathf.Abs(d.b),Mathf.Abs(d.a))<.001f;}
                case ShaderPropertyType.Vector: {var w=m.GetVector(p)+new Vector4(.13f,.27f,.39f,.51f);m.SetVector(p,w);return (m.GetVector(p)-w).sqrMagnitude<.00001f;}
                case ShaderPropertyType.Texture: m.SetTexture(p,pattern);return m.GetTexture(p)==pattern;
                default:return false;
            }
        }
        void Run()
        {
            report=new Report{unity=Application.unityVersion,graphics=SystemInfo.graphicsDeviceType.ToString(),timestamp=DateTime.Now.ToString("o"),fullSweep=fullSweep,allVariants=allVariants};
            output=Path.GetFullPath(Path.Combine("Library","NNToonValidation",DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")));
            Directory.CreateDirectory(output);
            PreviewRenderUtility preview=null;Mesh mesh=null;Texture2D rgba=null,normal=null,pattern=null;
            bool cancel=false;
            try
            {
                var shaders=AssetDatabase.FindAssets("t:Shader",new[]{Root}).Select(AssetDatabase.GUIDToAssetPath).Distinct().Select(AssetDatabase.LoadAssetAtPath<Shader>).Where(s=>s).Distinct().OrderBy(s=>s.name).ToArray();
                report.shaderCount=shaders.Length;
                if(shaders.Length==0) throw new Exception("パッケージ内シェーダーが見つかりません");
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) throw new Exception("GPUなし。Unityを通常起動して実行してください");
                preview=new PreviewRenderUtility();mesh=Sphere();rgba=MakeTexture(1);normal=MakeTexture(2);pattern=MakeTexture(0);
                foreach(var s in shaders)
                {
                    if(EditorUtility.DisplayCancelableProgressBar("NN 自動機能検証",s.name,Array.IndexOf(shaders,s)/(float)shaders.Length)){cancel=true;break;}
                    string err=Messages(s);
                    Add(report,s,"コンパイル診断",err.Length>0?"エラー":s.isSupported?"検査OK":"要確認",err.Length>0?err:s.isSupported?"現在取得できるコンパイル診断にエラーなし（全バリアント保証ではない）":"現在のGPU/環境では未対応");
                    if(!s.isSupported||Internal(s)||(!allVariants&&s.name!="NN/NNToon Shader"&&s.name!="Hidden/NNToonTransparent"&&s.name!="Hidden/NNToonCutout"&&s.name!="Hidden/NNToonOutline"))
                    {Add(report,s,"描画検証","対象外","内部パス・旧互換・GPU非対応、または選択範囲外");continue;}
                    Material baseline=new Material(s){hideFlags=HideFlags.HideAndDontSave};
                    try
                    {
                        T(baseline,"_MainTex",pattern);C(baseline,"_Color",new Color(.65f,.75f,.85f,1));
                        var basePixels=Render(preview,mesh,baseline,null);var repeat=Render(preview,mesh,baseline,null);
                        float noise=Difference(basePixels,repeat),threshold=Mathf.Max(.001f,noise*4+.0005f);
                        bool usable=HasGeometry(basePixels)&&!Pink(basePixels);
                        Add(report,s,"基準描画",Pink(basePixels)?"エラー":usable?"検査OK":"要確認",Pink(basePixels)?"ピンクのエラー描画を検出":usable?"基準画像取得済み":"球体の表示を確認できない（特殊シェーダー等）",noise);
                        foreach(var p in Probes(rgba,normal,pattern))
                        {
                            if(!p.required.All(baseline.HasProperty)){Add(report,s,p.name,"対象外","必要プロパティなし");continue;}
                            if(EditorUtility.DisplayCancelableProgressBar("NN 自動機能検証",s.name+" / "+p.name,Array.IndexOf(shaders,s)/(float)shaders.Length)){cancel=true;break;}
                            var a=new Material(baseline);var b=new Material(baseline);
                            try
                            {
                                p.setup?.Invoke(a);p.setup?.Invoke(b);p.off(a);p.on(b);
                                string prefix=saveImages?Path.Combine(output,Safe(s.name+"_"+p.name)):null;
                                var x=Render(preview,mesh,a,prefix==null?null:prefix+"_off.png");var y=Render(preview,mesh,b,prefix==null?null:prefix+"_on.png");
                                float d=Difference(x,y);bool pink=Pink(x)||Pink(y);
                                Add(report,s,p.name,pink?"エラー":usable&&d>threshold?"差分あり":"要確認",pink?"ピンク描画を検出":usable&&d>threshold?"OFF/ONで画素差を検出。見た目の正しさは未判定":"画素差が閾値以下、依存条件不足または描画対象外の可能性",d);
                            }
                            catch(Exception e){Add(report,s,p.name,"エラー",e.Message);}
                            finally{DestroyImmediate(a);DestroyImmediate(b);}
                        }
                        if(cancel)break;
                        for(int i=0;i<s.GetPropertyCount();i++)
                        {
                            string p=s.GetPropertyName(i);
                            if(!fullSweep){Add(report,s,p,"対象外","全プロパティ検査OFF");continue;}
                            if(i%20==0&&EditorUtility.DisplayCancelableProgressBar("NN 自動機能検証",s.name+" / "+p,Array.IndexOf(shaders,s)/(float)shaders.Length)){cancel=true;break;}
                            if((s.GetPropertyFlags(i)&ShaderPropertyFlags.PerRendererData)!=0 || (s.GetPropertyType(i)==ShaderPropertyType.Texture&&s.GetPropertyTextureDimension(i)!=TextureDimension.Tex2D))
                            {Add(report,s,p,"対象外","外部レンダラー値または2D以外のテクスチャ");continue;}
                            var m=new Material(baseline);
                            try
                            {
                                if(!Alternate(m,i,pattern)){Add(report,s,p,"要確認","代替値の書き戻し未確認");continue;}
                                // A write/read round trip is not proof of rendering. Independently probe visible changes.
                                var y=Render(preview,mesh,m,null);float d=Difference(basePixels,y);
                                Add(report,s,p,Pink(y)?"エラー":usable&&d>threshold?"差分あり":"要確認",Pink(y)?"ピンク描画を検出":usable&&d>threshold?"設定値の書き戻し成功・画素差あり":"設定値の書き戻し成功・画素差未検出（依存項目等）",d);
                            }
                            catch(Exception e){Add(report,s,p,"エラー",e.Message);}
                            finally{DestroyImmediate(m);}
                        }
                        err=Messages(s);if(err.Length>0)Add(report,s,"描画後コンパイル診断","エラー",err);
                    }
                    catch(Exception e){Add(report,s,"描画検証","エラー",e.Message);}
                    finally{DestroyImmediate(baseline);}
                    if(cancel)break;
                }
                report.cancelled=cancel;
            }
            catch(Exception e){Add(report,null,"実行","エラー",e.ToString());}
            finally
            {
                EditorUtility.ClearProgressBar();
                if(preview!=null)preview.Cleanup();if(mesh)DestroyImmediate(mesh);if(rgba)DestroyImmediate(rgba);if(normal)DestroyImmediate(normal);if(pattern)DestroyImmediate(pattern);
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                string Q(string x)=>"\""+(x??"").Replace("\"","\"\"")+"\"";
                File.WriteAllLines(Path.Combine(output,"report.csv"),new[]{"Shader,Property,Status,PixelDifference,Detail"}.Concat(report.results.Select(r=>string.Join(",",Q(r.shader),Q(r.property),Q(r.status),r.pixelDifference.ToString(System.Globalization.CultureInfo.InvariantCulture),Q(r.detail)))),new System.Text.UTF8Encoding(true));
                Debug.Log("NN 自動機能検証: "+output);Repaint();
            }
        }
    }
}
#endif
