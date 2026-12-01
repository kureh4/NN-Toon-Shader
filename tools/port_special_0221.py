from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='ee0fd56b781599e03bb5e4bc694723e574f7b5d8'
version='0.2.0-alpha.21'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
# FakeShadow is a multiplicative projected tint, not a lit surface.
# Keep its stock blending/stencil and add only color controls.
source=read(pkg/'Shader/lts.shader').split('SubShader',1)[0]
decl=[line.strip() for line in source.splitlines()
      if re.search(r'_NNPoi(?:Hue\w*|RGBA(?:Enabled|Mask|[RGBA](?:Color|Blend)))\s*\(',line)]
added=props('\n'.join(decl));assert len(added)==14,(len(added),added)
p=pkg/'Shader/lts_fakeshadow.shader';s=read(p)
assert not added&props(s)
match=re.search(r'\bProperties\s*\{',s);assert match
put(p,s[:match.end()]+'\n        '+'\n        '.join(decl)+'\n'+s[match.end():])
rel=p.relative_to(root).as_posix();changed=[rel];per_file={rel:added}
inc=pkg/'Shader/Includes'
p=inc/'lil_common_input.hlsl'
uniforms='''    float _NNPoiChromatize;
    float _NNPoiHueEnabled;
    float _NNPoiHueMode;
    float _NNPoiHue;
    float _NNPoiHueSpeed;
    float _NNPoiRGBAEnabled;
'''
for c in 'RGBA':
    uniforms+=f'    float4 _NNPoiRGBA{c}Color;\n    float _NNPoiRGBA{c}Blend;\n'
edit(p,'#elif defined(LIL_FAKESHADOW)\n    float4  _Color;','#elif defined(LIL_FAKESHADOW)\n'+uniforms+'    float4  _Color;')
edit(p,'// Custom properties\n#if !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)','// Custom properties\n#if defined(LIL_FAKESHADOW)\n    TEXTURE2D(_NNPoiRGBAMask);\n#endif\n#if !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)')
p=inc/'lil_pass_forward_fakeshadow.hlsl'
edit(p,'#include "lil_common_appdata.hlsl"','#include "lil_common_appdata.hlsl"\n#include "NNPoiChromatize.hlsl"')
code='''    // Projected shadow tint only; no lighting or additive emission.
    fd.col.rgb = NNPoiChromatizeMain(fd.col.rgb, _NNPoiChromatize);
    fd.col.rgb = NNPoiHueMain(fd.col.rgb, _NNPoiHueEnabled, _NNPoiHue, _NNPoiHueSpeed, _NNPoiHueMode);
    UNITY_BRANCH
    if (_NNPoiRGBAEnabled > 0.5)
    {
        float4 nnShadowMask = LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uv0);
'''
for c in 'RGBA':
    code+=f'        fd.col.rgb = NNPoiRGBAColor(fd.col.rgb, nnShadowMask.{c.lower()}, _NNPoiRGBA{c}Color, _NNPoiRGBA{c}Blend);\n'
code+='    }\n'
edit(p,'    fd.col *= _Color;\n    LIL_HDRP_DEEXPOSURE(fd.col);','    fd.col *= _Color;\n'+code+'    LIL_HDRP_DEEXPOSURE(fd.col);')
# Use the Lite color inspector controls, but omit the emission UI entirely.
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs';s=read(gui)
start=s.index('                        if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiChromatize")))')
end=s.index('                        EditorGUILayout.HelpBox("Lite追加機能',start)
block=s[start:end]
a=block.index('                                if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAEmissionEnabled")))')
b=block.index('                                EditorGUI.indentLevel--;\n                            }\n                            if(nnRGBA',a)
block=block[:a]+block[b:]
a=s.index('            else if(isFakeShadow)')
b=s.index('                        LocalizedPropertyTexture(mainColorRGBAContent, mainTex, mainColor);\n',a)+len('                        LocalizedPropertyTexture(mainColorRGBAContent, mainTex, mainColor);\n')
s=s[:b]+block+'                        EditorGUILayout.HelpBox("FakeShadowの乗算色に適用します。発光・法線・反射は対象外です。", MessageType.Info);\n'+s[b:]
put(gui,s)
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.20"','validatorVersion="0.2.0-alpha.21"')
edit(v,'            if(m.shader.name.Contains("OutlineOnly"))','''            if(m.shader.name.Contains("FakeShadow"))
            {
                V(m,"_FakeShadowVector",new Vector4(1,0,0,.05f));
                F(m,"_StencilRef",51);F(m,"_StencilComp",(int)CompareFunction.Equal);
                F(m,"_Cull",(int)CullMode.Off);
            }
            if(m.shader.name.Contains("OutlineOnly"))''')
