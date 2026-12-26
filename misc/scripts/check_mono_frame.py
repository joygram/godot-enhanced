"""Run a packed FrameTest scene against a GE Mono template in local Chrome."""
import argparse
import functools
import http.server
import shutil
import tempfile
import threading
import zipfile
from pathlib import Path

from playwright.sync_api import sync_playwright


class Handler(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        self.send_header("Cross-Origin-Opener-Policy", "same-origin")
        self.send_header("Cross-Origin-Embedder-Policy", "require-corp")
        super().end_headers()


def check(args, root):
    with zipfile.ZipFile(args.template) as archive:
        if args.commit.encode() not in archive.read("godot.wasm"):
            raise ValueError("Template commit mismatch")
        for name in archive.namelist():
            if name.startswith("godot.") and Path(name).name == name and name.endswith((".js", ".wasm")):
                (root / name.replace("godot.", "index.", 1)).write_bytes(archive.read(name))
    shutil.copyfile(args.pack, root / "index.pck")
    (root / "index.html").write_text("""<!doctype html><meta charset="utf-8"><link rel="icon" href="data:,"><canvas id="canvas"></canvas>
<script src="index.js"></script><script>
const engine = new Engine({args:['--verbose', '--audio-driver', 'Dummy'], executable:'index', canvas:document.querySelector('canvas'),
    godotPoolSize:4, emscriptenPoolSize:16, onPrint:console.log, onPrintError:console.error});
engine.startGame().catch(e => console.error('START_FAILED', e.stack));
</script>""", encoding="utf-8")
    handler = functools.partial(Handler, directory=str(root))
    with http.server.ThreadingHTTPServer(("127.0.0.1", 0), handler) as server, sync_playwright() as pw:
        thread = threading.Thread(target=server.serve_forever, daemon=True)
        thread.start()
        try:
            browser = pw.chromium.launch(channel="chrome", args=["--enable-unsafe-swiftshader"])
            page = browser.new_page()
            logs = []
            page.on("console", lambda msg: logs.append(msg.text))
            page.on("pageerror", lambda error: logs.append("PAGE_ERROR " + str(error)))
            marker = "Cannot reload C# script" if args.missing_feature else "MONO_WEB_FRAME_OK"
            try:
                with page.expect_console_message(predicate=lambda msg: marker in msg.text or "START_FAILED" in msg.text or ("ERROR:" in msg.text and not args.missing_feature), timeout=60000):
                    page.goto(f"http://127.0.0.1:{server.server_port}")
                if args.missing_feature:
                    page.evaluate("new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r(true))))")
            finally:
                browser.close()
                print("\n".join(logs))
            fatal = ["RuntimeError:", "PAGE_ERROR", "START_FAILED", "Unhandled exception"]
            if not args.missing_feature:
                fatal.append("ERROR:")
            if any(token in line for line in logs for token in fatal):
                raise RuntimeError("Browser reported an engine failure")
            if args.missing_feature and not any("Completed load for: 'res://main.tscn'" in line for line in logs):
                raise RuntimeError("Scene loading stopped after the missing feature diagnostic")
            if not args.missing_feature and not any("MONO_DISPATCH_OK" in line for line in logs):
                raise RuntimeError("Missing Mono dispatch checks")
            if not args.missing_feature and not any("MONO_COLLECTIONS_OK" in line for line in logs):
                raise RuntimeError("Missing Mono collection checks")
            if args.missing_feature == any("MONO_NATIVE_MATRIX_OK" in line for line in logs):
                raise RuntimeError("Unexpected managed initialization state")
        finally:
            server.shutdown()
            thread.join()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("template", type=Path)
    parser.add_argument("pack", type=Path)
    parser.add_argument("commit")
    parser.add_argument("--missing-feature", action="store_true")
    with tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parents[2] / "bin") as tmp:
        check(parser.parse_args(), Path(tmp))
