"""Run a packed FrameTest scene against a GE Mono template in local Chrome."""
import argparse
import functools
import http.server
import shutil
import tempfile
import threading
import zipfile
from xml.etree import ElementTree
from pathlib import Path

from playwright.sync_api import sync_playwright


class Handler(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        self.send_header("Cross-Origin-Opener-Policy", "same-origin")
        self.send_header("Cross-Origin-Embedder-Policy", "require-corp")
        super().end_headers()


def check(args, root):
    with zipfile.ZipFile(args.template) as archive:
        wasm = archive.read("godot.wasm")
        if args.commit.encode() not in wasm:
            raise ValueError("Template commit mismatch")
        props = ElementTree.fromstring(archive.read("godotEnhancedSharp.props"))
        marker = props.findtext("PropertyGroup/GodotEnhancedBinding")
        if not marker or marker.encode() not in wasm:
            raise ValueError("Missing template binding identity")
        if args.wrong_binding:
            # Change only the identity in the isolated test copy, preserving
            # WASM section lengths and the complete callback table.
            alternate = marker[:-1] + ("0" if marker[-1] != "0" else "1")
            wasm = wasm.replace(marker.encode(), alternate.encode())
        for name in archive.namelist():
            if name.startswith("godot.") and Path(name).name == name and name.endswith((".js", ".wasm")):
                (root / name.replace("godot.", "index.", 1)).write_bytes(wasm if name == "godot.wasm" else archive.read(name))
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
            rejected = args.missing_feature or args.stale_api or args.wrong_binding
            marker = "Cannot reload C# script" if rejected else "MONO_WEB_FRAME_OK"
            try:
                with page.expect_console_message(predicate=lambda msg: marker in msg.text or "START_FAILED" in msg.text or ("ERROR:" in msg.text and not rejected), timeout=60000):
                    page.goto(f"http://127.0.0.1:{server.server_port}")
                if rejected:
                    page.evaluate("new Promise(r => requestAnimationFrame(() => requestAnimationFrame(() => r(true))))")
            finally:
                browser.close()
                print("\n".join(logs))
            fatal = ["RuntimeError:", "PAGE_ERROR", "START_FAILED", "Unhandled exception"]
            if not rejected:
                fatal.append("ERROR:")
            if any(token in line for line in logs for token in fatal):
                raise RuntimeError("Browser reported an engine failure")
            if rejected and not any("Completed load for: 'res://main.tscn'" in line for line in logs):
                raise RuntimeError("Scene loading stopped after the rejected startup")
            if not rejected:
                for required in ("MONO_PROPERTY_BATCH_OK", "MONO_NODE_BATCH_OK", "MONO_DISPATCH_OK", "MONO_COLLECTIONS_OK", "MONO_MATH_BATCH_OK", "MONO_INTEROP_OK"):
                    if not any(required in line for line in logs):
                        raise RuntimeError(f"Missing check: {required}")
            if args.wrong_binding and not any("GE binding mismatch" in line and alternate in line for line in logs):
                raise RuntimeError("An incompatible same-size binding was not rejected")
            if args.stale_api and not any("callbacks size mismatch" in line or "GE binding mismatch" in line for line in logs):
                raise RuntimeError("Stale API did not reach the binding version check")
            if rejected and any("MONO_" in line and "_OK" in line for line in logs):
                raise RuntimeError("Rejected pack executed a managed probe")
            if rejected == any("MONO_NATIVE_MATRIX_OK" in line for line in logs):
                raise RuntimeError("Unexpected managed initialization state")
        finally:
            server.shutdown()
            thread.join()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("template", type=Path)
    parser.add_argument("pack", type=Path)
    parser.add_argument("commit")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--missing-feature", action="store_true")
    mode.add_argument("--stale-api", action="store_true")
    mode.add_argument("--wrong-binding", action="store_true")
    with tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parents[2] / "bin") as tmp:
        check(parser.parse_args(), Path(tmp))
