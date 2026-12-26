#!/usr/bin/env python3
"""Derive the PR Artifacts probe variants from pr-artifacts-probe.html.

Writes, into the output directory (default: <repo>/.tmp/171-probe):

  pr-artifacts-probe.html       the base probe, unchanged
  pr-artifacts-probe-csp.html   with the CSP the real report will carry
                                (architecture.md §3.4): only the embedded
                                <style> and <script> are allowed, by sha256 hash
  pr-artifacts-probe-1mb.html   base probe padded to exactly 1 MiB
  pr-artifacts-probe-3mb.html   ... 3 MiB
  pr-artifacts-probe-4mb.html   ... 4 MiB

The padding is hidden text (<div hidden>) before the end marker, so a body
that was cut short shows no "END OF DOCUMENT" line.

Usage: python3 -I docs/features/171-html-output/probe/make-variants.py [out-dir]
"""
import base64
import hashlib
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parents[3]
SOURCE = HERE / "pr-artifacts-probe.html"
MIB = 1024 * 1024
BASE_LABEL = "Variant: <b>base</b> (no CSP meta, no padding)"


def sha256_of(tag: str, html: str) -> str:
    m = re.search(rf"<{tag}>(.*?)</{tag}>", html, re.S)
    if not m:
        sys.exit(f"no <{tag}> element in {SOURCE}")
    if len(re.findall(rf"<{tag}>", html)) != 1:
        sys.exit(f"expected exactly one <{tag}> element in {SOURCE}")
    digest = hashlib.sha256(m.group(1).encode("utf-8")).digest()
    return "'sha256-" + base64.b64encode(digest).decode() + "'"


def relabel(html: str, label: str) -> str:
    if BASE_LABEL not in html:
        sys.exit("variant label not found in the probe")
    return html.replace(BASE_LABEL, label).replace(
        "<title>tfplan2md 2.0 — PR Artifacts probe</title>",
        f"<title>tfplan2md 2.0 — PR Artifacts probe ({re.sub('<[^>]+>', '', label)})</title>")


def padded(html: str, target: int, label: str) -> str:
    html = relabel(html, label)
    head, tail = html.split("<!--PADDING-->")
    opening, closing = '<div hidden id="padding">\n', "</div>\n"
    line = "Padding resource azurerm_resource_group.padding_0000000 - known after apply. \n"
    room = target - len((head + opening + closing + tail).encode("utf-8"))
    if room < 0:
        sys.exit(f"probe is already larger than {target} bytes")
    body = (line * (room // len(line) + 1))[:room]
    out = head + opening + body + closing + tail
    assert len(out.encode("utf-8")) == target, len(out.encode("utf-8"))
    return out


def main() -> None:
    out_dir = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else REPO / ".tmp" / "171-probe"
    out_dir.mkdir(parents=True, exist_ok=True)
    html = SOURCE.read_text(encoding="utf-8")
    if "<!--CSP-->" not in html or "<!--PADDING-->" not in html:
        sys.exit("probe lacks the <!--CSP--> or <!--PADDING--> marker")

    variants = {"pr-artifacts-probe.html": html}

    csp = ("default-src 'none'; img-src data:; "
           f"style-src {sha256_of('style', html)}; script-src {sha256_of('script', html)}; "
           "base-uri 'none'; form-action 'none'")
    variants["pr-artifacts-probe-csp.html"] = relabel(
        html.replace("<!--CSP-->", f'<meta http-equiv="Content-Security-Policy" content="{csp}">'),
        "Variant: <b>csp</b> (the report's CSP meta: hashed &lt;style&gt;/&lt;script&gt; only)")

    for mib in (1, 3, 4):
        variants[f"pr-artifacts-probe-{mib}mb.html"] = padded(
            html, mib * MIB, f"Variant: <b>{mib} MiB</b> ({mib * MIB:,} bytes, hidden-text padding)")

    for name, text in variants.items():
        path = out_dir / name
        path.write_text(text, encoding="utf-8", newline="\n")
        print(f"{path.stat().st_size:>9,} bytes  {path}")


if __name__ == "__main__":
    main()
