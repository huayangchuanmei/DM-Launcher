from pathlib import Path
from html.parser import HTMLParser
from PIL import Image
import json, hashlib, html, re, base64, io
ROOT=Path(__file__).resolve().parents[1]
BASE=ROOT/'docs/design'
OUT=BASE/'catalog'
class Sections(HTMLParser):
 def __init__(self): super().__init__();self.title='';self.in_h=False;self.rows=[]
 def handle_starttag(self,tag,attrs):
  a=dict(attrs)
  if tag=='h2': self.in_h=True;self.title=''
  if tag=='img': self.rows.append((self.title,a['src']))
 def handle_endtag(self,tag):
  if tag=='h2':self.in_h=False
 def handle_data(self,data):
  if self.in_h:self.title+=data
parser=Sections();parser.feed((BASE/'reviewed/index.html').read_text(encoding='utf-8-sig'))
titles={file:title for title,file in parser.rows}
for name in ['expanded-manifest.json','storage-recovery-manifest.json']:
 data=json.loads((BASE/'reviewed'/name).read_text(encoding='utf-8-sig'))
 if isinstance(data,list):
  for item in data:
   if 'file' in item: titles.setdefault(item['file'],item.get('title',item['file']))
groups=[('首页与首次使用',list(range(59,62))+list(range(74,80))),('实例与安装',[1,4,28,29,30,31,32,33,50,51,52,53,54,55,56,73]),('联机与房间',list(range(2,4))+list(range(5,25))),('资源与下载',[25,26,27,62]),('账号与身份',[34,35,36,63,64,67]),('游戏与Java设置',[37,38,39,65,66,68,69,80]),('网络与存储',list(range(40,47))),('外观与启动器',[57,58,70,71,72]),('诊断与维护',[47,48,49])]
def group(n):return next((g for g,ids in groups if n in ids),'其他')
records=[]
for p in sorted((BASE/'reviewed').glob('*.png')):
 m=re.match(r'(\d+)',p.name)
 if not m:continue
 n=int(m[1]); is_old=(p.stem+'-v2.png') in [q.name for q in (BASE/'reviewed').glob('*.png')]
 status='历史旧稿' if is_old or n in [7,8,9] else '当前参考'
 title=titles.get(p.name,p.stem)
 im=Image.open(p)
 records.append(dict(key=f'{n:02d}'+('-v2' if '-v2' in p.name else ''),number=n,title=title,group=group(n),status=status,file='../reviewed/'+p.name,width=im.width,height=im.height,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),note='按原比例显示；图中文字与示例数据不作为真实状态。'))
root_titles={
'home-approved-reference.png':('H0','首页全景与三面板 · 已确认母版','首页与首次使用','视觉母版'),
'home-account-login-concept.png':('H1','首页账号登录补充','首页与首次使用','补充参考'),
'exec-33f67037-ce72-4fcf-b40c-0c1c08db39a8.png':('M0','精修实例与联机 · 内页母版','实例与安装','视觉母版'),
'exec-1721edf7-403b-4645-be53-242a55c660ef.png':('M1','资源中心 · 精修列表','资源与下载','补充参考'),
'exec-ac6ddd85-c2b7-4b64-a6bc-263a541f25a7.png':('M2','房间详情 · 精修布局','联机与房间','补充参考'),
'exec-d5f71822-71c7-40af-819e-b6c25c3821e4.png':('M3','下载与外观 · 精修布局','外观与启动器','补充参考'),
'exec-4ebd8534-e51a-4c7c-8f0e-04638a31363a.png':('M4','资源详情与数据包管理','资源与下载','补充参考'),
'exec-ae41f8c4-705b-44a9-bad2-a0a4918a2489.png':('M5','账号管理 · 精修布局','账号与身份','补充参考'),
'exec-91b52044-ff97-4f69-a575-d29014f770a7.png':('A1','Java与网络 · 早期探索','网络与存储','历史旧稿'),
'exec-7b4222e3-0a37-42ea-8e64-12216ed7532f.png':('A2','资源下载外观账号 · 早期总览','其他','历史旧稿'),
'exec-b90b2a8e-4ea1-4482-91c4-24912361ce53.png':('A3','资源与设置 · 二级页总览','其他','历史旧稿'),
'exec-df4b80a0-edb0-4ed2-a20f-28bf1d0033dc.png':('A4','启动与联机 · 早期总览','其他','历史旧稿'),
'exec-fd17b1d9-66ac-4278-b060-e0d679701ef5.png':('A5','通用弹窗 · 早期总览','其他','历史旧稿')}
for filename,(key,title,g,status) in root_titles.items():
 p=BASE/filename;im=Image.open(p)
 records.append(dict(key=key,number=0,title=title,group=g,status=status,file='../'+filename,width=im.width,height=im.height,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),note='多页拼图保留完整比例；仅对应区域作为布局参考。' if key.startswith(('M','A')) else '保留已批准构图，后续状态变化参照编号页。'))