edit(v,'            if(mat.shader.name.Contains("Fur") || mat.shader.name.Contains("OutlineOnly")) size=Mathf.Max(size,192);','''            bool fake=mat.shader.name.Contains("FakeShadow");
            if(fake || mat.shader.name.Contains("Fur") || mat.shader.name.Contains("OutlineOnly")) size=Mathf.Max(size,192);''')
edit(v,'                if(refractionBackground)\n                {\n                    var shader=Shader.Find("Unlit/Texture");','''                if(refractionBackground || fake)
                {
                    var shader=Shader.Find(fake?"NN/NNToon Shader":"Unlit/Texture");''')
edit(v,'                    backMat.mainTexture=backTex;\n                    backMesh=new Mesh','''                    backMat.mainTexture=backTex;
                    if(fake)
                    {
                        C(backMat,"_Color",Color.white);F(backMat,"_AsUnlit",1);
                        F(backMat,"_Cull",(int)CullMode.Off);
                        F(backMat,"_StencilRef",51);F(backMat,"_StencilComp",(int)CompareFunction.Always);
                        F(backMat,"_StencilPass",(int)StencilOp.Replace);
                        F(backMat,"_StencilReadMask",255);F(backMat,"_StencilWriteMask",255);
                        F(backMat,"_ZWrite",1);backMat.renderQueue=2000;
                    }
                    backMesh=new Mesh''')
edit(v,'                if(!backgroundOnly) preview.DrawMesh(mesh,Matrix4x4.identity,mat,0);','''                if(!backgroundOnly)
                {
                    if(fake) preview.DrawMesh(backMesh,Matrix4x4.TRS(Vector3.zero,preview.camera.transform.rotation,new Vector3(.68f,.68f,1)),mat,0);
                    else preview.DrawMesh(mesh,Matrix4x4.identity,mat,0);
                }''')
edit(v,'            yield return new Probe{name="Outline Width",required=new[]{"_OutlineWidth"},off=m=>F(m,"_OutlineWidth",.04f),on=m=>F(m,"_OutlineWidth",.18f)};','''            yield return new Probe{name="Outline Width",required=new[]{"_OutlineWidth"},setup=m=>{T(m,"_OutlineWidthMask",Texture2D.whiteTexture);F(m,"_OutlineVertexR2Width",0);F(m,"_OutlineFixWidth",0);},off=m=>F(m,"_OutlineWidth",.04f),on=m=>F(m,"_OutlineWidth",1),fine=true};''')
edit(v,'        static IEnumerable<Probe> LiteProbes(Texture2D pattern)','''        static IEnumerable<Probe> FakeShadowProbes(Texture2D pattern)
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
        static IEnumerable<Probe> LiteProbes(Texture2D pattern)''')
edit(v,'            yield return new Probe{name="Lite Shadow Texture",required=new[]{"_UseShadow","_ShadowColorTex","_Shadow2ndColorTex"},setup=m=>{F(m,"_UseShadow",1);F(m,"_ShadowBorder",.7f);F(m,"_ShadowEnvStrength",0);T(m,"_Shadow2ndColorTex",pattern);},off=m=>T(m,"_ShadowColorTex",Texture2D.whiteTexture),on=m=>T(m,"_ShadowColorTex",pattern)};','''            yield return new Probe{name="Lite Shadow Texture",required=new[]{"_UseShadow","_ShadowColorTex","_Shadow2ndColorTex"},setup=m=>{LiteShadowSetup(m);F(m,"_UseShadow",1);},off=m=>{T(m,"_ShadowColorTex",Texture2D.whiteTexture);T(m,"_Shadow2ndColorTex",Texture2D.whiteTexture);},on=m=>{T(m,"_ShadowColorTex",pattern);T(m,"_Shadow2ndColorTex",pattern);},backlight=true};''')
s=read(v)
a=s.index('                if(m.shader.name.Contains("Lite"))\n                {',s.index('yield return Toggle("_UseShadow"'))
b=s.index('\n                }',a)+len('\n                }')
put(v,s[:a]+'                if(m.shader.name.Contains("Lite")) LiteShadowSetup(m);'+s[b:])
# Give the shadow receiver a real reference image, instead of counting
# the receiver alone as proof of a successful FakeShadow draw.
edit(v,'                        bool usable=HasGeometry(basePixels)&&!Pink(basePixels);','''                        bool fake=s.name.Contains("FakeShadow");
                        var fakeBackdrop=fake?Render(preview,mesh,baseline,null,backgroundOnly:true):null;
                        bool usable=HasGeometry(basePixels)&&!Pink(basePixels) && (!fake || Difference(basePixels,fakeBackdrop)>.001f);''')
edit(v,'                                    bool valid=HasGeometry(sp)&&HasGeometry(np)&&!Pink(sp)&&!Pink(np);','''                                    bool valid=HasGeometry(sp)&&HasGeometry(np)&&!Pink(sp)&&!Pink(np);
                                    if(fake)valid &= Difference(sp,fakeBackdrop)>.001f && Difference(np,fakeBackdrop)>.001f;''')
