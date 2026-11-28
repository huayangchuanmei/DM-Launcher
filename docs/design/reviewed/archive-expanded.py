"""Archive one completed image and checkpoint the design index."""
from pathlib import Path
import hashlib, json, re, struct, sys

out = Path(__file__).resolve().parent
specfile = out / 'expanded-generation-prompts.json'
specdoc = json.loads(specfile.read_text(encoding='utf-8'))
spec = next(s for s in specdoc['screens'] if str(s['id']) == sys.argv[1])
generated = Path('C:/Users/Administrator/.codex/generated_images/01a1a71b-6d17-7f01-9004-44d9a38a7122')
source = Path(sys.argv[2]) if len(sys.argv) > 2 else max(generated.glob('*.png'), key=lambda p: p.stat().st_mtime_ns)
data = source.read_bytes()
assert data[:8] == b'\x89PNG\r\n\x1a\n', source
target = out / spec['file']
if target.exists():
    assert target.read_bytes() == data, f'Refusing overwrite: {target}'
else:
    target.write_bytes(data)
w, h = struct.unpack('>II', data[16:24])
record = {**spec, 'status': 'generated-concept', 'source': str(source), 'width': w, 'height': h, 'sha256': hashlib.sha256(data).hexdigest()}
record['review'] = sys.argv[3] if len(sys.argv) > 3 else '人工复核后按概念图归档；待统一组件及真实交互验收。'
manifestfile = out / 'expanded-manifest.json'
manifest = json.loads(manifestfile.read_text(encoding='utf-8')) if manifestfile.exists() else []
assert not any(m['source'] == str(source) and m['id'] != spec['id'] for m in manifest), 'Source already assigned to another screen'
manifest = [m for m in manifest if m['id'] != spec['id']] + [record]
manifestfile.write_text(json.dumps(sorted(manifest, key=lambda m: m['id']), ensure_ascii=False, indent=2), encoding='utf-8')
index = out / 'index.html'
html = index.read_text(encoding='utf-8')
block = f'<section id="{spec["id"]}"><h2>{spec["title"]}</h2><p>概念稿 · 原图{w}×{h} · 固定1120×760等比预览 · 示例数据，真实功能另行验证</p><a href="{spec["file"]}"><img src="{spec["file"]}" alt="{spec["title"]}"></a></section>\n'
if spec.get('replaces'):
    pattern = r'<section\b[^>]*>(?:(?!</section>).)*?src="' + re.escape(spec['replaces']) + r'"(?:(?!</section>).)*?</section>'
    html, count = re.subn(pattern, lambda _: block, html, flags=re.S)
    assert count == 1 or f'src="{spec["file"]}"' in html, 'Original index entry missing'
elif f'src="{spec["file"]}"' not in html:
    html += block
index.write_text(html, encoding='utf-8')
assert 'width:1120px;height:760px' in html and 'object-fit:contain' in html
for src in re.findall(r'<img[^>]+src="([^"]+)"', html):
    assert (out / src).is_file(), src
assert target.read_bytes() == data
print(f'Archived {spec["id"]}: {target.name}, {w}x{h}; original intact; index valid. Completed {len(manifest)} screens.')
