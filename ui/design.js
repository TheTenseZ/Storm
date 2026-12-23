const icons={
tiles:'<rect x="3" y="3" width="7" height="7" rx="1.5"/><rect x="14" y="3" width="7" height="7" rx="1.5"/><rect x="3" y="14" width="7" height="7" rx="1.5"/><rect x="14" y="14" width="7" height="7" rx="1.5"/>',
disk:'<path d="M3 12 6 5h12l3 7"/><rect x="2" y="12" width="20" height="7" rx="2"/><path d="M6 15.5h.1m3.4 0h.1"/>',
stack:'<path d="m12 3 10 5-10 5L2 8zM2 12l10 5 10-5M2 16l10 5 10-5"/>',
installed:'<path d="M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4M12 3v12m-5-5 5 5 5-5"/>',
plus:'<path d="M12 4v16M4 12h16"/>',
key:'<circle cx="7.5" cy="15.5" r="5.3"/><path d="M11.5 11.6 21 2.2m-4 4 3.4 3.4m-1-5.8L22 6.4"/>',
friends:'<circle cx="9" cy="7.6" r="4"/><path d="M1.5 20.5v-1a6 6 0 0 1 6-5.5h3a6 6 0 0 1 6 5.5v1M16 4a4 4 0 0 1 0 7.5M18 14a5.8 5.8 0 0 1 4.5 5.7v.8"/>',
arrow:'<path d="m9 6 6 6-6 6"/>',
left:'<path d="m15 6-6 6 6 6"/>',
enter:'<path d="M14 3h5a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-5M2 12h13m-5-5 5 5-5 5"/>',
crown:'<path d="m2 6 5.5 4L12 3l4.5 7L22 6l-2.5 12h-15z" fill="currentColor" stroke="none"/><path d="M5 20h14" stroke-width="1.7"/>',
wave:'<path d="M2 10v4m5-8v12m5-16v20m5-15v10m5-8v6" stroke-width="2.6"/>',
menu:'<path d="M4 6h16M4 12h16M4 18h16"/>',
edit:'<path d="M4 16 17 3a1.8 1.8 0 0 1 2.5 0L21 4.5A1.8 1.8 0 0 1 21 7L8 20l-5 1zM15 5l4 4"/>',
pad:'<path d="M7.5 6h9c2.5 0 3.6 2 4.2 4.5l1.5 6c.6 3.2-2.3 4.6-4.3 2.6l-3.1-3.4H9.2l-3.1 3.4c-2 2-4.9.6-4.3-2.6l1.5-6C3.9 8 5 6 7.5 6Z"/><path d="M5.5 11h5M8 8.5v5M15.5 11.8h.1M18 9.5h.1"/>',
lock:'<rect x="4" y="10" width="16" height="12" rx="3"/><path d="M7 10V7a5 5 0 0 1 10 0v3M12 15v2"/>',
userplus:'<circle cx="8.5" cy="7" r="4"/><path d="M1 21v-1a6 6 0 0 1 6-6h3a6 6 0 0 1 6 6v1M19 7v7m-3.5-3.5h7"/>',
copy:'<rect x="8" y="8" width="13" height="14" rx="2.5"/><path d="M15 5V4a2 2 0 0 0-2-2H5a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h.5"/>',
net:'<rect x="8" y="2" width="8" height="6" rx="1"/><rect x="1" y="16" width="8" height="6" rx="1"/><rect x="15" y="16" width="8" height="6" rx="1"/><path d="M12 8v4m-7 4v-4h14v4"/>',
gear:'<path d="m10 2-1 2.7-2 .9-2.5-.8L2 9l2 2v2l-2 2 2.5 4.2L7 18.4l2 .9 1 2.7h4l1-2.7 2-.9 2.5.8L22 15l-2-2v-2l2-2-2.5-4.2-2.5.8-2-.9L14 2z"/><circle cx="12" cy="12" r="3.3"/>',
refresh:'<path d="M21 10a9 9 0 0 0-16-4L3 9m0-6v6h6m-6 5a9 9 0 0 0 16 4l2-3m0 6v-6h-6"/>',
backspace:'<path d="M8 4h13v16H8l-7-8zM11 9l6 6m0-6-6 6"/>',
check:'<path d="m4 12 5 5L20 6"/>',
more:'<path d="M5 12h.1m6.9 0h.1m6.9 0h.1" stroke-width="3.8"/>'
};
function ic(n,s=26,c='currentColor'){return '<svg style="color:'+c+';flex:none" width="'+s+'" height="'+s+'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.95" stroke-linecap="round" stroke-linejoin="round">'+icons[n]+'</svg>'}
function av(i,s,cls=''){return '<div class="av '+cls+'" style="width:'+s+'px;height:'+s+'px;background-position:'+((i%3)*50)+'% '+(Math.floor(i/3)*50)+'%"></div>'}
const bolt='<svg width="48" height="64" viewBox="0 0 48 64" style="filter:drop-shadow(0 0 10px hsl(var(--ui-hue,266.27) 100% 60.59% / 0.612))"><defs><linearGradient id="lg" x2=".35" y2="1"><stop stop-color="hsl(var(--ui-hue,273.53) 100% 93.33%)"/><stop offset=".35" stop-color="hsl(var(--ui-hue,271.08) 100% 72.75%)"/><stop offset="1" stop-color="hsl(var(--ui-hue,260.82) 100% 57.06%)"/></linearGradient></defs><path fill="url(#lg)" d="M24 3H47L24 27H43L4 62 17 35H1Z"/><path fill="hsl(var(--ui-hue,271.2) 100% 95.1%)" d="M24 3h23l-5 4H23L1 35Z"/></svg>';
const word='<svg viewBox="0 0 652 82" width="652" height="82" class="word"><defs><linearGradient id="link" x1="0" y1="0" x2=".2" y2="1"><stop stop-color="hsl(var(--ui-hue,268.7) 100% 86.47%)"/><stop offset=".5" stop-color="hsl(var(--ui-hue,268.7) 100% 72.94%)"/><stop offset="1" stop-color="hsl(var(--ui-hue,263.87) 100% 63.53%)"/></linearGradient></defs><g transform="translate(15 3) skewX(-11)" fill="white"><path d="M74 0H14L0 14V37L10 46H51V58H0V76H59L73 62V39L62 29H21V18H74ZM79 0H151V18H126V76H104V18H79ZM169 0H219L231 12V63L218 76H166L154 64V14ZM176 18V58H209V18Z" fill-rule="evenodd"/><path d="M238 0H302L313 11V39L300 51 316 76H290L275 53H260V76H238ZM260 18V35H291V18Z" fill-rule="evenodd"/><path d="M321 76V0H344L367 33 390 0H412V76H391V31L367 64 342 31V76Z"/><g fill="url(#link)"><path d="M0 0H22V58H60V76H0ZM66 0H88V76H66ZM96 0H117L153 43V0H174V76H153L117 33V76H96ZM182 0H204V29L233 0H260L223 37 261 76H232L204 46V76H182Z" transform="translate(440 0) scale(.758 1)"/></g></g></svg>';
let ps=false;
// The ring and glyph share a single SVG viewport, including at fractional DPI.
const padSymbols={
 A:'M10.7 10.7l12.6 12.6M23.3 10.7L10.7 23.3',
 B:'M24.6 17a7.6 7.6 0 1 1-15.2 0 7.6 7.6 0 1 1 15.2 0',
 X:'M10.4 10.4h13.2v13.2H10.4Z',
 Y:'M17 8.25L25.5 23H8.5Z'
}
const xboxSymbols={
 A:'M10.7 23.4L16.3 10.6h1.4l5.6 12.8M13 19h8',
 B:'M12.6 10.4h5.3c5.6 0 5.6 6.4 0 6.4h-5.3m5.3 0c6.3 0 6.3 6.8 0 6.8h-5.3V10.4',
 X:'M11.5 10.5l11 13m0-13-11 13',
 Y:'M11.2 10.7L17 18l5.8-7.3M17 18v6'
}
const shoulderSymbols={
 L:'M1 1v11h7',
 R:'M1 12V1h4a3.1 3.1 0 0 1 0 6.2H1m4 0L8.4 12',
 B:'M1 1h4a2.75 2.75 0 0 1 0 5.5H1m4 0A2.75 2.75 0 0 1 5 12H1V1',
 T:'M.5 1h8M4.5 1v11',
 1:'M1.5 3.2L5 1v11m-3 0h6',
 2:'M1.2 3.3C2-1 10 .8 7.5 5.5L1.1 12H8'
}
function key(k){
  const label=ps?({A:'×',B:'○',X:'□',Y:'△',LB:'L1',RB:'R1',LT:'L2',RT:'R2'})[k]||k:k
  const colors=ps?{A:'#9abbff',B:'#ff8a99',X:'#ffa5dc',Y:'#85e9cb'}:{A:'#77ebad',B:'#ff828c',X:'#87baff',Y:'#ffdb83'}
  const long=label.length===2
  const outline=long?'<rect x="1" y="1" width="44" height="32" rx="7"/>':'<circle cx="17" cy="17" r="16"/>'
  const glyph=long?[...label].map((c,i)=>'<path transform="translate('+(12.5+i*12)+' 10.5)" d="'+shoulderSymbols[c]+'"/>').join(''):
    '<path stroke-width="'+(ps?2.1:2.35)+'" d="'+(k==='≡'?'M9.5 12h15m-15 5h15m-15 5h15':(ps?padSymbols:xboxSymbols)[k])+'"/>'
  return '<b class="key'+(long?' long':'')+'" aria-label="'+label+'" style="--ink:'+(colors[k]||'var(--icon,#e4e0f1)')+'"><svg aria-hidden="true" viewBox="0 0 '+(long?46:34)+' 34" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><g fill="hsl(var(--ui-hue,249.23) 23.64% 10.78%)">'+outline+'</g><g fill="none">'+glyph+'</g></svg></b>'
}
function header(index){return '<header><div class="logo">'+bolt+'<strong>ШТОРМ</strong></div><nav>'+['Главная','Библиотека','Друзья','Тусовка','Локальная игра','Настройки'].map((n,i)=>'<div class="'+(i===index?'on':'')+'">'+n+'</div>').join('')+'</nav><div class="party">'+ic('wave',26,'var(--icon,#bc8aff)')+av(2,44)+av(1,44)+av(3,44)+'</div><div class="me">'+av(5,54,'profile')+'</div><div class="date"><b>21:47</b><span>19 декабря</span></div></header>'}
function footer(action){return '<footer><div>'+key('A')+action+'</div><div>'+key('B')+'Назад</div><div>'+key('LB')+key('RB')+'Разделы</div><div>'+key('LT')+key('RT')+'Прокрутка</div><div style="margin-left:auto">'+key('≡')+'Быстрое меню</div></footer>'}
function btn(t,i,cls=''){return '<div class="btn '+cls+'">'+(i?ic(i,29):'')+t+'</div>'}
const userNames=['Raven','Foxy','Nord','Akira','Vega','Phantom','Pixel','Orbit','Hunter'];
function room(i,name,game,count,selected){return '<div class="room '+(selected?'focus':'')+'">'+av(i,65)+'<div class="roomtext"><b>'+userNames[i]+'</b><span>'+game+'<em>•</em>'+name+'</span></div><div class="count">'+ic('friends',23)+count+'</div>'+ic('arrow',26,selected?'white':'var(--icon,#aaa3bf)')+'</div>'}
function member(i,owner){return '<div class="member">'+av(i,52)+'<b>'+userNames[i]+'</b>'+(owner?'<span class="owner">'+ic('crown',23,'var(--icon,#d0a1ff)')+' Владелец</span>':'')+'</div>'}
function hub(){return '<div class="hero">'+word+'<p>Играйте с друзьями по локальной сети через интернет</p><div class="buttons">'+btn('Создать сервер','plus','bright')+btn('Войти по коду','key')+'</div></div><main><section class="rooms"><div class="heading">'+ic('friends',32,'var(--icon,#bf90ff)')+'Комнаты друзей<span class="num">3</span><div class="refresh">'+key('Y')+'Обновить</div></div><div class="roomlist">'+room(0,'Северный берег','Valheim','3 / 8',true)+room(3,'Ночная смена','Project Zomboid','2 / 4')+room(4,'Новый мир','Minecraft','5 / 8')+'</div></section><section class="preview"><div class="heading">Северный берег<span class="capacity">'+ic('friends',25)+'3 из 8</span></div><div class="members">'+member(0,true)+member(1)+member(2)+'</div>'+btn('Подключиться','enter','purple')+'</section></main>'+footer('Подключиться')}

