(()=>{
 const end=Date.parse('2026-12-23T00:00:00+08:00')
 if(Date.now()>=end)return
 const style=document.createElement('style')
 style.textContent=`
 .winter h1 span{background:linear-gradient(110deg,#0088f8,#6835fa);background-clip:text;color:transparent}
 .winter h1:before{content:"冬至";display:block;width:max-content;font:700 18px/1.3 SimSun,serif;color:white;background:#bd2924;border:2px solid #fff6e5;outline:1px solid #b22d29;border-radius:6px;letter-spacing:3px;padding:4px 6px 4px 9px;margin-bottom:15px;box-shadow:0 4px 10px #94252124}
 .winter.cabin:before{background:linear-gradient(90deg,#f7fbff54,#f7fbffaf 34%,transparent 67%),linear-gradient(transparent 93%,#fff)}
 .winter>button{width:14%;right:21%;bottom:17%}
 .winter output{box-shadow:0 4px 20px #28385b28;color:#23355c;font-weight:600;bottom:104%}
 .winter .controls{z-index:3}
 .winter .snow{position:absolute;inset:0;margin:0;width:100%;height:100%;filter:none;pointer-events:none}
 .fest{position:absolute;right:4%;bottom:6%;z-index:3}
 .fest button{cursor:pointer;border:1px solid white;border-radius:24px;color:#25365b;background:#ffffffda;padding:9px 15px;font:600 14px system-ui;box-shadow:0 3px 14px #17205426}
 .fest button:hover{background:white}
 .fest .bowl{margin-right:8px}
 .winter:not(.cabin) .bowl{display:none}
 @media(max-width:850px){
 .winter h1:before{display:inline-block;vertical-align:middle;writing-mode:vertical-rl;font-size:14px;padding:5px 3px;margin:0 10px 5px 0}
 .winter.cabin:before{background:linear-gradient(#edf7ff calc(100% - 85vw),transparent calc(100% - 61vw)),linear-gradient(transparent 94%,white)}
 .winter>button{width:26%;right:31%;bottom:16vw}
 .winter .controls{left:10px;transform:none;bottom:12px}
 .fest{bottom:14px;right:10px}
 .fest button{padding:8px;font-size:13px}
 .winter output{font-size:13px}
 .winter .controls button{width:32px}
 .winter .controls span{min-width:58px}
 }
 @media(max-width:380px){.fest .bowl{display:none}}
 `
 document.head.append(style)
 const flurry=document.createElement('canvas'),group=document.createElement('div')
 group.className='fest'
 group.innerHTML='<button class="bowl">🥟 吃饺子</button><button aria-label="飘雪"></button>'
 flurry.className='snow';flurry.setAttribute('aria-hidden','true')
 hero.append(flurry,group)
 const [bowl,toggle]=group.children
 const g=flurry.getContext('2d')
 const flakes=Array.from({length:85},()=>[Math.random(),Math.random(),.4+Math.random()])
 let snow=!motion.matches,wind=0,lastX=pet.offsetLeft,tail=0,meal=0
 function switchSnow(){
  toggle.textContent=snow?'❄ 关雪':'❄ 飘雪'
  toggle.setAttribute('aria-pressed',String(snow))
  if(!snow)g.clearRect(0,0,flurry.width,flurry.height)
 }
 toggle.onclick=()=>{snow=!snow;switchSnow()}
 function preference(){snow=!motion.matches;switchSnow()}
 motion.addEventListener('change',preference)
 switchSnow()
 const breeze=e=>wind=Math.max(-2,Math.min(2,e.movementX*.12))
 hero.addEventListener('pointermove',breeze)
 const snowTimer=setInterval(()=>{
  if(!snow||!visible||document.hidden)return
  const w=hero.clientWidth,h=hero.clientHeight
  if(flurry.width!==w||flurry.height!==h){flurry.width=w;flurry.height=h}
  g.clearRect(0,0,w,h)
  wind*=.94
  for(const f of flakes){
   const r=f[2]
   f[0]=(1+f[0]+(wind+.45*Math.sin(f[1]*9+r*7))*r/w)%1
   f[1]=(f[1]+r/h)%1
   g.fillStyle='rgba(255,255,255,'+(f[0]<.52?.34:.82)+')'
   if(r<1.08){
    g.beginPath();g.arc(f[0]*w,f[1]*h,2.7*r,0,7);g.fill()
   }else{
    g.save()
    g.translate(f[0]*w,f[1]*h)
    g.rotate(f[1]*3+r)
    g.scale(r,r)
    g.strokeStyle=g.fillStyle
    g.lineWidth=1.25;g.lineCap='round'
    g.beginPath()
    for(let k=0;k<6;k++){
     g.moveTo(0,0);g.lineTo(0,6)
     g.moveTo(-1.65,3.2);g.lineTo(0,4.65);g.lineTo(1.65,3.2)
     g.rotate(Math.PI/3)
    }
    g.stroke();g.restore()
   }
  }
 },40)
 function greet(text){
  clearTimeout(timer);out.textContent=text
  timer=setTimeout(()=>out.textContent='',3000)
 }
 bowl.onclick=()=>{
  stopWalk();epoch=performance.now()+1800;meal=epoch
  greet(['好烫！呼——','给你留了一个！','冬至快乐，记得趁热吃！'][count++%3])
 }
 // Paint the knit in each skin face's own UV coordinates before lighting.
 const yarn={d:'#811c36',r:'#c42238',s:'#f04442',p:'#ff7060',w:'#ffebc8'}
 function pixels(rows,x=0,y=0){
  rows.forEach((row,j)=>{
   for(let i=0;i<row.length;i++)if(yarn[row[i]]){
    ctx.fillStyle=yarn[row[i]]
    ctx.fillRect(x+i/2,y+j/2,.52,.52)
   }
  })
 }
 function knit(id,x,y,w,h){
  if(id===0&&y===8){
   pixels(['rssssrrssrssssrr','ddrrrddrrddrrrdd'],0,7)
  }
  if(id!==1)return
  if(y===16){ctx.fillStyle=yarn.d;ctx.fillRect(0,0,w,h);return}
  if(y!==20)return
  const front=x===20,back=x===32
  if(front||back){
   const sway=motion.matches?0:Math.round(Math.sin(performance.now()/370)+tail*.45)
   const left=front?9:3
   const rows=['drrsrd','drssrd','drrsrd','drrsrd','drrsrd','drrsrd','drrsrd','drssrd','drssrd','drrrdd','.d.d.d']
   const edge=i=>(left+Math.round(i*sway/11))/2
   rows.forEach((row,i)=>pixels([row],edge(i),1+i/2))
   ctx.fillStyle=yarn.w
   const stitch=['...#...','.#.#.#.','..###..','#######','..###..','.#.#.#.','...#...']
   stitch.forEach((row,j)=>{
    for(let k=0;k<7;k++)if(row[k]==='#')ctx.fillRect(edge(6)+.36+k*.32,3+j*.32,.34,.34)
   })
   pixels(['drrrsssrrrsssrrd','rspsrspsrssrspsr','rsssrrssssrrrssr','rrrssrrrrrrssrrd','ddrrrssrrrssrddd','...dddddddddd...'])
   if(front)pixels(['drrsrd','rsppsr','rsssrd','drrrdd'],4.5,.75)
  }else pixels(['drrsrrrd','rsrssssr','rrrssrrr','ddrrrddd'])
 }
 // The far end starts behind the shoulders and trails the direction of travel.
 function trail(frame,bob){
  const dx=pet.offsetLeft-lastX
  lastX=pet.offsetLeft
  const top=frame.find(f=>f[0]===1&&f[2]===16)
  if(!top)return
  const t=motion.matches?0:performance.now()/300
  const target=motion.matches?0:Math.max(-12,Math.min(12,-dx*5))
  tail+=(target-tail)*.24
  const [, , , , , , , ,a,b,c,d]=top
  if(Math.abs(tail)<2)return
  const side=tail<0?-1:1
  ctx.save()
  ctx.scale(12,12)
  ctx.translate(6+(a+c)/2,.5+(b+d)/2+bob)
  for(let i=0;i<24;i++){
   const u=i/23
   const x=Math.round(2*(tail*u+side*2+u*Math.sin(t-3*u)))/2
   const y=Math.round(2*(u*(7-Math.abs(tail)*.41)+u*Math.sin(t-4*u)))/2
   pixels([i>21?'d.d.d':i===19||i===20?'dwwwd':'drsrd'],x-1.25,y)
  }
  ctx.restore()
 }
 function snack(bob){
  ctx.save();ctx.scale(12,12);ctx.translate(18,11+bob)
  if(performance.now()<meal){
   const y=motion.matches?5:6-3*Math.sin(Math.PI*(meal-performance.now())/1800)
   ctx.font='7px "Segoe UI Emoji",sans-serif';ctx.textAlign='center';ctx.fillText('🥟',0,y)
  }
  ctx.restore()
 }
 winter={knit,trail,snack,messages:['冬至快乐，吃饺子啦！','围脖暖暖的，谢谢你！','今天的长夜，陪你一起玩。']}
 hero.classList.add('winter')
 scenes.push(['solstice','冬至暖屋'])
 change(-1)
 greet(winter.messages[0])
 let alarm
 function check(){
  clearTimeout(alarm)
  const left=end-Date.now()
  if(left>0){alarm=setTimeout(check,Math.min(left,60000));return}
  winter=null;clearInterval(snowTimer);clearTimeout(timer);out.textContent=''
  hero.removeEventListener('pointermove',breeze)
  motion.removeEventListener('change',preference)
  document.removeEventListener('visibilitychange',check)
  window.removeEventListener('pageshow',check)
  window.removeEventListener('focus',check)
  group.remove();flurry.remove();style.remove()
  hero.classList.remove('winter','cabin')
  const seasonal=images[scenes.length-1]
  scenes.pop();images.length=scenes.length
  if(index===scenes.length||seasonal?.classList.contains('active')){
   ++requestId;index=0;images[0].classList.add('active');label.textContent=scenes[0][1];schedule()
  }
  seasonal?.remove()
  stopWalk();if(position&&!drag)settle(pet.offsetLeft,pet.offsetTop)
  if(skin.naturalWidth)paint(3)
 }
 document.addEventListener('visibilitychange',check)
 window.addEventListener('pageshow',check)
 window.addEventListener('focus',check)
 check()
})()

