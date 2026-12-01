from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='055039514eb23d080f053961b5b2d4928f2e69a0'
version='0.2.0-alpha.20'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
# Lite deliberately supports only color and emission, sharing one extra
# mask read for both. Preserve native TriMask and all stock textures.
source=read(pkg/'Shader/lts.shader').split('SubShader',1)[0]
decl=[line.strip() for line in source.splitlines()
      if re.search(r'_NNPoi(?:Hue\w*|RGBA(?:Enabled|Mask|EmissionEnabled|[RGBA](?:Color|Blend|EmissionColor|EmissionStrength)))\s*\(',line)]
added=props('\n'.join(decl));assert len(added)==23,(len(added),added)
changed=[];per_file={}
for p in sorted((pkg/'Shader').glob('*.shader')):
    if not (p.name.startswith('ltsl') or p.name.startswith('ltspass_lite_')):continue
    s=read(p);assert not added&props(s)
    match=re.search(r'\bProperties\s*\{',s);assert match
    put(p,s[:match.end()]+'\n        '+'\n        '.join(decl)+'\n'+s[match.end():])
    rel=p.relative_to(root).as_posix();changed.append(rel);per_file[rel]=added
assert len(changed)==15
inc=pkg/'Shader/Includes'
# Extend the outer uniform/texture declarations only, leaving expensive
# normal, PBR and per-channel texture declarations excluded from Lite.
p=inc/'lil_common_input.hlsl'
g='!defined(LIL_LITE) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
liteg='!defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
edit(p,'#if '+g+'\n    float _NNPoiChromatize;','#if '+liteg+'\n    float _NNPoiChromatize;')
edit(p,'#if '+g+'\n    TEXTURE2D(_NNPoiRGBAMask);','#if '+liteg+'\n    TEXTURE2D(_NNPoiRGBAMask);')
p=inc/'lil_pass_forward_lite.hlsl'
edit(p,'#include "lil_common_frag.hlsl"','#include "lil_common_frag.hlsl"\n#include "NNPoiChromatize.hlsl"')
code='''        // NN Lite: exact no-op at default values; at most one extra mask read.
        fd.col.rgb = NNPoiChromatizeMain(fd.col.rgb, _NNPoiChromatize);
        fd.col.rgb = NNPoiHueMain(fd.col.rgb, _NNPoiHueEnabled, _NNPoiHue, _NNPoiHueSpeed, _NNPoiHueMode);
        float4 nnLiteMask = 0;
        UNITY_BRANCH
        if (_NNPoiRGBAEnabled > 0.5)
        {
            nnLiteMask = LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain);
'''
for c in 'RGBA':
    code+=f'            fd.col.rgb = NNPoiRGBAColor(fd.col.rgb, nnLiteMask.{c.lower()}, _NNPoiRGBA{c}Color, _NNPoiRGBA{c}Blend);\n'
code+='        }\n'
edit(p,'        OVERRIDE_MAIN\n        fd.triMask','        OVERRIDE_MAIN\n'+code+'        fd.triMask')
code='''            // Reuse the same mask; preserve stock emission and alpha blending.
            if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAEmissionEnabled > 0.5)
            {
'''
for c in 'RGBA':
    code+=f'                fd.emissionColor += nnLiteMask.{c.lower()} * _NNPoiRGBA{c}EmissionColor.rgb * max(0.0, _NNPoiRGBA{c}EmissionStrength);\n'
