from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='3009cee7b38786173c5651cad4b4120edb8baad2'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def edit(p,a,b):
    s=p.read_text(encoding='utf-8-sig');assert s.count(a)==1,(p,a)
    p.write_text(s.replace(a,b),encoding='utf-8')
p=pkg/'package.json'
m=json.loads(p.read_text());assert m['version']=='0.2.0-alpha.8'
m['version']='0.2.0-alpha.9';m['url']=m['url'].replace('alpha.8','alpha.9')
m['description']='lilToon-first NN shader with automated editor feature validation, corrected validation script GUID; Unity validation pending.'
p.write_text(json.dumps(m,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.8"','"0.2.0-alpha.9"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.8</h2>','<h2>0.2.0-alpha.9</h2><p>自動機能検証スクリプトの無効な33桁GUIDを32桁に修正。色の読み戻し比較を修正。既存シェーダーとGUIDは変更なし。Unity実機未検証。</p><h2>0.2.0-alpha.8</h2>')
allowed={'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/NNShaderValidationWindow.cs.meta'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    if rel not in allowed:assert p.read_bytes()==git('show',base+':'+rel),rel
meta=pkg/'Editor/NNShaderValidationWindow.cs.meta'
guid=re.search(r'(?m)^guid: ([0-9a-f]{32})\s*$',meta.read_text())
assert guid
assert sum(guid.group(1) in p.read_text(encoding='utf-8-sig') for p in pkg.rglob('*.meta'))==1
assert len(list(pkg.rglob('*.shader')))==66
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{m['version']}.zip"
idx=json.loads((root/'docs/index.json').read_text())['packages'][m['name']]['versions']
assert '0.2.0-alpha.8' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[m['version']]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print('Validation GUID fixed, unique; existing shader files and GUIDs unchanged; ZIP verified. Unity not tested.')
