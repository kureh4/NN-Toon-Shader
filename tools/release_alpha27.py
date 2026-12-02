from pathlib import Path
import subprocess, json, re, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='83c96c2a02b091a4b498f006cdbf0d2753bce270'
version='0.2.0-alpha.27'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
old_index=json.loads(read(root/'docs/index.json'))
old_versions=old_index['packages']['jp.nekoneko.nntoon']['versions'].copy()
assert version not in old_versions and '0.2.0-alpha.26' in old_versions
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel
    assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel.endswith('.meta'):assert before==p.read_bytes(),rel
    if rel.endswith(('.hlsl','.cginc')):assert p.read_bytes()==before,rel
    if rel.endswith('.shader'):
        if rel=='package/Shader/lts_array_pilot.shader':
            assert read(p).replace('    CustomEditor "NekoNeko.NNToon.NNGlobalMaskArrayInspector"','    // Deliberately not using the production inspector: experimental material must not be switched to a normal shader.')==before.decode('utf-8-sig'),rel
        else:assert p.read_bytes()==before,rel
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
assert len(list(pkg.rglob('*.shader')))==68
for p in [* (pkg/'Editor').glob('NN*.meta'),pkg/'Shader/lts_array_pilot.shader.meta',pkg/'Shader/ltspass_opaque_array_pilot.shader.meta']:
    assert re.search(r'(?m)^guid: [a-f0-9]{32}$',read(p)),p
m=json.loads(read(pkg/'package.json'))
assert m['version']=='0.2.0-alpha.26'
m['version']=version
m['description']='Unity validation: guarded Global Mask array inspector, normal Inspector UI placement fix, and 20 asset tests. Rendering unchanged.'
m['url']=m['url'].replace('alpha.26','alpha.27')
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
notice=pkg/'Editor/NNUpdateNotice.cs'
s=read(notice);assert '"0.2.0-alpha.26"' in s
put(notice,s.replace('"0.2.0-alpha.26"','"0.2.0-alpha.27"'))
cl=root/'docs/changelog.html'
s=read(cl);assert '<h2>0.2.0-alpha.26</h2>' in s
put(cl,s.replace('<h2>0.2.0-alpha.26</h2>','<h2>0.2.0-alpha.27</h2><p>Global Maskの通常Inspector表示位置修正、配列専用Inspector、安全な再生成操作、20項目の生成・管理検証を追加。通常の描画処理と既存GUIDは保持。配列コピーで全通常機能の編集は未対応。Unity検証待ち。</p><h2>0.2.0-alpha.26</h2>',1))
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert all(idx[k]==v for k,v in old_versions.items())
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':version,'shader_count':68,'existing_shader_files_unchanged_except_pilot_custom_editor':True,'array_pilot_prior_user_pass':44,'array_asset_prior_user_pass':14,'array_asset_expected_checks':20,'existing_hlsl_cginc_byte_identical':True,'array_pilot_only':True,'unity_tested':False,'old_versions_preserved':True,'existing_shader_names_properties_and_meta_preserved':True,'zip_verified':True,'zipSHA256':idx[version]['zipSHA256']}
put(root/'extension-0227-report.json',json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
