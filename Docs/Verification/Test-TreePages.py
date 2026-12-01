"""Drives the tree view of a generated React, Angular or Blazor WebAssembly app in a real browser (Playwright, the installed Chrome) over a throwaway SQLite project with TreeTables.

  python Test-TreePages.py --stack react
  python Test-TreePages.py --stack angular
  python Test-TreePages.py --stack blazor

It generates Tools/Schemas/trees.sql (API and the chosen front end), builds and starts the API (port 5080) and the dev server, then on an ordinary list page (Category, three levels at most), a name and
active page (Region) and a master-detail page (Folder): opens Tree view, compares the rows with GET tree, closes and opens the branches, and starts Add child on a row, saves the form and checks through
the API that the new row has that parent. Category also checks that a row at the deepest level offers no Add child. Prints PASS / FAIL lines and exits 1 on a failure; what it started is stopped at the end.
--build-cli builds the command-line tool first. --out <folder> uses a generated project. --browser chrome|msedge picks the installed browser. Needs `pip install playwright`.
"""
import argparse
import importlib.util
import os
import re
import shutil
import subprocess
import sys
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("front_end_pages", HERE / "Test-FrontEndPages.py")
pages = importlib.util.module_from_spec(spec)
spec.loader.exec_module(pages)

SETTINGS = ["TreeTables=Category:ParentCategoryId:3,Region,Folder", "Screens=Category,Region,Folder,FolderFile"]   # Region is lookup-shaped: listed to get a screen

# page path, API route, key, parent, the box of the name, the deepest level (0: none)
SCREENS = [("category", "/api/categories", "categoryId", "parentCategoryId", "Name", 3),
           ("region", "/api/regions", "regionId", "parentRegionId", "Name", 0),
           ("folder", "/api/folders", "folderId", "parentFolderId", "Title", 0)]


def counted(page, items, expected):
    """The number of rows once it is the expected one, or after a few seconds (Angular redraws after the click returns)."""
    for _ in range(30):
        if items.count() == expected:
            break
        page.wait_for_timeout(100)
    return items.count()


