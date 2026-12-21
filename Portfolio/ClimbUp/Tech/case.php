<?php if ( 'climbup' === $slug ) : ?>
<section id="cu-tech" aria-labelledby="cu-tech-title">
<h2 id="cu-tech-title"><span class="lang-en">Behind the game</span><span class="lang-ru">Как устроена игра</span></h2>
<details open>
<summary><svg viewBox="0 0 24 24"><path d="M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 17h7m-3.5-3.5v7"/></svg><span class="lang-en">Level editor</span><span class="lang-ru">Редактор уровней</span></summary>
<div class="cu-body">
<p><span class="lang-en">I built a Unity editor window to lay out platforms, place keys and link switches to disappearing tiles. Each world has its own tile palette.</span><span class="lang-ru">В редакторе Unity я собираю платформы из тайлов, расставляю ключи и связываю кнопки с исчезающими опорами. У каждого мира своя палитра тайлов.</span></p>
<p><span class="lang-en">On level 01, the red line shows the route to the flag. Green branches lead to the keys. The editor estimates which holds are reachable. I then test the route with the player controller.</span><span class="lang-ru">На первом уровне красная линия показывает путь к флагу, зелёные ветки ведут к ключам. Редактор оценивает, до каких опор можно дотянуться. Затем я проверяю маршрут с игровым контроллером.</span></p>
<div class="cu-editor">
<a href="<?php echo esc_url( $img_uri ); ?>climb-level-editor.png" target="_blank" rel="noopener"><img src="<?php echo esc_url( $img_uri ); ?>climb-level-editor.png" loading="lazy" width="460" height="880" alt="Unity Level Editor"></a>
<a href="<?php echo esc_url( $img_uri ); ?>climb-level-map.png" target="_blank" rel="noopener"><img src="<?php echo esc_url( $img_uri ); ?>climb-level-map.png" loading="lazy" width="1120" height="880" alt="Unity Scene View · 01"></a>
</div>
</div></details>
<details open>
<summary><svg viewBox="0 0 24 24"><rect x="3" y="6" width="18" height="14" rx="4"/><path d="M12 2v4M8 11v2m8-2v2m-6 3h4"/></svg><span class="lang-en">Playtesting with a bot</span><span class="lang-ru">Тестирование уровней ботом</span></summary>
<div class="cu-body">
<p><span class="lang-en">The bot reads the level geometry and moves the same two hand controls as the player. I compare runs to tune time limits and check whether the bot can reach the next hold before a platform disappears.</span><span class="lang-ru">Бот анализирует геометрию уровня и управляет теми же двумя руками, что и игрок. По результатам прогонов я настраиваю лимиты времени и проверяю, успевает ли бот перехватить опору до исчезновения платформы.</span></p>
<p><span class="lang-en">Compare two recordings of level 01. The finish run picks up one key along the way. Getting all three requires a detour to the left, then a crossing to the right.</span><span class="lang-ru">Сравни две записи первого уровня. По пути к флагу бот подбирает один ключ. Чтобы собрать все три, он сначала уходит влево, а затем пересекает уровень вправо.</span></p>
<div class="cu-modes"><button type="button" aria-pressed="true"><span class="lang-en">All keys + finish</span><span class="lang-ru">Все ключи и финиш</span></button><button type="button" aria-pressed="false"><span class="lang-en">Finish</span><span class="lang-ru">До финиша</span></button></div>
<div class="cu-demo">
<video controls playsinline muted preload="none" width="1440" height="810" poster="<?php echo esc_url( $img_uri ); ?>climb-test-keys.jpg" src="<?php echo esc_url( $img_uri ); ?>climb-test-keys.mp4"></video>
<div class="cu-plot"><svg viewBox="0 0 320 278" role="img" aria-label="01"></svg></div>
<div class="cu-stats" aria-live="polite">
<div><span class="lang-en">Time</span><span class="lang-ru">Время</span><strong></strong></div><div><span class="lang-en">Grips</span><span class="lang-ru">Захваты</span><strong></strong></div><div><span class="lang-en">Keys</span><span class="lang-ru">Ключи</span><strong></strong></div>
</div>
<small><span class="lang-en">The diagram connects recorded hand positions. Blue marks the left hand and red the right. Scrub the video to follow each move. The Russian developer panel shows the level, objective, input mode and live test stats. FPS reflects the recording session in Unity.</span><span class="lang-ru">Схема соединяет записанные позиции рук. Синим отмечена левая рука, красным — правая. Перематывай видео, чтобы проследить за движениями. Справа видны уровень, цель, режим ввода и текущие показатели теста. FPS относится к записи в Unity.</span></small></div>
</div></details>
<details><summary><svg viewBox="0 0 24 24"><circle cx="5" cy="8" r="3"/><circle cx="19" cy="8" r="3"/><path d="M5 11q7 19 14 0"/></svg><span class="lang-en">Physics and controls</span><span class="lang-ru">Физика и управление</span></summary><div class="cu-body"><p><span class="lang-en">When one hand lets go, the body swings from the other grip. The angle of the swing changes what the free hand can reach. Players drag the hand pads with a mouse or use a separate thumbstick for each hand on a phone.</span><span class="lang-ru">Когда одна рука отпускает опору, тело раскачивается на второй. От угла раскачивания зависит, куда дотянется свободная рука. На компьютере игрок перетаскивает пэды мышью, на телефоне каждой руке соответствует свой стик.</span></p></div></details>
<details><summary><svg viewBox="0 0 24 24"><circle cx="4" cy="17" r="2"/><circle cx="12" cy="6" r="2"/><circle cx="20" cy="14" r="2"/><path d="M5 15l6-7m3-1 5 5"/></svg><span class="lang-en">Procedural animation</span><span class="lang-ru">Процедурная анимация</span></summary><div class="cu-body"><p><span class="lang-en">I use a two-bone inverse kinematics solver for each arm. The hand follows the grip while the elbow bends with the turning torso. A separate wrist adjustment aligns the palm with the hold.</span><span class="lang-ru">Для каждой руки я рассчитываю положение плеча и предплечья методом обратной кинематики. Кисть следует за точкой захвата, а направление сгиба локтя меняется при повороте корпуса. Отдельно подстраивается разворот ладони.</span></p></div></details>
<details><summary><svg viewBox="0 0 24 24"><path d="M12 2l10 6-10 6L2 8zM2 12l10 6 10-6M2 16l10 6 10-6"/></svg><span class="lang-en">Progress and character customization</span><span class="lang-ru">Прогресс и гардероб</span></summary><div class="cu-body"><p><span class="lang-en">Each level tracks three goals independently. A player can finish quickly on one attempt and collect all the keys on another. First-time goals award bonus coins. The wardrobe previews changes across six slots and saves the outfit and purchases together.</span><span class="lang-ru">Игра хранит три цели уровня независимо. Можно сначала пройти маршрут на время, а в другой попытке собрать все ключи. За первое выполнение целей игрок получает бонусные монеты. В гардеробе можно примерить вещи в шести слотах и сохранить образ вместе с покупками.</span></p></div></details>
<div class="cu-stack"><b><span class="lang-en">Technologies</span><span class="lang-ru">Технологии</span></b><span>Unity 6</span><span>C#</span><span>WebGL</span><span>Physics</span><span>Inverse Kinematics</span><span>Editor Tools</span><span>JavaScript</span></div>
</section>
<style>
#cu-tech{max-width:960px;margin:40px auto;color:#eeeafa;line-height:1.55}
#cu-tech h2{font:700 clamp(24px,4vw,36px)/1.2 var(--font-display,sans-serif);margin:0 0 20px}
#cu-tech details{background:#10101f;border:1px solid #2c2347;border-radius:16px;margin-bottom:12px}
#cu-tech summary{display:flex;align-items:center;gap:14px;padding:20px;cursor:pointer;font-size:clamp(16px,2vw,20px);font-weight:700;list-style:none}
#cu-tech summary::-webkit-details-marker{display:none}
#cu-tech summary svg{width:24px;flex:none;stroke:#ad86ff;stroke-width:1.7;fill:none;stroke-linecap:round;stroke-linejoin:round}
#cu-tech summary:after{content:'+';margin-left:auto;color:#ad86ff;font:24px sans-serif}
#cu-tech details[open] summary:after{content:'−'}
#cu-tech .cu-body{padding:0 22px 22px;color:#bfbed6}
#cu-tech p{margin:0 0 12px}
#cu-tech .cu-editor{display:grid;grid-template-columns:460fr 1120fr;gap:10px;margin-top:20px}
#cu-tech img,#cu-tech video{display:block;width:100%;height:auto;border-radius:10px}
#cu-tech img{cursor:zoom-in}
#cu-tech .cu-modes,#cu-tech .cu-stack{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin:20px 0 14px}
#cu-tech button,#cu-tech .cu-stack>span{border-radius:20px;border:1px solid #413361;background:#19162c;color:#ded6f7;padding:7px 14px;font-size:14px}
#cu-tech button{font:inherit;cursor:pointer}
#cu-tech button[aria-pressed=true]{background:#6840cb;color:white;border-color:#9673ed}
#cu-tech button:hover{border-color:white}
#cu-tech .cu-stack>span{font-size:13px}
#cu-tech .cu-demo{display:grid;grid-template-columns: minmax(0,1fr) 32%;gap:16px;align-items:center}
#cu-tech video{grid-column:1/-1;background:#080815}
#cu-tech .cu-plot{grid-column:2;grid-row:2/4;background:#090914;border-radius:10px}
#cu-tech .cu-plot svg{display:block;width:100%}
#cu-tech .cu-stats{display:grid;grid-template-columns:repeat(3,1fr);text-align:center;font-size:14px}
#cu-tech .cu-stats strong{display:block;color:white;font-size:clamp(17px,2.4vw,26px)}
#cu-tech small{display:block;font-size:14px}
@media(max-width:640px){
#cu-tech summary{padding:15px;gap:9px}
#cu-tech .cu-body{padding:0 12px 14px;font-size:15px}
#cu-tech .cu-editor{grid-template-columns:1fr}
#cu-tech .cu-editor a:first-child{width:65%;margin:auto}
#cu-tech .cu-demo{display:flex;flex-direction:column}
#cu-tech .cu-stats{width:100%;order:1}
#cu-tech .cu-plot{width:80%;order:2}
#cu-tech small{order:3}
#cu-tech button{font-size:13px;padding:8px}
}
</style>

