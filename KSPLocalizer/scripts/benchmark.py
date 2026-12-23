#!/usr/bin/env python3
"""Measure dry-run wall time on a disposable synthetic mod."""
import argparse, pathlib, subprocess, tempfile, time, hashlib, json
p=argparse.ArgumentParser(); p.add_argument('dll',type=pathlib.Path); p.add_argument('--files',type=int,default=1000); p.add_argument('--runs',type=int,default=3); a=p.parse_args()
if min(a.files,a.runs)<1: p.error('counts must be positive')
def snapshot(root): return {str(f.relative_to(root)):hashlib.sha256(f.read_bytes()).hexdigest() for f in root.rglob('*') if f.is_file()}
with tempfile.TemporaryDirectory() as tmp:
    root=pathlib.Path(tmp)
    for i in range(a.files):
        (root/f'Part{i}.cs').write_text(f'class C{i} {{ void M() {{ GUILayout.Label("Fuel capacity {i}"); }} }}\n',encoding='utf-8')
        (root/f'Part{i}.cfg').write_text(f'PART\n{{\n name = part{i}\n title = Fuel tank {i}\n}}\n',encoding='utf-8')
    before=snapshot(root); times=[]
    for _ in range(a.runs):
        start=time.perf_counter(); subprocess.run(['dotnet',str(a.dll.resolve()),'scan',str(root),'--prefix=Bench','--quiet'],check=True); times.append(time.perf_counter()-start)
        if snapshot(root)!=before: raise RuntimeError('Dry run modified fixture')
    print(json.dumps({'source_files':2*a.files,'seconds':times,'minimum_seconds':min(times)},indent=2))