Object.assign(icons,{
 search:'<circle cx="10.5" cy="10.5" r="7.5"/><path d="m16 16 5.5 5.5"/>',
 folder:'<path d="M2 7V5a2 2 0 0 1 2-2h6l3 3h7a2 2 0 0 1 2 2v11a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7zm0 2h20"/>',
 scan:'<path d="M3 8V4q0-1 1-1h4m8 0h4q1 0 1 1v4m0 8v4q0 1-1 1h-4M8 21H4q-1 0-1-1v-4M2 12h20"/>',
 sort:'<path d="M3 6h12M3 11h8m-8 5h4M18 5v15l-4-4m4 4 4-4"/>',
 filter:'<path d="M3 7h4m4 0h10M3 17h10m4 0h4"/><circle cx="9" cy="7" r="2.5"/><circle cx="15" cy="17" r="2.5"/>',
 heart:'<path d="M12 21 3.9 13A5.8 5.8 0 0 1 12 4.7 5.8 5.8 0 0 1 20.1 13z" fill="currentColor" stroke="none"/>',
 chat:'<path d="M5 18a8 8 0 0 1-2-5.8C3 7 6.7 3.5 12 3.5S21.5 7 21.5 12 17.4 20.5 12 20.5a11 11 0 0 1-4.1-.8L3 21z"/><path d="M8 10h8m-8 4h5"/>',
 headphones:'<path d="M3 16v-5a9 9 0 1 1 18 0v5M3 14q0-2 2-2h3v9H5q-2 0-2-2zm18 0q0-2-2-2h-3v9h3q2 0 2-2z"/>',
 mic:'<rect x="9" y="2" width="6" height="13" rx="3"/><path d="M5 10v1a7 7 0 0 0 14 0v-1M12 18v4m-3 0h6"/>',
 mute:'<path d="M9 5a3 3 0 0 1 6 0v5M9 9v3a3 3 0 0 0 4 3M5 11a7 7 0 0 0 12 5m2-4v-1m-7 7v4m-3 0h6M2 2l20 20"/>',
 speakerOff:'<path d="M3 8h4l5-4v16l-5-4H3zM16 9l6 6m0-6-6 6"/>',
 volume:'<path d="M3 8h4l5-4v16l-5-4H3zM16 8a6 6 0 0 1 0 8m3-11a10 10 0 0 1 0 14"/>',
 phone:'<path d="M2 16v-3q0-5 10-5t10 5v3h-5v-3q-5-2-10 0v3Z"/>',
 keyboard:'<rect x="1" y="5" width="22" height="14" rx="3"/><path d="M5 9h.1m3.4 0h.1m3.4 0h.1m3.4 0h.1m3.4 0h.1M5 12h.1m3.4 0h.1m3.4 0h.1m3.4 0h.1m3.4 0h.1M8 15.5h8"/>',
 display:'<rect x="2" y="3" width="20" height="14" rx="2"/><path d="M12 17v4M7 21h10"/>',
 bell:'<path d="M5 10c0-9 14-9 14 0 0 4 1 5 2 7H3c1-2 2-3 2-7zm5 10q2 3 4 0M12 2v1"/>',
 power:'<path d="M12 2v10m-5-7a9 9 0 1 0 10 0"/>',
 globe:'<circle cx="12" cy="12" r="10"/><ellipse cx="12" cy="12" rx="4" ry="10"/><path d="M2 12h20"/>',
 sun:'<circle cx="12" cy="12" r="4"/><path d="M12 1v2m0 18v2M1 12h2m18 0h2M4 4l1.5 1.5m13 13L20 20M4 20l1.5-1.5m13-13L20 4"/>',
 moon:'<path d="M20.9 14.1A9.2 9.2 0 0 1 9.9 3.1a9.2 9.2 0 1 0 11 11Z"/>',
 clock:'<circle cx="12" cy="12" r="9.5"/><path d="M12 6v6l4 2"/>',
 trophy:'<path d="M7 3h10v5q0 7-5 7T7 8ZM7 5H2q0 7 6 7m9-7h5q0 7-6 7m-4 3v6m-5 0h10"/>',
 down:'<path d="m6 9 6 6 6-6"/>',
 person:'<circle cx="12" cy="7" r="4"/><path d="M4 21v-1q0-6 8-6t8 6v1"/>',
 mail:'<rect x="2" y="4" width="20" height="16" rx="3"/><path d="m3 6 9 7 9-7"/>',
 play:'<path d="m6 3 15 9-15 9z" fill="currentColor" stroke="none"/>'
});
const accent='var(--icon,#c695ff)';
function cover(n){return `<div class="cover" style="background-position:${(n%3)*50}% ${Math.floor(n/3)*100}%"></div>`}
function title(title,number,actions){return `<div class="titlebar"><h1>${title}</h1>${number?'<div class="total">'+number+'</div>':''}<div class="buttons">${actions}</div></div>`}
function tabset(items){return `<div class="tabs">${items.map((s,i)=>`<div class="${i===0?'current':''}">${s}</div>`).join('')}</div>`}
function foot(a,x,y){return `<footer><div>${key('A')}${a}</div><div>${key('B')}Назад</div>${x?'<div>'+key('X')+x+'</div>':''}${y?'<div>'+key('Y')+y+'</div>':''}<div>${key('LB')+key('RB')}Разделы</div><div>${key('LT')+key('RT')}Прокрутка</div><div style="margin-left:auto">${key('≡')}Быстрое меню</div></footer>`}

