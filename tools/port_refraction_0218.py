from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='19ee1e0639122d26d714b69c10b935cff9fd0315'
version='0.2.0-alpha.18'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
# Preserve normal/texture properties already present on ordinary Refraction.
source=read(pkg/'Shader/lts.shader').split('SubShader',1)[0]
decl=[line.strip() for line in source.splitlines()
      if re.search(r'_NNPoiRGBA(?:TextureEnabled|NormalEnabled|PBREnabled|[RGBA](?:AlbedoTex|TextureWeight|NormalMap|NormalStrength|Metallic(?:Weight)?|Smoothness(?:Weight)?))\s*\(',line)]
assert len(props('\n'.join(decl)))==35
changed=[];per_file={}
for file in ('lts_ref.shader','lts_ref_blur.shader','ltsmulti_ref.shader'):
    p=pkg/'Shader'/file;s=read(p);prev=props(s)
    use=[x for x in decl if not props(x)&prev]
    new=props('\n'.join(use))
    assert len(new)==(35 if 'multi' in file else 17),(file,new)
    match=re.search(r'\bProperties\s*\{',s);assert match
    put(p,s[:match.end()]+'\n        '+'\n        '.join(use)+'\n'+s[match.end():])
    rel=p.relative_to(root).as_posix();changed.append(rel);per_file[rel]=new
added=set().union(*per_file.values())
inc=pkg/'Shader/Includes'
guard='!defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
ng=guard+' && (!defined(LIL_MULTI) || (!defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)))'
pg=guard+' && !defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)'
p=inc/'lil_common_input.hlsl';s=read(p)
assert s.count(ng)==4 and s.count(pg)==1
put(p,s.replace(ng,guard).replace(pg,guard))
p=inc/'lil_common_frag.hlsl';s=read(p)
assert s.count(ng)==1 and s.count(pg)==3
put(p,s.replace(ng,guard).replace(pg,guard))
p=inc/'lil_pass_forward_normal.hlsl';edit(p,ng,guard)
# Blur uses a separable kernel: match the masked smoothness in BOTH blur
# passes, after the stock smoothness texture and before roughness conversion.
# The ordinary reflection function already avoids reapplying it in Blur base.
def smooth(indent,sampler):
    pad=' '*indent
    lines=[pad+'#if '+guard,pad+'    if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAPBREnabled > 0.5)',pad+'    {',
           pad+f'        float4 nnBlurMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, {sampler}, fd.uvMain));']
    for c in 'RGBA':
        lines.append(pad+f'        fd.smoothness = lerp(fd.smoothness, saturate(_NNPoiRGBA{c}Smoothness), saturate(nnBlurMask.{c.lower()} * _NNPoiRGBA{c}SmoothnessWeight));')
    lines += [pad+'    }',pad+'#endif']
    return '\n'.join(lines)+'\n'
anchor='                fd.perceptualRoughness = fd.perceptualRoughness - fd.smoothness * fd.perceptualRoughness;'
edit(p,anchor,smooth(16,'sampler_MainTex')+anchor)
p=inc/'lil_pass_forward_refblur.hlsl'
anchor='    float perceptualRoughness = 1.0 - fd.smoothness;'
edit(p,anchor,smooth(4,'lil_sampler_linear_repeat')+anchor)
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
edit(gui,'MultiRefractionは未対応です。','MultiRefractionにも対応します。')
edit(gui,'標準の反射設定を有効にしてください。','反射への適用には標準の反射設定を有効にしてください。Refraction Blurのぼけには反射OFFでもSmoothnessが適用されます。')
edit(gui,'合成強度0では元の値を維持します。','合成強度0では元の値を維持します。Refraction BlurではSmoothnessが屈折のぼけにも反映されます。')
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.17"','validatorVersion="0.2.0-alpha.18"')
# Dedicated refraction tests draw a real opaque patterned backdrop. Also render
# it without the test object, so the backdrop alone cannot pass geometry checks.
edit(v,'bool backlight=false,int size=Size)','bool backlight=false,int size=Size,bool refractionBackground=false,bool backgroundOnly=false)')
edit(v,'            Texture2D tex=null; bool began=false;','            Texture2D tex=null,backTex=null; Material backMat=null; Mesh backMesh=null; bool began=false;')
edit(v,'                preview.DrawMesh(mesh,Matrix4x4.identity,mat,0);','''                if(refractionBackground)
                {
                    var shader=Shader.Find("Unlit/Texture");
                    if(!shader || !shader.isSupported) throw new Exception("屈折検証用の背景シェーダーがありません");
                    backTex=MakeTexture(0);
                    backMat=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                    backMat.mainTexture=backTex;
                    backMesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};
                    backMesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
                    backMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
                    backMesh.triangles=new[]{0,2,1,0,3,2};
                    backMesh.RecalculateBounds();
                    var tr=preview.camera.transform;
                    preview.DrawMesh(backMesh,Matrix4x4.TRS(tr.forward*1.6f,tr.rotation,new Vector3(2.5f,2.5f,1)),backMat,0);
                }
                if(!backgroundOnly) preview.DrawMesh(mesh,Matrix4x4.identity,mat,0);''')
edit(v,'                if(tex) DestroyImmediate(tex);','''                if(tex) DestroyImmediate(tex);
                if(backMat) DestroyImmediate(backMat);
                if(backMesh) DestroyImmediate(backMesh);
                if(backTex) DestroyImmediate(backTex);''')
