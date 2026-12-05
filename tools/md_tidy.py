# Makes README.md render the same in GitHub and in Python-Markdown (used for README.pdf):
# nested list items get 4-space indentation, and every list is preceded by a blank line.
import pathlib
import re

p = pathlib.Path(__file__).resolve().parents[1] / 'README.md'
lines = p.read_text(encoding='utf-8').split('\n')
out, in_code = [], False
item = re.compile(r'^(\s*)([-*]|\d+\.)\s')
for line in lines:
    if line.startswith('```'):
        in_code = not in_code
    m = None if in_code else item.match(line)
    if m:
        indent = len(m.group(1))
        if 0 < indent < 4:
            line = '    ' + line.lstrip()
        prev = out[-1] if out else ''
        if prev.strip() and not item.match(prev) and not prev.startswith(' ') and not prev.startswith('|'):
            out.append('')
    out.append(line)
p.write_text('\n'.join(out), encoding='utf-8')
print('ok')