<script>
(()=>{
const root=document.querySelector('#cu-tech'), v=root.querySelector('video'), base=v.src.slice(0,v.src.lastIndexOf('/')+1);
const buttons=root.querySelectorAll('button'), stats=root.querySelectorAll('strong'), plot=root.querySelector('.cu-plot svg');
const runs=[{"time": 26.8006, "grips": 14, "keys": 3, "items": [[2, -4.25, 3.5], [0, 2.0, 5.5], [1, -1.25, 9.0]], "times": {"2": 4.592, "0": 16.134, "1": 21.676}, "moves": [[1, 0.634, 0.759, 0.5, 3.445, 0.426, 3.445], [0, 0.842, 1.676, -0.5, 3.445, -1.607, 4.445], [1, 1.759, 4.592, 0.426, 3.445, -3.571, 3.5], [1, 4.592, 7.592, -3.571, 3.5, -3.37, 4.445], [0, 7.676, 8.134, -1.607, 4.445, -2.879, 4.445], [1, 8.384, 8.801, -3.37, 4.445, -2.619, 4.445], [0, 8.884, 9.967, -2.879, 4.445, -0.632, 5.445], [1, 10.051, 12.092, -2.619, 4.445, 0.375, 6.945], [0, 12.176, 16.134, -0.632, 5.445, 1.98, 6.177], [0, 16.134, 16.676, 1.98, 6.177, 1.882, 5.445], [0, 17.009, 18.426, 1.882, 5.445, 1.623, 6.945], [1, 18.509, 19.342, 0.375, 6.945, -0.264, 7.945], [0, 19.426, 21.676, 1.623, 6.945, -0.571, 9.0], [0, 21.676, 21.801, -0.571, 9.0, -0.617, 8.945], [1, 21.884, 22.592, -0.264, 7.945, -0.609, 8.945], [0, 22.676, 22.842, -0.617, 8.945, -0.848, 8.945], [1, 22.926, 23.967, -0.609, 8.945, -2.762, 9.945]]}, {"time": 13.1346, "grips": 6, "keys": 1, "items": [[1, -1.25, 9.0]], "times": {"1": 7.385}, "moves": [[0, 0.385, 1.176, -0.5, 3.445, -1.37, 4.445], [1, 1.26, 2.843, 0.5, 3.445, -0.621, 5.445], [0, 2.926, 4.593, -1.37, 4.445, 0.262, 6.945], [1, 4.676, 6.301, -0.621, 5.445, -0.611, 7.945], [0, 6.385, 7.801, 0.262, 6.945, -1.881, 8.945], [1, 7.885, 10.301, -0.611, 7.945, -2.764, 9.945]]}], tiles=[[-4.0, 3.75], [-5.0, 2.75], [-2.0, 7.25], [-4.5, 6.25], [-4.0, 6.25], [-3.5, 2.75], [1.5, 3.75], [-5.5, 1.25], [-1.0, 7.25], [1.0, 4.25], [2.0, 1.75], [-4.0, 4.75], [-7.5, 1.75], [-1.5, 2.75], [-2.5, 2.75], [2.5, 1.75], [-4.0, 8.75], [0.0, 3.75], [-5.0, 0.25], [-4.5, 5.25], [-3.5, 7.25], [1.0, 5.25], [-0.5, 6.25], [1.0, 6.25], [2.0, 3.75], [-4.0, 5.25], [1.0, 5.75], [-6.0, 0.25], [-0.5, 3.75], [-4.0, 3.25], [-2.0, 6.25], [-4.0, 8.25], [-3.0, 2.75], [-2.5, 7.25], [-5.5, 1.75], [-1.0, 6.25], [-4.0, 10.75], [-4.5, 4.25], [2.5, 3.75], [-7.0, 1.75], [1.5, 5.25], [-1.5, 7.25], [1.5, 6.75], [-2.5, 6.25], [-1.5, 6.25], [-3.5, 6.25], [0.5, 1.75], [-4.0, 1.25], [-4.0, 9.75], [-4.0, 5.75], [0.5, 6.75], [-5.5, 2.75], [-4.0, 9.25], [1.0, 4.75], [-4.0, 5.75], [0.5, 3.75], [1.0, 1.75], [0.0, 1.75], [-3.0, 7.25], [-4.0, 2.75], [-3.0, 8.25], [-3.0, 6.25], [-0.5, 1.75], [-5.5, 2.25], [-4.5, 1.25], [1.5, 1.75], [-4.0, 4.25], [-4.5, 2.75], [1.0, 3.75], [3.0, 1.75], [-5.5, 2.25], [1.0, 6.25], [0.5, 5.25], [-0.5, 7.25], [1.0, 6.75], [-4.0, 7.25], [-5.5, 0.25], [-3.5, 8.25], [-4.0, 10.25], [-2.0, 2.75]];
let mode=0;
function totals(){
 const ru=document.documentElement.classList.contains('is-ru'), r=runs[mode];
 stats[0].textContent=r.time.toFixed(2).replace('.',ru?',':'.')+(ru?' с':' s');
 stats[1].textContent=r.grips;
 stats[2].textContent=r.keys+'/3';
}
function draw(){
 const r=runs[mode], t=v.currentTime || (v.paused?Infinity:0);
 const X=x=>210+x*25,Y=y=>284-y*25;
 let html=tiles.map(([x,y])=>`<rect x="${X(x)}" y="${Y(y+.5)}" width="12" height="12" fill="#33344e"/>`).join('');
 html+='<path d="M129 40V17l17 6-17 6" fill="#fff" stroke="#fff"/>';
 for(const [id,x,y] of runs[0].items){
  const done=r.times[id]<=t;
  html+=`<circle cx="${X(x)}" cy="${Y(y)}" r="5" stroke="#ffca55" stroke-width="2" fill="${done?'#ffca55':'#090914'}"/>`;
 }
 for(const [hand,color] of ['#4dabff','#ff737a'].entries()){
  let last;
  for(const [p,start,end,x,y,a,b] of r.moves){
   if(p!==hand)continue;
   const f=Math.max(0,Math.min(1,(t-start)/(end-start||.01)));
   const point=[X(x+(a-x)*f),Y(y+(b-y)*f)];
   if(!last||t>=start)last=point;
   html+=`<path d="M${X(x)} ${Y(y)}L${X(a)} ${Y(b)}" stroke="${color}" stroke-width="2" opacity="${f?1:.2}"/><circle cx="${X(a)}" cy="${Y(b)}" r="3" fill="${color}" opacity="${f===1?1:.2}"/>`;
  }
  if(last)html+=`<circle cx="${last[0]}" cy="${last[1]}" r="5" stroke="white" fill="${color}"/>`;
 }
 plot.innerHTML=html;
}
buttons.forEach((b,i)=>b.onclick=()=>{
 if(mode===i)return;
 mode=i;
 buttons.forEach(el=>el.setAttribute('aria-pressed',String(el===b)));
 v.pause();
 const url=base+'climb-test-'+(i?'finish':'keys');
 v.poster=url+'.jpg';v.src=url+'.mp4';v.load();
 totals();draw();
});
for(const event of ['timeupdate','seeked','play'])v.addEventListener(event,draw);
const panel=v.closest('details');
panel.addEventListener('toggle',()=>{if(!panel.open)v.pause()});
new MutationObserver(totals).observe(document.documentElement,{attributes:true,attributeFilter:['class']});
totals();draw();
})();
</script>
<?php endif; ?>