function friend(i,what,online,cls=''){
return `<div class="friend ${cls}"><div class="pic">${av(i,66)}<i class="${online}"></i></div><div class="fcopy"><b>${userNames[i]}</b><span>${what}</span></div>${cls?' '+ic('arrow',26):online==='playing'?ic('pad',27,'var(--icon,#b7a3d8)'):''}</div>`}

function channel(label,num,privateRoom,chosen){
return `<div class="channel ${chosen?'here':''}">${ic(privateRoom?'lock':'headphones',29,chosen?'var(--icon,#d9b4ff)':'var(--icon,#bcb6d0)')}${label}<span>${ic('friends',22)}${num}</span></div>`}

function pref(icon,name,value,cls=''){
return `<div class="pref ${cls}">${ic(icon,29,'var(--icon,#cca5ff)')}${name}<div class="val">${typeof value==='boolean'?'<div class="switch '+(value?'yes':'')+'"><i></i></div>':value.startsWith('<')?value:ic('left',23,'var(--icon,#c4b8db)')+value+ic('arrow',23,'var(--icon,#c4b8db)')}</div></div>`}

function home(){
return `<div class="home"><div class="feature"><h1>NORTHVEIL</h1>
<p>Пройдите через заснеженные перевалы и узнайте,<br>почему погасли маяки северных фьордов.</p>
<div class="milestones">${ic('clock',27,'var(--icon,#c8a9ff)')}87 ч 32 мин<i></i>${ic('trophy',28,'var(--icon,#c8a9ff)')}32 из 50 достижений</div>
<div class="buttons">${btn('Играть','play','purple selected')+btn('Об игре','more','dark')}</div></div>
<div class="recents"><div class="recHead">Недавние игры <span>Библиотека ${ic('arrow',24)}</span></div>
<div class="strip">${[2,0,1,5,4,3].map(shortGame).join('')}</div></div>
<div class="compact"><section><div class="socialTitle">${ic('friends',29,accent)}Друзья <span>12 в сети</span>${ic('arrow',25)}</div><div class="quickavatars">${[2,1,0,3,4,7].map(i=>av(i,51)).join('')}<span>+6</span></div></section>
<section class="linkTile"><div class="socialTitle">${ic('net',29,accent)}Локальная игра ${ic('arrow',25)}</div><div class="miniword">${word}</div></section></div></div>${footer('Играть')}`}

