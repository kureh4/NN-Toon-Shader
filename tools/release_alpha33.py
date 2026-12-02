from pathlib import Path
import subprocess, json, re, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='6b7147aaff55ea874f7a982be0e6f0bb211df63a'
version='0.2.0-alpha.33'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
old_index=json.loads(read(root/'docs/index.json'))
old_versions=old_index['packages']['jp.nekoneko.nntoon']['versions'].copy()
assert version not in old_versions and '0.2.0-alpha.32' in old_versions
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel
    assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel.endswith('.meta'):assert before==p.read_bytes(),rel
    if rel=='package/Shader/Includes/lil_common_input.hlsl':
        assert read(p).replace("        #if defined(NN_OPT_NO_RGBA_ALBEDO)\n            // No RGBA albedo texture binding in the static profile.\n        #elif defined(NN_RGBA_ALBEDO_ARRAY_PILOT)","        #if defined(NN_RGBA_ALBEDO_ARRAY_PILOT)")==before.decode('utf-8-sig'),rel
    elif rel=='package/Shader/Includes/lil_common_frag.hlsl':
        assert read(p).replace("        #if defined(NN_OPT_NO_RGBA_ALBEDO)\n            #define NN_RGBA_ALBEDO_TINT(tint, mask, tex, st, weight, uv, slice)\n        #elif defined(NN_RGBA_ALBEDO_ARRAY_PILOT)","        #if defined(NN_RGBA_ALBEDO_ARRAY_PILOT)").replace(" && !defined(NN_OPT_NO_RGBA_PBR)","")==before.decode('utf-8-sig'),rel
    elif rel=='package/Shader/Includes/lil_pass_forward_normal.hlsl':
        assert read(p).replace(" && !defined(NN_OPT_NO_RGBA_PBR)","").replace(" && !defined(NN_OPT_NO_RGBA_EMISSION)","")==before.decode('utf-8-sig'),rel
    elif rel=='package/Shader/Includes/lil_pass_meta.hlsl':
        assert read(p).replace(" && !defined(NN_OPT_NO_RGBA_EMISSION)","")==before.decode('utf-8-sig'),rel
    elif rel.endswith(('.hlsl','.cginc')):assert p.read_bytes()==before,rel
    if rel.endswith('.shader'):
        assert p.read_bytes()==before,rel
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
assert len(list(pkg.rglob('*.shader')))==78
for p in [* (pkg/'Editor').glob('NN*.meta'),* (pkg/'Shader').glob('*array_pilot.shader.meta'),* (pkg/'Shader').glob('*opt_no_rgba_normal.shader.meta'),* (pkg/'Shader').glob('*opt_packed.shader.meta'),* (pkg/'Shader').glob('*opt_unused.shader.meta')]:
    assert re.search(r'(?m)^guid: [a-f0-9]{32}$',read(p)),p
m=json.loads(read(pkg/'package.json'))
assert m['version']=='0.2.0-alpha.32'
m['version']=version
m['description']='Unity validation: five-feature unused static profile, preserving RGBA tint and native features; 19 checks.'
m['url']=m['url'].replace('alpha.32','alpha.33')
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
notice=pkg/'Editor/NNUpdateNotice.cs'
s=read(notice);assert '"0.2.0-alpha.32"' in s
put(notice,s.replace('"0.2.0-alpha.32"','"0.2.0-alpha.33"'))
cl=root/'docs/changelog.html'
s=read(cl);assert '<h2>0.2.0-alpha.32</h2>' in s
put(cl,s.replace('<h2>0.2.0-alpha.32</h2>','<h2>0.2.0-alpha.33</h2><p>RGBA法線・カラー画像・発光・PBR・Global Maskが全てOFFの場合の専用除外プロファイルを追加。RGBA単色合成・既存機能・元データ・旧版を保持。19項目の描画・安全性検証。Unity実機、Meta描画、GPU実測、VRChatビルドは未検証。</p><h2>0.2.0-alpha.32</h2>',1))
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert all(idx[k]==v for k,v in old_versions.items())
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':version,'shader_count':78,'existing_shader_files_byte_identical':True,'global_mask_draw_prior_user_pass':44,'global_mask_asset_prior_user_pass':20,'rgba_array_prior_user_pass':60,'array_asset_prior_user_pass':30,'normal_draw_prior_user_pass':29,'imported_normal_prior_user_pass':24,'optimizer_prior_user_pass':15,'combined_draw_prior_user_pass':15,'optimizer_asset_prior_user_pass':10,'unused_profile_expected_checks':19,'old_hlsl_paths_preserved':True,'optimizer_pilot_only':True,'unity_tested':False,'old_versions_preserved':True,'existing_shader_names_properties_and_meta_preserved':True,'zip_verified':True,'zipSHA256':idx[version]['zipSHA256']}
put(root/'extension-0233-report.json',json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