for p in sorted((BASE/'complete').glob('*.png')):
 im=Image.open(p);records.append(dict(key='C'+p.stem[:2],number=0,title=p.stem,group='早期覆盖总览',status='历史旧稿',file='../complete/'+p.name,width=im.width,height=im.height,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),note='状态覆盖拼图，不作为逐页复刻母版。'))
for p in sorted((BASE/'fixed').glob('*.png')):
 im=Image.open(p);records.append(dict(key='F'+p.stem[:2],number=0,title={'01':'环境准备 · 尺寸校对','02':'建立连接 · 尺寸校对','03':'等待游戏确认 · 尺寸校对','04':'访客房间 · 尺寸校对'}.get(p.stem[:2],p.stem),group='联机尺寸校对',status='补充参考',file='../fixed/'+p.name,width=im.width,height=im.height,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),note='固定尺寸派生校对稿；不替代原图视觉母版。'))
OUT.mkdir(exist_ok=True)
(OUT/'manifest.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf-8')
# Keep the distributed preview self-contained: app previews may not expose sibling paths.
def jpeg_uri(image):
 stream=io.BytesIO()
 image.convert('RGB').save(stream,format='JPEG',quality=85,optimize=True)
 return 'data:image/jpeg;base64,'+base64.b64encode(stream.getvalue()).decode('ascii')
preview_records=[]
for record in records:
 with Image.open(OUT/record['file']) as original:
  thumbnail=original.copy()
  thumbnail.thumbnail((480,360))
  preview_records.append(dict(record,thumbnail=jpeg_uri(thumbnail),preview=jpeg_uri(original),previewWidth=original.width,previewHeight=original.height))