icons.minus='<path d="M4 12h16"/>';
icons.back='<path d="M20 12H4m7-7-7 7 7 7"/>';
function shortGame(i){
  const name=['Ashfall','Neon Shift','Northveil','Orbital','Wildbound','Ronin'][i];
  return '<div class="gameMini"><div class="cube" style="background-position:'+i%3*50+'% '+(i<3?0:75)+'%"></div><b>'+name+'</b></div>';
}
function level(value,active=false){
  return '<div class="gain '+(active?'adjusting':'')+'"><div class="step">'+ic('minus',22)+'</div><div class="level"><i style="width:'+value+'%"></i></div><div class="step">'+ic('plus',22)+'</div><b>'+value+'%</b></div>';
}
function mate(i,game,status,vol,focus=false){
  const me=i===5,talk=status==='Говорит',off=status==='Микрофон выкл.';
  return '<div class="mate '+(talk?'actual ':'')+(off?'silent ':'')+(me?'own':'')+'">'+
    '<div class="playerInfo">'+av(i,73)+'<div class="gamer"><b>'+userNames[i]+(me?' <em>(вы)</em>':'')+'</b>'+
    (game?'<span>'+ic('pad',23,'var(--icon,#c9a9f6)')+game+'</span>':'')+'</div></div>'+
    '<div class="voiceStatus">'+(talk?ic('wave',27,'var(--icon,#c997ff)'):'')+status+'</div>'+
    (me?'<div></div>':level(vol,focus))+
    '<div class="micState">'+ic(off?'mute':'mic',27)+'</div></div>';
}
function manageVoice(){
return '<section class="ops"><div class="opHead">Управление</div><div class="topActions">'+btn('Выключить микрофон','mic','purple')+btn('Выйти','phone','danger')+'</div>'+
    '<div class="audioAction">'+ic('gear',29,accent)+'<b>Настройки звука</b><span>'+ic('arrow',26)+'</span></div>'+
    '<div class="opHead second">Голосовые каналы<span class="num">4</span></div>'+
    channel('Ночная смена',4,false,true)+channel('Общий',2)+channel('Кооператив',3,true)+channel('Без спойлеров',0,true)+'</section>';
}
function soundPanel(){
return '<section class="ops soundOps"><div class="opHead">'+ic('back',28)+'Настройки звука</div>'+
  '<div class="audioBlock"><div class="soundLabel">'+ic('mic',28,accent)+'Мой микрофон</div>'+
  '<div class="audioAction">Микрофон USB<span>'+ic('down',26)+'</span></div>'+
  '<div class="soundLevel"><div>Громкость микрофона</div>'+level(80,true)+'</div></div>'+
  '<div class="audioBlock output"><div class="soundLabel">'+ic('headphones',28,accent)+'Устройство вывода</div>'+
  '<div class="audioAction">Наушники<span>'+ic('down',26)+'</span></div></div>'+
  btn('Готово','check','purple')+'</section>';
}
function partyV3(sound=false){
  const channelTitle='<div class="meetingTitle"><h2>Ночная смена</h2><span>'+ic('friends',24)+'4 участника</span>'+btn('Пригласить','userplus')+'</div>';
  const people=mate(5,'Northveil','Микрофон вкл.')+mate(2,'Northveil','Говорит',80,!sound)+mate(1,'','Слушает',65)+mate(3,'Ronin','Микрофон выкл.',90);
  const overall='<div class="overall">'+ic('volume',30,accent)+'Громкость канала<div class="level"><i style="width:75%"></i></div><b>75%</b></div>';
  return '<div class="voice v3">'+title('Тусовка','',btn('Войти по коду','key')+btn('Создать канал','plus','bright'))+
    '<div class="split"><section class="voicesBox">'+channelTitle+'<div class="people">'+people+'</div>'+overall+'</section>'+
    (sound?soundPanel():manageVoice())+'</div></div>'+foot('Выбрать','Микрофон','Пригласить').replace('<footer>', '<footer><div class="leftRight"><span>'+ic('left',20)+ic('arrow',20)+'</span>Громкость</div>');
}