edit(v,'        static bool SurfaceOnlyProbe(string name)','''        static IEnumerable<Probe> RefractionProbes(Texture2D[] masks, bool blur)
        {
            Action<Material> setup=m=>{C(m,"_Color",new Color(.65f,.75f,.85f,.15f));F(m,"_RefractionColorFromMain",0);F(m,"_UseReflection",0);C(m,"_RefractionColor",Color.white);};
            yield return new Probe{name="Refraction Strength",required=new[]{"_RefractionStrength"},setup=setup,off=m=>F(m,"_RefractionStrength",0),on=m=>F(m,"_RefractionStrength",.8f),fine=true};
            yield return new Probe{name="Refraction Fresnel",required=new[]{"_RefractionStrength","_RefractionFresnelPower"},setup=m=>{setup(m);F(m,"_RefractionStrength",.8f);},off=m=>F(m,"_RefractionFresnelPower",.1f),on=m=>F(m,"_RefractionFresnelPower",3),fine=true};
            yield return new Probe{name="Refraction Color",required=new[]{"_RefractionColor"},setup=setup,off=m=>C(m,"_RefractionColor",Color.white),on=m=>C(m,"_RefractionColor",new Color(.3f,.9f,.5f,1)),fine=true};
            yield return new Probe{name="Refraction Color From Main",required=new[]{"_RefractionColorFromMain"},setup=setup,off=m=>F(m,"_RefractionColorFromMain",0),on=m=>F(m,"_RefractionColorFromMain",1),fine=true};
            if(!blur)yield break;
            yield return new Probe{name="Refraction Blur Smoothness",required=new[]{"_Smoothness"},setup=setup,off=m=>F(m,"_Smoothness",0),on=m=>F(m,"_Smoothness",1),fine=true};
            foreach(string ch in new[]{"R","G","B","A"})
            {
                string c=ch,value="_NNPoiRGBA"+c+"Smoothness";
                Texture2D mask=masks["RGBA".IndexOf(c,StringComparison.Ordinal)];
                yield return new Probe{name="Refraction Blur RGBA "+c,required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBAPBREnabled",value,value+"Weight"},setup=m=>{setup(m);F(m,"_Smoothness",0);F(m,"_NNPoiRGBAEnabled",1);T(m,"_NNPoiRGBAMask",mask);F(m,value,1);F(m,value+"Weight",1);},off=m=>F(m,"_NNPoiRGBAPBREnabled",0),on=m=>F(m,"_NNPoiRGBAPBREnabled",1),fine=true};
            }
        }
        static bool SurfaceOnlyProbe(string name)''')
edit(v,'                        if(outlineOnly) probes=probes.Concat(OutlineProbes(pattern));','''                        if(outlineOnly) probes=probes.Concat(OutlineProbes(pattern));
                        if(s.name.Contains("Refraction")) probes=probes.Concat(RefractionProbes(masks,s.name.Contains("RefractionBlur")));''')
edit(v,'                                bool furSurface=s.name.Contains("Fur")','''                                bool refractProbe=p.name.StartsWith("Refraction ");
                                bool furSurface=s.name.Contains("Fur")''')
for old,new in [('p.backlight,sz);','p.backlight,sz,refractProbe);')]:
    s=read(v);assert s.count(old)==4
    put(v,s.replace(old,new))
edit(v,'                                        bool good=HasGeometry(x)&&HasGeometry(y)&&!Pink(x)&&!Pink(y);','''                                        bool good=HasGeometry(x)&&HasGeometry(y)&&!Pink(x)&&!Pink(y);
                                        Color32[] backdrop=null;
                                        if(refractProbe)
                                        {
                                            backdrop=Render(preview,mesh,a,null,angle,p.backlight,sz,true,true);
                                            good &= Mathf.Max(Difference(x,backdrop),Difference(y,backdrop))>.001f;
                                        }''')
edit(v,'                                            refValid&=ok;','''                                            if(refractProbe) ok &= Mathf.Max(Difference(sx,backdrop),Difference(sy,backdrop))>.001f;
                                            refValid&=ok;''')
edit(v,'                                if(outlineOnly)row.detail+=" / 輪郭線専用条件";','''                                if(outlineOnly)row.detail+=" / 輪郭線専用条件";
                                if(refractProbe)row.detail+=" / パターン背景・背景のみ画像比較";''')
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.17'
m['version']=version;m['url']=m['url'].replace('alpha.17','alpha.18');m['description']='lilToon-first NN shader with RGBA Refraction, MultiRefraction and two-pass blur smoothness; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.17"','"0.2.0-alpha.18"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.17</h2>','<h2>0.2.0-alpha.18</h2><p>Refraction/RefractionBlur/MultiRefractionにRGBA法線・個別テクスチャ・Metallic/Smoothnessを拡張。Blurの水平・垂直パス両方にマスク付きSmoothnessを適用。屈折専用背景付き描画検証を17件追加。初期値OFF、Unity実機未検証。</p><h2>0.2.0-alpha.17</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_common_frag.hlsl','package/Shader/Includes/lil_pass_forward_normal.hlsl','package/Shader/Includes/lil_pass_forward_refblur.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==per_file[rel],rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'properties_per_file':{k:len(v) for k,v in per_file.items()},'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Reflection uses stock feature; RefractionBlur smoothness also affects blur when reflection is off','Dedicated backdrop probes require working GrabPass in Unity preview; no real Unity run yet','Unity shader variants and VRChat build retention not tested']}
put(root/'extension-0218-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.17' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