# Embed data so the atlas also works directly from a local file, without a server.
page='''<!doctype html><html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>DM · 设计总图册</title><style>
*{box-sizing:border-box}body{margin:0;background:#edf3fc;color:#172b4d;font:14px 'Microsoft YaHei UI',sans-serif}header{padding:30px 36px 20px;background:#fff;border-bottom:1px solid #dce6f4}h1{font-size:28px;margin:0 0 10px}p{line-height:1.8;color:#58708f;margin:8px 0}main{padding:24px 36px}.filters{display:flex;gap:12px;align-items:center;flex-wrap:wrap;position:sticky;top:0;background:#edf3fcf5;padding:14px 0;z-index:1}input,select,button{font:inherit;padding:10px 14px;border:1px solid #c1d2e8;border-radius:8px;background:white;color:#172b4d}input{width:300px}button{cursor:pointer}a{color:#176fe5}#grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(310px,1fr));gap:20px;margin:18px 0}article{padding:12px;background:#fff;border:1px solid #dce6f4;border-radius:12px}article img{width:100%;height:230px;object-fit:contain;background:#eaf1fb;display:block}article h2{font-size:16px;margin:12px 0 8px}small{color:#64748b}.badge{color:#176fe5;font-size:12px}dialog{width:min(96vw,1450px);height:94vh;border:0;border-radius:16px;padding:18px;background:#edf3fc}dialog::backdrop{background:#071d3dcc}.viewerhead{display:flex;gap:12px;align-items:center;margin-bottom:12px}.viewerhead strong{flex:1}.frame{height:calc(100% - 95px);display:flex;justify-content:center;align-items:center;overflow:auto}.frame img{max-width:100%;max-height:100%;object-fit:contain}.raw img{max-width:none;max-height:none}nav a{margin-right:16px}label{display:flex;align-items:center;gap:8px}label input{width:auto}#empty{display:none}</style></head><body><header><h1>DM 联机启动器 · 设计总图册</h1><p>先对照设计，再实现软件。112张预览图已内置在本文件中，无需读取外部图片。预览使用压缩图片，尺寸与比例保持不变；原PNG文件未修改。</p><nav><a href="implementation-map.md">逐页实现对照表</a><a href="verification/comparison.html">当前软件与设计对照</a><a href="../ui-baseline.md">统一尺寸规范</a><a href="../reviewed/home-carousel-spec.md">轮播交互规则</a><a href="../multiplayer-flow.html">联机交互样稿</a></nav><p>采用关系：首页 H0 保留全景构图，74 增加轮播，61 作为无实例状态；内页 M0 统一外壳，编号单页补充具体内容。44/50/53/54/55/56 使用 v2。07—09 是重复续图，10—12 保留原流程。业务与生成偏差以规范为准。</p></header><main><div class="filters"><input id="search" aria-label="搜索设计" placeholder="搜索编号、页面或关键词"><select id="group" aria-label="模块"><option value="">所有模块</option></select><label><input type="checkbox" id="archive">显示历史旧稿</label><button id="reset">清除筛选</button><span id="count" role="status"></span></div><div id="grid"></div><p id="empty">没有匹配设计，请调整筛选条件。</p></main><dialog id="viewer"><div class="viewerhead"><button id="prev" aria-label="上一张">←</button><strong id="title"></strong><button id="next" aria-label="下一张">→</button><button id="raw">预览实际尺寸 / 适应窗口</button><button id="close">关闭 Esc</button></div><div class="frame" id="frame"><img id="large" alt=""></div><p id="meta"></p></dialog><script>
const records=__DATA__;
const $=id=>document.getElementById(id);let visible=[],current=0;
for(const name of [...new Set(records.map(r=>r.group))]){const o=document.createElement('option');o.textContent=name;o.value=name;$('group').append(o)}
function render(){const q=$('search').value.trim().toLowerCase();visible=records.filter(r=>($('archive').checked||r.status!=='历史旧稿')&&(!$('group').value||r.group===$('group').value)&&[r.key,r.title,r.group,r.file].join(' ').toLowerCase().includes(q));$('grid').replaceChildren();visible.forEach((r,i)=>{const a=document.createElement('article');const b=document.createElement('button');b.style.cssText='padding:0;border:0;width:100%;display:block';b.setAttribute('aria-label','查看 '+r.title);const img=document.createElement('img');img.src=r.thumbnail;img.alt=r.title;img.loading='lazy';b.append(img);b.onclick=()=>open(i);const h=document.createElement('h2');h.textContent=r.key+' · '+r.title;const tag=document.createElement('p');tag.className='badge';tag.textContent=r.group+' · '+r.status;const m=document.createElement('small');m.textContent=r.width+' × '+r.height+' · 图片已内置';a.append(b,h,tag,m);$('grid').append(a)});$('count').textContent=visible.length+' / '+records.length+' 张';$('empty').style.display=visible.length?'none':'block'}
function show(){const r=visible[current];$('title').textContent=r.key+' · '+r.title;$('large').src=r.preview;$('large').alt=r.title;$('meta').textContent=r.width+' × '+r.height+' · '+r.status+' · '+r.note;$('frame').classList.remove('raw')}
function open(i){current=i;show();$('viewer').showModal()}
$('prev').onclick=()=>{current=(current+visible.length-1)%visible.length;show()};$('next').onclick=()=>{current=(current+1)%visible.length;show()};$('raw').onclick=()=>$('frame').classList.toggle('raw');$('close').onclick=()=>$('viewer').close();$('viewer').addEventListener('keydown',e=>{if(e.key==='ArrowLeft')$('prev').click();if(e.key==='ArrowRight')$('next').click()});for(const id of ['search','group','archive'])$(id).addEventListener('input',render);$('reset').onclick=()=>{$('search').value='';$('group').value='';$('archive').checked=false;render()};render();
</script></body></html>'''
built_page=page.replace('__DATA__',json.dumps(preview_records,ensure_ascii=False).replace('</','<\\/'))
(OUT/'index.html').write_text(built_page,encoding='utf-8')
(OUT/'design-catalog-embedded.html').write_text(built_page,encoding='utf-8')
statuses=json.loads((OUT/'implementation-status.json').read_text(encoding='utf-8')) if (OUT/'implementation-status.json').exists() else {}
lines=['# 设计 → 软件逐页对照表','','设计母版与状态按原图整理；“待还原”表示尚未通过同尺寸截图对照，不表示功能已完成。','','|编号|模块|页面 / 状态|采用版本|界面还原|','|---|---|---|---|---|']
for r in records:
 lines.append(f"|{r['key']}|{r['group']}|[{r['title']}]({r['file']})|{r['status']}|{'不纳入当前实现' if r['status']=='历史旧稿' else statuses.get(r['key'],'待还原与截图对照')}|")
lines+=['','## 实现顺序','','1. 共用窗口、导航、首页全景、三面板与空态（H0 / 61 / 74）。','2. 实例与安装（M0 / 01 / 04 / 28—33 / 50—56）。','3. 联机大厅、房主/访客及完整流程（02—24）。','4. 资源与下载（M1 / 25—27 / 62）。','5. 账号、设置、外观与维护（34—49 / 57—73 / 75—80）。','','## 统一处理','','- 1120×760 为逻辑设计画布；不同尺寸原图等比映射，不拉伸整图。','- 原图保留不改；公共控件差异先遵循 ui-baseline.md，再记录必要设计调整。','- 轮播内容及后台上传最后接入；先实现空配置状态，不虚构推荐图片和公共数据。','- 软件必须用原生控件重建，不能用整张设计图冒充可操作界面。','- 每页记录参考图、实际截图、差异与交互检查；没有截图不得标注 1:1 验收通过。']
(OUT/'implementation-map.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
print(f'Catalog: {len(records)} images, {sum(r["status"]!="历史旧稿" for r in records)} current/master/supplement, {sum(r["status"]=="历史旧稿" for r in records)} archived')
assert len({r['key'] for r in records})==len(records)
assert all((OUT/r['file']).exists() for r in records)
