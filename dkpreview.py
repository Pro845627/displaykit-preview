#!/usr/bin/env python3
"""DisplayKit preview loop backed by the real Northwood.SCPSL.dll.

  python dkpreview.py run   <scenario.csproj|dir> [--scenario NAME]
  python dkpreview.py watch <scenario.csproj|dir> [--watch DIR ...] [--port 8765]
  python dkpreview.py png   <scenario.csproj|dir|scene.json> --scenario NAME
                            [--frame N|all|last] [--viewer ID] [--res 1920x1080]
                            [--scale constant|1920x1080] [--cjk fallback|tofu]
                            [--metrics client|reference] [--badges] [--layout] [--out FILE]

The scenarios are compiled against the game's real Northwood.SCPSL.dll. A preview
runtime registers fake Mirror connections and runs DisplayKit's real server-side
Spawn/Show/Hide/Destroy code, then records the canvas tree into the same scene JSON
the bundled HTML renderer already understands.
"""
from __future__ import annotations

import argparse
import functools
import http.server
import json
import os
import shutil
import subprocess
import sys
import threading
import time
import uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
OUT = HERE / "out"
RUNNER_PROJ = HERE / "src" / "DisplayKit.Preview.Runner" / "DisplayKit.Preview.Runner.csproj"
RUNNER_EXE = HERE / "src" / "DisplayKit.Preview.Runner" / "bin" / "Release" / "net8.0" / "DisplayKit.Preview.Runner.exe"
PREVIEW_PROJ = HERE / "src" / "DisplayKit.Preview" / "DisplayKit.Preview.csproj"
PREVIEW_DLL = HERE / "src" / "DisplayKit.Preview" / "bin" / "Release" / "net48" / "DisplayKit.Preview.dll"
RUNNER_DLL = HERE / "src" / "DisplayKit.Preview.Runner" / "bin" / "Release" / "net8.0" / "DisplayKit.Preview.Runner.dll"
BROWSERS = [
    os.environ.get("DK_CHROME", ""),
    r"C:\Program Files\Google\Chrome\Application\chrome.exe",
    r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
    "/usr/bin/google-chrome", "/usr/bin/chromium",
    "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
]


# ---------------------------------------------------------------- build + run

def find_project(arg: str) -> Path:
    p = Path(arg).resolve()
    if p.is_dir():
        projs = sorted(p.glob("*.csproj"))
        if len(projs) != 1:
            sys.exit(f"{p}: expected exactly one .csproj, found {len(projs)}")
        return projs[0]
    if p.suffix == ".csproj" and p.exists():
        return p
    sys.exit(f"not a scenario project: {arg}")


def out_dir_for(project: Path) -> Path:
    return OUT / project.stem


def runner_needs_build() -> bool:
    if not RUNNER_EXE.exists() or not RUNNER_DLL.exists() or not PREVIEW_DLL.exists():
        return True

    props = HERE / "DisplayKitPreview.props"
    if props.exists():
        props_time = props.stat().st_mtime
        if props_time > RUNNER_DLL.stat().st_mtime or props_time > PREVIEW_DLL.stat().st_mtime:
            return True

    for folder, output in (
        (HERE / "src" / "DisplayKit.Preview", PREVIEW_DLL),
        (HERE / "src" / "DisplayKit.Preview.Runner", RUNNER_DLL),
    ):
        if folder.exists():
            for p in folder.rglob("*"):
                if p.suffix in (".cs", ".csproj") and "bin" not in p.parts and "obj" not in p.parts:
                    if p.stat().st_mtime > output.stat().st_mtime:
                        return True
    return False


def ensure_runner() -> None:
    if not runner_needs_build():
        return
    print("building preview runner...")
    subprocess.run(["dotnet", "build", str(RUNNER_PROJ), "-c", "Release", "-nologo", "-v", "q"], check=True)


@functools.lru_cache(maxsize=None)
def target_path(project: Path) -> Path:
    r = subprocess.run(
        ["dotnet", "msbuild", str(project), "-nologo", "-getProperty:TargetPath", "-p:Configuration=Debug"],
        capture_output=True, text=True, encoding="utf-8", errors="replace", check=True)
    return Path(r.stdout.strip())


def write_status(out: Path, state: str, message: str, seconds: float = 0.0) -> None:
    out.mkdir(parents=True, exist_ok=True)
    (out / "_status.json").write_text(json.dumps({
        "state": state,
        "message": message,
        "seconds": round(seconds, 2),
        "time": time.time()
    }), encoding="utf-8")