def walk(page, screen):
    path, route, key, parent, box, deepest = screen
    name_member = box.lower()
    page.goto(f"{pages.DEV}/{path}")
    opener = page.get_by_role("button", name="Tree view")
    try:
        opener.wait_for(timeout=30000)
    except Exception:
        print("page text: " + " | ".join(page.locator("body").inner_text()[:600].splitlines()))
        raise
    nodes = pages.api_rows(f"{route}/tree")
    roots = [n for n in nodes if n["depth"] == 1]

    opener.click()
    tree = page.get_by_role("tree")
    items = tree.get_by_role("treeitem")
    items.first.wait_for()
    shown = counted(page, items, len(nodes))
    pages.check(f"{path}: the tree view lists every row of GET tree", shown == len(nodes), f"{shown} of {len(nodes)}")
    page.get_by_role("button", name="Collapse all").click()
    shown = counted(page, items, len(roots))
    pages.check(f"{path}: Collapse all leaves the roots", shown == len(roots), f"{shown} of {len(roots)}")
    top = next(n for n in roots if n["hasChildren"])
    tree.get_by_role("button", name=f"Expand {top['text']}").click()
    children = [n for n in nodes if n["parentId"] == top["id"]]
    shown = counted(page, items, len(roots) + len(children))
    pages.check(f"{path}: opening a branch shows its children", shown == len(roots) + len(children), str(shown))
    page.get_by_role("button", name="Expand all").click()
    shown = counted(page, items, len(nodes))
    pages.check(f"{path}: Expand all shows every row again", shown == len(nodes), str(shown))
    if deepest:
        low = next(n for n in nodes if n["depth"] == deepest)
        pages.check(f"{path}: a row at the deepest level offers no Add child", tree.get_by_role("button", name=f"Add child of {low['text']}", exact=True).count() == 0)

    target = children[0]
    tree.get_by_role("button", name=f"Add child of {target['text']}", exact=True).click()
    form = page.locator("dialog[open], [role=\"dialog\"]")
    gone = counted(page, page.get_by_role("tree"), 0)
    pages.check(f"{path}: Add child closes the tree view", gone == 0)
    form.wait_for()
    made_name = f"Harness {path}"
    form.locator(f'[aria-label="{box}"], #{path}{box}').fill(made_name)
    form.get_by_role("button", name=pages.SUBMIT).click()
    form.wait_for(state="hidden")
    made = [r for r in pages.api_rows(route) if r[name_member] == made_name]
    pages.check(f"{path}: the new row is saved under the picked row", len(made) == 1 and made[0][parent] == target["id"], str(made))
    for row in made:
        urllib.request.urlopen(urllib.request.Request(f"{pages.API}{route}/{row[key]}", method="DELETE"), timeout=10).close()


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stack", choices=["react", "angular", "blazor"], default="react")
    parser.add_argument("--out")
    parser.add_argument("--build-cli", action="store_true")
    parser.add_argument("--browser", default="chrome")
    args = parser.parse_args()
    try:
        from playwright.sync_api import sync_playwright
    except ImportError:
        sys.exit("pip install playwright")
    pages.DEV = f"http://localhost:{pages.STACKS[args.stack]}"
    for port in (5080, pages.STACKS[args.stack]):
        if not pages.port_free(port):
            sys.exit(f"port {port} is in use: stop what is listening there")

    if args.out:
        out = Path(args.out)
    else:
        extra = ["--set", "AngularVersion=22"] if args.stack == "angular" else []
        result = subprocess.run([sys.executable, str(HERE / "Tools" / "new_scratch_project.py"), "PwTree" + args.stack.title(), "--schema", "trees", "--stack", "api," + args.stack,
                                 *[x for s in SETTINGS for x in ("--set", s)], *extra, *(["--build-cli"] if args.build_cli else [])], capture_output=True, text=True, cwd=HERE / "Tools")
        if result.returncode != 0:
            sys.exit(result.stderr or result.stdout)
        out = Path(re.search(r"^output:\s+(.+)$", result.stdout, re.M).group(1).strip())
    print(f"project: {out}")
    api_dir = next(out.glob("*.Api"))
    front = next(out.glob("*.Blazor")) if args.stack == "blazor" else out / "frontend"
    npm = shutil.which("npm") or "npm.cmd"
    build = subprocess.run(["dotnet", "build", str(api_dir), "-v", "q"], capture_output=True, text=True)
    if build.returncode != 0:
        sys.exit("API build failed:\n" + "\n".join(l for l in build.stdout.splitlines() if " error " in l))
    if args.stack == "blazor":
        build = subprocess.run(["dotnet", "build", str(front), "-v", "q"], capture_output=True, text=True)
        if build.returncode != 0:
            sys.exit("front end build failed:\n" + "\n".join(l for l in build.stdout.splitlines() if " error " in l))
    elif not (front / "node_modules").exists():
        install = subprocess.run([npm, "install", "--no-audit", "--no-fund"], cwd=front, capture_output=True, text=True)
        if install.returncode != 0:
            sys.exit("npm install failed:\n" + (install.stderr + install.stdout)[-800:])

    api = dev = None
    try:
        api = subprocess.Popen(["dotnet", "run", "--no-build"], cwd=api_dir, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=os.name != "nt")
        pages.wait_for(f"{pages.API}/api/categories", 60, "the API")
        command = {"react": [npm, "run", "dev", "--", "--strictPort"], "angular": [npm, "start", "--", "--port", "4200"], "blazor": ["dotnet", "run", "--no-build", "--launch-profile", "http"]}[args.stack]
        dev = subprocess.Popen(command, cwd=front, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, env=dict(os.environ, NG_CLI_ANALYTICS="false"), start_new_session=os.name != "nt")
        pages.wait_for(pages.DEV, 240, "the dev server")
        with sync_playwright() as p:
            browser = p.chromium.launch(channel=args.browser, headless=True)
            try:
                page = browser.new_page()
                errors = []
                page.on("pageerror", lambda e: errors.append(str(e)))
                page.set_default_timeout(5000)
                for screen in SCREENS:
                    try:
                        walk(page, screen)
                    except Exception as e:
                        pages.check(f"the {screen[0]} walk reached its end", False, str(e).splitlines()[0][:200])
                pages.check("the pages raised no script error", not errors, "; ".join(errors)[:200])
            finally:
                browser.close()
    finally:
        pages.stop(dev)
        pages.stop(api)
    print(f"{'FAILED' if pages.failures else 'OK'}: {pages.failures} failing check(s)")
    sys.exit(1 if pages.failures else 0)


if __name__ == "__main__":
    main()
