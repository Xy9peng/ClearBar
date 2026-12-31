"""Offline smoke test with .NET 8. Does not start ClearBar or use a real transport."""
import os
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def between(source, start, end):
    first = source.index(start)
    return source[first:source.index(end, first)]


def run(folder, variant):
    folder.mkdir()
    for unit in ("Feedback/Feedback", "Updates/Delivery", "Updates/DeliveryState",
                 "Updates/NoticeHistory", "Updates/SignedFeed", "Updates/Updates", "Updates/Upgrade"):
        path = ROOT / ("src/" + unit + ".cs")
        (folder / path.name).write_bytes(path.read_bytes())
    # Use actual formatters and allowlist; replace only unrelated runtime and OS dependencies.
    diag = (ROOT / "src/Feedback/Diagnostics.cs").read_text(encoding="utf-8-sig")
    tests = (ROOT / "tests/DeliveryTests.cs").read_text(encoding="utf-8-sig")
    source = diag[:diag.index("    internal static class Diagnostics")] + """
    internal static class Diagnostics
    {
        const int MaxFile=32768;
        internal const int Epoch=0;
        internal static bool Current(int epoch){return false;}
        internal static void RenderAt(int epoch,params string[] lines){throw new InvalidOperationException();}
        internal const int MaxDetail=36*1024;
        static void Append(DateTime now,string line){throw new InvalidOperationException();}
    """
    source += between(diag, "internal static string[] Recent", "internal static string[] ReportEvents")
    source += between(diag, "internal static void WriteEvents", "static bool RepeatedPoll")
    source += between(diag, "internal static string LogText", "internal static string Snapshot")
    source += between(diag, "internal static bool ValidLine", "static int revision=")
    source += between(diag, "static readonly Regex Allowed", "internal static void TrimRecovery")
    source += """
    }
    class RenderTrace {internal static bool Valid(string line){return false;}}
    class RuntimeTrace {internal static bool Valid(string line){return false;}}
    class TaskbarGuard {internal static void Log(string area,Exception error){}}
    class Engine {
        internal static bool Logging {get{return false;}}
        internal const int KeepDays=1;
        internal const string Regions="mock/settings",NoticeState="mock/notice";
        internal static void WriteSettings(string file,string[] lines){throw new InvalidOperationException();}
    }
    class Locale {internal static string Text(string key){return key;}}
    class FeedbackFile {
        internal string Type;
        internal byte[] Bytes;
        internal static bool Fits(FeedbackFile[] old,FeedbackFile[] current){return old.Length+current.Length==0;}
    }
}
namespace System.Windows.Forms {
    class Application {
        public const string ExecutablePath="mock/ClearBar.exe", ProductVersion="1.0.20261231.24";
    }
}
"""
    (folder / "Platform.cs").write_text(source, encoding="utf-8")
    incident = (ROOT / "src/Feedback/FailureReport.cs").read_text(encoding="utf-8-sig")
    (folder / "Incident.cs").write_text(
        incident[:incident.index("        internal static bool Parse(")] + "    }\n}\n", encoding="utf-8")
    suite = tests[:tests.index("    static int CheckEmbeddedFeed")]
    suite += between(tests, "    static void CheckNetworkDiagnostics()", "    static void CheckMirror()")
    suite += """
    static int checks;
    static void Assert(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
    static void Main(){
        CheckNetworkDiagnostics();
        Console.WriteLine("PASS "+checks+" offline assertions");
    }
}
"""
    (folder / "Checks.cs").write_text(suite, encoding="utf-8")
    (folder / "Offline.csproj").write_text("""
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <LangVersion>5</LangVersion>
    <NuGetAudit>false</NuGetAudit>
    <DefineConstants>""" + variant + """</DefineConstants>
    <NoWarn>0649;CA1416;SYSLIB0014</NoWarn>
  </PropertyGroup>
</Project>""", encoding="utf-8")
    (folder / "NuGet.Config").write_text(
        "<configuration><packageSources><clear/></packageSources></configuration>", encoding="utf-8")
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1",
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="1")
    print(variant, flush=True)
    env.update(APPDATA=str(folder), LOCALAPPDATA=str(folder), DOTNET_CLI_HOME=str(folder), NUGET_PACKAGES=str(folder / "packages"))
    subprocess.run(["dotnet", "restore", "--configfile", str(folder / "NuGet.Config")], cwd=folder, env=env, check=True)
    subprocess.run(["dotnet", "run", "--no-restore", "--configuration", "Release"], cwd=folder, env=env, check=True)


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as temp:
        for name in ("DESKTOP", "MSIX"):
            run(Path(temp) / name, name)
