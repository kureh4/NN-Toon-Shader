from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='7db219a42168201da57958869b78603417a2c51b'
version='0.2.0-alpha.15'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
# Copy the existing NN property declarations exactly, keeping material IDs.
source=read(pkg/'Shader/lts.shader')
decl=[line.strip() for line in source.split('SubShader',1)[0].splitlines()
      if re.search(r'_NNPoiRGBA(?:TextureEnabled|NormalEnabled|PBREnabled|[RGBA](?:AlbedoTex|TextureWeight|NormalMap|NormalStrength|Metallic(?:Weight)?|Smoothness(?:Weight)?))\s*\(',line)]
added=props('\n'.join(decl));assert len(added)==35,(len(added),decl)
changed=[]
for file in ('ltsmulti.shader','ltsmulti_o.shader'):
    p=pkg/'Shader'/file;s=read(p)
    assert not added&props(s)
    match=re.search(r'\bProperties\s*\{',s);assert match
    put(p,s[:match.end()]+'\n        '+'\n        '.join(decl)+'\n'+s[match.end():])
    changed.append(p.relative_to(root).as_posix())
# Only standard Multi / MultiOutline pass families are enabled. Keep non-Multi
# refraction normals/albedo working; exclude MultiRefraction until separately tested.
guard='!defined(LIL_MULTI) && !defined(LIL_FUR) && !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
wide=guard.replace('!defined(LIL_MULTI) && ','')
normal_guard=wide+' && (!defined(LIL_MULTI) || (!defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)))'
pbr_guard=wide+' && !defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)'
inc=pkg/'Shader/Includes'
p=inc/'lil_common_input.hlsl'
s=read(p)
assert s.count(guard+' && !defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)')==1
s=s.replace(guard+' && !defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)',pbr_guard)
assert s.count(guard)==4
put(p,s.replace(guard,normal_guard))
p=inc/'lil_common_frag.hlsl';s=read(p)
assert s.count(guard+' && !defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)')==3
s=s.replace(guard+' && !defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)',pbr_guard)
assert s.count('defined(LIL_PASS_FORWARD_NORMAL_INCLUDED) && '+guard)==1
put(p,s.replace('defined(LIL_PASS_FORWARD_NORMAL_INCLUDED) && '+guard,'defined(LIL_PASS_FORWARD_NORMAL_INCLUDED) && '+normal_guard))
edit(inc/'lil_pass_forward_normal.hlsl',guard,normal_guard)
# Reuse Multi's existing normal keyword. The stock normal code independently
# checks _UseBumpMap, so the stock property need not be modified.
u=pkg/'Editor/lilMaterialUtils.cs'
edit(u,'            bool useBumpMap = IsFeatureOnFloat(material, "_UseBumpMap");','''            bool useBumpMap = IsFeatureOnFloat(material, "_UseBumpMap");
            bool useNNRGBANormal = material.HasProperty("_NNPoiRGBANormalEnabled")
                && IsFeatureOnFloat(material, "_NNPoiRGBAEnabled")
                && IsFeatureOnFloat(material, "_NNPoiRGBANormalEnabled");''')
edit(u,'SetShaderKeywords(material, "_NORMALMAP",                           useBumpMap);','SetShaderKeywords(material, "_NORMALMAP",                           useBumpMap || useNNRGBANormal);')
# Preserve the keyword for animation curves targeting NN enables; do not
# enable it on unsupported variants.
edit(u,'                Set("_MainGradationStrength", "EFFECT_HUE_VARIATION");','''                Set("_MainGradationStrength", "EFFECT_HUE_VARIATION");
                if(propname.Contains("_NNPoiRGBANormalEnabled") || propname.Contains("_NNPoiRGBAEnabled"))
                    foreach(var m in ms)
                        if(m.HasProperty("_NNPoiRGBANormalEnabled"))
                        {
                            m.EnableKeyword("_NORMALMAP");
                            EditorUtility.SetDirty(m);
                        }''')
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
edit(gui,'EditorGUILayout.HelpBox("メインUVを使用し、標準ノーマルにR/G/B/A順で合成します。標準法線機能がコンパイルされている通常描画パスが対象です。", MessageType.Info);','EditorGUILayout.HelpBox("メインUVを使用し、標準ノーマルにR/G/B/A順で合成します。通常Multiでは必要な法線キーワードを自動同期します。MultiFur/MultiRefractionは未対応です。", MessageType.Info);')
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.14"','validatorVersion="0.2.0-alpha.15"')
# Explicitly compare against stock Multi instead of silently missing its name.
# Original lilToon name follows the _lil/lilToonMulti convention.
# Existing probes now cover the two new shader families without changes.
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.14'
m['version']=version;m['url']=m['url'].replace('alpha.14','alpha.15');m['description']='lilToon-first NN shader with RGBA normal, reflection and texture support for standard Multi and MultiOutline; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.14"','"0.2.0-alpha.15"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.14</h2>','<h2>0.2.0-alpha.15</h2><p>通常Multi/MultiOutlineにRGBA法線・Metallic/Smoothness・個別テクスチャを追加。法線キーワード同期を拡張。既存設定・GUID保持。MultiFur/MultiRefraction未対応。Unity実機未検証。</p><h2>0.2.0-alpha.14</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_common_frag.hlsl','package/Shader/Includes/lil_pass_forward_normal.hlsl','package/Editor/lilMaterialUtils.cs'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==added,rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'multi_variants':['NN/NNToonMulti','Hidden/NNToonMultiOutline'],'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Standard Multi and MultiOutline only; MultiFur/MultiRefraction unsupported','Existing normal keyword synchronized without changing stock normal properties','Unity shader variants and VRChat build retention not tested']}
put(root/'extension-0215-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.14' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