def build_and_run(project: Path, scenario: str | None = None) -> tuple[bool, str, float]:
    """Build the scenario project and run the real-DLL recorder. Writes out/<Project>/*.json."""
    ensure_runner()
    out = out_dir_for(project)
    out.mkdir(parents=True, exist_ok=True)
    t0 = time.time()
    write_status(out, "building", "")

    b = subprocess.run(
        ["dotnet", "build", str(project), "-c", "Debug", "-nologo", "-v", "q", "-clp:NoSummary;ErrorsOnly"],
        capture_output=True, text=True, encoding="utf-8", errors="replace")
    if b.returncode != 0:
        msg = (b.stdout + b.stderr).strip()
        write_status(out, "error", msg, time.time() - t0)
        return False, msg, time.time() - t0

    args = [str(RUNNER_EXE), "--assembly", str(target_path(project)), "--out", str(out)]
    if scenario:
        args += ["--scenario", scenario]
    r = subprocess.run(args, capture_output=True, text=True, encoding="utf-8", errors="replace")
    secs = round(time.time() - t0, 2)
    msg = (r.stdout + r.stderr).strip()
    write_status(out, "ok" if r.returncode == 0 else "failed", msg, secs)
    return r.returncode == 0, msg, secs


def cmd_run(a) -> int:
    project = find_project(a.project)
    ok, msg, secs = build_and_run(project, a.scenario)
    print(msg)
    print(f"{'ok' if ok else 'FAILED'} in {secs}s -> {out_dir_for(project)}")
    return 0 if ok else 1


# ---------------------------------------------------------------- watch / serve

