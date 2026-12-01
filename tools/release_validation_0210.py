from pathlib import Path
import subprocess,json,zipfile,hashlib
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='01adf7dc198b6981bcc2f941d949bf2e45d8dd5b'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def edit(p,a,b):
    s=p.read_text(encoding='utf-8-sig');assert s.count(a)==1,(p,a)
    p.write_text(s.replace(a,b),encoding='utf-8')
p=pkg/'package.json'
m=json.loads(p.read_text());assert m['version']=='0.2.0-alpha.9'
m['version']='0.2.0-alpha.10';m['url']=m['url'].replace('alpha.9','alpha.10')
m['description']='lilToon-first NN shader with three-view feature probes and stock lilToon comparison; Unity validation pending.'
p.write_text(json.dumps(m,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.9"','"0.2.0-alpha.10"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.9</h2>','<h2>0.2.0-alpha.10</h2><p>自動検証を改善：独立RGBAマスク、3方向、法線・異方性・逆光・ラメの検証条件、純正lilToon比較、設定値検査と描画検査を分離。既存シェーダーとGUIDは変更なし。Unity実機未検証。</p><h2>0.2.0-alpha.9</h2>')
allowed={'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    if rel not in allowed:assert p.read_bytes()==git('show',base+':'+rel),rel
assert len(list(pkg.rglob('*.shader')))==66
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{m['version']}.zip"
idx=json.loads((root/'docs/index.json').read_text())['packages'][m['name']]['versions']
assert '0.2.0-alpha.9' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[m['version']]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print('Existing shader and meta files unchanged; ZIP verified. Unity not tested.')