edit(v,'                        if(s.name.Contains("Lite")) probes=probes.Concat(LiteProbes(pattern));','''                        if(s.name.Contains("Lite")) probes=probes.Concat(LiteProbes(pattern));
                        if(fake) probes=probes.Concat(FakeShadowProbes(pattern));''')
edit(v,'                            if(gem && GemUnsupportedProbe(p.name))','''                            if(s.name.Contains("FurOnly") && FurOnlyUnsupportedProbe(p.name))
                            {Add(report,s,p.name,"対象外","毛束専用パスには通常表面処理が存在しない（ソース監査）");continue;}
                            if(gem && GemUnsupportedProbe(p.name))''')
edit(v,'                                bool refractProbe=p.name.StartsWith("Refraction ") || (gem && (p.name.StartsWith("Gem ") || p.required.Any(k=>k.StartsWith("_NNPoi"))));','''                                bool refractProbe=p.name.StartsWith("Refraction ") || (gem && (p.name.StartsWith("Gem ") || p.required.Any(k=>k.StartsWith("_NNPoi"))));
                                bool backgroundProbe=refractProbe || fake;
                                bool liteShadow=s.name.Contains("Lite") && (p.name=="_UseShadow" || p.name=="Lite Shadow Texture");
                                bool backlight=p.backlight || liteShadow;''')
edit(v,'bool furSurface=s.name.Contains("Fur") && !s.name.Contains("FurOnly") && SurfaceOnlyProbe(p.name);','bool furSurface=s.name.Contains("Fur") && !s.name.Contains("FurOnly") && FurSurfaceProbe(p.name);')
edit(v,'SetupBase(sa,pattern);SetupBase(sb,pattern);p.setup?.Invoke(sa);p.setup?.Invoke(sb);p.off(sa);p.on(sb);','''SetupBase(sa,pattern);SetupBase(sb,pattern);p.setup?.Invoke(sa);p.setup?.Invoke(sb);p.off(sa);p.on(sb);
                                        if(furSurface){IsolateFurSurface(sa);IsolateFurSurface(sb);}''')
edit(v,'int sz=p.fine?256:Size;','int sz=p.name=="Outline Width"?512:p.fine?256:Size;')
s=read(v)
assert s.count('angle,p.backlight,sz,refractProbe')==4
s=s.replace('angle,p.backlight,sz,refractProbe','angle,backlight,sz,backgroundProbe')
s=s.replace('if(refractProbe)\n                                        {','if(backgroundProbe)\n                                        {',1)
s=s.replace('angle,p.backlight,sz,true,true','angle,backlight,sz,true,true')
s=s.replace('if(refractProbe) ok &=','if(backgroundProbe) ok &=')
put(v,s)
edit(v,'                                if(refractProbe)row.detail+=" / パターン背景・背景のみ画像比較";','''                                if(refractProbe)row.detail+=" / パターン背景・背景のみ画像比較";
                                if(fake)row.detail+=" / ステンシル受け面・受け面のみ画像比較";
                                if(liteShadow)row.detail+=" / 逆光・環境影補正0・不透明影テクスチャ";''')
# Internal shader providers and Baker are not normal material render tests.
# Record the explicit audit in the report without claiming baked parity.
edit(v,'                    {Add(report,s,"描画検証","対象外","内部パス・旧互換・GPU非対応、または選択範囲外");continue;}','''                    {
                        string reason=s.name.Contains("baker")?"Baker専用処理：通常プレビュー対象外。NN追加機能の焼き込みは未検証":s.name.Contains("ltspass")?"UsePass等の内部パス：公開シェーダー経由で描画検査":"旧互換・GPU非対応、または選択範囲外";
                        Add(report,s,"描画検証","対象外",reason);continue;
                    }''')
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.20'
m['version']=version;m['url']=m['url'].replace('alpha.20','alpha.21');m['description']='lilToon-first NN shader with FakeShadow tint extensions and focused special-pass validation; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.20"','"0.2.0-alpha.21"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.20</h2>','<h2>0.2.0-alpha.21</h2><p>FakeShadowにOKLab色度・色相、RGBA9色合成を追加。ステンシル受け面付き検証を追加。FurOnlyの非対応通常表面処理を明示、Fur土台・Lite影・Outline幅の検証条件を改善。Bakerは別途焼き込み検証が必要。Unity実機未検証。</p><h2>0.2.0-alpha.20</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_pass_forward_fakeshadow.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==per_file[rel],rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'properties_per_file':{k:len(v) for k,v in per_file.items()},'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['FakeShadow extends projected tint only, native blending and stencil unchanged','FakeShadow receiver requires stencil-capable preview target; actual rendering pending','FurOnly exclusions based on audited dedicated pass; remaining probe improvements require Unity retest','Baker and Meta texture/emission parity not yet verified','Unity shader variants and VRChat build retention not tested']}
put(root/'extension-0221-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.20' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