class QuietHandler(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def log_message(self, *args):
        pass


def cmd_watch(a) -> int:
    project = find_project(a.project)
    watch_dirs = [project.parent] + [Path(d).resolve() for d in a.watch]
    out = out_dir_for(project)
    handler = functools.partial(QuietHandler, directory=str(HERE))
    server = http.server.ThreadingHTTPServer(("127.0.0.1", a.port), handler)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    rel = out.relative_to(HERE).as_posix()
    print(f"preview: http://127.0.0.1:{a.port}/html/index.html?dir={rel}")
    print("watching:", ", ".join(str(d) for d in watch_dirs), "(Ctrl+C to stop)")

    def snapshot():
        stamp = {}
        for d in watch_dirs:
            for p in d.rglob("*"):
                if p.suffix in (".cs", ".csproj", ".props") and "bin" not in p.parts and "obj" not in p.parts:
                    stamp[p] = p.stat().st_mtime
        return stamp

    last = None
    try:
        while True:
            now = snapshot()
            if now != last:
                last = now
                ok, msg, secs = build_and_run(project)
                print(time.strftime("%H:%M:%S"), "ok" if ok else "FAILED", f"{secs}s")
                if not ok:
                    print(msg)
            time.sleep(0.4)
    except KeyboardInterrupt:
        server.shutdown()
    return 0


# ---------------------------------------------------------------- PNG via headless browser

def find_browser() -> str:
    for b in BROWSERS:
        if b and Path(b).exists():
            return b
    for name in ("chrome", "msedge", "chromium", "google-chrome"):
        if shutil.which(name):
            return shutil.which(name)
    sys.exit("no Chrome/Edge found; set DK_CHROME")


def resolve_scene(a) -> Path:
    p = Path(a.source).resolve()
    if p.suffix == ".json":
        return p
    project = find_project(a.source)
    if not a.no_build:
        ok, msg, _ = build_and_run(project, a.scenario)
        if not ok:
            sys.exit(msg)
    if not a.scenario:
        sys.exit("--scenario is required with a project")
    return out_dir_for(project) / f"{a.scenario}.json"


def frame_indices(scene: dict, frame: str | None) -> list[int]:
    n = len(scene["frames"])
    if frame in (None, "last"):
        return [n - 1]
    if frame == "all":
        return list(range(n))
    return [int(frame) % n]


def render_html(scene: dict, frame: int, viewer, res: str, scale: str, cjk: str, badges: bool,
                png: Path, layout: Path | None = None, backdrop: str = "#2b2e2b",
                metrics: str = "client") -> None:
    w, h = (int(v) for v in res.split("x"))
    work = OUT / "_render" / uuid.uuid4().hex[:10]
    work.mkdir(parents=True)
    for f in ("render.html", "dk-render.js", "dk-render.css"):
        shutil.copy2(HERE / "html" / f, work / f)
    job = {
        "scene": scene, "frame": frame, "viewer": viewer, "width": w, "height": h,
        "scale": scale, "cjk": cjk, "badges": badges, "backdrop": backdrop,
        "metrics": metrics, "fontBase": (HERE / "fonts").as_uri() + "/"
    }
    (work / "job.js").write_text("window.DK_JOB = " + json.dumps(job, ensure_ascii=False) + ";", encoding="utf-8")
    url = (work / "render.html").as_uri()
    profile = OUT / "_chrome-profile"
    base = [
        find_browser(), "--headless=new", "--disable-gpu", "--hide-scrollbars",
        "--allow-file-access-from-files", "--force-device-scale-factor=1",
        "--no-first-run", "--no-default-browser-check", f"--user-data-dir={profile}",
        f"--window-size={w},{h}", "--virtual-time-budget=4000",
        "--run-all-compositor-stages-before-draw"
    ]
    png.parent.mkdir(parents=True, exist_ok=True)
    try:
        subprocess.run(base + [f"--screenshot={png}", url], capture_output=True, check=True, timeout=120)
    except (subprocess.CalledProcessError, OSError) as e:
        sys.exit(f"headless browser failed to render the scene ({e}). "
                 "Use the live page (python dkpreview.py watch ...), or set DK_CHROME to a working Chrome/Edge.")
    if layout:
        try:
            r = subprocess.run(base + ["--dump-dom", url], capture_output=True, check=True, timeout=120,
                               text=True, encoding="utf-8")
        except (subprocess.CalledProcessError, OSError) as e:
            sys.exit(f"headless browser failed to dump the layout ({e}).")
        start = r.stdout.find('<pre id="dk-layout">')
        end = r.stdout.find("</pre>", start)
        text = r.stdout[start + len('<pre id="dk-layout">'):end]
        text = text.replace("&lt;", "<").replace("&gt;", ">").replace("&quot;", '"').replace("&amp;", "&")
        layout.write_text(text, encoding="utf-8")
    shutil.rmtree(work, ignore_errors=True)


def cmd_png(a) -> int:
    scene_path = resolve_scene(a)
    scene = json.loads(scene_path.read_text(encoding="utf-8"))
    frames = frame_indices(scene, a.frame)
    for i in frames:
        out = Path(a.out) if a.out and len(frames) == 1 else (
            Path(a.out).with_suffix("") / f"{scene['scenario']}-f{i}.png" if a.out else
            OUT / "png" / f"{scene['scenario']}-f{i}-{a.res}.png")
        t0 = time.time()
        render_html(scene, i, a.viewer, a.res, a.scale, a.cjk, a.badges, out.resolve(),
                    out.with_suffix(".layout.json").resolve() if a.layout else None,
                    metrics=a.metrics)
        print(f"{out}  ({time.time() - t0:.1f}s)")
    return 0


# ----------------------------------------------------------------

def main() -> int:
    sys.stdout.reconfigure(line_buffering=True)
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)

    r = sub.add_parser("run")
    r.add_argument("project")
    r.add_argument("--scenario")
    r.set_defaults(fn=cmd_run)

    w = sub.add_parser("watch")
    w.add_argument("project")
    w.add_argument("--watch", action="append", default=[])
    w.add_argument("--port", type=int, default=8765)
    w.set_defaults(fn=cmd_watch)

    png = sub.add_parser("png")
    png.add_argument("source", help="scenario project/dir or a scene .json")
    png.add_argument("--scenario")
    png.add_argument("--frame")
    png.add_argument("--viewer", type=int)
    png.add_argument("--res", default="1920x1080")
    png.add_argument("--scale", default="constant")
    png.add_argument("--cjk", default="fallback", choices=["fallback", "tofu"])
    png.add_argument("--metrics", default="client", choices=["client", "reference"])
    png.add_argument("--badges", action="store_true")
    png.add_argument("--layout", action="store_true")
    png.add_argument("--no-build", action="store_true")
    png.add_argument("--out")
    png.set_defaults(fn=cmd_png)

    a = p.parse_args()
    return a.fn(a)


if __name__ == "__main__":
    sys.exit(main())
