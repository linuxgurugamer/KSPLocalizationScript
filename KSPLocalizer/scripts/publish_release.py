#!/usr/bin/env python3
"""Publish CLI and GUI into a common release directory, validating before copying."""
import argparse, pathlib, shutil, subprocess, tempfile
ROOT = pathlib.Path(__file__).resolve().parents[1]

def verify_gui(stage, rid):
    native = (('libSkiaSharp.dll','libHarfBuzzSharp.dll') if rid.startswith('win-') else
              ('libSkiaSharp.dylib','libHarfBuzzSharp.dylib') if rid.startswith('osx-') else
              ('libSkiaSharp.so','libHarfBuzzSharp.so'))
    names = ('KSPLocalizer.GUI'+('.exe' if rid.startswith('win-') else ''),
             'KSPLocalizer.GUI.dll','KSPLocalizer.GUI.deps.json','KSPLocalizer.GUI.runtimeconfig.json',
             'KSPLocalizer.Core.dll','Avalonia.Base.dll','Avalonia.Desktop.dll','SkiaSharp.dll','HarfBuzzSharp.dll',
             'Rules/UnityIMGUI.ini','BuildHost-netcore/Microsoft.CodeAnalysis.Workspaces.MSBuild.BuildHost.dll', *native)
    for name in names:
        if not (stage/name).is_file(): raise RuntimeError('Missing published GUI dependency: '+name)

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--rid', default='win-x64', choices=('win-x64','win-arm64','linux-x64','linux-arm64','osx-x64','osx-arm64'))
    p.add_argument('--output', type=pathlib.Path, default=ROOT.parent/'ReleaseDir')
    a=p.parse_args()
    def run(*args): subprocess.run(args,cwd=ROOT,check=True)
    with tempfile.TemporaryDirectory() as tmp:
        cli=pathlib.Path(tmp)/'cli'; gui=pathlib.Path(tmp)/'gui'
        for project, stage in ((ROOT/'KSPLocalizer.csproj',cli),(ROOT.parent/'KSPLocalizer.GUI/KSPLocalizer.GUI.csproj',gui)):
            run('dotnet','publish',str(project),'-c','Release','-r',a.rid,'--self-contained','false','-p:SkipLegacyRelease=true','-p:RunLegacyRelease=false','-o',str(stage))
        for name in ('KSPLocalizer.dll','KSPLocalizer.deps.json','KSPLocalizer.runtimeconfig.json','KSPLocalizer'+('.exe' if a.rid.startswith('win-') else '')):
            if not (cli/name).is_file(): raise RuntimeError('Missing CLI dependency: '+name)
        verify_gui(gui,a.rid)
        for f in gui.rglob('*'):
            other=cli/f.relative_to(gui)
            if f.is_file() and other.is_file() and f.read_bytes()!=other.read_bytes():
                raise RuntimeError('Conflicting published files: '+str(f.relative_to(gui)))
        shutil.copytree(gui,cli,dirs_exist_ok=True)
        for name in ('README.md','USER_GUIDE.md','GUI_USER_GUIDE.md','CHANGELOG.md','RELEASE_CHECKLIST.md'):
            shutil.copy2(ROOT/name,cli/name)
        for name in ('localization.ini','License.md','localizer.cmd','localizer.sh'):
            for folder in (ROOT/'Files',ROOT.parent/'Files',ROOT):
                if (folder/name).is_file():
                    shutil.copy2(folder/name,cli/name); break
        verify_gui(cli,a.rid)
        shutil.copytree(cli,a.output.resolve(),dirs_exist_ok=True)
        verify_gui(a.output.resolve(),a.rid)
    print('Published CLI and GUI to',a.output.resolve())
if __name__=='__main__': main()
