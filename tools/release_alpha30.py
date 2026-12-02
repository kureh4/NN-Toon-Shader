from pathlib import Path
import subprocess, json, re, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='7e46a81e27b7dcdabf84a6eed46d7bc5c6aff785'
version='0.2.0-alpha.30'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
old_index=json.loads(read(root/'docs/index.json'))
old_versions=old_index['packages']['jp.nekoneko.nntoon']['versions'].copy()
assert version not in old_versions and '0.2.0-alpha.29' in old_versions
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel
    assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel.endswith('.meta'):assert before==p.read_bytes(),rel
    if rel.endswith(('.hlsl','.cginc')):assert p.read_bytes()==before,rel
    if rel.endswith('.shader'):
        if rel=='package/Shader/lts_normal_array_pilot.shader':
            assert read(p).replace('    CustomEditor "NekoNeko.NNToon.NNGlobalMaskArrayInspector"','    // Isolated GPU validation shader; no production conversion or Inspector integration.')==before.decode('utf-8-sig'),rel
        else:assert p.read_bytes()==before,rel
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
assert len(list(pkg.rglob('*.shader')))==72
for p in [* (pkg/'Editor').glob('NN*.meta'),* (pkg/'Shader').glob('*array_pilot.shader.meta')]:
    assert re.search(r'(?m)^guid: [a-f0-9]{32}$',read(p)),p
m=json.loads(read(pkg/'package.json'))
assert m['version']=='0.2.0-alpha.29'
m['version']=version
m['description']='Unity validation: three-array asset generation, exact encoded normal mip copy for RGBA32 / BC5 / DXT5, 24 imported normal asset and draw tests.'
m['url']=m['url'].replace('alpha.29','alpha.30')
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
notice=pkg/'Editor/NNUpdateNotice.cs'
s=read(notice);assert '"0.2.0-alpha.29"' in s
put(notice,s.replace('"0.2.0-alpha.29"','"0.2.0-alpha.30"'))
cl=root/'docs/changelog.html'
s=read(cl);assert '<h2>0.2.0-alpha.29</h2>' in s
put(cl,s.replace('<h2>0.2.0-alpha.29</h2>','<h2>0.2.0-alpha.30</h2><p>Global Mask・RGBAカラー・RGBAノーマルの3配列生成・保存・管理を統合。読み取り可能な同形式RGBA32/BC5/DXT5の法線4枚を再圧縮せずコピー。24項目の実インポート・描画検証を追加。元アセット・旧版保持。Unity実機、GPU実測、VRChatビルドは未検証。</p><h2>0.2.0-alpha.29</h2>',1))
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert all(idx[k]==v for k,v in old_versions.items())
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':version,'shader_count':72,'existing_shader_files_unchanged_except_normal_pilot_custom_editor':True,'global_mask_draw_prior_user_pass':44,'global_mask_asset_prior_user_pass':20,'rgba_array_prior_user_pass':60,'array_asset_prior_user_pass':30,'normal_draw_prior_user_pass':29,'imported_normal_expected_checks':24,'existing_hlsl_cginc_byte_identical':True,'array_pilot_only':True,'unity_tested':False,'old_versions_preserved':True,'existing_shader_names_properties_and_meta_preserved':True,'zip_verified':True,'zipSHA256':idx[version]['zipSHA256']}
put(root/'extension-0230-report.json',json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
