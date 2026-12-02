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
            public string referenceShader, referenceStatus;
            public float referenceDifference, referenceImageDifference;
        }
        [Serializable] internal class Report
        {
            public string unity, graphics, timestamp, validatorVersion, lilToonVersion;
            public bool cancelled, fullSweep, allVariants;
            public int shaderCount;
            public List<Row> results = new List<Row>();
        }
        sealed class Probe
        {
            public string name;
            public string[] required;
            public Action<Material> setup, off, on;
            public bool backlight, fine;
        }
        Report report;
        Vector2 scroll;
        bool fullSweep = true, allVariants = true, saveImages = true, compareStock = true;
        string filter = "要確認", output = "";
        [MenuItem("ねこねこツール/NN - Toon Shader/自動機能検証")]
        static void Open() { GetWindow<NNShaderValidationWindow>("NN 自動機能検証"); }
        void OnGUI()
        {
            EditorGUILayout.HelpBox("テスト用マテリアルをメモリ上に生成し、コンパイル診断・設定の書き戻し・OFF/ONの描画差を検査します。既存マテリアルは変更しません。描画差なしは不合格ではなく要確認。VRChat固有機能は別途検証が必要です。", MessageType.Info);
            fullSweep = EditorGUILayout.ToggleLeft("全プロパティの設定値書き戻しテスト",fullSweep);
            allVariants = EditorGUILayout.ToggleLeft("全公開・描画用シェーダーを対象",allVariants);
            saveImages = EditorGUILayout.ToggleLeft("個別機能の比較画像を保存",saveImages);
            compareStock = EditorGUILayout.ToggleLeft("純正lilToonと同条件で描画比較",compareStock);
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
                if(!string.IsNullOrEmpty(r.referenceStatus)) EditorGUILayout.LabelField("純正比較: "+r.referenceStatus,EditorStyles.wordWrappedMiniLabel);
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
            if(!m.shader.name.Contains("Multi")) return;
            if(m.shader.name.Contains("NNToon")) { lilMaterialUtils.SetupMultiMaterial(m); return; }
            var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("lilToon.lilMaterialUtils",false)).FirstOrDefault(t=>t!=null);
            var method=type?.GetMethod("SetupMultiMaterial",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static,null,new[]{typeof(Material)},null);
            if(method==null) throw new InvalidOperationException("純正Multiのキーワード同期APIが見つかりません");
            method.Invoke(null,new object[]{m});
        }
        static Texture2D MakeTexture(int kind)
        {
            var t=new Texture2D(32,32,TextureFormat.RGBA32,false,kind!=0){hideFlags=HideFlags.HideAndDontSave};
            var px=new Color[32*32];
            for(int y=0;y<32;y++) for(int x=0;x<32;x++)
            {
                float u=x/31f,v=y/31f; bool b=((x/4+y/4)&1)==0;
                px[y*32+x]=kind==1?new Color(x<16?1:0,x>=16?1:0,y<16?1:0,y>=16?1:0):
                    kind==2?new Color(b?.85f:.15f,((x/4)%2==0)?.75f:.25f,1,1):
                    new Color(.15f+.7f*u,.15f+.6f*v,b?.75f:.25f,1);
            }
            t.SetPixels(px);t.Apply();return t;
        }
        static Texture2D ChannelMask(int channel)
        {
            var t=new Texture2D(32,32,TextureFormat.RGBA32,false,true){hideFlags=HideFlags.HideAndDontSave};
            var pixels=new Color[32*32];
            for(int y=0;y<32;y++) for(int x=0;x<32;x++)
            {
                var c=Color.clear; c[channel]=((x/4+y/4)&1)==0?1f:0.2f; pixels[y*32+x]=c;
            }
            t.SetPixels(pixels);t.Apply();return t;
        }
        static Shader StockShader(Shader s)
        {
            if(s.name=="NN/NNToon Shader") return Shader.Find("lilToon");
            string name=s.name.StartsWith("NN/")?"_lil/"+s.name.Substring(3):s.name;
            return Shader.Find(name.Replace("NNToon","lilToon"));
        }
        static void SetupBase(Material m,Texture2D pattern)
        {
            T(m,"_MainTex",pattern);C(m,"_Color",new Color(.65f,.75f,.85f,1));
            if(m.shader.name.Contains("FakeShadow"))
            {
                V(m,"_FakeShadowVector",new Vector4(1,0,0,.05f));
                F(m,"_StencilRef",51);F(m,"_StencilComp",(int)CompareFunction.Equal);
                F(m,"_Cull",(int)CullMode.Off);
            }
            if(m.shader.name.Contains("OutlineOnly"))
            {
                T(m,"_OutlineTex",pattern);C(m,"_OutlineColor",new Color(.65f,.75f,.85f,1));
                F(m,"_OutlineWidth",.12f);F(m,"_OutlineEnableLighting",0);
                C(m,"_OutlineLitColor",new Color(0,0,0,0));
            }
            // Same controlled fur geometry for NN and stock reference.
            if(m.shader.name.Contains("Fur") && m.HasProperty("_FurVector"))
            {
                V(m,"_FurVector",new Vector4(0,0,1,.12f));
                F(m,"_FurLayerNum",3);F(m,"_FurRandomize",0);
                T(m,"_FurMask",Texture2D.whiteTexture);
                T(m,"_FurLengthMask",Texture2D.whiteTexture);
                T(m,"_FurNoiseMask",Texture2D.whiteTexture);
            }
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
        static Color32[] Render(PreviewRenderUtility preview,Mesh mesh,Material mat,string png,int angle=0,bool backlight=false,int size=Size,bool refractionBackground=false,bool backgroundOnly=false)
        {
            Sync(mat);
            bool fake=mat.shader.name.Contains("FakeShadow");
            if(fake || mat.shader.name.Contains("Fur") || mat.shader.name.Contains("OutlineOnly")) size=Mathf.Max(size,192);
            Texture2D tex=null,backTex=null; Material backMat=null; Mesh backMesh=null; bool began=false;
            try
            {
                preview.BeginStaticPreview(new Rect(0,0,size,size));began=true;
                preview.camera.transform.position=Quaternion.Euler(0,angle,0)*new Vector3(0,0,-4);
                preview.camera.transform.rotation=Quaternion.LookRotation(-preview.camera.transform.position,Vector3.up);
                preview.camera.fieldOfView=36;
                preview.camera.clearFlags=CameraClearFlags.SolidColor;
                preview.camera.backgroundColor=new Color(.12f,.14f,.16f,1);
                preview.camera.nearClipPlane=.1f;preview.camera.farClipPlane=20;
                preview.lights[0].intensity=1.2f;preview.lights[0].transform.rotation=Quaternion.Euler(40,35,0);
                preview.lights[1].intensity=.35f;preview.lights[1].transform.rotation=Quaternion.Euler(340,210,0);
                if(backlight)
                {
                    preview.lights[0].intensity=1.5f;
                    preview.lights[0].transform.rotation=Quaternion.LookRotation(-preview.camera.transform.forward,Vector3.up);
                    preview.lights[1].intensity=0;
                }
                preview.ambientColor=new Color(.3f,.3f,.3f,1);
                if(refractionBackground || fake)
                {
                    var shader=Shader.Find(fake?"NN/NNToon Shader":"Unlit/Texture");
                    if(!shader || !shader.isSupported) throw new Exception("屈折検証用の背景シェーダーがありません");
                    backTex=MakeTexture(0);
                    backMat=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                    backMat.mainTexture=backTex;
                    if(fake)
                    {
                        C(backMat,"_Color",Color.white);F(backMat,"_AsUnlit",1);
                        F(backMat,"_Cull",(int)CullMode.Off);
                        F(backMat,"_StencilRef",51);F(backMat,"_StencilComp",(int)CompareFunction.Always);
                        F(backMat,"_StencilPass",(int)StencilOp.Replace);
                        F(backMat,"_StencilReadMask",255);F(backMat,"_StencilWriteMask",255);
                        F(backMat,"_ZWrite",1);backMat.renderQueue=2000;
                    }
                    backMesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};
                    backMesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
                    backMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
                    backMesh.triangles=new[]{0,2,1,0,3,2};
                    backMesh.RecalculateBounds();
                    var tr=preview.camera.transform;
                    preview.DrawMesh(backMesh,Matrix4x4.TRS(tr.forward*1.6f,tr.rotation,new Vector3(2.5f,2.5f,1)),backMat,0);
                }
                if(!backgroundOnly)
                {
                    if(fake) preview.DrawMesh(backMesh,Matrix4x4.TRS(Vector3.zero,preview.camera.transform.rotation,new Vector3(.68f,.68f,1)),mat,0);
                    else preview.DrawMesh(mesh,Matrix4x4.identity,mat,0);
                }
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
                if(backMat) DestroyImmediate(backMat);
                if(backMesh) DestroyImmediate(backMesh);
                if(backTex) DestroyImmediate(backTex);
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
        static Probe Toggle(string p,Action<Material> setup=null,bool backlight=false,bool fine=false)
        {return new Probe{name=p,required=new[]{p},setup=setup,off=m=>F(m,p,0),on=m=>F(m,p,1),backlight=backlight,fine=fine};}
        static IEnumerable<Probe> OutlineProbes(Texture2D pattern)
        {
            yield return new Probe{name="Outline Color",required=new[]{"_OutlineColor"},off=m=>C(m,"_OutlineColor",new Color(.65f,.75f,.85f,1)),on=m=>C(m,"_OutlineColor",new Color(.9f,.15f,.3f,1))};
            yield return new Probe{name="Outline Texture",required=new[]{"_OutlineTex"},off=m=>T(m,"_OutlineTex",Texture2D.whiteTexture),on=m=>T(m,"_OutlineTex",pattern)};
            yield return new Probe{name="Outline Width",required=new[]{"_OutlineWidth"},setup=m=>{T(m,"_OutlineWidthMask",Texture2D.whiteTexture);F(m,"_OutlineVertexR2Width",0);F(m,"_OutlineFixWidth",0);},off=m=>F(m,"_OutlineWidth",.04f),on=m=>F(m,"_OutlineWidth",1),fine=true};
            yield return new Probe{name="Outline HSVG",required=new[]{"_OutlineTexHSVG","_OutlineTex"},off=m=>V(m,"_OutlineTexHSVG",new Vector4(0,1,1,1)),on=m=>V(m,"_OutlineTexHSVG",new Vector4(.3f,.4f,.6f,1.5f))};
            yield return new Probe{name="Outline Lighting",required=new[]{"_OutlineEnableLighting"},off=m=>F(m,"_OutlineEnableLighting",0),on=m=>F(m,"_OutlineEnableLighting",1)};
            yield return new Probe{name="NN Outline Enable",required=new[]{"_NNPoiOutlineEnabled","_NNPoiChromatize"},setup=m=>F(m,"_NNPoiChromatize",2),off=m=>F(m,"_NNPoiOutlineEnabled",0),on=m=>F(m,"_NNPoiOutlineEnabled",1)};
        }
        static IEnumerable<Probe> RefractionProbes(Texture2D[] masks, bool blur)
        {
            Action<Material> setup=m=>{C(m,"_Color",new Color(.65f,.75f,.85f,.15f));F(m,"_RefractionColorFromMain",0);F(m,"_UseReflection",0);C(m,"_RefractionColor",Color.white);};
            yield return new Probe{name="Refraction Strength",required=new[]{"_RefractionStrength"},setup=setup,off=m=>F(m,"_RefractionStrength",0),on=m=>F(m,"_RefractionStrength",.8f),fine=true};
            yield return new Probe{name="Refraction Fresnel",required=new[]{"_RefractionStrength","_RefractionFresnelPower"},setup=m=>{setup(m);F(m,"_RefractionStrength",.8f);},off=m=>F(m,"_RefractionFresnelPower",.1f),on=m=>F(m,"_RefractionFresnelPower",3),fine=true};
            yield return new Probe{name="Refraction Color",required=new[]{"_RefractionColor"},setup=setup,off=m=>C(m,"_RefractionColor",Color.white),on=m=>C(m,"_RefractionColor",new Color(.3f,.9f,.5f,1)),fine=true};
            yield return new Probe{name="Refraction Color From Main",required=new[]{"_RefractionColorFromMain"},setup=setup,off=m=>F(m,"_RefractionColorFromMain",0),on=m=>F(m,"_RefractionColorFromMain",1),fine=true};
            if(!blur)yield break;
            yield return new Probe{name="Refraction Blur Smoothness",required=new[]{"_Smoothness"},setup=setup,off=m=>F(m,"_Smoothness",0),on=m=>F(m,"_Smoothness",1),fine=true};
            foreach(string ch in new[]{"R","G","B","A"})
            {
                string c=ch,value="_NNPoiRGBA"+c+"Smoothness";
                Texture2D mask=masks["RGBA".IndexOf(c,StringComparison.Ordinal)];
                yield return new Probe{name="Refraction Blur RGBA "+c,required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBAPBREnabled",value,value+"Weight"},setup=m=>{setup(m);F(m,"_Smoothness",0);F(m,"_NNPoiRGBAEnabled",1);T(m,"_NNPoiRGBAMask",mask);F(m,value,1);F(m,value+"Weight",1);},off=m=>F(m,"_NNPoiRGBAPBREnabled",0),on=m=>F(m,"_NNPoiRGBAPBREnabled",1),fine=true};
            }
        }
        static IEnumerable<Probe> FakeShadowProbes(Texture2D pattern)
        {
            yield return new Probe{name="FakeShadow Color",required=new[]{"_Color"},off=m=>C(m,"_Color",new Color(.8f,.8f,.8f,1)),on=m=>C(m,"_Color",new Color(.25f,.5f,.8f,1)),fine=true};
            yield return new Probe{name="FakeShadow Texture",required=new[]{"_MainTex"},off=m=>T(m,"_MainTex",Texture2D.whiteTexture),on=m=>T(m,"_MainTex",pattern),fine=true};
            yield return new Probe{name="FakeShadow Offset",required=new[]{"_FakeShadowVector"},off=m=>V(m,"_FakeShadowVector",new Vector4(1,0,0,0)),on=m=>V(m,"_FakeShadowVector",new Vector4(1,0,0,.25f)),fine=true};
            yield return new Probe{name="FakeShadow Stencil",required=new[]{"_StencilRef","_StencilComp"},setup=m=>F(m,"_StencilComp",(int)CompareFunction.Equal),off=m=>F(m,"_StencilRef",52),on=m=>F(m,"_StencilRef",51),fine=true};
        }
        static bool FurOnlyUnsupportedProbe(string name)
        {
            // Audited against lil_pass_forward_fur.hlsl: no normal/TBN,
            // main layers/tone correction, surface reflection, MatCap,
            // ordinary rim, glitter, standard emission or parallax calls.
            return new[]{"HSV/Gamma","_UseMain2ndTex","_UseMain3rdTex","_UseBumpMap","_UseBump2ndMap","_UseAnisotropy","_UseBacklight","_UseReflection","_UseMatCap","_UseMatCap2nd","_UseRim","_UseGlitter","_UseEmission","_UseEmission2nd","_UseParallax"}.Contains(name);
        }
        static bool FurSurfaceProbe(string name)
        {
            return SurfaceOnlyProbe(name) || new[]{"_UseBacklight","_UseRim","_UseParallax","_UseRimShade"}.Contains(name);
        }
        static void LiteShadowSetup(Material m)
        {
            F(m,"_AsUnlit",0);F(m,"_ShadowBorder",1);F(m,"_ShadowBlur",.01f);
            F(m,"_Shadow2ndBorder",0);F(m,"_Shadow2ndBlur",.01f);
            F(m,"_ShadowBorderRange",0);C(m,"_ShadowBorderColor",Color.black);
            F(m,"_ShadowEnvStrength",0);F(m,"_LightMinLimit",0);
            F(m,"_LightMaxLimit",1);F(m,"_BackfaceForceShadow",0);
            T(m,"_ShadowColorTex",Texture2D.blackTexture);
            T(m,"_Shadow2ndColorTex",Texture2D.blackTexture);
        }
        static IEnumerable<Probe> LiteProbes(Texture2D pattern)
        {
            yield return new Probe{name="Lite Shadow Texture",required=new[]{"_UseShadow","_ShadowColorTex","_Shadow2ndColorTex"},setup=m=>{LiteShadowSetup(m);F(m,"_UseShadow",1);},off=m=>{T(m,"_ShadowColorTex",Texture2D.whiteTexture);T(m,"_Shadow2ndColorTex",Texture2D.whiteTexture);},on=m=>{T(m,"_ShadowColorTex",pattern);T(m,"_Shadow2ndColorTex",pattern);},backlight=true};
            yield return new Probe{name="Lite TriMask MatCap",required=new[]{"_UseMatCap","_MatCapTex","_TriMask"},setup=m=>{F(m,"_UseMatCap",1);T(m,"_MatCapTex",pattern);},off=m=>T(m,"_TriMask",Texture2D.blackTexture),on=m=>T(m,"_TriMask",Texture2D.whiteTexture)};
            yield return new Probe{name="Lite TriMask Rim",required=new[]{"_UseRim","_TriMask"},setup=m=>{F(m,"_UseRim",1);C(m,"_RimColor",new Color(.2f,.8f,1,1));},off=m=>T(m,"_TriMask",Texture2D.blackTexture),on=m=>T(m,"_TriMask",Texture2D.whiteTexture)};
            yield return new Probe{name="Lite TriMask Emission",required=new[]{"_UseEmission","_TriMask","_EmissionMap"},setup=m=>{F(m,"_UseEmission",1);T(m,"_EmissionMap",pattern);C(m,"_EmissionColor",new Color(.3f,.7f,.9f,1));},off=m=>T(m,"_TriMask",Texture2D.blackTexture),on=m=>T(m,"_TriMask",Texture2D.whiteTexture)};
        }
        static bool GemUnsupportedProbe(string name)
        {
            return new[]{"HSV/Gamma","_UseMain2ndTex","_UseMain3rdTex","_UseShadow","_UseBacklight","_UseRimShade","_UseReflection","_UseParallax"}.Contains(name);
        }
        static IEnumerable<Probe> GemProbes()
        {
            Action<Material> setup=m=>{C(m,"_Color",new Color(.45f,.6f,.8f,1));F(m,"_GemEnvContrast",1.5f);F(m,"_RefractionStrength",.4f);};
            yield return new Probe{name="Gem Refraction Strength",required=new[]{"_RefractionStrength"},setup=setup,off=m=>F(m,"_RefractionStrength",0),on=m=>F(m,"_RefractionStrength",.8f),fine=true};
            yield return new Probe{name="Gem Fresnel",required=new[]{"_RefractionFresnelPower","_RefractionStrength"},setup=setup,off=m=>F(m,"_RefractionFresnelPower",.1f),on=m=>F(m,"_RefractionFresnelPower",3),fine=true};
            yield return new Probe{name="Gem Chromatic Aberration",required=new[]{"_GemChromaticAberration"},setup=setup,off=m=>F(m,"_GemChromaticAberration",0),on=m=>F(m,"_GemChromaticAberration",.35f),fine=true};
            yield return new Probe{name="Gem Environment Contrast",required=new[]{"_GemEnvContrast"},setup=setup,off=m=>F(m,"_GemEnvContrast",1),on=m=>F(m,"_GemEnvContrast",3),fine=true};
            yield return new Probe{name="Gem Environment Color",required=new[]{"_GemEnvColor"},setup=setup,off=m=>C(m,"_GemEnvColor",Color.white),on=m=>C(m,"_GemEnvColor",new Color(.15f,.8f,.4f,1)),fine=true};
            yield return new Probe{name="Gem Smoothness",required=new[]{"_Smoothness"},setup=setup,off=m=>F(m,"_Smoothness",0),on=m=>F(m,"_Smoothness",1),fine=true};
            yield return new Probe{name="Gem Particle Color",required=new[]{"_GemParticleColor","_GemParticleLoop"},setup=m=>{setup(m);F(m,"_GemParticleLoop",8);},off=m=>C(m,"_GemParticleColor",Color.black),on=m=>C(m,"_GemParticleColor",new Color(4,2,1,1)),fine=true};
            yield return new Probe{name="Gem Particle Loop",required=new[]{"_GemParticleColor","_GemParticleLoop"},setup=m=>{setup(m);C(m,"_GemParticleColor",new Color(4,2,1,1));},off=m=>F(m,"_GemParticleLoop",4),on=m=>F(m,"_GemParticleLoop",12),fine=true};
        }
        static bool SurfaceOnlyProbe(string name)
        {
            return name.EndsWith(" normal") || name.EndsWith(" Metallic") || name.EndsWith(" Smoothness");
        }
        static void IsolateFurSurface(Material m)
        {
            V(m,"_FurVector",new Vector4(0,0,1,0));
            T(m,"_FurMask",Texture2D.blackTexture);
            T(m,"_FurLengthMask",Texture2D.blackTexture);
        }
        static IEnumerable<Probe> GlobalMaskProbes(Texture2D[] masks)
        {
            foreach (string effect in new[]{"Chroma","Hue"})
            for (int slot=0;slot<3;slot++)
            for (int channel=0;channel<4;channel++)
            {
                string prefix="_NNGlobalMask"+effect;
                string tex="_NNGlobalMask"+slot;
                int selector=slot*4+channel+1;
                var mask=masks[channel];
                yield return new Probe{
                    name="Global Mask "+effect+" "+(slot+1)+" "+"RGBA"[channel],
                    required=new[]{"_NNGlobalMaskEnabled",tex,prefix+"Channel",prefix+"Blend","_NNPoiChromatize","_NNPoiHueEnabled","_NNPoiHue","_NNPoiHueMode"},
                    setup=m=>{
                        F(m,"_NNGlobalMaskEnabled",1);
                        F(m,prefix+"Channel",selector);F(m,prefix+"Blend",0);
                        F(m,"_NNPoiChromatize",effect=="Chroma"?2:0);
                        F(m,"_NNPoiHueEnabled",effect=="Hue"?1:0);
                        F(m,"_NNPoiHueMode",1);F(m,"_NNPoiHue",.35f);F(m,"_NNPoiHueSpeed",0);
                    },
                    off=m=>T(m,tex,Texture2D.whiteTexture),on=m=>T(m,tex,mask)
                };
            }
        }
        static IEnumerable<Probe> Probes(Texture2D[] masks,Texture2D normal,Texture2D pattern)
        {
            yield return new Probe{name="HSV/Gamma",required=new[]{"_MainTexHSVG"},off=m=>V(m,"_MainTexHSVG",new Vector4(0,1,1,1)),on=m=>V(m,"_MainTexHSVG",new Vector4(.3f,.4f,.6f,1.5f))};
            yield return Toggle("_UseMain2ndTex",m=>{T(m,"_Main2ndTex",pattern);C(m,"_Color2nd",new Color(0,.8f,.2f,1));});
            yield return Toggle("_UseMain3rdTex",m=>{T(m,"_Main3rdTex",pattern);C(m,"_Color3rd",new Color(.2f,0,.8f,1));});
            yield return Toggle("_UseShadow",m=>{
                C(m,"_ShadowColor",new Color(.08f,.12f,.3f,1));
                if(m.shader.name.Contains("Lite")) LiteShadowSetup(m);
            });
            yield return Toggle("_UseBumpMap",m=>{T(m,"_BumpMap",normal);F(m,"_BumpScale",2);F(m,"_UseShadow",1);F(m,"_UseReflection",1);F(m,"_Smoothness",.7f);F(m,"_ShadowNormalStrength",1);});
            yield return Toggle("_UseBump2ndMap",m=>{T(m,"_Bump2ndMap",normal);F(m,"_Bump2ndScale",2);F(m,"_UseShadow",1);F(m,"_UseReflection",1);F(m,"_Smoothness",.7f);F(m,"_ShadowNormalStrength",1);});
            yield return Toggle("_UseAnisotropy",m=>{F(m,"_UseReflection",1);F(m,"_Anisotropy2Reflection",1);F(m,"_Smoothness",.8f);F(m,"_AnisotropyScale",1);F(m,"_AnisotropyTangentWidth",.15f);F(m,"_AnisotropyBitangentWidth",2);F(m,"_AnisotropySpecularStrength",2);T(m,"_AnisotropyTangentMap",normal);});
            yield return Toggle("_UseBacklight",m=>{C(m,"_BacklightColor",new Color(.8f,.1f,.2f,1));F(m,"_BacklightDirectivity",1);F(m,"_BacklightBorder",.15f);F(m,"_BacklightReceiveShadow",0);},true);
            yield return Toggle("_UseRimShade",m=>C(m,"_RimShadeColor",new Color(.1f,.2f,.5f,1)));
            yield return Toggle("_UseReflection",m=>{F(m,"_Smoothness",.85f);F(m,"_Metallic",.7f);});
            yield return Toggle("_UseMatCap",m=>{T(m,"_MatCapTex",pattern);C(m,"_MatCapColor",new Color(.1f,.8f,.3f,1));});
            yield return Toggle("_UseMatCap2nd",m=>{T(m,"_MatCap2ndTex",pattern);C(m,"_MatCap2ndColor",new Color(.8f,.1f,.3f,1));});
            yield return Toggle("_UseRim",m=>C(m,"_RimColor",new Color(.2f,.8f,1,1)));
            yield return Toggle("_UseGlitter",m=>{C(m,"_GlitterColor",new Color(2,2,2,1));V(m,"_GlitterParams1",new Vector4(32,32,.4f,5));F(m,"_GlitterSensitivity",1);F(m,"_GlitterEnableLighting",0);},false,true);
            yield return Toggle("_UseEmission",m=>{C(m,"_EmissionColor",new Color(.1f,.7f,.2f,1));T(m,"_EmissionMap",pattern);});
            yield return Toggle("_UseEmission2nd",m=>{C(m,"_Emission2ndColor",new Color(.7f,.1f,.2f,1));T(m,"_Emission2ndMap",pattern);});
            yield return Toggle("_UseParallax",m=>{T(m,"_ParallaxMap",pattern);F(m,"_Parallax",.1f);});
            yield return new Probe{name="OKLab 色度補正",required=new[]{"_NNPoiChromatize"},off=m=>F(m,"_NNPoiChromatize",0),on=m=>F(m,"_NNPoiChromatize",2)};
            yield return new Probe{name="OKLab 色相",required=new[]{"_NNPoiHueEnabled","_NNPoiHue","_NNPoiHueMode"},setup=m=>{F(m,"_NNPoiHueMode",1);F(m,"_NNPoiHue",.35f);F(m,"_NNPoiHueSpeed",0);},off=m=>F(m,"_NNPoiHueEnabled",0),on=m=>F(m,"_NNPoiHueEnabled",1)};
            foreach(string ch in new[]{"R","G","B","A"})
            {
                string c=ch;
                Texture2D mask=masks["RGBA".IndexOf(c,StringComparison.Ordinal)];
                yield return new Probe{name="RGBA "+c+" normal",required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBANormalEnabled","_NNPoiRGBA"+c+"NormalMap","_NNPoiRGBA"+c+"NormalStrength"},setup=m=>{T(m,"_NNPoiRGBAMask",mask);F(m,"_NNPoiRGBAEnabled",1);T(m,"_NNPoiRGBA"+c+"NormalMap",normal);F(m,"_NNPoiRGBA"+c+"NormalStrength",1);F(m,"_UseShadow",1);F(m,"_UseReflection",1);F(m,"_Smoothness",.7f);F(m,"_ShadowNormalStrength",1);},off=m=>F(m,"_NNPoiRGBANormalEnabled",0),on=m=>F(m,"_NNPoiRGBANormalEnabled",1)};
                foreach(string field in new[]{"Metallic","Smoothness"})
                {
                    string f=field;
                    string value="_NNPoiRGBA"+c+f;
                    yield return new Probe{name="RGBA "+c+" "+f,required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBAPBREnabled","_UseReflection",value,value+"Weight"},setup=m=>{T(m,"_NNPoiRGBAMask",mask);F(m,"_NNPoiRGBAEnabled",1);F(m,"_UseReflection",1);F(m,"_ApplySpecular",1);F(m,"_ApplyReflection",1);F(m,"_SpecularToon",0);F(m,"_Metallic",.05f);F(m,"_Smoothness",.2f);F(m,value,.9f);F(m,value+"Weight",1);},off=m=>F(m,"_NNPoiRGBAPBREnabled",0),on=m=>F(m,"_NNPoiRGBAPBREnabled",1)};
                }
                string texProp="_NNPoiRGBA"+c+"AlbedoTex", texWeight="_NNPoiRGBA"+c+"TextureWeight";
                var texRequired=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBATextureEnabled","_NNPoiRGBA"+c+"Color","_NNPoiRGBA"+c+"Blend",texProp,texWeight};
                Action<Material> textureSetup=m=>{T(m,"_NNPoiRGBAMask",mask);F(m,"_NNPoiRGBAEnabled",1);C(m,"_NNPoiRGBA"+c+"Color",Color.white);F(m,"_NNPoiRGBA"+c+"Blend",0);T(m,texProp,pattern);F(m,texWeight,1);F(m,"_NNPoiRGBATextureEnabled",1);m.SetTextureScale(texProp,Vector2.one);m.SetTextureOffset(texProp,Vector2.zero);};
                yield return new Probe{name="RGBA "+c+" albedo texture",required=texRequired,setup=textureSetup,off=m=>F(m,"_NNPoiRGBATextureEnabled",0),on=m=>F(m,"_NNPoiRGBATextureEnabled",1)};
                yield return new Probe{name="RGBA "+c+" texture scale",required=texRequired,setup=textureSetup,off=m=>m.SetTextureScale(texProp,Vector2.one),on=m=>m.SetTextureScale(texProp,new Vector2(2,3))};
                yield return new Probe{name="RGBA "+c+" texture offset",required=texRequired,setup=textureSetup,off=m=>m.SetTextureOffset(texProp,Vector2.zero),on=m=>m.SetTextureOffset(texProp,new Vector2(.31f,.23f))};
                yield return new Probe{name="RGBA "+c+" texture influence",required=texRequired,setup=textureSetup,off=m=>F(m,texWeight,0),on=m=>F(m,texWeight,.5f)};
                foreach(int mode in new[]{0,1,2,5,6,7,8,9,20})
                {
                    int b=mode;
                    yield return new Probe{name="RGBA "+c+" blend "+b,required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBA"+c+"Color","_NNPoiRGBA"+c+"Blend"},setup=m=>{T(m,"_NNPoiRGBAMask",mask);C(m,"_NNPoiRGBA"+c+"Color",new Color(.9f,.12f,.65f,1));F(m,"_NNPoiRGBA"+c+"Blend",b);},off=m=>F(m,"_NNPoiRGBAEnabled",0),on=m=>F(m,"_NNPoiRGBAEnabled",1)};
                }
                yield return new Probe{name="RGBA "+c+" emission",required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBAEmissionEnabled","_NNPoiRGBA"+c+"EmissionColor","_NNPoiRGBA"+c+"EmissionStrength"},setup=m=>{T(m,"_NNPoiRGBAMask",mask);F(m,"_NNPoiRGBAEnabled",1);C(m,"_NNPoiRGBA"+c+"EmissionColor",new Color(.8f,.15f,.5f,1));F(m,"_NNPoiRGBA"+c+"EmissionStrength",2);},off=m=>F(m,"_NNPoiRGBAEmissionEnabled",0),on=m=>F(m,"_NNPoiRGBAEmissionEnabled",1)};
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
                case ShaderPropertyType.Texture: {Texture t=m.GetTexture(p)==pattern?Texture2D.blackTexture:pattern;m.SetTexture(p,t);return m.GetTexture(p)==t;}
                default:return false;
            }
        }
        // Dedicated full Opaque path comparison, not a generic property sweep.
        [MenuItem("ねこねこツール/NN - Toon Shader/Global Mask 配列描画検証")]
        static void RunGlobalMaskArrayPilot()
        {
            if(!SystemInfo.supports2DArrayTextures || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            { Debug.LogError("NN Global Mask Array: Texture2DArray/GPU非対応");return; }
            var stock=Shader.Find("NN/NNToon Shader");
            var packed=Shader.Find("Hidden/NNToonGlobalMaskArrayPilot");
            var provider=Shader.Find("Hidden/NNToon_ltspass_opaque_array_pilot");
            if(!stock || !packed || !provider || !stock.isSupported || !packed.isSupported || !provider.isSupported)
            { Debug.LogError("NN Global Mask Array: シェーダーが見つからないか非対応");return; }
            PreviewRenderUtility preview=null;Mesh mesh=null;Texture2D pattern=null;
            var layers=new Texture2D[4];Texture2DArray array=null;Material a=null,b=null;
            int passed=0,total=0;
            try
            {
                preview=new PreviewRenderUtility();mesh=Sphere();pattern=MakeTexture(0);
                pattern.filterMode=FilterMode.Point;pattern.wrapMode=TextureWrapMode.Repeat;
                array=new Texture2DArray(32,32,4,TextureFormat.RGBA32,false,true);
                array.filterMode=FilterMode.Point;array.wrapMode=TextureWrapMode.Repeat;
                for(int slot=0;slot<4;slot++)
                {
                    var tex=new Texture2D(32,32,TextureFormat.RGBA32,false,true);
                    layers[slot]=tex;tex.filterMode=FilterMode.Point;tex.wrapMode=TextureWrapMode.Repeat;
                    var pixels=new Color32[32*32];
                    for(int y=0;y<32;y++) for(int x=0;x<32;x++)
                    {
                        byte P(int c)=>(byte)(24+((x/(2+c)*31+y/(3+slot)*17+slot*43+c*59)%210));
                        pixels[y*32+x]=new Color32(P(0),P(1),P(2),P(3));
                    }
                    tex.SetPixels32(pixels);tex.Apply(false,false);
                    array.SetPixels32(tex.GetPixels32(),slot,0);
                }
                array.Apply(false,false);
                a=new Material(stock);b=new Material(packed);
                SetupBase(a,pattern);SetupBase(b,pattern);
                b.SetTexture("_NNGlobalMaskArray",array);
                Vector2 Scale(int n)=>new Vector2(1f+n*.25f,1f+n*.125f);
                Vector2 Offset(int n)=>new Vector2(n*.13f,n*.07f);
                void Slot(Material m,int destination,int source)
                {
                    string p="_NNGlobalMask"+destination;
                    m.SetTexture(p,layers[source]);m.SetTextureScale(p,Scale(source));m.SetTextureOffset(p,Offset(source));
                }
                foreach(var m in new[]{a,b})
                {
                    F(m,"_NNGlobalMaskEnabled",1);F(m,"_NNPoiHueMode",1);F(m,"_NNPoiHue",.35f);F(m,"_NNPoiHueSpeed",0);
                    F(m,"_NNGlobalMaskChromaLocal",.7f);F(m,"_NNGlobalMaskHueLocal",.7f);
                }
                for(int slot=0;slot<4;slot++) Slot(b,slot,slot);
                F(a,"_NNGlobalMaskEnabled",0);F(b,"_NNGlobalMaskEnabled",0);
                var baseA=Render(preview,mesh,a,null);var baseB=Render(preview,mesh,b,null);
                float threshold=Mathf.Max(.001f,Difference(baseA,Render(preview,mesh,a,null))*4+.0005f);
                void Check(string label,Color32[] expected,Color32[] actual)
                {
                    total++;float d=Difference(expected,actual);
                    bool ok=HasGeometry(expected)&&HasGeometry(actual)&&!Pink(expected)&&!Pink(actual)&&d<=threshold;
                    if(ok){passed++;Debug.Log("NN Array PASS: "+label+" diff="+d);}
                    else Debug.LogError("NN Array FAIL: "+label+" diff="+d+" threshold="+threshold);
                }
                Check("disabled baseline parity",baseA,baseB);
                F(a,"_NNGlobalMaskEnabled",1);F(b,"_NNGlobalMaskEnabled",1);
                void Configure(Material m,int ch,int hue,int blend)
                {
                    F(m,"_NNPoiChromatize",ch==0?0:2);
                    F(m,"_NNPoiHueEnabled",hue==0?0:1);
                    F(m,"_NNGlobalMaskChromaChannel",ch);F(m,"_NNGlobalMaskHueChannel",hue);
                    F(m,"_NNGlobalMaskChromaBlend",blend);F(m,"_NNGlobalMaskHueBlend",blend);
                }
                for(int slot=0;slot<4;slot++)
                for(int c=0;c<4;c++)
                {
                    // The original 3-slot path can serve as the oracle for layer 4:
                    // move its source and ST into reference slot 1, not a shader-side remap.
                    Slot(a,0,slot);
                    int n=slot*4+c+1;
                    Configure(a,c+1,0,0);Configure(b,n,0,0);
                    Check("Chroma "+(slot+1)+"RGBA"[c],Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                    Configure(a,0,c+1,0);Configure(b,0,n,0);
                    Check("Hue "+(slot+1)+"RGBA"[c],Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                }
                Slot(a,0,3);Slot(a,1,1);
                for(int mode=0;mode<8;mode++)
                {
                    Configure(a,1,8,mode);Configure(b,13,8,mode);
                    Check("dual different layers / blend "+mode,Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                }
                Configure(a,1,4,0);Configure(b,13,16,0);
                Check("dual same layer",Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                // Ensure the fourth-layer reference is not a no-op.
                Configure(b,13,0,0);var masked=Render(preview,mesh,b,null);
                F(b,"_NNGlobalMaskChromaChannel",0);var unmasked=Render(preview,mesh,b,null);
                total++;
                if(HasGeometry(masked)&&HasGeometry(unmasked)&&!Pink(masked)&&!Pink(unmasked)&&Difference(masked,unmasked)>threshold)
                {passed++;Debug.Log("NN Array PASS: layer 4 effect observed");}
                else Debug.LogError("NN Array FAIL: layer 4 effect not observed");
                string errors=Messages(stock)+Messages(packed)+Messages(provider);
                total++;
                if(errors.Length==0){passed++;Debug.Log("NN Array PASS: shader diagnostics");}
                else Debug.LogError("NN Array FAIL: shader diagnostics "+errors);
                Debug.Log("NN Global Mask Array self-test: "+passed+" / "+total+" PASS (GPU resource reflection and VRChat build still pending)");
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(preview!=null)preview.Cleanup();if(mesh)DestroyImmediate(mesh);if(a)DestroyImmediate(a);if(b)DestroyImmediate(b);
                if(pattern)DestroyImmediate(pattern);if(array)DestroyImmediate(array);
                foreach(var t in layers)if(t)DestroyImmediate(t);
            }
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/RGBA カラー配列描画検証")]
        static void RunRGBAAlbedoArrayPilot()
        {
            if(!SystemInfo.supports2DArrayTextures || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            { Debug.LogError("NN RGBA Array: Texture2DArray/GPU非対応");return; }
            var original=Shader.Find("Hidden/NNToonGlobalMaskArrayPilot");
            var packed=Shader.Find("Hidden/NNToonRGBAAlbedoArrayPilot");
            var provider=Shader.Find("Hidden/NNToon_ltspass_opaque_rgba_array_pilot");
            if(!original || !packed || !provider || !original.isSupported || !packed.isSupported || !provider.isSupported)
            { Debug.LogError("NN RGBA Array: シェーダーが見つからないか非対応");return; }
            PreviewRenderUtility preview=null;Mesh mesh=null;Material a=null,b=null;
            Texture2D pattern=null,mask=null,zero=null;
            Texture2DArray linearArray=null,srgbArray=null,globalArray=null;
            var linear=new Texture2D[4];var srgb=new Texture2D[4];
            int passed=0,total=0;
            const string channels="RGBA";
            const string arrayProp="_NNPoiRGBAAlbedoArray";
            try
            {
                preview=new PreviewRenderUtility();mesh=Sphere();pattern=MakeTexture(0);
                a=new Material(original);b=new Material(packed);
                SetupBase(a,pattern);SetupBase(b,pattern);
                mask=new Texture2D(32,32,TextureFormat.RGBA32,false,true);
                zero=new Texture2D(1,1,TextureFormat.RGBA32,false,true);
                zero.SetPixel(0,0,Color.clear);zero.Apply(false,false);
                var masks=new Color32[32*32];
                for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                    masks[y*32+x]=new Color32((byte)(64+x*5),(byte)(56+y*5),(byte)(48+(x+y)*3),(byte)(72+((x*3+y*5)%170)));
                mask.SetPixels32(masks);mask.Apply(false,false);
                Texture2DArray MakeLayers(Texture2D[] textures,bool isLinear)
                {
                    var arr=new Texture2DArray(32,32,4,TextureFormat.RGBA32,true,isLinear);
                    try
                    {
                        for(int slot=0;slot<4;slot++)
                        {
                            var t=new Texture2D(32,32,TextureFormat.RGBA32,true,isLinear);
                            textures[slot]=t;
                            for(int mip=0;mip<t.mipmapCount;mip++)
                            {
                                int n=Mathf.Max(1,32>>mip);
                                var px=new Color32[n*n];
                                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                                {
                                    byte P(int c)=>(byte)(28+((x*13+y*19+slot*47+c*61+mip*23)%200));
                                    px[y*n+x]=new Color32(P(0),P(1),P(2),P(3));
                                }
                                t.SetPixelData(px,mip);
                                arr.SetPixelData(px,mip,slot);
                            }
                            t.Apply(false,false);
                        }
                        arr.Apply(false,false);
                        return arr;
                    }
                    catch{DestroyImmediate(arr);throw;}
                }
                linearArray=MakeLayers(linear,true);srgbArray=MakeLayers(srgb,false);
                globalArray=new Texture2DArray(1,1,4,TextureFormat.RGBA32,false,true);
                for(int i=0;i<4;i++)globalArray.SetPixels32(new[]{new Color32((byte)(48+i*48),128,200,96)},i,0);
                globalArray.Apply(false,false);
                foreach(var m in new[]{a,b})
                {
                    T(m,"_NNPoiRGBAMask",mask);T(m,"_NNGlobalMaskArray",globalArray);
                    F(m,"_NNGlobalMaskEnabled",0);F(m,"_NNPoiChromatize",0);F(m,"_NNPoiHueEnabled",0);
                    F(m,"_NNPoiRGBAEnabled",1);F(m,"_NNPoiRGBATextureEnabled",1);
                    F(m,"_NNPoiRGBAEmissionEnabled",0);F(m,"_NNPoiRGBANormalEnabled",0);F(m,"_NNPoiRGBAPBREnabled",0);
                    for(int i=0;i<4;i++)
                    {
                        string p="_NNPoiRGBA"+channels[i];
                        m.SetTextureScale(p+"AlbedoTex",new Vector2(1+i*.25f,1+i*.13f));
                        m.SetTextureOffset(p+"AlbedoTex",new Vector2(i*.11f,i*.07f));
                    }
                }
                void Bind(Texture2D[] textures,Texture2DArray arr)
                {
                    for(int i=0;i<4;i++)
                    {
                        string p="_NNPoiRGBA"+channels[i]+"AlbedoTex";
                        T(a,p,textures[i]);T(b,p,textures[i]);
                    }
                    T(b,arrayProp,arr);
                }
                void Configure(int active,int mode,float weight,float alpha)
                {
                    foreach(var m in new[]{a,b})
                    {
                        F(m,"_NNPoiRGBAEnabled",1);F(m,"_NNPoiRGBATextureEnabled",1);
                        T(m,"_NNPoiRGBAMask",mask);
                        for(int i=0;i<4;i++)
                        {
                            string p="_NNPoiRGBA"+channels[i];
                            bool on=active<0 || i==active;
                            C(m,p+"Color",new Color(.32f+i*.1f,.72f-i*.1f,.43f+i*.09f,on?alpha:0));
                            F(m,p+"Blend",mode);F(m,p+"TextureWeight",on?weight:0);
                        }
                    }
                }
                Bind(linear,linearArray);Configure(0,0,.65f,.85f);
                F(a,"_NNPoiRGBAEnabled",0);F(b,"_NNPoiRGBAEnabled",0);
                var baseline=Render(preview,mesh,a,null);
                float threshold=Mathf.Max(.001f,Difference(baseline,Render(preview,mesh,a,null))*4+.0005f);
                bool Valid(Color32[] px)=>HasGeometry(px)&&!Pink(px);
                void Check(string label,Color32[] expected,Color32[] actual,bool changed=false)
                {
                    total++;float d=Difference(expected,actual);
                    bool ok=Valid(expected)&&Valid(actual)&&(changed?d>threshold:d<=threshold);
                    if(ok){passed++;Debug.Log("NN RGBA Array PASS: "+label+" diff="+d);}
                    else Debug.LogError("NN RGBA Array FAIL: "+label+" diff="+d+" threshold="+threshold);
                }
                void Parity(string label)=>Check(label,Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                Check("disabled baseline",baseline,Render(preview,mesh,b,null));
                int[] modes={0,1,2,5,6,7,8,9,20};
                for(int i=0;i<4;i++)
                {
                    foreach(int mode in modes)
                    {
                        Configure(i,mode,.65f,.85f);
                        Parity(channels[i]+" blend "+mode+" linear");
                    }
                    Configure(i,0,1,.85f);
                    var enabled=Render(preview,mesh,b,null);
                    F(b,"_NNPoiRGBATextureEnabled",0);
                    Check(channels[i]+" texture effect observed",enabled,Render(preview,mesh,b,null),true);
                    Configure(i,0,0,.85f);Parity(channels[i]+" zero weight");
                    Configure(i,0,1,0);Parity(channels[i]+" zero tint alpha");
                    Configure(i,0,1,.85f);T(a,"_NNPoiRGBAMask",zero);T(b,"_NNPoiRGBAMask",zero);
                    Parity(channels[i]+" zero mask");
                }
                Bind(srgb,srgbArray);
                for(int i=0;i<4;i++){Configure(i,0,1,.85f);Parity(channels[i]+" sRGB");}
                Bind(linear,linearArray);Configure(-1,9,.8f,.7f);Parity("all four layers together");
                foreach(var m in new[]{a,b})
                {
                    F(m,"_NNGlobalMaskEnabled",1);F(m,"_NNPoiChromatize",2);F(m,"_NNPoiHueEnabled",1);
                    F(m,"_NNPoiHueMode",1);F(m,"_NNPoiHue",.35f);F(m,"_NNPoiHueSpeed",0);
                    F(m,"_NNGlobalMaskChromaChannel",13);F(m,"_NNGlobalMaskHueChannel",16);
                    F(m,"_NNGlobalMaskChromaBlend",0);F(m,"_NNGlobalMaskHueBlend",0);
                }
                Parity("RGBA and fourth Global Mask layer together");
                total++;string errors=Messages(original)+Messages(packed)+Messages(provider);
                if(errors.Length==0){passed++;Debug.Log("NN RGBA Array PASS: shader diagnostics");}
                else Debug.LogError("NN RGBA Array FAIL: shader diagnostics "+errors);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(preview!=null)preview.Cleanup();
                foreach(var o in new UnityEngine.Object[]{mesh,a,b,pattern,mask,zero,linearArray,srgbArray,globalArray})
                    if(o)DestroyImmediate(o);
                foreach(var t in linear.Concat(srgb))if(t)DestroyImmediate(t);
                Debug.Log("NN RGBA Albedo Array self-test: "+passed+" / 60 PASS (executed "+total+"; GPU resource reflection and VRChat build pending)");
            }
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/RGBA ノーマル配列描画検証")]
        static void RunRGBANormalArrayPilot()
        {
            if(!SystemInfo.supports2DArrayTextures || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            { Debug.LogError("NN Normal Array: Texture2DArray/GPU非対応");return; }
            var original=Shader.Find("Hidden/NNToonRGBAAlbedoArrayPilot");
            var packed=Shader.Find("Hidden/NNToonRGBANormalArrayPilot");
            var provider=Shader.Find("Hidden/NNToon_ltspass_opaque_normal_array_pilot");
            if(!original || !packed || !provider || !original.isSupported || !packed.isSupported || !provider.isSupported)
            { Debug.LogError("NN Normal Array: シェーダー非対応");return; }
            PreviewRenderUtility preview=null;Mesh mesh=null;Material a=null,b=null;
            Texture2D pattern=null,mask=null,zero=null;
            Texture2DArray normalArray=null,albedoArray=null,globalArray=null;
            var normals=new Texture2D[4];
            int total=0,passed=0;
            const string channels="RGBA";
            try
            {
                preview=new PreviewRenderUtility();mesh=Sphere();pattern=MakeTexture(0);
                a=new Material(original);b=new Material(packed);
                SetupBase(a,pattern);SetupBase(b,pattern);
                mask=new Texture2D(32,32,TextureFormat.RGBA32,false,true);
                zero=new Texture2D(1,1,TextureFormat.RGBA32,false,true);
                zero.SetPixel(0,0,Color.clear);zero.Apply(false,false);
                var pixels=new Color32[32*32];
                for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                    pixels[y*32+x]=new Color32((byte)(96+x*5),(byte)(96+y*5),(byte)(90+(x+y)*2),(byte)(100+((x*7+y*3)%150)));
                mask.SetPixels32(pixels);mask.Apply(false,false);
                normalArray=new Texture2DArray(32,32,4,TextureFormat.RGBA32,true,true);
                for(int slot=0;slot<4;slot++)
                {
                    var t=new Texture2D(32,32,TextureFormat.RGBA32,true,true);normals[slot]=t;
                    for(int mip=0;mip<t.mipmapCount;mip++)
                    {
                        int n=Mathf.Max(1,32>>mip);
                        var raw=new Color32[n*n];
                        for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                        {
                            // Synthetic linear RGBA: XY in RG, alpha 1 for RG-or-RG*alpha unpacking.
                            // Imported compressed normal-map encodings require separate verification.
                            float nx=Mathf.Sin((x+1)*.4f+slot*1.3f)*.55f;
                            float ny=Mathf.Cos((y+1)*.33f+slot*.7f)*.55f;
                            byte X=(byte)Mathf.RoundToInt((nx*.5f+.5f)*255);
                            byte Y=(byte)Mathf.RoundToInt((ny*.5f+.5f)*255);
                            raw[y*n+x]=new Color32(X,Y,(byte)Mathf.RoundToInt(Mathf.Sqrt(1-nx*nx-ny*ny)*255),255);
                        }
                        t.SetPixelData(raw,mip);normalArray.SetPixelData(raw,mip,slot);
                    }
                    t.Apply(false,false);
                }
                normalArray.Apply(false,false);
                albedoArray=new Texture2DArray(1,1,4,TextureFormat.RGBA32,false,true);
                globalArray=new Texture2DArray(1,1,4,TextureFormat.RGBA32,false,true);
                for(int i=0;i<4;i++)
                {
                    albedoArray.SetPixels32(new[]{new Color32((byte)(80+i*32),180,210,255)},i,0);
                    globalArray.SetPixels32(new[]{new Color32((byte)(48+i*48),128,200,96)},i,0);
                }
                albedoArray.Apply(false,false);globalArray.Apply(false,false);
                T(b,"_NNPoiRGBANormalArray",normalArray);
                foreach(var m in new[]{a,b})
                {
                    T(m,"_NNPoiRGBAAlbedoArray",albedoArray);T(m,"_NNGlobalMaskArray",globalArray);
                    F(m,"_NNGlobalMaskEnabled",0);F(m,"_NNPoiChromatize",0);F(m,"_NNPoiHueEnabled",0);
                    F(m,"_NNPoiRGBAEnabled",1);F(m,"_NNPoiRGBATextureEnabled",0);
                    F(m,"_NNPoiRGBAEmissionEnabled",0);F(m,"_NNPoiRGBANormalEnabled",1);F(m,"_NNPoiRGBAPBREnabled",0);
                    F(m,"_AsUnlit",0);F(m,"_UseShadow",1);F(m,"_UseReflection",1);F(m,"_Smoothness",.7f);
                    F(m,"_ShadowNormalStrength",1);
                    for(int i=0;i<4;i++)
                    {
                        string p="_NNPoiRGBA"+channels[i];
                        T(m,p+"NormalMap",normals[i]);C(m,p+"Color",new Color(1,1,1,0));
                        F(m,p+"TextureWeight",0);
                    }
                }
                void Configure(int active,float strength)
                {
                    foreach(var m in new[]{a,b})
                    {
                        F(m,"_NNPoiRGBAEnabled",1);F(m,"_NNPoiRGBANormalEnabled",1);T(m,"_NNPoiRGBAMask",mask);
                        for(int i=0;i<4;i++)F(m,"_NNPoiRGBA"+channels[i]+"NormalStrength",active<0 || active==i?strength:0);
                    }
                }
                Configure(0,1);F(a,"_NNPoiRGBANormalEnabled",0);F(b,"_NNPoiRGBANormalEnabled",0);
                var baseline=Render(preview,mesh,a,null);
                float threshold=Mathf.Max(.001f,Difference(baseline,Render(preview,mesh,a,null))*4+.0005f);
                void Check(string label,Color32[] expected,Color32[] actual,bool changed=false)
                {
                    total++;float d=Difference(expected,actual);
                    bool ok=HasGeometry(expected)&&HasGeometry(actual)&&!Pink(expected)&&!Pink(actual)&&(changed?d>threshold:d<=threshold);
                    if(ok){passed++;Debug.Log("NN Normal Array PASS: "+label+" diff="+d);}
                    else Debug.LogError("NN Normal Array FAIL: "+label+" diff="+d+" threshold="+threshold);
                }
                void Parity(string label)=>Check(label,Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                Check("disabled baseline",baseline,Render(preview,mesh,b,null));
                for(int i=0;i<4;i++)
                {
                    foreach(float strength in new[]{.35f,1f,1.6f})
                    {Configure(i,strength);Parity(channels[i]+" strength "+strength);}
                    Configure(i,1);
                    var enabled=Render(preview,mesh,b,null);F(b,"_NNPoiRGBANormalEnabled",0);
                    Check(channels[i]+" normal effect observed",enabled,Render(preview,mesh,b,null),true);
                    Configure(i,0);Parity(channels[i]+" zero strength");
                    Configure(i,1);T(a,"_NNPoiRGBAMask",zero);T(b,"_NNPoiRGBAMask",zero);Parity(channels[i]+" zero mask");
                }
                Configure(-1,.85f);Parity("all four normals blended");
                foreach(var m in new[]{a,b})
                {
                    F(m,"_UseBumpMap",1);T(m,"_BumpMap",normals[2]);F(m,"_BumpScale",.7f);
                    F(m,"_UseBump2ndMap",1);T(m,"_Bump2ndMap",normals[1]);F(m,"_Bump2ndScale",.5f);
                }
                Parity("standard normal maps plus RGBA normals");
                foreach(var m in new[]{a,b})
                {
                    F(m,"_NNGlobalMaskEnabled",1);F(m,"_NNPoiChromatize",2);
                    F(m,"_NNGlobalMaskChromaChannel",13);F(m,"_NNGlobalMaskChromaBlend",0);
                    F(m,"_NNPoiRGBATextureEnabled",1);
                    for(int i=0;i<4;i++){string p="_NNPoiRGBA"+channels[i];F(m,p+"TextureWeight",.5f);C(m,p+"Color",new Color(.7f,.6f,.9f,.5f));}
                }
                Parity("all three arrays together");
                total++;string errors=Messages(original)+Messages(packed)+Messages(provider);
                if(errors.Length==0){passed++;Debug.Log("NN Normal Array PASS: shader diagnostics");}
                else Debug.LogError("NN Normal Array FAIL: shader diagnostics "+errors);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(preview!=null)preview.Cleanup();
                foreach(var o in new UnityEngine.Object[]{mesh,a,b,pattern,mask,zero,normalArray,albedoArray,globalArray})
                    if(o)DestroyImmediate(o);
                foreach(var t in normals)if(t)DestroyImmediate(t);
                Debug.Log("NN RGBA Normal Array self-test: "+passed+" / 29 PASS (executed "+total+"; imported normal formats and VRChat build pending)");
            }
        }
        // Use the real imported normal encoding in both paths; temporary materials only.
        internal static void CompareImportedNormalArray(Material source,Material generated,out bool parity,out bool effect,out string detail)
        {
            parity=false;effect=false;detail="";
            PreviewRenderUtility preview=null;Mesh mesh=null;Texture2D pattern=null;Material a=null,b=null;
            try
            {
                preview=new PreviewRenderUtility();mesh=Sphere();pattern=MakeTexture(0);
                a=new Material(source);b=new Material(generated);
                foreach(var m in new[]{a,b})
                {
                    SetupBase(m,pattern);
                    T(m,"_NNPoiRGBAMask",Texture2D.whiteTexture);
                    F(m,"_NNGlobalMaskEnabled",0);F(m,"_NNPoiChromatize",0);F(m,"_NNPoiHueEnabled",0);
                    F(m,"_NNPoiRGBAEnabled",1);F(m,"_NNPoiRGBANormalEnabled",1);
                    F(m,"_NNPoiRGBATextureEnabled",0);F(m,"_NNPoiRGBAEmissionEnabled",0);F(m,"_NNPoiRGBAPBREnabled",0);
                    F(m,"_AsUnlit",0);F(m,"_UseShadow",1);F(m,"_UseReflection",1);F(m,"_Smoothness",.7f);F(m,"_ShadowNormalStrength",1);
                    foreach(char c in "RGBA")C(m,"_NNPoiRGBA"+c+"Color",new Color(1,1,1,0));
                }
                var x=Render(preview,mesh,a,null);
                float threshold=Mathf.Max(.001f,Difference(x,Render(preview,mesh,a,null))*4+.0005f);
                var y=Render(preview,mesh,b,null);
                F(b,"_NNPoiRGBANormalEnabled",0);
                var z=Render(preview,mesh,b,null);
                float delta=Difference(x,y),changed=Difference(y,z);
                parity=HasGeometry(x)&&HasGeometry(y)&&!Pink(x)&&!Pink(y)&&delta<=threshold;
                effect=HasGeometry(y)&&HasGeometry(z)&&!Pink(y)&&!Pink(z)&&changed>threshold;
                detail="diff="+delta+" normalEffect="+changed+" threshold="+threshold;
            }
            finally
            {
                if(preview!=null)preview.Cleanup();
                foreach(var o in new UnityEngine.Object[]{mesh,pattern,a,b})if(o)DestroyImmediate(o);
            }
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/Optimizer 描画・安全性検証")]
        static void RunOptimizerPilot()
        {
            int passed=0,total=0;
            PreviewRenderUtility preview=null;Mesh mesh=null;Texture2D pattern=null,normal=null;Material a=null,b=null;
            AnimationClip clip=null,swap=null,unrelated=null;
            void Check(string label,bool ok)
            {
                total++;if(ok){passed++;Debug.Log("NN Optimizer PASS: "+label);}
                else Debug.LogError("NN Optimizer FAIL: "+label);
            }
            try
            {
                var original=Shader.Find("NN/NNToon Shader");
                var stripped=Shader.Find(global::NekoNeko.NNToon.NNOptimizerPlanner.StaticShader);
                var provider=Shader.Find("Hidden/NNToon_ltspass_opaque_opt_no_rgba_normal");
                if(!original||!stripped||!provider||!original.isSupported||!stripped.isSupported||!provider.isSupported)
                    throw new InvalidOperationException("最適化シェーダー非対応");
                preview=new PreviewRenderUtility();mesh=Sphere();pattern=MakeTexture(0);
                normal=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                normal.SetPixels(Enumerable.Repeat(new Color(.8f,.65f,1,1),16).ToArray());normal.Apply();
                a=new Material(original);SetupBase(a,pattern);
                F(a,"_NNPoiRGBAEnabled",1);F(a,"_NNPoiRGBANormalEnabled",0);
                F(a,"_NNPoiRGBATextureEnabled",0);F(a,"_UseShadow",1);F(a,"_AsUnlit",0);
                F(a,"_UseReflection",1);F(a,"_Smoothness",.7f);
                T(a,"_NNPoiRGBAMask",Texture2D.whiteTexture);
                foreach(char c in "RGBA")
                {
                    string p="_NNPoiRGBA"+c;T(a,p+"NormalMap",normal);F(a,p+"NormalStrength",.8f);
                    C(a,p+"Color",new Color(.5f,.7f,.8f,0));
                }
                Check("disabled normal eligible",global::NekoNeko.NNToon.NNOptimizerPlanner.StaticStateError(a)==null);
                b=global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.CopyTyped(a,stripped);
                Check("source shader and stored normal properties retained",a.shader==original && b.shader==stripped &&
                    b.GetTexture("_NNPoiRGBARNormalMap")==normal && b.GetFloat("_NNPoiRGBARNormalStrength")==a.GetFloat("_NNPoiRGBARNormalStrength"));
                var x=Render(preview,mesh,a,null);
                float threshold=Mathf.Max(.001f,Difference(x,Render(preview,mesh,a,null))*4+.0005f);
                void Compare(string label,Color32[] expected,Color32[] actual,bool different=false)
                {
                    float d=Difference(expected,actual);
                    Check(label+" diff="+d,HasGeometry(expected)&&HasGeometry(actual)&&!Pink(expected)&&!Pink(actual)&&(different?d>threshold:d<=threshold));
                }
                Compare("normal disabled parity",x,Render(preview,mesh,b,null));
                F(a,"_NNPoiRGBANormalEnabled",1);
                Check("enabled normal rejected",global::NekoNeko.NNToon.NNOptimizerPlanner.StaticStateError(a)!=null);
                Compare("original normal effect observed",x,Render(preview,mesh,a,null),true);
                F(b,"_NNPoiRGBANormalEnabled",1);
                Compare("stripped normal cannot be re-enabled",x,Render(preview,mesh,b,null));
                F(a,"_NNPoiRGBANormalEnabled",0);F(b,"_NNPoiRGBANormalEnabled",0);
                foreach(var m in new[]{a,b})
                {
                    F(m,"_UseBumpMap",1);T(m,"_BumpMap",normal);F(m,"_BumpScale",.6f);
                    F(m,"_NNPoiRGBAEnabled",1);C(m,"_NNPoiRGBARColor",new Color(.8f,.5f,.6f,.5f));
                    F(m,"_NNPoiRGBARBlend",2);
                }
                Compare("standard normal and RGBA color retained",Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                clip=new AnimationClip{name="RelevantFloat"};
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._NNPoiRGBANormalEnabled"),AnimationCurve.Constant(0,1,1));
                Check("animated normal enable blocks",!global::NekoNeko.NNToon.NNOptimizerPlanner.CanStrip(a,new[]{clip}));
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._NNPoiRGBANormalEnabled"),null);
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._NNPoiRGBARNormalStrength"),AnimationCurve.Constant(0,1,1));
                Check("animated normal strength blocks",!global::NekoNeko.NNToon.NNOptimizerPlanner.CanStrip(a,new[]{clip}));
                swap=new AnimationClip{name="MaterialSwap"};
                AnimationUtility.SetObjectReferenceCurve(swap,EditorCurveBinding.PPtrCurve("Body",typeof(MeshRenderer),"m_Materials.Array.data[0]"),new[]{new ObjectReferenceKeyframe{time=0,value=a}});
                Check("material swap blocks",!global::NekoNeko.NNToon.NNOptimizerPlanner.CanStrip(a,new[]{swap}));
                unrelated=new AnimationClip{name="Unrelated"};
                AnimationUtility.SetEditorCurve(unrelated,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._Color.r"),AnimationCurve.Constant(0,1,1));
                Check("unrelated curve allowed",global::NekoNeko.NNToon.NNOptimizerPlanner.CanStrip(a,new[]{unrelated}));
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._NNPoiRGBAEnabled"),AnimationCurve.Constant(0,1,1));
                Check("master RGBA animation blocks",!global::NekoNeko.NNToon.NNOptimizerPlanner.CanStrip(a,new[]{clip}));
                AnimationUtility.SetObjectReferenceCurve(unrelated,EditorCurveBinding.PPtrCurve("Body",typeof(MeshRenderer),"material._NNPoiRGBARAlbedoTex"),new[]{new ObjectReferenceKeyframe{time=0,value=pattern}});
                Check("packed texture animation detected",global::NekoNeko.NNToon.NNOptimizerPlanner.ClipRisks(a,new[]{unrelated},true).Count>0);
                Check("unpacked albedo animation does not block normal-only exclusion",global::NekoNeko.NNToon.NNOptimizerPlanner.CanStrip(a,new[]{unrelated}));
                Check("shader diagnostics",Messages(original).Length+Messages(stripped).Length+Messages(provider).Length==0);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(preview!=null)preview.Cleanup();
                foreach(var o in new UnityEngine.Object[]{mesh,pattern,normal,a,b,clip,swap,unrelated})if(o)DestroyImmediate(o);
                Debug.Log("NN Optimizer self-test: "+passed+" / 15 PASS (executed "+total+"; GPU reflection and VRChat build pending)");
            }
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/Optimizer 統合検証")]
        static void RunCombinedOptimizer()
        {
            int passed=0,total=0;
            PreviewRenderUtility preview=null;Mesh mesh=null;Texture2D pattern=null,normal=null;
            Material source=null,a=null,b=null;Texture2DArray masks=null,albedo=null;
            AnimationClip clip=null;
            const int expected=15;
            void Check(string label,bool ok)
            {
                total++;if(ok){passed++;Debug.Log("NN Combined Opt PASS: "+label);}
                else Debug.LogError("NN Combined Opt FAIL: "+label);
            }
            try
            {
                var original=Shader.Find("NN/NNToon Shader");
                var reference=Shader.Find("Hidden/NNToonRGBAAlbedoArrayPilot");
                var optimized=Shader.Find(global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.PackedStripShader);
                var provider=Shader.Find("Hidden/NNToon_ltspass_opaque_opt_packed");
                if(!original||!reference||!optimized||!provider||!original.isSupported||!reference.isSupported||!optimized.isSupported||!provider.isSupported)
                    throw new InvalidOperationException("統合Optimizerシェーダー非対応");
                if(!SystemInfo.supports2DArrayTextures)throw new InvalidOperationException("Texture2DArray非対応");
                preview=new PreviewRenderUtility();mesh=Sphere();pattern=MakeTexture(0);
                normal=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                normal.SetPixels(Enumerable.Repeat(new Color(.8f,.65f,1,1),16).ToArray());normal.Apply();
                source=new Material(original);SetupBase(source,pattern);
                F(source,"_NNPoiRGBAEnabled",1);F(source,"_NNPoiRGBANormalEnabled",0);
                F(source,"_NNPoiRGBATextureEnabled",1);F(source,"_NNPoiRGBAEmissionEnabled",0);F(source,"_NNPoiRGBAPBREnabled",0);
                F(source,"_UseShadow",1);F(source,"_AsUnlit",0);F(source,"_UseReflection",1);F(source,"_Smoothness",.7f);
                T(source,"_NNPoiRGBAMask",Texture2D.whiteTexture);
                for(int i=0;i<4;i++)
                {
                    string p="_NNPoiRGBA"+"RGBA"[i];
                    T(source,p+"AlbedoTex",normal);T(source,p+"NormalMap",normal);
                    F(source,p+"TextureWeight",.6f);F(source,p+"NormalStrength",.8f);
                    C(source,p+"Color",new Color(.35f+i*.12f,.6f,.8f,.5f));
                    F(source,p+"Blend",0);
                    source.SetTextureScale(p+"AlbedoTex",new Vector2(1+i*.2f,1+i*.1f));
                    T(source,"_NNGlobalMask"+i,normal);
                }
                Check("eligible combined mode",global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.Validate(source,true,false,true)==null);
                Check("normal packing and stripping mutually exclusive",global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.Validate(source,true,true,true)!=null);
                Check("stripping requires albedo array",global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.Validate(source,false,false,true)!=null);
                masks=global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.BuildArray(source);
                albedo=global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.BuildAlbedoArray(source);
                a=global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.BuildMaterial(source,masks,albedo);
                b=global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.BuildMaterial(source,masks,albedo,null,true);
                Check("two arrays bound; source and normal values retained",source.shader==original && b.shader==optimized &&
                    b.GetTexture("_NNGlobalMaskArray")==masks && b.GetTexture("_NNPoiRGBAAlbedoArray")==albedo &&
                    b.GetTexture("_NNPoiRGBARNormalMap")==normal && b.GetFloat("_NNPoiRGBARNormalStrength")==source.GetFloat("_NNPoiRGBARNormalStrength"));
                var x=Render(preview,mesh,a,null);
                float threshold=Mathf.Max(.001f,Difference(x,Render(preview,mesh,a,null))*4+.0005f);
                void Compare(string label,Color32[] e,Color32[] v,bool different=false)
                {
                    float d=Difference(e,v);
                    Check(label+" diff="+d,HasGeometry(e)&&HasGeometry(v)&&!Pink(e)&&!Pink(v)&&(different?d>threshold:d<=threshold));
                }
                Compare("packed color reference parity",x,Render(preview,mesh,b,null));
                F(b,"_NNPoiRGBATextureEnabled",0);
                Compare("packed color effect observed",x,Render(preview,mesh,b,null),true);
                F(b,"_NNPoiRGBATextureEnabled",1);
                foreach(var m in new[]{a,b})
                {
                    F(m,"_NNGlobalMaskEnabled",1);F(m,"_NNPoiChromatize",2);F(m,"_NNPoiHueEnabled",1);
                    F(m,"_NNPoiHueMode",1);F(m,"_NNPoiHue",.35f);F(m,"_NNPoiHueSpeed",0);
                    F(m,"_NNGlobalMaskChromaChannel",13);F(m,"_NNGlobalMaskHueChannel",16);
                    F(m,"_NNGlobalMaskChromaBlend",0);F(m,"_NNGlobalMaskHueBlend",0);
                }
                Compare("fourth Global Mask layer parity",Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                foreach(var m in new[]{a,b}){F(m,"_UseBumpMap",1);T(m,"_BumpMap",normal);F(m,"_BumpScale",.65f);}
                var before=Render(preview,mesh,a,null);
                Compare("standard normal retained",before,Render(preview,mesh,b,null));
                F(a,"_NNPoiRGBANormalEnabled",1);F(b,"_NNPoiRGBANormalEnabled",1);
                Compare("reference normal effect observed",before,Render(preview,mesh,a,null),true);
                Compare("stripped normal cannot be re-enabled",before,Render(preview,mesh,b,null));
                F(source,"_NNPoiRGBANormalEnabled",1);
                Check("active normal cannot be stripped",global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.Validate(source,true,false,true)!=null);
                F(source,"_NNPoiRGBANormalEnabled",0);
                clip=new AnimationClip{name="CombinedFixture"};
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._NNPoiRGBANormalEnabled"),AnimationCurve.Constant(0,1,1));
                Check("animated normal detected",global::NekoNeko.NNToon.NNOptimizerPlanner.ClipRisks(source,new[]{clip},true).Count>0);
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._NNPoiRGBANormalEnabled"),null);
                AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve("Body",typeof(MeshRenderer),"material._NNGlobalMask3"),new[]{new ObjectReferenceKeyframe{time=0,value=normal}});
                Check("packed mask swap detected",global::NekoNeko.NNToon.NNOptimizerPlanner.ClipRisks(source,new[]{clip},true).Count>0);
                AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve("Body",typeof(MeshRenderer),"material._NNGlobalMask3"),null);
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._Color.r"),AnimationCurve.Constant(0,1,1));
                Check("unrelated curve allowed",global::NekoNeko.NNToon.NNOptimizerPlanner.ClipRisks(source,new[]{clip},true).Count==0);
                Check("shader diagnostics",Messages(original).Length+Messages(reference).Length+Messages(optimized).Length+Messages(provider).Length==0);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(preview!=null)preview.Cleanup();
                foreach(var o in new UnityEngine.Object[]{source,a,b,mesh,pattern,normal,masks,albedo,clip})if(o)DestroyImmediate(o);
                Debug.Log("NN Combined Optimizer self-test: "+passed+" / "+expected+" PASS (executed "+total+"; GPU reflection and VRChat build pending)");
            }
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/Optimizer 5機能除外検証")]
        static void RunUnusedProfile()
        {
            int passed=0,total=0;
            PreviewRenderUtility preview=null;Mesh mesh=null;Texture2D pattern=null,normal=null;
            Material a=null,b=null;AnimationClip clip=null;
            const int expected=19;
            void Check(string label,bool ok)
            {
                total++;if(ok){passed++;Debug.Log("NN Unused Profile PASS: "+label);}
                else Debug.LogError("NN Unused Profile FAIL: "+label);
            }
            try
            {
                var original=Shader.Find("NN/NNToon Shader");
                var optimized=Shader.Find(global::NekoNeko.NNToon.NNOptimizerPlanner.UnusedShader);
                var provider=Shader.Find("Hidden/NNToon_ltspass_opaque_opt_unused");
                if(!original||!optimized||!provider||!original.isSupported||!optimized.isSupported||!provider.isSupported)
                    throw new InvalidOperationException("5機能除外シェーダー非対応");
                preview=new PreviewRenderUtility();mesh=Sphere();pattern=MakeTexture(0);
                normal=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                normal.SetPixels(Enumerable.Repeat(new Color(.8f,.65f,1,1),16).ToArray());normal.Apply();
                a=new Material(original);SetupBase(a,pattern);
                string[] switches={"_NNPoiRGBANormalEnabled","_NNPoiRGBATextureEnabled","_NNPoiRGBAEmissionEnabled","_NNPoiRGBAPBREnabled","_NNGlobalMaskEnabled"};
                foreach(string p in switches)F(a,p,0);
                F(a,"_NNPoiRGBAEnabled",1);F(a,"_UseShadow",1);F(a,"_AsUnlit",0);
                F(a,"_UseReflection",1);F(a,"_Smoothness",.7f);
                F(a,"_UseBumpMap",1);T(a,"_BumpMap",normal);F(a,"_BumpScale",.65f);
                T(a,"_NNPoiRGBAMask",Texture2D.whiteTexture);
                F(a,"_NNPoiChromatize",2);F(a,"_NNPoiHueEnabled",1);F(a,"_NNPoiHueMode",1);F(a,"_NNPoiHue",.35f);F(a,"_NNPoiHueSpeed",0);
                F(a,"_NNGlobalMaskChromaChannel",1);F(a,"_NNGlobalMaskHueChannel",2);
                for(int i=0;i<4;i++)
                {
                    string p="_NNPoiRGBA"+"RGBA"[i];
                    T(a,p+"AlbedoTex",normal);T(a,p+"NormalMap",normal);T(a,"_NNGlobalMask"+i,normal);
                    C(a,p+"Color",new Color(.35f+i*.12f,.6f,.8f,.5f));F(a,p+"Blend",0);
                    F(a,p+"TextureWeight",.6f);F(a,p+"NormalStrength",.8f);
                    C(a,p+"EmissionColor",new Color(.5f,.4f,.6f,1));F(a,p+"EmissionStrength",.8f);
                    F(a,p+"Metallic",.8f);F(a,p+"MetallicWeight",.8f);F(a,p+"Smoothness",.2f);F(a,p+"SmoothnessWeight",.8f);
                }
                Check("all five explicitly off",global::NekoNeko.NNToon.NNOptimizerPlanner.StaticStateError(a,true)==null);
                b=global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.CopyTyped(a,optimized);
                Check("source properties and original shader retained",a.shader==original && b.shader==optimized &&
                    b.GetTexture("_NNPoiRGBARAlbedoTex")==normal && b.GetTexture("_NNPoiRGBARNormalMap")==normal &&
                    b.GetTexture("_NNGlobalMask0")==normal && b.GetFloat("_NNPoiRGBAREmissionStrength")==a.GetFloat("_NNPoiRGBAREmissionStrength"));
                var x=Render(preview,mesh,a,null);
                float threshold=Mathf.Max(.001f,Difference(x,Render(preview,mesh,a,null))*4+.0005f);
                void Compare(string label,Color32[] e,Color32[] v,bool changed=false)
                {
                    float d=Difference(e,v);
                    Check(label+" diff="+d,HasGeometry(e)&&HasGeometry(v)&&!Pink(e)&&!Pink(v)&&(changed?d>threshold:d<=threshold));
                }
                Compare("five disabled with native normal, RGBA tint, hue and chroma",x,Render(preview,mesh,b,null));
                foreach(string p in switches)
                {
                    F(a,p,1);
                    Check(p+" active rejected",global::NekoNeko.NNToon.NNOptimizerPlanner.StaticStateError(a,true)!=null);
                    F(a,p,0);F(b,p,1);
                    Compare(p+" compile-time exclusion",x,Render(preview,mesh,b,null));
                    F(b,p,0);
                }
                F(a,"_NNPoiRGBAEnabled",0);F(b,"_NNPoiRGBAEnabled",0);
                Compare("RGBA tint remains functional",x,Render(preview,mesh,b,null),true);
                Compare("master disabled parity",Render(preview,mesh,a,null),Render(preview,mesh,b,null));
                clip=new AnimationClip{name="NN Profile Fixture"};
                foreach(string p in new[]{"_NNPoiRGBAEmissionEnabled","_NNPoiRGBARMetallicWeight","_NNGlobalMaskHueChannel"})
                {
                    var binding=EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material."+p);
                    AnimationUtility.SetEditorCurve(clip,binding,AnimationCurve.Constant(0,1,1));
                    Check(p+" animation blocks",!global::NekoNeko.NNToon.NNOptimizerPlanner.CanStrip(a,new[]{clip},true));
                    AnimationUtility.SetEditorCurve(clip,binding,null);
                }
                Check("shader diagnostics",Messages(original).Length+Messages(optimized).Length+Messages(provider).Length==0);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(preview!=null)preview.Cleanup();
                foreach(var o in new UnityEngine.Object[]{a,b,mesh,pattern,normal,clip})if(o)DestroyImmediate(o);
                Debug.Log("NN Unused Profile self-test: "+passed+" / "+expected+" PASS (executed "+total+"; GPU reflection, Meta rendering and VRChat pending)");
            }
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/Detail Map 描画検証")]
        static void RunDetailPilot()
        {
            int passed=0,total=0;
            const int expected=15;
            PreviewRenderUtility preview=null;Mesh mesh=null;Material a=null,b=null;
            Texture2D pattern=null,detail=null,normal=null,red=null,green=null,both=null,zero=null;
            void Check(string label,bool ok)
            {
                total++;if(ok){passed++;Debug.Log("NN Detail PASS: "+label);}
                else Debug.LogError("NN Detail FAIL: "+label);
            }
            Texture2D Solid(Color c)
            {
                var t=new Texture2D(1,1,TextureFormat.RGBA32,false,true);
                t.SetPixel(0,0,c);t.Apply(false,false);return t;
            }
            try
            {
                var original=Shader.Find("Hidden/NNToonOptimizerUnusedProfile");
                var pilot=Shader.Find("Hidden/NNToonDetailPilot");
                var provider=Shader.Find("Hidden/NNToon_ltspass_opaque_detail");
                if(!original||!pilot||!provider||!original.isSupported||!pilot.isSupported||!provider.isSupported)
                    throw new InvalidOperationException("Detail Map試験シェーダー非対応");
                preview=new PreviewRenderUtility();mesh=Sphere();pattern=MakeTexture(0);detail=MakeTexture(1);
                normal=Solid(new Color(.8f,.65f,1,1));red=Solid(Color.red);green=Solid(Color.green);
                both=Solid(new Color(1,1,0,1));zero=Solid(Color.black);
                a=new Material(original);SetupBase(a,pattern);
                F(a,"_AsUnlit",0);F(a,"_UseShadow",1);F(a,"_UseReflection",1);F(a,"_Smoothness",.7f);
                F(a,"_UseBumpMap",1);T(a,"_BumpMap",normal);F(a,"_BumpScale",.25f);
                b=global::NekoNeko.NNToon.NNGlobalMaskArrayBuilder.CopyTyped(a,pilot);
                T(b,"_NNDetailTex",detail);T(b,"_NNDetailNormalMap",normal);T(b,"_NNDetailMask",both);
                C(b,"_NNDetailTint",new Color(.7f,.8f,.9f,1));
                F(b,"_NNDetailIntensity",.75f);F(b,"_NNDetailNormalScale",.8f);
                F(b,"_NNDetailBrightness",1);
                var baseline=Render(preview,mesh,a,null);
                float threshold=Mathf.Max(.001f,Difference(baseline,Render(preview,mesh,a,null))*4+.0005f);
                void Compare(string label,Color32[] x,Color32[] y,bool changed=false)
                {
                    float d=Difference(x,y);
                    Check(label+" diff="+d,HasGeometry(x)&&HasGeometry(y)&&!Pink(x)&&!Pink(y)&&(changed?d>threshold:d<=threshold));
                }
                Color32[] Draw()=>Render(preview,mesh,b,null);
                Check("default off",b.GetFloat("_NNDetailEnabled")==0);
                Compare("disabled parity",baseline,Draw());
                F(b,"_NNDetailEnabled",1);T(b,"_NNDetailMask",zero);
                Compare("zero mask parity",baseline,Draw());
                T(b,"_NNDetailMask",red);var color=Draw();
                Compare("R color effect",baseline,color,true);
                F(b,"_NNDetailNormalScale",0);Compare("R independent of normal strength",color,Draw());
                F(b,"_NNDetailIntensity",0);Compare("zero color strength parity",baseline,Draw());
                F(b,"_NNDetailIntensity",.75f);F(b,"_NNDetailNormalScale",.8f);
                T(b,"_NNDetailMask",green);var norm=Draw();
                Compare("G normal effect",baseline,norm,true);
                F(b,"_NNDetailIntensity",0);Compare("G independent of color strength",norm,Draw());
                F(b,"_NNDetailNormalScale",0);Compare("zero normal strength parity",baseline,Draw());
                F(b,"_NNDetailIntensity",.75f);F(b,"_NNDetailNormalScale",.8f);
                T(b,"_NNDetailMask",both);var combined=Draw();
                Compare("both channels differ from color only",color,combined,true);
                Compare("both channels differ from normal only",norm,combined,true);
                F(b,"_NNDetailBrightness",.3f);Compare("brightness effect",combined,Draw(),true);
                F(b,"_NNDetailBrightness",1);
                b.SetTextureScale("_NNDetailTex",new Vector2(3,2));b.SetTextureOffset("_NNDetailTex",new Vector2(.13f,.21f));
                Compare("independent color ST effect",combined,Draw(),true);
                F(b,"_NNDetailEnabled",0);Compare("disabled after edits",baseline,Draw());
                Check("shader diagnostics",Messages(original).Length+Messages(pilot).Length+Messages(provider).Length==0);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(preview!=null)preview.Cleanup();
                foreach(var o in new UnityEngine.Object[]{a,b,mesh,pattern,detail,normal,red,green,both,zero})if(o)DestroyImmediate(o);
                Debug.Log("NN Detail Map self-test: "+passed+" / "+expected+" PASS (executed "+total+"; Poiyomi pixel parity, Meta rendering and VRChat pending)");
            }
        }
        void Run()
        {
            report=new Report{unity=Application.unityVersion,graphics=SystemInfo.graphicsDeviceType.ToString(),timestamp=DateTime.Now.ToString("o"),validatorVersion=UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().FirstOrDefault(p=>p.name=="jp.nekoneko.nntoon")?.version??"unknown",lilToonVersion=UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().FirstOrDefault(p=>p.name=="jp.lilxyzw.liltoon")?.version??"未導入",fullSweep=fullSweep,allVariants=allVariants};
            output=Path.GetFullPath(Path.Combine("Library","NNToonValidation",DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")));
            Directory.CreateDirectory(output);
            PreviewRenderUtility preview=null;Mesh mesh=null;Texture2D[] masks=null;Texture2D normal=null,pattern=null;
            bool cancel=false;
            try
            {
                var shaders=AssetDatabase.FindAssets("t:Shader",new[]{Root}).Select(AssetDatabase.GUIDToAssetPath).Distinct().Select(AssetDatabase.LoadAssetAtPath<Shader>).Where(s=>s).Distinct().OrderBy(s=>s.name).ToArray();
                report.shaderCount=shaders.Length;
                if(shaders.Length==0) throw new Exception("パッケージ内シェーダーが見つかりません");
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) throw new Exception("GPUなし。Unityを通常起動して実行してください");
                preview=new PreviewRenderUtility();mesh=Sphere();masks=Enumerable.Range(0,4).Select(ChannelMask).ToArray();normal=MakeTexture(2);pattern=MakeTexture(0);
                foreach(var s in shaders)
                {
                    if(EditorUtility.DisplayCancelableProgressBar("NN 自動機能検証",s.name,Array.IndexOf(shaders,s)/(float)shaders.Length)){cancel=true;break;}
                    string err=Messages(s);
                    Add(report,s,"コンパイル診断",err.Length>0?"エラー":s.isSupported?"検査OK":"要確認",err.Length>0?err:s.isSupported?"現在取得できるコンパイル診断にエラーなし（全バリアント保証ではない）":"現在のGPU/環境では未対応");
                    if(!s.isSupported||Internal(s)||(s.name=="Hidden/NNToonGlobalMaskArrayPilot"||s.name=="Hidden/NNToonRGBAAlbedoArrayPilot"||s.name=="Hidden/NNToonRGBANormalArrayPilot"||s.name=="Hidden/NNToonOptimizerNoRGBANormal"||s.name=="Hidden/NNToonOptimizerPackedNoRGBANormal"||s.name=="Hidden/NNToonOptimizerUnusedProfile"||s.name=="Hidden/NNToonDetailPilot")||(!allVariants&&s.name!="NN/NNToon Shader"&&s.name!="Hidden/NNToonTransparent"&&s.name!="Hidden/NNToonCutout"&&s.name!="Hidden/NNToonOutline"))
                    {
                        string reason=s.name=="Hidden/NNToonDetailPilot"?"Detail Map専用：Detail Map 描画検証を実行":s.name=="Hidden/NNToonOptimizerUnusedProfile"?"Optimizer専用：Optimizer 5機能除外検証を実行":s.name=="Hidden/NNToonOptimizerPackedNoRGBANormal"?"Optimizer専用：Optimizer 統合検証を実行":s.name=="Hidden/NNToonOptimizerNoRGBANormal"?"Optimizer専用：Optimizer 描画・安全性検証を実行":s.name=="Hidden/NNToonRGBANormalArrayPilot"?"配列専用：RGBA ノーマル配列描画検証を実行":s.name=="Hidden/NNToonRGBAAlbedoArrayPilot"?"配列専用：RGBA カラー配列描画検証を実行":s.name=="Hidden/NNToonGlobalMaskArrayPilot"?"配列専用：Global Mask 配列描画検証を実行":s.name.Contains("baker")?"Baker専用処理：通常プレビュー対象外。NN追加機能の焼き込みは未検証":s.name.Contains("ltspass")?"UsePass等の内部パス：公開シェーダー経由で描画検査":"旧互換・GPU非対応、または選択範囲外";
                        Add(report,s,"描画検証","対象外",reason);continue;
                    }
                    Material baseline=new Material(s){hideFlags=HideFlags.HideAndDontSave};
                    try
                    {
                        SetupBase(baseline,pattern);
                        var basePixels=Render(preview,mesh,baseline,null);var repeat=Render(preview,mesh,baseline,null);
                        float noise=Difference(basePixels,repeat),threshold=Mathf.Max(.001f,noise*4+.0005f);
                        bool fake=s.name.Contains("FakeShadow");
                        var fakeBackdrop=fake?Render(preview,mesh,baseline,null,backgroundOnly:true):null;
                        bool usable=HasGeometry(basePixels)&&!Pink(basePixels) && (!fake || Difference(basePixels,fakeBackdrop)>.001f);
                        Add(report,s,"基準描画",Pink(basePixels)?"エラー":usable?"検査OK":"要確認",Pink(basePixels)?"ピンクのエラー描画を検出":usable?"基準画像取得済み":"球体の表示を確認できない（特殊シェーダー等）",noise);
                        Shader stock=compareStock?StockShader(s):null;
                        if(compareStock)
                        {
                            if(!stock||!stock.isSupported) Add(report,s,"純正基準比較","対象外","対応する純正シェーダーが未導入または未対応");
                            else
                            {
                                var sm=new Material(stock);
                                try
                                {
                                    SetupBase(sm,pattern);
                                    var sp=Render(preview,mesh,sm,saveImages?Path.Combine(output,Safe(s.name)+"_stock_base.png"):null);
                                    var np=Render(preview,mesh,baseline,saveImages?Path.Combine(output,Safe(s.name)+"_nn_base.png"):null);
                                    float sd=Difference(sp,np);
                                    bool valid=HasGeometry(sp)&&HasGeometry(np)&&!Pink(sp)&&!Pink(np);
                                    if(fake)valid &= Difference(sp,fakeBackdrop)>.001f && Difference(np,fakeBackdrop)>.001f;
                                    Add(report,s,"純正基準比較",valid&&sd<=threshold?"検査OK":"要確認",valid?"同一入力の基準画像比較（純正版 "+report.lilToonVersion+"）":"基準描画が比較できません",sd);
                                }
                                catch(Exception e){Add(report,s,"純正基準比較","要確認",e.Message);}
                                finally{DestroyImmediate(sm);}
                            }
                        }
                        bool outlineOnly=s.name.Contains("OutlineOnly");
                        var probes=Probes(masks,normal,pattern);
                        if(baseline.HasProperty("_NNGlobalMaskEnabled")) probes=probes.Concat(GlobalMaskProbes(masks));
                        if(outlineOnly) probes=probes.Concat(OutlineProbes(pattern));
                        if(s.name.Contains("Refraction")) probes=probes.Concat(RefractionProbes(masks,s.name.Contains("RefractionBlur")));
                        bool gem=s.name.Contains("Gem");
                        if(gem) probes=probes.Concat(GemProbes());
                        if(s.name.Contains("Lite")) probes=probes.Concat(LiteProbes(pattern));
                        if(fake) probes=probes.Concat(FakeShadowProbes(pattern));
                        foreach(var p in probes)
                        {
                            if(s.name.Contains("FurOnly") && FurOnlyUnsupportedProbe(p.name))
                            {Add(report,s,p.name,"対象外","毛束専用パスには通常表面処理が存在しない（ソース監査）");continue;}
                            if(gem && GemUnsupportedProbe(p.name))
                            {Add(report,s,p.name,"対象外","Gem専用パスでは通常表面機能は使用しない");continue;}
                            if(outlineOnly && !p.name.StartsWith("Outline ") && p.name!="NN Outline Enable" &&
                               (!p.required.Any(k=>k.StartsWith("_NNPoi")) || SurfaceOnlyProbe(p.name)))
                            {Add(report,s,p.name,"対象外","輪郭線専用パスでは通常表面機能は使用しない");continue;}
                            if(!p.required.All(baseline.HasProperty)){Add(report,s,p.name,"対象外","必要プロパティなし");continue;}
                            if(EditorUtility.DisplayCancelableProgressBar("NN 自動機能検証",s.name+" / "+p.name,Array.IndexOf(shaders,s)/(float)shaders.Length)){cancel=true;break;}
                            var a=new Material(baseline);var b=new Material(baseline);
                            try
                            {
                                if(outlineOnly && p.name!="NN Outline Enable" && p.required.Any(k=>k.StartsWith("_NNPoi")))
                                {F(a,"_NNPoiOutlineEnabled",1);F(b,"_NNPoiOutlineEnabled",1);}
                                p.setup?.Invoke(a);p.setup?.Invoke(b);p.off(a);p.on(b);
                                bool refractProbe=p.name.StartsWith("Refraction ") || (gem && (p.name.StartsWith("Gem ") || p.required.Any(k=>k.StartsWith("_NNPoi"))));
                                bool backgroundProbe=refractProbe || fake;
                                bool liteShadow=s.name.Contains("Lite") && (p.name=="_UseShadow" || p.name=="Lite Shadow Texture");
                                bool backlight=p.backlight || liteShadow;
                                bool furSurface=s.name.Contains("Fur") && !s.name.Contains("FurOnly") && FurSurfaceProbe(p.name);
                                if(furSurface){IsolateFurSurface(a);IsolateFurSurface(b);}
                                string prefix=saveImages?Path.Combine(output,Safe(s.name+"_"+p.name)):null;
                                float d=0,refD=0,refImage=0;bool pink=false,valid=false,refValid=true;
                                Material sa=null,sb=null;string refStatus="";
                                bool compare=stock&&stock.isSupported&&!p.required.Any(k=>k.StartsWith("_NNPoi"))&&p.required.All(k=>stock.FindPropertyIndex(k)>=0);
                                try
                                {
                                    if(compare)
                                    {
                                        sa=new Material(stock);sb=new Material(stock);
                                        SetupBase(sa,pattern);SetupBase(sb,pattern);p.setup?.Invoke(sa);p.setup?.Invoke(sb);p.off(sa);p.on(sb);
                                        if(furSurface){IsolateFurSurface(sa);IsolateFurSurface(sb);}
                                    }
                                    foreach(int angle in new[]{0,120,240})
                                    {
                                        int sz=p.name=="Outline Width"?512:p.fine?256:Size;
                                        string pre=prefix==null?null:prefix+"_"+angle;
                                        var x=Render(preview,mesh,a,pre==null?null:pre+"_off.png",angle,backlight,sz,backgroundProbe);
                                        var y=Render(preview,mesh,b,pre==null?null:pre+"_on.png",angle,backlight,sz,backgroundProbe);
                                        bool good=HasGeometry(x)&&HasGeometry(y)&&!Pink(x)&&!Pink(y);
                                        Color32[] backdrop=null;
                                        if(backgroundProbe)
                                        {
                                            backdrop=Render(preview,mesh,a,null,angle,backlight,sz,true,true);
                                            good &= Mathf.Max(Difference(x,backdrop),Difference(y,backdrop))>.001f;
                                        }
                                        pink|=Pink(x)||Pink(y);valid|=good;
                                        if(good)d=Mathf.Max(d,Difference(x,y));
                                        if(compare)
                                        {
                                            var sx=Render(preview,mesh,sa,pre==null?null:pre+"_stock_off.png",angle,backlight,sz,backgroundProbe);
                                            var sy=Render(preview,mesh,sb,pre==null?null:pre+"_stock_on.png",angle,backlight,sz,backgroundProbe);
                                            bool ok=good&&HasGeometry(sx)&&HasGeometry(sy)&&!Pink(sx)&&!Pink(sy);
                                            if(backgroundProbe) ok &= Mathf.Max(Difference(sx,backdrop),Difference(sy,backdrop))>.001f;
                                            refValid&=ok;
                                            if(ok){refD=Mathf.Max(refD,Difference(sx,sy));refImage=Mathf.Max(refImage,Mathf.Max(Difference(x,sx),Difference(y,sy)));}
                                        }
                                    }
                                    if(compare)refStatus=!refValid?"比較不能":refImage<=threshold?"描画一致":d<=threshold&&refD>threshold?"NNのみ変化なし":d<=threshold&&refD<=threshold?"両方変化なし・画像差あり":"純正と画像差あり";
                                    else if(compareStock)refStatus="対応する純正機能なし・未比較";
                                }
                                finally{if(sa)DestroyImmediate(sa);if(sb)DestroyImmediate(sb);}
                                Add(report,s,p.name,pink?"エラー":valid&&d>threshold?"差分あり":"要確認",pink?"ピンク描画を検出":valid&&d>threshold?"3方向のOFF/ONで画素差を検出":"画素差未検出。純正比較・依存条件を参照",d);
                                var row=report.results[report.results.Count-1];
                                if(furSurface)row.detail+=" / Fur土台専用条件（毛束長0・マスク黒）";
                                if(outlineOnly)row.detail+=" / 輪郭線専用条件";
                                if(refractProbe)row.detail+=" / パターン背景・背景のみ画像比較";
                                if(fake)row.detail+=" / ステンシル受け面・受け面のみ画像比較";
                                if(liteShadow)row.detail+=" / 逆光・環境影補正0・不透明影テクスチャ";
                                if(liteShadow && d<=threshold && compare && refValid && refD<=threshold && refImage<=threshold)
                                    row.detail+=" / 純正も画素差なし：検証条件の再確認が必要";
                                row.referenceShader=compare?stock.name:"";row.referenceStatus=refStatus;row.referenceDifference=refD;row.referenceImageDifference=refImage;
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
                                // Isolate storage tests from semantic probes. Child properties often need other features ON.
                                Add(report,s,p,"検査OK","設定値の書き戻し成功（描画は個別機能テストで判定）");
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
                if(preview!=null)preview.Cleanup();if(mesh)DestroyImmediate(mesh);if(masks!=null)foreach(var mask in masks)if(mask)DestroyImmediate(mask);if(normal)DestroyImmediate(normal);if(pattern)DestroyImmediate(pattern);
                File.WriteAllText(Path.Combine(output,"report.json"),JsonUtility.ToJson(report,true));
                string Q(string x)=>"\""+(x??"").Replace("\"","\"\"")+"\"";
                File.WriteAllLines(Path.Combine(output,"report.csv"),new[]{"Shader,Property,Status,PixelDifference,Detail,ReferenceShader,ReferenceStatus,ReferenceDifference,ReferenceImageDifference"}.Concat(report.results.Select(r=>string.Join(",",Q(r.shader),Q(r.property),Q(r.status),r.pixelDifference.ToString(System.Globalization.CultureInfo.InvariantCulture),Q(r.detail),Q(r.referenceShader),Q(r.referenceStatus),r.referenceDifference.ToString(System.Globalization.CultureInfo.InvariantCulture),r.referenceImageDifference.ToString(System.Globalization.CultureInfo.InvariantCulture)))),new System.Text.UTF8Encoding(true));
                Debug.Log("NN 自動機能検証: "+output);Repaint();
            }
        }
    }
}
#endif