function field(label,value,icon,mode='select',focused=false){return '<div class="line '+(focused?'focus':'')+'">'+ic(icon,29,'var(--icon,#c7a6fa)')+'<span>'+label+'</span><b>'+(mode==='select'?ic('left',24,'var(--icon,#c6afeb)'):'')+value+ic(mode==='edit'?'edit':'arrow',24,'var(--icon,#c6afeb)')+'</b></div>'}
function create(){return '<div class="bigart"></div><div class="setup">'+word+'<h1>Создать сервер</h1><div class="sheet">'+field('Название','Полярная ночь','net','edit',true)+field('Игра','Valheim','pad')+field('Доступ','Для друзей','lock')+field('Лимит игроков','8','friends')+'<p class="hint">Друзья увидят комнату в списке и смогут войти без кода.</p><div class="buttons">'+btn('Создать сервер','plus','purple')+btn('Отмена')+'</div></div></div>'+footer('Изменить')}
function person(i,owner){return '<div class="row"><div class="player">'+av(i,60)+'<b>'+userNames[i]+(owner?' <span>(вы)</span>':'')+'</b></div><div class="role">'+(owner?ic('crown',24,'var(--icon,#c891ff)')+'Владелец':'Участник')+'</div><div>—</div><div>—</div><div>—</div><div>'+(owner?'':ic('more',30))+'</div></div>'}
function manage(){return '<div class="manage">'+word+'<h1>Полярная ночь</h1><div class="game">'+ic('pad',30)+'Valheim<i></i>'+ic('friends',27)+'Для друзей</div><div class="buttons">'+btn('Пригласить друзей','userplus','purple selected')+btn('Настройки комнаты','gear')+'</div></div><section class="list"><div class="heading">Участники <span class="capacity">'+ic('friends',25)+'3 из 8</span><div class="code">'+key('X')+'Показать код</div></div><div class="row columns"><div>Игрок</div><div>Роль</div><div>Виртуальный IP</div><div>Качество связи</div><div>Пинг</div><div></div></div>'+person(5,true)+person(0)+person(1)+'<div class="note">'+ic('net',23,'var(--icon,#c099ff)')+'IP, качество связи и пинг появятся после подключения.</div></section>'+footer('Выбрать')}
function code(){return '<div class="bigart"></div><div class="setup join">'+word+'<h1>Войти по коду</h1><p class="intro">Введите 6 цифр, которые вам прислал друг</p><div class="digits">'+['4','8','2','','',''].map((v,i)=>'<div class="'+(i===3?'current':'')+'">'+v+'</div>').join('')+'</div><div class="pad">'+['1','2','3','4','5','6','7','8','9',ic('backspace',32),'0','Войти'].map((v,i)=>'<div class="cell '+(i===4?'focus':i===11?'disabled':'')+'">'+v+'</div>').join('')+'</div></div>'+footer('Выбрать')}

