"""Runs the generated desktop Auth0 sign-in (Auth0Desktop.cs of a WinUI3 or Uno app) against a fake browser and a fake Auth0, end to end, in a throwaway console project.

  python auth0_desktop_check.py [--build-cli]

Generates a scratch Uno project with AuthProvider=Auth0 (new_scratch_project.py), copies its Services/Auth0Desktop.cs next to Auth0DesktopHarness/Program.cs and runs it. The harness plays
the browser (it reads the authorize address and comes back to the loopback address) and Auth0 (it answers the token call), and checks: the name, roles and owner id read from the tokens, the PKCE
address, a refused state, an error answer, a refused code, a stray request on the loopback port, the port free again, and the logout address. Needs the .NET SDK and a built CLI. No tenant is called.
Exit code 1 when a check fails.
"""
import argparse
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
NAME = "Auth0Uno"


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--build-cli", action="store_true")
    args = parser.parse_args()

    command = [sys.executable, str(HERE / "new_scratch_project.py"), NAME, "--schema", "master_detail", "--stack", "uno",
               "--set", "ApiAuth=true", "--set", "Auth=true", "--set", "AuthProvider=Auth0", "--set", "Auth0Domain=test.example.auth0.com",
               "--set", "Auth0ClientId=abc123", "--set", "Auth0Audience=https://api.test.example"]
    if args.build_cli:
        command.append("--build-cli")
    result = subprocess.run(command, capture_output=True, text=True)
    if result.returncode != 0:
        sys.exit("generation failed:\n" + result.stdout + result.stderr)
    out = Path(re.search(r"^output:\s*(.+)$", result.stdout, re.M).group(1).strip())
    source = next(out.rglob("Auth0Desktop.cs"), None)
    if source is None:
        sys.exit("no Auth0Desktop.cs in " + str(out))
    namespace = re.search(r"^namespace\s+([\w.]+);", source.read_text(encoding="utf-8"), re.M).group(1)

    work = Path(tempfile.mkdtemp(prefix="auth0_desktop_"))
    try:
        shutil.copy(HERE / "Auth0DesktopHarness" / "Harness.csproj", work)
        shutil.copy(source, work)
        program = (HERE / "Auth0DesktopHarness" / "Program.cs").read_text(encoding="utf-8")
        (work / "Program.cs").write_text(re.sub(r"^using Auth0Uno\.[\w.]+;", f"using {namespace};", program, flags=re.M), encoding="utf-8")
        run = subprocess.run(["dotnet", "run", "--project", str(work)], capture_output=True, text=True, timeout=600)
        print(run.stdout.strip() or run.stderr.strip())
        sys.exit(run.returncode)
    finally:
        shutil.rmtree(work, ignore_errors=True)
        shutil.rmtree(out.parent, ignore_errors=True)


if __name__ == "__main__":
    main()
