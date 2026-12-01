from pathlib import Path
import subprocess,json,zipfile,hashlib
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='3a21a5347b7b990786d4f06208cd390761e2b47d'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def edit(p,a,b):
    s=p.read_text(encoding='utf-8-sig');assert s.count(a)==1,(p,a)
    p.write_text(s.replace(a,b),encoding='utf-8')
p=pkg/'package.json'
m=json.loads(p.read_text());assert m['version']=='0.2.0-alpha.7'
m['version']='0.2.0-alpha.8';m['url']=m['url'].replace('alpha.7','alpha.8')
m['description']='lilToon-first NN shader with automated editor feature validation; Unity validation pending.'
p.write_text(json.dumps(m,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.7"','"0.2.0-alpha.8"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.7</h2>','<h2>0.2.0-alpha.8</h2><p>自動機能検証ウィンドウを追加。シェーダー診断、独立プロパティ変更、代表機能のOFF/ON描画比較、JSON/CSV・比較画像出力。既存描画コード・GUIDは変更なし。Unity実機未検証。</p><h2>0.2.0-alpha.7</h2>')
paths=git('ls-tree','-r','--name-only',base,'package').decode().splitlines()
for rel in paths:
    p=root/rel;assert p.is_file(),rel
    if rel not in ('package/package.json','package/Editor/NNUpdateNotice.cs'):assert p.read_bytes()==git('show',base+':'+rel),rel
assert len(list(pkg.rglob('*.shader')))==66
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{m['version']}.zip"
idx=json.loads((root/'docs/index.json').read_text())['packages'][m['name']]['versions']
assert '0.2.0-alpha.7' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[m['version']]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print('Existing package files unchanged except version metadata; ZIP verified. Unity execution not tested.')
