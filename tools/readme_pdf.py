# README.md → README.pdf (GitHub-like look) via headless Chrome. Run: python tools/readme_pdf.py
import pathlib
import subprocess

import markdown

ROOT = pathlib.Path(__file__).resolve().parents[1]
CHROME = r'C:\Program Files\Google\Chrome\Application\chrome.exe'
CSS = """
@page { size: A4; margin: 14mm 14mm; }
body { font-family: "Segoe UI", sans-serif; font-size: 10pt; color: #1f2328; line-height: 1.5; }
h1 { font-size: 22pt; border-bottom: 1px solid #d0d7de; padding-bottom: 4px; }
h2 { font-size: 15pt; border-bottom: 1px solid #d0d7de; padding-bottom: 3px; margin-top: 22px; page-break-after: avoid; }
h3 { font-size: 12pt; margin-top: 16px; page-break-after: avoid; }
code { font-family: Consolas, monospace; font-size: 8.8pt; background: #eff1f3; padding: 1px 4px; border-radius: 4px; }
pre { background: #f6f8fa; padding: 9px 11px; border-radius: 6px; overflow: hidden; white-space: pre-wrap; page-break-inside: avoid; }
pre code { background: none; padding: 0; }
table { border-collapse: collapse; margin: 8px 0; page-break-inside: avoid; }
th, td { border: 1px solid #d0d7de; padding: 4px 9px; vertical-align: top; }
th { background: #f6f8fa; }
img { max-width: 100%; border: 1px solid #d0d7de; border-radius: 6px; margin: 4px 0; }
p > img { display: block; }
hr { border: 0; border-top: 1px solid #d0d7de; }
"""

md = (ROOT / 'README.md').read_text(encoding='utf-8')
body = markdown.markdown(md, extensions=['tables', 'fenced_code', 'toc'])
html = ROOT / 'tests' / 'readme_preview.html'
html.write_text(f'<!DOCTYPE html><html><head><meta charset="utf-8"><style>{CSS}</style></head>'
                f'<body>{body}</body></html>'.replace('src="docs/', 'src="../docs/'), encoding='utf-8')
subprocess.run([CHROME, '--headless=new', rf'--user-data-dir={ROOT}\tests\chrome_profile', '--disable-gpu',
                '--no-pdf-header-footer', f'--print-to-pdf={ROOT / "README.pdf"}', html.as_uri()],
               capture_output=True, timeout=120)
print(ROOT / 'README.pdf')
