from pathlib import Path
import subprocess, json, re, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='a59b238706172839cbbc8a1bb0992ac25fdf37de'
version='0.2.0-alpha.31'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
old_index=json.loads(read(root/'docs/index.json'))
old_versions=old_index['packages']['jp.nekoneko.nntoon']['versions'].copy()
assert version not in old_versions and '0.2.0-alpha.30' in old_versions
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel
    assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel.endswith('.meta'):assert before==p.read_bytes(),rel
    if rel=='package/Shader/Includes/lil_common_input.hlsl':
        assert read(p).replace("        #if defined(NN_OPT_NO_RGBA_NORMAL)\n            // Static optimizer: no RGBA normal texture binding.\n        #elif defined(NN_RGBA_NORMAL_ARRAY_PILOT)","        #if defined(NN_RGBA_NORMAL_ARRAY_PILOT)")==before.decode('utf-8-sig'),rel
    elif rel=='package/Shader/Includes/lil_pass_forward_normal.hlsl':
        assert read(p).replace(" && !defined(NN_OPT_NO_RGBA_NORMAL)","")==before.decode('utf-8-sig'),rel
    elif rel.endswith(('.hlsl','.cginc')):assert p.read_bytes()==before,rel
    if rel.endswith('.shader'):
        assert p.read_bytes()==before,rel
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
assert len(list(pkg.rglob('*.shader')))==74
for p in [* (pkg/'Editor').glob('NN*.meta'),* (pkg/'Shader').glob('*array_pilot.shader.meta'),* (pkg/'Shader').glob('*opt_no_rgba_normal.shader.meta')]:
    assert re.search(r'(?m)^guid: [a-f0-9]{32}$',read(p)),p
m=json.loads(read(pkg/'package.json'))
assert m['version']=='0.2.0-alpha.30'
m['version']=version
m['description']='Unity validation: static RGBA normal exclusion optimizer, animation safety preflight, non-destructive copy and 15 draw and safety tests.'
m['url']=m['url'].replace('alpha.30','alpha.31')
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
notice=pkg/'Editor/NNUpdateNotice.cs'
s=read(notice);assert '"0.2.0-alpha.30"' in s
put(notice,s.replace('"0.2.0-alpha.30"','"0.2.0-alpha.31"'))
cl=root/'docs/changelog.html'
s=read(cl);assert '<h2>0.2.0-alpha.30</h2>' in s
put(cl,s.replace('<h2>0.2.0-alpha.30</h2>','<h2>0.2.0-alpha.31</h2><p>Shader Optimizer試験版を追加。未使用RGBA法線をコンパイル時に除外する独立Opaqueシェーダー、AnimationClip事前検査、非破壊コピー、15項目の描画・安全性検証。配列化との同時適用は未対応。既存シェーダー・GUID・旧版保持。Unity実機、GPU実測、VRChatビルドは未検証。</p><h2>0.2.0-alpha.30</h2>',1))
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert all(idx[k]==v for k,v in old_versions.items())
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':version,'shader_count':74,'existing_shader_files_byte_identical':True,'global_mask_draw_prior_user_pass':44,'global_mask_asset_prior_user_pass':20,'rgba_array_prior_user_pass':60,'array_asset_prior_user_pass':30,'normal_draw_prior_user_pass':29,'imported_normal_prior_user_pass':24,'optimizer_expected_checks':15,'old_hlsl_paths_preserved':True,'optimizer_pilot_only':True,'unity_tested':False,'old_versions_preserved':True,'existing_shader_names_properties_and_meta_preserved':True,'zip_verified':True,'zipSHA256':idx[version]['zipSHA256']}
put(root/'extension-0231-report.json',json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
