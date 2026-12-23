using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Net.Mime.MediaTypeNames;

namespace KspLocalizer
{
    internal class Help
    {
        static internal void ShowHelp()
        {
            EngineIO.Out.WriteLine("C# analysis: --semantic --reference=DLL (repeatable) --defines=SYMBOL,SYMBOL --discover-references --validate-semantic");
            EngineIO.Out.WriteLine("Project analysis: --project=PATH | --solution=PATH [--configuration=Debug|Release] [--framework=TFM]");
            EngineIO.Out.WriteLine("C# trailing directives: LOC_KEY key | LOC_CONTEXT context | LOC_COMMENT note | LOC_GROUP group | LOC_IGNORE");
            EngineIO.Out.WriteLine("Missing keys: --recover-missing creates marked English placeholders during localization; validate remains strict.");
            EngineIO.Out.WriteLine("Previews: --diff --diff-file=PATH --report-file=PATH --verbose --quiet --summary --diagnostics=json");
            EngineIO.Out.WriteLine("Commands: scan, localize, update, validate, report, export, import, revert, clean, delocalize");
            EngineIO.Out.WriteLine("Usage: KSPLocalizer <command> <root> [options]");
            EngineIO.Out.WriteLine("Translation options: --language=de-de --format=csv|tsv|json|xliff|po|pot --file=PATH --dry-run");
            EngineIO.Out.WriteLine("Report: --strict returns failure for missing translations. --version prints version.");

            EngineIO.Out.WriteLine("Usage: KSPLocalizer <root> [--prefix=NAME] [--inifile=PATH] [--outdir=PATH] [--excludedir=DIR] [--maxLength=N] [--numerictags[=N]] [--separatepartscfg] [--csonly|--cfgonly] [--update|--validate|--revert|--cleanbak] [--dry-run] [--rules=PATH]");
        }
    }
}