code+='            }\n'
edit(p,'            BEFORE_BLEND_EMISSION\n            OVERRIDE_BLEND_EMISSION',code+'            BEFORE_BLEND_EMISSION\n            OVERRIDE_BLEND_EMISSION')
# Lite has a separate Inspector path. Reuse guarded existing controls;
# do not expose the unsupported texture, PBR or normal blocks.
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs';s=read(gui)
start=s.index('                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiChromatize")))')
end=s.index('                                    EditorGUILayout.EndVertical();',start)
block=s[start:end]
a=block.index('                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiOutlineEnabled")')
b=block.index('                                    // NN extensions',a)
block=block[:a]+block[b:]
a=block.index('                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBATextureEnabled")))')
b=block.index('                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAEmissionEnabled")))',a)
block=block[:a]+block[b:]
block='\n'.join(x[12:] if x.startswith('            ') else x for x in block.splitlines())+'\n'
anchor='                        if(isUseAlpha) lilEditorGUI.SetAlphaIsTransparencyGUI(mainTex);\n                        EditorGUILayout.EndVertical();'
# Restrict insertion to Lite's advanced branch (the first occurrence).
assert s.count(anchor)>=1
s=s.replace(anchor,'                        if(isUseAlpha) lilEditorGUI.SetAlphaIsTransparencyGUI(mainTex);\n'+block+'                        EditorGUILayout.HelpBox("Lite追加機能は色・発光のみ。RGBAマスクを1回共有します。輪郭線・個別テクスチャ・法線・PBRは対象外です。", MessageType.Info);\n                        EditorGUILayout.EndVertical();',1)
put(gui,s)
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.19"','validatorVersion="0.2.0-alpha.20"')
# The old shadow probe assigns _ShadowColor, a property Lite does not use.
# Supply actual Lite shadow textures identically for NN and stock.
edit(v,'yield return Toggle("_UseShadow",m=>C(m,"_ShadowColor",new Color(.08f,.12f,.3f,1)));','''yield return Toggle("_UseShadow",m=>{
                C(m,"_ShadowColor",new Color(.08f,.12f,.3f,1));
                if(m.shader.name.Contains("Lite"))
                {
                    T(m,"_ShadowColorTex",pattern);T(m,"_Shadow2ndColorTex",pattern);
                    F(m,"_ShadowBorder",.65f);F(m,"_ShadowBlur",.05f);
                    F(m,"_ShadowEnvStrength",0);
                }
            });''')
edit(v,'        static bool GemUnsupportedProbe(string name)','''        static IEnumerable<Probe> LiteProbes(Texture2D pattern)
        {
            yield return new Probe{name="Lite Shadow Texture",required=new[]{"_UseShadow","_ShadowColorTex","_Shadow2ndColorTex"},setup=m=>{F(m,"_UseShadow",1);F(m,"_ShadowBorder",.7f);F(m,"_ShadowEnvStrength",0);T(m,"_Shadow2ndColorTex",pattern);},off=m=>T(m,"_ShadowColorTex",Texture2D.whiteTexture),on=m=>T(m,"_ShadowColorTex",pattern)};
            yield return new Probe{name="Lite TriMask MatCap",required=new[]{"_UseMatCap","_MatCapTex","_TriMask"},setup=m=>{F(m,"_UseMatCap",1);T(m,"_MatCapTex",pattern);},off=m=>T(m,"_TriMask",Texture2D.blackTexture),on=m=>T(m,"_TriMask",Texture2D.whiteTexture)};
            yield return new Probe{name="Lite TriMask Rim",required=new[]{"_UseRim","_TriMask"},setup=m=>{F(m,"_UseRim",1);C(m,"_RimColor",new Color(.2f,.8f,1,1));},off=m=>T(m,"_TriMask",Texture2D.blackTexture),on=m=>T(m,"_TriMask",Texture2D.whiteTexture)};
            yield return new Probe{name="Lite TriMask Emission",required=new[]{"_UseEmission","_TriMask","_EmissionMap"},setup=m=>{F(m,"_UseEmission",1);T(m,"_EmissionMap",pattern);C(m,"_EmissionColor",new Color(.3f,.7f,.9f,1));},off=m=>T(m,"_TriMask",Texture2D.blackTexture),on=m=>T(m,"_TriMask",Texture2D.whiteTexture)};
        }
        static bool GemUnsupportedProbe(string name)''')
edit(v,'                        if(gem) probes=probes.Concat(GemProbes());','''                        if(gem) probes=probes.Concat(GemProbes());
                        if(s.name.Contains("Lite")) probes=probes.Concat(LiteProbes(pattern));''')
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.19'
m['version']=version;m['url']=m['url'].replace('alpha.19','alpha.20');m['description']='lilToon-first NN shader with Lite OKLab, RGBA color and emission sharing one mask; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.19"','"0.2.0-alpha.20"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.19</h2>','<h2>0.2.0-alpha.20</h2><p>LiteにOKLab色度・色相、RGBA9色合成モード・発光を追加。色と発光でマスク1回共有。Lite影検証修正、TriMask等の専用検証48件追加。個別テクスチャ・法線・PBR・輪郭線への追加機能は対象外。Unity実機未検証。</p><h2>0.2.0-alpha.19</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_pass_forward_lite.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==per_file[rel],rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'properties_per_file':{k:len(v) for k,v in per_file.items()},'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Lite only main surface color and emission, one conditional extra mask read shared by both; no per-channel texture/normal/PBR or outline extension','GPU compiler branch behavior and measured performance not verified','Unity shader variants and VRChat build retention not tested']}
put(root/'extension-0220-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.19' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