Object.assign(icons,{
  outlineHeart:'<path d="M12 21 3.9 13A5.8 5.8 0 0 1 12 4.7 5.8 5.8 0 0 1 20.1 13z"/>',
  send:'<path d="m3 3 19 9-19 9 2.5-9Zm3 9h15" stroke-width="1.8"/>',
  smile:'<circle cx="12" cy="12" r="9.5"/><path d="M8 14.2a4.8 4.8 0 0 0 8 0M9 9h.01M15 9h.01" stroke-width="2.1"/>',
  offline:'<circle cx="12" cy="12" r="9"/><path d="M8 12h8"/>',
  read:'<path d="m1 12 5 5 10-10M10 15l2 2L22 7" stroke-width="2.1"/>'
});
function msg(text,time,mine=false){
  return '<div class="im '+(mine?'mine':'theirs')+'">'+
    (!mine?av(2,44):'')+
    '<div class="bubble">'+text+'<time>'+time+(mine?ic('read',21,'var(--icon,#dfcaff)'):'')+'</time></div>'+
    (mine?av(5,44):'')+'</div>';
}
function updatedFriends(offline){
  const friendsHeader=title('Друзья',offline?'11 в сети':'12 в сети',btn('Поиск','search')+btn('Заявки <span class="badge">2</span>','mail')+btn('Добавить друга','userplus','bright'));
  const sidebar='<section class="fleft">'+
    '<div class="tabs"><div class="'+(!offline?'current':'')+'">В сети</div><div class="'+(offline?'current':'')+'">Все друзья</div><div>Избранное</div></div>'+
    '<div class="flist">'+friend(2,offline?'Не в сети':'Играет в Northveil',offline?'absent':'playing','focus')+
    friend(1,'В голосовой тусовке','online')+friend(0,'Играет в Ashfall','playing')+
    friend(3,'В голосовой тусовке','online')+friend(4,'Играет в Neon Shift','playing')+friend(7,'Отошёл','away')+'</div></section>';
  const badge=offline?ic('offline',23,'var(--icon,#c7c1d5)')+'Не в сети':ic('pad',27,'var(--icon,#c9a7ff)')+'Играет в Northveil';
  const details='<div class="identity"><div class="portraitNew">'+av(2,76)+'</div><div class="nickname"><h2>Nord</h2><div>'+badge+'</div></div><div class="heartBtn">'+ic('heart',34,'var(--icon,#e3bcff)')+'</div></div>';
  const messages=offline?
    msg('Завтра продолжим с перевала?','20:14')+msg('Да, давай часов в девять.','20:15',true)+msg('Договорились! До завтра.','20:16')+msg('До завтра!','20:16',true):
    msg('Ты сегодня в Northveil?','21:39')+msg('Да, уже запускаю. Ты где?','21:40',true)+msg('У северного маяка. Кинешь инвайт в тусовку?','21:43')+msg('Сейчас приглашу!','21:44',true);
  const dialog='<div class="dialog"><div class="day"><span></span>Сегодня<span></span></div><div class="bubbles">'+messages+'</div>'+
    '<div class="write">'+ic('smile',30,'var(--icon,#c7bedc)')+'<span>Написать сообщение…</span><div class="sendBtn">'+ic('send',27,'var(--icon,#e9d8ff)')+'</div></div></div>';
  const buttons='<div class="invitations">'+btn('Пригласить в игру','pad')+btn('Пригласить в тусовку','headphones','purple')+'</div>';
  return '<div class="friends '+(offline?'offline':'live')+'">'+friendsHeader+'<div class="split">'+sidebar+'<section class="dialogPanel">'+details+dialog+buttons+'</section></div></div>'+foot('Выбрать','Написать','Поиск');
}
