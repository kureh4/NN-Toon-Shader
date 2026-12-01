from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='e61b7b3e8bd1da4a0f90c43dc707603199bf7775'
version='0.2.0-alpha.16'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
# Match existing property names and defaults, and keep FurOnly free of
# properties which require the regular surface forward pass.
source=read(pkg/'Shader/lts.shader').split('SubShader',1)[0]
decl=[line.strip() for line in source.splitlines()
      if re.search(r'_NNPoiRGBA(?:TextureEnabled|NormalEnabled|PBREnabled|[RGBA](?:AlbedoTex|TextureWeight|NormalMap|NormalStrength|Metallic(?:Weight)?|Smoothness(?:Weight)?))\s*\(',line)]
texture_decl=[line for line in decl if re.search(r'TextureEnabled|AlbedoTex|TextureWeight',line)]
added=props('\n'.join(decl));assert len(added)==35
assert len(props('\n'.join(texture_decl)))==9
changed=[]
per_file={}
for file in ('lts_fur.shader','lts_fur_cutout.shader','lts_fur_two.shader','ltsmulti_fur.shader','lts_furonly.shader','lts_furonly_cutout.shader','lts_furonly_two.shader'):
    p=pkg/'Shader'/file;s=read(p)
    use=texture_decl if 'furonly' in file else decl
    new=props('\n'.join(use))
    assert not new&props(s)
    match=re.search(r'\bProperties\s*\{',s);assert match
    put(p,s[:match.end()]+'\n        '+'\n        '.join(use)+'\n'+s[match.end():])
    rel=p.relative_to(root).as_posix();changed.append(rel);per_file[rel]=new
# Surface normals/PBR only in regular forward pass. Fur strand color texture
# is also enabled in the dedicated geometry/fragment pass.
wide='!defined(LIL_FUR) && !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
normal_guard=wide+' && (!defined(LIL_MULTI) || (!defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)))'
pbr_guard=wide+' && !defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)'
wide_new=wide.replace('!defined(LIL_FUR) && ','')
ng=normal_guard.replace(wide,wide_new);pg=pbr_guard.replace(wide,wide_new)
inc=pkg/'Shader/Includes'
p=inc/'lil_common_input.hlsl';s=read(p)
assert s.count(normal_guard)==4 and s.count(pbr_guard)==1
s=s.replace(normal_guard,ng).replace(pbr_guard,pg)
put(p,s)
p=inc/'lil_common_frag.hlsl';s=read(p)
assert s.count(pbr_guard)==3
s=s.replace(pbr_guard,pg)
anchor='defined(LIL_PASS_FORWARD_NORMAL_INCLUDED) && '+normal_guard
assert s.count(anchor)==1
put(p,s.replace(anchor,'(defined(LIL_PASS_FORWARD_NORMAL_INCLUDED) || defined(LIL_PASS_FORWARD_FUR_INCLUDED)) && '+ng))
edit(inc/'lil_pass_forward_normal.hlsl',normal_guard,ng)
# Strand emission is added after fur shading, before distance fade/fog.
# Never add again in forward-add light passes; existing alpha and geometry stay intact.
p=inc/'lil_pass_forward_fur.hlsl'
anchor='    // Distance Fade\n    BEFORE_DISTANCE_FADE'
code='''    // NN RGBA emission on fur strands, independent of the number of lights.
    #if !defined(LIL_PASS_FORWARDADD) && !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)
        if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAEmissionEnabled > 0.5)
        {
            float4 nnFurEmissionMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
            fd.col.rgb += nnFurEmissionMask.r * _NNPoiRGBAREmissionColor.rgb * max(0.0, _NNPoiRGBAREmissionStrength);
            fd.col.rgb += nnFurEmissionMask.g * _NNPoiRGBAGEmissionColor.rgb * max(0.0, _NNPoiRGBAGEmissionStrength);
            fd.col.rgb += nnFurEmissionMask.b * _NNPoiRGBABEmissionColor.rgb * max(0.0, _NNPoiRGBABEmissionStrength);
            fd.col.rgb += nnFurEmissionMask.a * _NNPoiRGBAAEmissionColor.rgb * max(0.0, _NNPoiRGBAAEmissionStrength);
        }
    #endif

    //------------------------------------------------------------------------------------------------------------------------------
'''
edit(p,anchor,code+anchor)
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
edit(gui,'通常Multiでは必要な法線キーワードを自動同期します。MultiFur/MultiRefractionは未対応です。','Multiでは必要な法線キーワードを自動同期します。Furの法線とPBRは土台メッシュのみ対応（毛束自体は対象外）。MultiRefractionは未対応です。')
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.15"','validatorVersion="0.2.0-alpha.16"')
edit(v,'            T(m,"_MainTex",pattern);C(m,"_Color",new Color(.65f,.75f,.85f,1));','''            T(m,"_MainTex",pattern);C(m,"_Color",new Color(.65f,.75f,.85f,1));
            // Same controlled fur geometry for NN and stock reference.
            if(m.shader.name.Contains("Fur") && m.HasProperty("_FurVector"))
            {
                V(m,"_FurVector",new Vector4(0,0,1,.12f));
                F(m,"_FurLayerNum",3);F(m,"_FurRandomize",0);
                T(m,"_FurMask",Texture2D.whiteTexture);
                T(m,"_FurLengthMask",Texture2D.whiteTexture);
                T(m,"_FurNoiseMask",Texture2D.whiteTexture);
            }''')
# Higher resolution only for fur, and consistently across baseline and comparisons.
edit(v,'            Sync(mat);\n            Texture2D tex=null; bool began=false;','''            Sync(mat);
            if(mat.shader.name.Contains("Fur")) size=Mathf.Max(size,192);
            Texture2D tex=null; bool began=false;''')
# Record post-render shader diagnostics as a separate row to expose lazily compiled failures.
# FurOnly exercises the dedicated strand pass without a base surface.
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.15'
m['version']=version;m['url']=m['url'].replace('alpha.15','alpha.16');m['description']='lilToon-first NN shader with RGBA fur strand textures and emission, plus base surface normal and PBR; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.15"','"0.2.0-alpha.16"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.15</h2>','<h2>0.2.0-alpha.16</h2><p>Fur/MultiFur/FurOnlyにRGBA個別テクスチャ・発光を追加。Fur/MultiFurの土台メッシュに法線・反射を追加。毛束法線・PBRは対象外。Fur検証用毛長・解像度を改善。Unity実機未検証。</p><h2>0.2.0-alpha.15</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_common_frag.hlsl','package/Shader/Includes/lil_pass_forward_normal.hlsl','package/Shader/Includes/lil_pass_forward_fur.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==per_file[rel],rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'properties_per_file':{k:len(v) for k,v in per_file.items()},'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Fur strand pass supports albedo textures and emission; no strand normal/PBR','Fur and MultiFur base mesh supports normal/PBR; FurOnly has no base surface','Unity shader variants and VRChat build retention not tested']}
put(root/'extension-0216-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.15' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
