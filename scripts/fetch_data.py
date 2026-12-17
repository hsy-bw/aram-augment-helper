"""Download the latest public ARAM Mayhem snapshot for static hosting."""

from __future__ import annotations

import json
from pathlib import Path
from urllib.request import urlopen


SOURCE = "https://raw.githubusercontent.com/czgreat/aramhex-data/main/"
ROOT = Path(__file__).resolve().parents[1] / "data"


def read_json(url: str):
    with urlopen(url, timeout=30) as response:
        return json.loads(response.read().decode("utf-8"))


def main() -> None:
    latest = read_json(SOURCE + "latest.json")
    patch_path = str(latest.get("path", "")).strip("/")
    if not patch_path or ".." in Path(patch_path).parts or Path(patch_path).is_absolute():
        raise ValueError("latest.json contains an invalid data path")
    patch_root = ROOT / patch_path
    payloads: dict[str, dict] = {}
    for filename in ("heroes.json", "augments.json", "hero_augments.json", "meta.json"):
        payload = read_json(f"{SOURCE}{patch_path}/{filename}")
        if not isinstance(payload, dict) or not payload:
            raise ValueError(f"{filename} is not a non-empty JSON object")
        payloads[filename] = payload

    patch_root.mkdir(parents=True, exist_ok=True)
    updates = {patch_root / name: json.dumps(payload, ensure_ascii=False, separators=(",", ":")) + "\n"
               for name, payload in payloads.items()}
    updates[ROOT / "latest.json"] = json.dumps(latest, ensure_ascii=False, indent=2) + "\n"
    for destination, content in updates.items():
        temporary = destination.with_suffix(destination.suffix + ".tmp")
        temporary.write_text(content, encoding="utf-8")
        temporary.replace(destination)
        print(f"Updated {destination.name}")

    print(f"Prepared patch {latest.get('patch', 'unknown')} ({latest.get('snapshot_at', 'unknown snapshot')})")


if __name__ == "__main__":
    main()
