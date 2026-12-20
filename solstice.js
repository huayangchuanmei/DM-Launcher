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
 let snow=!motion.matches,wind=0,lastX=pet.offsetLeft,tail=6,meal=0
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
   g.beginPath();g.arc(f[0]*w,f[1]*h,1.8*r,0,7);g.fill()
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
 function scarf(n,bob){
  const t=motion.matches?0:performance.now()/370
  const dx=pet.offsetLeft-lastX;lastX=pet.offsetLeft
  const target=dx? -Math.sign(dx)*8:5.6
  tail=motion.matches?6:tail+(target-tail)*.17
  ctx.save();ctx.scale(12,12);ctx.translate(18,11+bob)
  ctx.lineCap='round';ctx.lineJoin='round'
  function stroke(color,width,points){
   ctx.strokeStyle=color;ctx.lineWidth=width;ctx.beginPath()
   points.forEach(([x,y],i)=>i?ctx.lineTo(x,y):ctx.moveTo(x,y));ctx.stroke()
  }
  const side=tail<0?-1:1
  const points=Array.from({length:16},(_,i)=>{
   const p=i/15
   return [side*3+tail*p,p*(4-Math.abs(tail)*.5+1.1*Math.sin(t-3*p))]
  })
  stroke('#84172d',2.6,points);stroke('#e73538',2.05,points)
  const [x,y]=points[15]
  for(let j=-1;j<=1;j++)stroke('#bf182a',.38,[[x,y+j*.66],[x+side*1.4,y+j*.8+.45]])
  stroke('#981427',3.2,[[-4,-.1],[0,.6],[4,-.1]])
  stroke('#ef3739',2.6,[[-4,-.32],[0,.33],[4,-.32]])
  for(let j=-2;j<=2;j++){
   const x=j*2+.28*Math.sin(n*Math.PI/24),y=.34-Math.abs(j)*.16
   for(let k=0;k<3;k++){
    const a=k*Math.PI/3,u=Math.sin(a)*.65,v=Math.cos(a)*.65
    stroke('#fff2c9',.22,[[x-u,y-v],[x+u,y+v]])
   }
  }
  if(performance.now()<meal){
   const y=motion.matches?5:6-3*Math.sin(Math.PI*(meal-performance.now())/1800)
   ctx.font='7px "Segoe UI Emoji",sans-serif';ctx.textAlign='center';ctx.fillText('🥟',0,y)
  }
  ctx.restore()
 }
 winter={scarf,messages:['冬至快乐，吃饺子啦！','围脖暖暖的，谢谢你！','今天的长夜，陪你一起玩。']}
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
