from pathlib import Path
import subprocess, json, re, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='08560c6a79630f5156368fe8069193e38e7e8ae5'
version='0.2.0-alpha.25'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
old_index=json.loads(read(root/'docs/index.json'))
old_versions=old_index['packages']['jp.nekoneko.nntoon']['versions'].copy()
assert version not in old_versions and '0.2.0-alpha.24' in old_versions
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel
    assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel.endswith('.meta'):assert before==p.read_bytes(),rel
    if rel.endswith('.shader'):
        assert p.read_bytes()==before,rel
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
assert len(list((pkg/'Shader').rglob('*.shader')))==68
for p in [* (pkg/'Editor').glob('NN*.meta'),pkg/'Shader/lts_array_pilot.shader.meta',pkg/'Shader/ltspass_opaque_array_pilot.shader.meta']:
    assert re.search(r'(?m)^guid: [a-f0-9]{32}$',read(p)),p
m=json.loads(read(pkg/'package.json'))
assert m['version']=='0.2.0-alpha.24'
m['version']=version
m['description']='Unity validation build: isolated four-layer Global Mask array pilot and read-only texture preflight. Existing production shaders unchanged.'
m['url']=m['url'].replace('alpha.24','alpha.25')
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
notice=pkg/'Editor/NNUpdateNotice.cs'
s=read(notice);assert '"0.2.0-alpha.24"' in s
put(notice,s.replace('"0.2.0-alpha.24"','"0.2.0-alpha.25"'))
cl=root/'docs/changelog.html'
s=read(cl);assert '<h2>0.2.0-alpha.24</h2>' in s
put(cl,s.replace('<h2>0.2.0-alpha.24</h2>','<h2>0.2.0-alpha.25</h2><p>独立Opaque配列試験版（4枚・16チャンネル）、44項目の描画比較、テクスチャ最適化事前検査を追加。通常版のGlobal Maskは3枚のまま。既存シェーダー・GUID・旧版を保持。Unity実機・GPU参照枠・VRChatビルドは未検証。</p><h2>0.2.0-alpha.24</h2>',1))
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert all(idx[k]==v for k,v in old_versions.items())
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':version,'shader_count':68,'existing_shader_files_byte_identical':True,'array_pilot_expected_checks':44,'array_pilot_only':True,'unity_tested':False,'old_versions_preserved':True,'existing_shader_names_properties_and_meta_preserved':True,'zip_verified':True,'zipSHA256':idx[version]['zipSHA256']}
put(root/'extension-0225-report.json',json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
