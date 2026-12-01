from pathlib import Path
import json, subprocess, sys, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
old='0.1.4-alpha.1'
new='0.1.5-alpha.1'
def read(p):return p.read_text(encoding='utf-8')
def put(p,s):p.write_text(s,encoding='utf-8')
m=json.loads(read(pkg/'package.json'))
assert m['version']==old
p=pkg/'Editor/NNToonLilInspector.cs'
s=read(p)
anchor='EditorGUILayout.LabelField("NN - Toon Shader  v'+old+'",LilInspectorGUI.boldLabel);'
assert s.count(anchor)==1
put(p,s.replace(anchor,anchor.replace(old,new)+'\n        NNUpdateNotice.Draw(Japanese);'))
p=pkg/'Editor/NNToonAlpha.cs'
put(p,read(p).replace(old,new))
src=root/'tools/NNUpdateNotice.cs'
dst=pkg/'Editor/NNUpdateNotice.cs'
assert not dst.exists()
put(dst,read(src))
put(Path(str(dst)+'.meta'),'fileFormatVersion: 2\nguid: 892b938d119a4f1e90229285e2af6df1\nMonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
m['version']=new
m['url']=m['url'].replace(old,new)
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
p=root/'docs/changelog.html'
s=read(p)
entry='<h2>'+new+'</h2><p>NN・lilToon・Poiyomi公式VPM更新情報を取得する通知と更新情報ウィンドウを追加。上流コードは自動更新されません。Unity実機未検証。</p>'
assert '</body>' in s or '<h1>' in s
if '</body>' in s:s=s.replace('</body>',entry+'</body>',1)
else:
    pos=s.index('</h1>')+len('</h1>')
    s=s[:pos]+entry+s[pos:]
put(p,s)
subprocess.run([sys.executable,str(root/'build_vpm.py')],check=True)
versions=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert old in versions and new in versions
bundle=root/'docs/packages'/f"{m['name']}-{new}.zip"
assert hashlib.sha256(bundle.read_bytes()).hexdigest()==versions[new]['zipSHA256']
with zipfile.ZipFile(bundle) as z:
    assert z.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert z.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print('ZIP checks passed. Unity editor compilation and notification behavior require real Unity testing.')
