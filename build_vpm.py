from pathlib import Path
import json, hashlib, zipfile
root = Path(__file__).resolve().parent
pkg = root / 'package'
m = json.loads((pkg/'package.json').read_text(encoding='utf-8'))
site = 'https://kureh4.github.io/NN-Toon-Shader'
name = f"{m['name']}-{m['version']}.zip"
assert m['url'] == site + '/packages/' + name
out = root/'docs'/'packages'/name
assert not out.exists(), 'Existing release is immutable; bump package version before publishing.'
out.parent.mkdir(parents=True,exist_ok=True)
with zipfile.ZipFile(out,'w',zipfile.ZIP_DEFLATED,compresslevel=9) as z:
    for p in sorted(pkg.rglob('*')):
        if p.is_file(): z.write(p,p.relative_to(pkg).as_posix())
idx = root/'docs'/'index.json'
data = json.loads(idx.read_text(encoding='utf-8'))
data['packages'].setdefault(m['name'],{'versions':{}})['versions'][m['version']] = dict(m,zipSHA256=hashlib.sha256(out.read_bytes()).hexdigest())
idx.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(out)
