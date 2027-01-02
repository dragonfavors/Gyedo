"""Serve the two published wwwroot directories, then check startup and rendering."""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread
import mimetypes
import os
import sys

from playwright.sync_api import sync_playwright


class QuietServer(SimpleHTTPRequestHandler):
    def log_message(self, fmt, *args):
        pass


def check(browser, directory, name):
    root = directory / f"{name}-web" / "wwwroot"
    handler = partial(QuietServer, directory=str(root))
    with ThreadingHTTPServer(("127.0.0.1", 0), handler) as server:
        Thread(target=server.serve_forever, daemon=True).start()
        page = browser.new_page(viewport={"width": 390, "height": 844})
        errors = []
        page.on("console", lambda message: errors.append(message.text) if "Unhandled exception" in message.text else None)
        page.on("pageerror", lambda error: errors.append(str(error)))
        page.on("response", lambda r: errors.append(f"{r.status} {r.url}") if r.status >= 400 else None)
        try:
            page.goto(f"http://127.0.0.1:{server.server_port}", timeout=60000)
            page.locator("canvas").first.wait_for(state="visible", timeout=60000)
            page.wait_for_timeout(3000)
            initial = page.screenshot(path=directory / f"{name}.png")
            # Avalonia draws the controls into one canvas. Open the catalog or a dialog.
            button = (167, 26) if name == "Gyedo.Samples.Avalonia" else (178, 408)
            page.mouse.click(*button)
            page.mouse.move(0, 0)
            page.wait_for_timeout(800)
            opened = page.screenshot(path=directory / f"{name}-opened.png")
            if errors or initial == opened:
                raise RuntimeError(f"{name} did not render a new screen. {errors}")
            print(f"PASS {name} startup and navigation")
        finally:
            page.close()
            server.shutdown()


if __name__ == "__main__":
    mimetypes.add_type("application/wasm", ".wasm")
    mimetypes.add_type("text/javascript", ".js")
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(channel=os.getenv("PLAYWRIGHT_CHANNEL"), args=["--enable-unsafe-swiftshader"])
        for app in ("Gyedo.Samples.Avalonia", "GyedoSmoke"):
            check(browser, Path(sys.argv[1]), app)
        browser.close()
