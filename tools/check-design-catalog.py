from pathlib import Path
import json,re,subprocess,tempfile,hashlib,base64,io
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
base=ROOT/'docs/design/catalog'
records=json.loads((base/'manifest.json').read_text(encoding='utf-8'))
assert len(records)==112
assert len({r['key'] for r in records})==112
for record in records:
 p=base/record['file'];assert p.is_file(),p
 assert hashlib.sha256(p.read_bytes()).hexdigest()==record['sha256'],p
for number in [44,50,53,54,55,56]:
 current=[r for r in records if r['number']==number and r['status']=='当前参考']
 assert len(current)==1 and current[0]['key'].endswith('-v2'),number
assert all(r['status']=='历史旧稿' for r in records if r['number'] in [7,8,9])
page=(base/'index.html').read_text(encoding='utf-8')
embedded_match=re.search(r'const records=(\[[\s\S]*?\]);\s*const \$',page)
assert embedded_match, 'Missing embedded catalog records'
embedded=json.loads(embedded_match[1])
assert len(embedded)==len(records)
for record in embedded:
 for field in ['thumbnail','preview']:
  uri=record.get(field,'')
  assert uri.startswith('data:image/jpeg;base64,'),f'{record["key"]}: {field} still depends on a sibling file'
  with Image.open(io.BytesIO(base64.b64decode(uri.split(',',1)[1],validate=True))) as image:
   image.verify()
 assert record['previewWidth']==record['width'] and record['previewHeight']==record['height']
assert 'img.src=r.thumbnail' in page and "$('large').src=r.preview" in page
script=re.search(r'<script>([\s\S]*?)</script>',page)[1]
with tempfile.NamedTemporaryFile(suffix='.js',delete=False,mode='w',encoding='utf-8') as f:f.write(script);name=f.name
try:subprocess.run(['node','--check',name],check=True)
finally:Path(name).unlink()
for filename in ['index.html','verification/comparison.html']:
 for href in re.findall(r'(?:href|src)="([^"]+)"',(base/filename).read_text(encoding='utf-8-sig')):
  if not href.startswith(('http:','https:','data:','#')):assert (base/filename).parent.joinpath(href).exists(),href
print('PASS: 112 catalog images, SHA256 integrity, replacement rules, local links, 224 embedded decodable previews, script syntax')
