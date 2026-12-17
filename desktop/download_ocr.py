"""Fetch pinned Tesseract OCR runtime and Chinese model files."""
from hashlib import sha256
from pathlib import Path
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parent / "build-cache"
FILES = {
    "tesseract.5.2.0.nupkg": (
        "https://api.nuget.org/v3-flatcontainer/tesseract/5.2.0/tesseract.5.2.0.nupkg",
        "202d82fc7c7d8384df7da57206d5e1f456ccdabd648c46e67cdfaa3a911d4795",
    ),
    "chi_sim.traineddata": (
        "https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/main/chi_sim.traineddata",
        "a5fcb6f0db1e1d6d8522f39db4e848f05984669172e584e8d76b6b3141e1f730",
    ),
}
ROOT.mkdir(parents=True, exist_ok=True)
for name, (url, expected) in FILES.items():
    output = ROOT / name
    if not output.exists() or sha256(output.read_bytes()).hexdigest() != expected:
        with urlopen(url, timeout=60) as response:
            data = response.read()
        if sha256(data).hexdigest() != expected:
            raise RuntimeError(f"SHA-256 check failed for {name}")
        output.write_bytes(data)
    print(output)
