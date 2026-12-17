"""Fetch the pinned official Microsoft WebView2 NuGet package."""

from pathlib import Path
from urllib.request import urlopen


VERSION = "1.0.4402.50"
PACKAGE = f"microsoft.web.webview2.{VERSION}.nupkg"
URL = f"https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/{VERSION}/{PACKAGE}"
OUTPUT = Path(__file__).resolve().parent / "build-cache" / PACKAGE

OUTPUT.parent.mkdir(parents=True, exist_ok=True)
if not OUTPUT.exists():
    with urlopen(URL, timeout=60) as response:
        OUTPUT.write_bytes(response.read())
print(OUTPUT)
