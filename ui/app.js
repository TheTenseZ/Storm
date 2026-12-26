const bridge = window.chrome?.webview;
const $ = (s) => document.querySelector(s);
const all = (s) => Array.from(document.querySelectorAll(s));
const esc = (x) => String(x).replace(/[&<>"']/g, c => '&#' + c.charCodeAt(0) + ';');
const send = (op, fields = {}) => bridge?.postMessage({ op, ...fields });
const tones = [[270, 'Шторм'], [215, 'Сапфир'], [178, 'Лагуна'], [148, 'Изумруд'], [32, 'Янтарь'], [352, 'Рубин'], [320, 'Фуксия'], [240, 'Индиго']];
function themeName() { return tones.find(t => t[0] === prefState.theme)?.[1] || 'Шторм'; }
function applyTheme() {
    const hue = tones.find(t => t[0] === prefState.theme)?.[0] ?? 270;
    if (document.body.dataset.tone === String(hue))
        return;
    document.body.dataset.tone = String(hue);
    document.body.style.setProperty('--h', String(hue));
    document.body.classList.toggle('personal', hue !== 270);
}
let panel = null;
let panelClock = 0;
function panelChange(m) {
    if (m.active) {
        if (panel)
            return;
        panel = { name: m.name, start: Date.now() - m.seconds * 1000, shortcut: m.shortcut, home: section, focus: current };
        document.body.classList.add('inGame');
        resize();
        panelClock = window.setInterval(sessionTime, 1000);
        panelNav(0);
    }
    else if (panel) {
        section = panel.home;
        current = panel.focus;
        panel = null;
        window.clearInterval(panelClock);
        modal = '';
        audio = false;
        sub = '';
        document.body.classList.remove('inGame');
        resize();
        draw();
    }
}
function sessionTime() {
    const counter = $('.sessionTime');
    if (counter && panel) {
        const t = Math.max(0, Math.floor((Date.now() - panel.start) / 1000));
        counter.textContent = [Math.floor(t / 3600), Math.floor(t / 60) % 60, t % 60].map(n => String(n).padStart(2, '0')).join(':');
    }
}
function panelNav(n) {
    section = [2, 3].includes(n) ? n : 0;
    modal = '';
    audio = false;
    sub = '';
    current = section ? historyIds[section] : 'resumeGame';
    draw();
}
function bindPanelHeader() {
    $('nav').innerHTML = [0, 2, 3].map((id, i) => '<div class="' + (section === id ? 'on' : '') + '">' + ['Сеанс', 'Друзья', 'Тусовка'][i] + '</div>').join('');
    all('nav>div').forEach((node, i) => bind(node, 'nav' + i, () => panelNav([0, 2, 3][i])));
    $('footer>div:last-child').innerHTML = key('≡') + 'К игре';
}
function sessionView() {
    const room = roomNow();
    return '<div class="sessionPage"><div class="sessionTag">' + ic('pad', 30, accent) + 'СЕЙЧАС В ИГРЕ</div><h1>' + esc(panel?.name) + '</h1>' +
        '<div class="sessionGrid"><section><h3>Игровой сеанс</h3><div class="sessionTime"></div><div class="sessionMeta">' +
        ic('display', 27, accent) + (prefState.fps ? '<span class="liveFps">' + (liveFps === null ? 'Ожидаем данные FPS' : liveFps + ' FPS') + '</span>' : 'Запись FPS выключена') + '</div>' +
        btn('Вернуться в игру', 'play', 'purple') + '</section><section><h3>На связи</h3><p>' + esc(room ? room.name + ' · ' + room.members.length + ' в канале' : 'Вы вне голосового канала') + '</p>' +
        btn('Друзья и сообщения · ' + onlineList().length + ' в сети', 'friends') + btn('Тусовка и звук', 'headphones') +
        (call ? btn(call.mic ? 'Выключить микрофон' : call.pending ? 'Отменить запрос' : 'Включить микрофон', call.mic ? 'mute' : 'mic') : '') +
        '</section></div><p class="sessionHint">' + (panel?.shortcut ? kbLabel() + '   ·   ' : '') + padLabel() + '   ·   Оверлей</p></div>' + footer('Выбрать');
}
function bindSession() {
    const buttons = all('.sessionGrid .btn');
    bind(buttons[0], 'resumeGame', () => send('gameBack'));
    bind(buttons[1], 'panelFriends', () => panelNav(2));
    bind(buttons[2], 'panelVoice', () => panelNav(3));
    if (buttons[3])
        bind(buttons[3], 'panelMic', () => { call?.toggle(); draw(); });
    sessionTime();
}
const defaults = { theme: 270, gamePanel: true, overlayPad: 1600, overlayKey: 121, overlayMods: 6, tileScale: 70, libraryOrder: 0, direct: false, presence: 'online', notifications: true, noise: true, sensitivity: 100, fps: false, mode: 'fullscreen', profile: 'Phantom', avatar: 5, glow: 85, animation: true, sounds: true, silenced: [], hide: true, pad: 'Авто', samples: false, stars: ['demo0', 'demo2', 'demo4'], people: [2], vol: [80, 65, 90, 75, 80], last: 'demo2', mute: false, microphone: '', speaker: '', voiceLevels: {} };
let prefState = structuredClone(defaults);
let local = [], section = 0, sub = '', modal = '', current = '', lastBefore = '', device = '', autoPS = false, activeSDL = false;
let cat = 0, filter = 0, sortBy = 0, offset = 0, query = '', friendTab = 1, friendQuery = '', audio = false;
let buffer = '', purpose = '', language = 'ru', previousModal = '', target = '', codeDigits = '', folder = '', files = [], firstFile = 0;
let draft = { name: 'Полярная ночь', game: 'Своя игра', hidden: false, limit: 8, port: 0 };
const historyIds = ['play', 'item0', 'startFriends', 'startVoice', 'new', 'cat0'];
const modes = ['window', 'borderless', 'fullscreen'], modeNames = ['Оконный', 'Безрамочный', 'Полноэкранный'];
const kinds = ['Авто', 'Xbox', 'PlayStation'];
const demoNames = ['Ashfall', 'Neon Shift', 'Northveil', 'Orbital', 'Wildbound', 'Ronin'];
const times = ['42 ч 18 мин', '16 ч 05 мин', '87 ч 32 мин', '6 ч 40 мин', '12 ч 54 мин', '23 ч 10 мин'];
const bios = ['Исследуйте руины затерянного королевства и раскройте тайну затмения.', 'Пройдите ночную трассу по улицам неонового города.', 'Пройдите через заснеженные перевалы и узнайте,<br>почему погасли маяки северных фьордов.', 'Отправьтесь на орбиту далёкой планеты и найдите пропавшую экспедицию.', 'Откройте тропы древнего леса вместе с его хранителем.', 'Пройдите путь странствующего самурая сквозь земли красных клёнов.'];
const demoGames = [2, 0, 1, 5, 4, 3].map(art => ({ art, id: 'demo' + art, name: demoNames[art], desc: bios[art], time: times[art], file: '', seconds: 0 }));
const decorate = (g) => ({ ...g, art: -1, desc: g.steamId ? 'Steam' : g.epicId ? 'Epic Games' : 'Локальная игра', time: g.seconds < 60 ? g.seconds + ' с' : Math.floor(g.seconds / 3600) + ' ч ' + Math.floor(g.seconds % 3600 / 60) + ' мин' });
const games = () => prefState.samples && !social ? local.map(decorate).concat(demoGames) : local.map(decorate);
const game = (id) => {
    const g = local.find(g => g.id === id);
    return g ? decorate(g) : prefState.samples && !social ? demoGames.find(d => d.id === id) : undefined;
};
const selected = () => game(prefState.last) || (local[0] ? decorate(local[0]) : prefState.samples && !social ? demoGames[0] : undefined);
const save = () => { if (bridge)
    send('save', { value: prefState });
else
    localStorage.setItem('prefs', JSON.stringify(prefState)); };
let toastTimer, cursorTimer;
function notice(text) { clearTimeout(toastTimer); $('#toast').textContent = text; $('#toast').className = 'show'; toastTimer = window.setTimeout(() => $('#toast').className = '', 3200); }
function unavailable() { notice('Доступен только просмотр. Подключение не выполняется.'); }
let canvasScale = 1;
const heroSource = new Image();
function resize() {
    if (!innerWidth || !innerHeight)
        return;
    canvasScale = Math.min(innerWidth / 1920, innerHeight / 1080);
    // Layout at display resolution instead of enlarging a precomposited 1080p layer.
    const style = document.body.style;
    style.setProperty('zoom', String(canvasScale));
    const full = document.body.classList.contains('inGame');
    style.width = full ? innerWidth / canvasScale + 'px' : '';
    style.height = full ? innerHeight / canvasScale + 'px' : '';
    style.left = full ? '0px' : (innerWidth / canvasScale - 1920) / 2 + 'px';
    style.top = full ? '0px' : (innerHeight / canvasScale - 1080) / 2 + 'px';
    updateHeroDetail();
    document.querySelectorAll('.localArt,.wideArt img').forEach(updateImageDetail);
}
onresize = resize;
resize();
function reveal() { document.body.classList.remove('invisible'); clearTimeout(cursorTimer); if (prefState.hide && prefState.mode !== 'window')
    cursorTimer = window.setTimeout(() => document.body.classList.add('invisible'), 2600); }
onmousemove = reveal;
function clock() { const d = new Date(); if ($('.date')) {
    $('.date b').textContent = d.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
    $('.date span').textContent = d.toLocaleDateString('ru-RU', { month: 'long', day: 'numeric' });
} }
setInterval(() => { if (!document.hidden)
    clock(); }, 15000);
document.addEventListener('visibilitychange', () => {
    if (!document.hidden) {
        clock();
        if (deferredView) {
            deferredView = false;
            draw();
        }
    }
});
let deferredView = false;
function setMode(mode) { if (panel)
    return; prefState.mode = mode; send('mode', { value: mode }); save(); reveal(); draw(); }
function cycleMode(step = 1) { setMode(modes[(modes.indexOf(prefState.mode) + step + 3) % 3]); }
let soundCtx, lastTone = -100;
function cue(tab = false) {
    if (!prefState.sounds || (!tab && performance.now() - lastTone < 48))
        return;
    lastTone = performance.now();
    try {
        const ctx = soundCtx ??= new AudioContext();
        if (ctx.state === 'suspended')
            void ctx.resume().catch(() => { });
        for (const [delay, hz, volume, length] of tab ? [[0, 415, .044, .16], [.055, 622, .037, .22]] : [[0, 660, .027, .082], [0, 990, .009, .06]]) {
            const t = ctx.currentTime + delay, osc = ctx.createOscillator(), gain = ctx.createGain();
            osc.frequency.setValueAtTime(hz, t);
            osc.frequency.exponentialRampToValueAtTime(hz * 1.025, t + length);
            gain.gain.setValueAtTime(.0001, t);
            gain.gain.linearRampToValueAtTime(volume, t + .007);
            gain.gain.exponentialRampToValueAtTime(.0001, t + length);
            osc.connect(gain).connect(ctx.destination);
            osc.start(t);
            osc.stop(t + length + .005);
        }
    }
    catch { }
}
function nav(n) {
    if (panel) {
        panelNav(n);
        return;
    }
    if ((n + 6) % 6 !== section)
        cue(true);
    if (!modal && !sub && current && !current.startsWith('nav'))
        historyIds[section] = current;
    section = (n + 6) % 6;
    sub = '';
    modal = '';
    audio = false;
    current = historyIds[section];
    draw(true);
    if (prefState.animation && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
        $('nav .on')?.animate([{ opacity: .54 }, { opacity: 1 }], { duration: 200, easing: 'ease-out' });
    }
    if (section === 1)
        requestStorage();
    if (section === 4 || section === 5)
        linkSend("status");
    if (section === 5 && cat === 4)
        readAutoStart();
}
const commands = new Map();
const sliders = new Map();
function bind(el, id, cb, slide) {
    const node = typeof el === 'string' ? $(el) : el;
    if (!node)
        return;
    node.dataset.id = id;
    node.tabIndex = -1;
    node.setAttribute('role', 'button');
    commands.set(id, cb);
    if (slide)
        sliders.set(id, slide);
}
const nodes = () => all((modal ? '#overlay' : '#view') + ' [data-id]');
function point(id) {
    const list = nodes();
    const node = list.find(e => e.dataset.id === id) || list.find(e => !e.closest('header')) || list[0];
    if (!node)
        return;
    all('.cursor').forEach(e => e.classList.remove('cursor'));
    node.classList.add('cursor');
    current = node.dataset.id;
    node.focus({ preventScroll: true });
    if (!modal && section === 1 && current.startsWith('item'))
        libraryInfo(shown[Number(current.slice(4))]);
    if (!modal && section === 3 && $('footer>div:nth-child(2)')) {
        const label = $('footer>div:nth-child(2)');
        label.innerHTML = key('A') + (current.startsWith('member') ? 'К динамику' : current.startsWith('silence') ? (localMute(current.slice(7)) ? 'Включить' : 'Заглушить') : 'Выбрать');
    }
    const card = node.closest('.gameInvite');
    if (card) {
        const log = $('.chatLog'), a = card.getBoundingClientRect(), b = log.getBoundingClientRect();
        const scale = b.height / log.offsetHeight;
        if (a.top < b.top + 6 * scale)
            log.scrollTop += (a.top - b.top) / scale - 8;
        else if (a.bottom > b.bottom - 6 * scale)
            log.scrollTop += (a.bottom - b.bottom) / scale + 8;
    }
}
function toggle(arr, val) { const i = arr.indexOf(val); if (i < 0)
    arr.push(val);
else
    arr.splice(i, 1); save(); draw(); }
function empty(s, t, icon = 'net') { return `<div class="empty">${ic(icon, 46, accent)}<strong>${s}</strong>${t}</div>`; }
function show(id, focus = '') {
    $('#toast').className = '';
    if (!modal)
        lastBefore = current;
    const entering = !modal;
    modal = id;
    current = focus;
    if (['text', 'info', 'artwork'].includes(id)) {
        commands.clear();
        sliders.clear();
        overlay();
        point(current);
    }
    else
        draw();
    if (entering && prefState.animation && !matchMedia('(prefers-reduced-motion: reduce)').matches)
        $('#overlay .box')?.animate([{ transform: 'translateY(6px) scale(.994)' }, { transform: 'none' }], { duration: 155, easing: 'ease-out' });
}
function dismiss() { if (modal === 'bindInput')
    stopBind(); modal = ''; current = lastBefore; draw(); }
let upperCase = false;
function keyboardChars() {
    const letters = language === 'ru' ? 'йцукенгшщзхъфывапролджэячсмитьбюё' : 'qwertyuiopasdfghjklzxcvbnm.,!?_@+';
    return '1234567890-' + (upperCase ? letters.toUpperCase() : letters);
}
function shiftLabel() {
    const abc = language === 'ru' ? 'абв' : 'abc';
    return '↑ ' + (upperCase ? abc.toUpperCase() : abc);
}
function refreshLetters() {
    const chars = keyboardChars();
    all('.typing [data-id^="letter"]').forEach((el, i) => {
        el.textContent = chars[i];
        commands.set(el.dataset.id, () => type(chars[i]));
    });
    const shift = $('.typing [data-id="shift"]');
    shift.textContent = shiftLabel();
    shift.classList.toggle('uppercase', upperCase);
    $('.typing [data-id="lang"]').textContent = language === 'ru' ? 'EN' : 'РУ';
    $('.typing .shiftHint').textContent = upperCase ? 'Строчные' : 'Заглавные';
}
// UTF-16 offsets for DOM ranges, with movement and deletion by visible character.
const characters = new Intl.Segmenter('ru', { granularity: 'grapheme' });
let caret = 0;
function adjacentCaret(delta) {
    const parts = characters.segment(buffer);
    if (delta < 0)
        return parts.containing(caret - 1)?.index ?? 0;
    return caret + (parts.containing(caret)?.segment.length ?? 0);
}
function moveCaret(delta) {
    caret = adjacentCaret(delta);
    refreshBuffer();
}
function refreshBuffer() {
    const field = $('.typed'), mark = field.querySelector('.caret');
    const visible = purpose === 'meshKey' ? '•'.repeat(buffer.length) : buffer;
    field.replaceChildren(visible.slice(0, caret), mark, visible.slice(caret));
    const x = (mark.getBoundingClientRect().left - field.getBoundingClientRect().left) / canvasScale;
    if (x < 20)
        field.scrollLeft += x - 24;
    else if (x > field.clientWidth - 20)
        field.scrollLeft += x - field.clientWidth + 24;
    if ($('.typing .cursor')?.dataset.id !== current)
        point(current);
}
function placeCaret(e) {
    const field = $('.typed');
    const range = document.caretRangeFromPoint(e.clientX, e.clientY);
    if (!range || !field.contains(range.startContainer))
        return;
    const prefix = document.createRange();
    prefix.selectNodeContents(field);
    prefix.setEnd(range.startContainer, range.startOffset);
    const offset = prefix.toString().length;
    caret = characters.segment(buffer).containing(offset)?.index ?? buffer.length;
    refreshBuffer();
}
function textEdit(p, start = '') {
    upperCase = false;
    previousModal = modal;
    purpose = p;
    buffer = start;
    caret = buffer.length;
    heldText.clear();
    show('text', 'letter0');
}
function artTile(g) {
    if (g.art >= 0)
        return shortGame(g.art);
    return `<div class="gameMini"><div class="cube letter">${poster(g)}</div><b>${esc(g.name)}</b></div>`;
}
function showGame(g, launch = false) {
    if (panel) {
        notice('Сначала завершите текущую игру');
        return;
    }
    if (!g) {
        browse();
        return;
    }
    target = g.id;
    show(launch && g.file ? 'launch' : 'info', launch && g.file ? 'confirm' : 'main');
}
let lastFolder = '', browseMode = 'exe', candidates = [], marked = new Set(), pageStart = 0, partial = false, skipped = 0, source = 'steam', waitingFor = 'Steam';
let artSlot = 'cover';
function pickArt(slot) { artSlot = slot; browse('', 'cover'); }
function artUrl(value) { return value && /^[a-f0-9]{32}\.(jpg|png)$/.test(value) ? 'https://covers.invalid/' + value : ''; }
function updateHeroDetail() {
    const layer = $('.art');
    if (!layer)
        return;
    const active = layer.dataset.hero === heroSource.src && heroSource.naturalHeight > 0;
    const pixels = canvasScale * devicePixelRatio;
    layer.classList.toggle('enhanced', active && (heroSource.naturalHeight * 1.15 < 1080 * pixels || heroSource.naturalWidth * 1.15 < 1920 * pixels));
}
heroSource.onload = updateHeroDetail;
function updateImageDetail(img) {
    if (!img.naturalWidth || !img.naturalHeight)
        return;
    const scale = canvasScale * devicePixelRatio;
    const x = img.offsetWidth * scale / img.naturalWidth, y = img.offsetHeight * scale / img.naturalHeight;
    const ratio = img.parentElement?.classList.contains('landscapeArt') ? Math.min(x, y) : Math.max(x, y);
    img.classList.toggle('enhanced', ratio > 1.15);
    const box = img.closest('.artPreview');
    if (!box)
        return;
    const hero = box.classList.contains('wideArt'), caption = box.nextElementSibling;
    const small = hero ? (img.naturalHeight * 1.15 < 1080 * scale || img.naturalWidth * 1.15 < 1920 * scale) : Math.min(img.naturalWidth, img.naturalHeight) < 175 * scale;
    caption.textContent = img.naturalWidth + ' × ' + img.naturalHeight + ' · ' + (small ? (hero ? 'Лучше от 1920 × 1080' : 'Лучше от 512 × 512') : (hero ? 'Фон 16:9' : 'Значок 1:1'));
    caption.classList.toggle('lowRes', small);
}
function poster(g) {
    const url = artUrl(g.cover);
    return url ? '<img class="localArt" alt="' + esc(g.name.slice(0, 2).toUpperCase()) + '" src="' + url + '">' : esc(g.name.slice(0, 2).toUpperCase());
}
document.addEventListener('error', event => {
    const img = event.target;
    if (img instanceof HTMLImageElement && img.matches('.localArt'))
        img.replaceWith(document.createTextNode(img.alt));
}, true);
// Keep the full title on splash images wider than their target tile.
document.addEventListener('load', event => {
    const img = event.target;
    if (!(img instanceof HTMLImageElement) || !img.matches('.localArt,.wideArt img'))
        return;
    const card = img.parentElement;
    if (card && img.matches('.localArt') && img.naturalWidth > img.naturalHeight * 1.03) {
        card.classList.add('landscapeArt');
        card.style.setProperty('--splash', 'url("' + img.src + '")');
    }
    updateImageDetail(img);
}, true);
function browse(id = '', mode = 'exe') {
    if (!bridge) {
        notice('Выбор файлов доступен в приложении Windows');
        return;
    }
    if (!id)
        browseMode = mode;
    send('browse', { id, mode: browseMode });
}
function startScan(kind) {
    if (!bridge) {
        notice('Поиск игр доступен в приложении Windows');
        return;
    }
    source = kind;
    show('scanning', 'cancelScan');
    send('scan', { source: kind });
}
function importSelected() {
    if (!marked.size) {
        notice('Отметьте игры для добавления');
        return;
    }
    show('saving', 'wait');
    send('import', { ids: [...marked] });
}
function focusGame(id) {
    const list = libraryList(), idx = list.findIndex(g => g.id === id);
    if (idx >= 0) {
        const { capacity } = libraryGrid();
        offset = Math.floor(idx / capacity) * capacity;
        current = 'item' + idx % capacity;
    }
    else
        current = 'item0';
    draw();
}
function fitTitle(heading, name) {
    heading.classList.add('localTitle');
    heading.style.fontSize = (name.length > 16 ? 80 : 111) + 'px';
    const font = parseFloat(getComputedStyle(heading).fontSize);
    // offsetWidth is in logical Big Picture pixels regardless of the window scale.
    const advance = heading.offsetWidth - 2 * parseFloat(getComputedStyle(heading).paddingRight);
    if (advance <= 1400)
        return;
    const single = Math.floor(font * 1398 / advance);
    if (single >= 52) {
        heading.style.fontSize = single + 'px';
        return;
    }
    heading.classList.add('multiline');
    for (let size = 52; size >= 32; size -= 2) {
        heading.style.fontSize = size + 'px';
        if (heading.offsetHeight <= Math.ceil((2 * 1.07 + .36) * size))
            return;
    }
    heading.classList.add('extraLong');
}
function ribbonGames() {
    return prefState.samples && !social ? [...local, ...demoGames] : local;
}
function selectRecent(index) {
    const list = ribbonGames(), item = list[index];
    if (!item)
        return;
    prefState.last = item.id;
    current = 'recent' + index;
    save();
    draw();
    if (prefState.animation && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
        $('.strip .picked')?.animate([{ scale: .91 }, { scale: 1 }], { duration: 175, easing: 'ease-out' });
        $('.feature h1')?.animate([{ opacity: .6, translate: '0 5px' }, { opacity: 1, translate: '0' }], { duration: 190, easing: 'ease-out' });
    }
}
function stepRecent(delta) {
    const list = ribbonGames();
    if (list.length < 2)
        return;
    const at = Math.max(0, list.findIndex(g => g.id === prefState.last));
    cue();
    selectRecent((at + delta + list.length) % list.length);
}
function drawHome() {
    const g = selected(), collection = ribbonGames(), layer = $('.art');
    const title = $('.feature h1');
    title.textContent = g ? g.name.toUpperCase() : 'Библиотека пуста';
    fitTitle(title, g?.name || title.textContent);
    const backdrop = artUrl(g?.hero);
    let scene = 'url(art0.png) center / cover';
    if (backdrop) {
        layer.dataset.hero = backdrop;
        if (heroSource.src !== backdrop)
            heroSource.src = backdrop;
        updateHeroDetail();
        scene = 'url(' + backdrop + ') center / cover';
    }
    else if (g && g.art >= 0) {
        layer.dataset.game = 'true';
        scene = g.art === 2 ? 'url(game1.png) center / cover' : 'url(game0.png) ' + (g.art % 3 * 50) + '% ' + (g.art < 3 ? '5%' : '74%') + ' / 303% auto';
    }
    layer.style.background = 'linear-gradient(0deg,#070711 1%,#080811d4 13%,#0706133b 52%,#07071042 80%,#090610d9),radial-gradient(ellipse at 50% 68%,#0504165e,transparent 44%),' + scene + ' no-repeat';
    $('.milestones').innerHTML = g ? ic('clock', 26) + esc(g.time) + '<i></i>' + (g.art === 2 ? ic('trophy', 27) + '32 из 50 достижений' : esc(g.file ? g.desc : 'Пример игры')) : 'Найдите установленные игры или добавьте EXE';
    $('.feature .buttons').innerHTML = g ? btn('Играть', 'play') + btn('', 'more') : btn('Найти игры', 'scan') + btn('Добавить EXE', 'plus');
    bind('.feature .btn', 'play', () => g ? showGame(g, true) : show('sources', 'steam'));
    bind('.feature .btn:last-child', 'info', () => g ? showGame(g) : browse());
    if (g)
        $('.feature .btn:last-child').setAttribute('aria-label', 'Об игре');
    else {
        $('footer>div').innerHTML = key('A') + 'Выбрать';
        $('footer>div:nth-child(2)').innerHTML = key('X') + 'Добавить EXE';
    }
    const count = Math.min(9, collection.length), middle = Math.floor(count / 2);
    const idx = collection.findIndex(x => x.id === g?.id);
    const indices = Array.from({ length: count }, (_, i) => (idx - middle + i + collection.length) % collection.length);
    $('.strip').innerHTML = indices.map(i => {
        const item = collection[i];
        return artTile('art' in item ? item : decorate(item));
    }).join('');
    all('.strip .gameMini').forEach((el, i) => {
        const n = indices[i], picked = n === idx;
        el.classList.toggle('picked', picked);
        el.setAttribute('aria-label', collection[n].name);
        el.setAttribute('aria-pressed', String(picked));
        bind(el, 'recent' + n, () => picked ? showGame(g, true) : selectRecent(n));
    });
    if (!modal && current.startsWith('recent'))
        current = g ? 'recent' + idx : 'play';
}
let shown = [], totalGames = 0;
let volumes, diskPage = 0, platform = '';
const sortModes = ['По названию', 'По названию Я–А', 'Недавно запускали', 'По времени в игре'];
const groupNames = ['Steam', 'Epic Games', 'Локальные игры', 'Примеры'];
function gameGroup(g) { return groupNames[!g.file ? 3 : g.steamId ? 0 : g.epicId ? 1 : 2]; }
const libraryOrder = new Intl.Collator('ru', { numeric: true });
function libraryList(collection = games()) {
    const search = query.toLocaleLowerCase('ru');
    let list = collection.filter(g => (filter !== 1 || g.file) && (filter !== 2 || prefState.stars.includes(g.id)) && (filter !== 3 || !g.file || !!g.lastPlayed || g.seconds > 0) && (filter !== 4 || gameGroup(g) === platform) && g.name.toLocaleLowerCase('ru').includes(search));
    const byName = (a, b) => libraryOrder.compare(a.name, b.name);
    if (sortBy < 2)
        list.sort((a, b) => (sortBy === 1 ? -1 : 1) * byName(a, b));
    else if (sortBy === 2)
        list.sort((a, b) => (Date.parse(b.lastPlayed || '') || 0) - (Date.parse(a.lastPlayed || '') || 0));
    else
        list.sort((a, b) => b.seconds - a.seconds || byName(a, b));
    return list;
}
function libraryGrid() {
    const scale = Math.min(100, Math.max(10, Math.round((Number(prefState.tileScale) || 70) / 10) * 10));
    const side = Math.round(2.9 * scale), gap = Math.min(18, Math.round(6 + scale * .18));
    const cols = Math.floor((1320 + gap) / (side + gap)), rows = Math.floor((648 + gap) / (side + gap));
    return { scale, side, gap, cols, rows, capacity: cols * rows };
}
function space(bytes) {
    const tb = bytes >= 1024 ** 4, gb = bytes >= 1024 ** 3;
    return (bytes / (tb ? 1024 ** 4 : gb ? 1024 ** 3 : 1024 ** 2)).toLocaleString('ru-RU', { maximumFractionDigits: tb ? 2 : gb ? 1 : 0 }) + (tb ? ' ТБ' : gb ? ' ГБ' : ' МБ');
}
function driveMeter(d, detail = false) {
    const used = Math.max(0, Math.min(100, 100 * (1 - d.free / d.size)));
    return '<div class="diskLine"><div><b>' + esc(d.name) + '</b><span>' + space(d.free) + (detail ? ' свободно из ' : ' / ') + space(d.size) + '</span></div><div class="diskTrack"><i class="' + (used > 90 ? 'nearlyFull' : '') + '" style="width:' + used + '%"></i></div></div>';
}
function driveSummary() {
    const list = volumes || [];
    return '<div class="diskHeading">' + ic('disk', 24, accent) + 'Диски<span>' + list.length + '</span>' + ic('arrow', 22) + '</div>' +
        (!volumes ? '<div class="diskEmpty">Читаем данные дисков…</div>' : !list.length ? '<div class="diskEmpty">Нет доступных дисков</div>' :
            '<div class="diskCaption">Свободно / всего</div>' + list.slice(0, 4).map(d => driveMeter(d)).join('') + (list.length > 4 ? '<div class="diskMore">Ещё ' + (list.length - 4) + ' · Открыть все</div>' : ''));
}
function requestStorage() { if (bridge)
    send('storage');
else
    volumes = []; }
window.addEventListener('focus', () => { if (section === 1)
    requestStorage(); });
window.setInterval(() => { if (section === 1 && !document.hidden)
    requestStorage(); }, 30000);
function changeScale(delta) {
    const { scale } = libraryGrid();
    const value = Math.max(10, Math.min(100, scale + delta * 10));
    if (value === scale)
        return;
    prefState.tileScale = value;
    const { capacity } = libraryGrid();
    offset = Math.floor(offset / capacity) * capacity;
    save();
    draw();
}
function libraryInfo(g) {
    const name = $('.gridSelected b'), time = $('.gridSelected span');
    if (!name || !time)
        return;
    name.textContent = g?.name || '';
    time.textContent = g ? g.time : '';
}
function libraryView() {
    const collection = games(), list = libraryList(collection), { side, gap, cols, capacity, scale } = libraryGrid();
    offset = Math.max(0, Math.min(Math.floor(offset / capacity) * capacity, Math.floor(Math.max(0, list.length - 1) / capacity) * capacity));
    totalGames = list.length;
    shown = list.slice(offset, offset + capacity);
    const counts = [collection.length, local.length, collection.filter(g => prefState.stars.includes(g.id)).length, collection.filter(g => !g.file || g.lastPlayed || g.seconds > 0).length];
    const tabs = ['Все игры', 'Установленные', 'Избранное', 'Недавние', filter === 4 ? platform : 'Группы'];
    const menu = tabs.map((name, i) => '<div class="collectionRow ' + (filter === i ? 'active' : '') + '">' + ic(['pad', 'installed', 'outlineHeart', 'clock', 'stack'][i], 27) + '<b>' + name + '</b>' + (i === 4 ? ic('arrow', 23) : '<span>' + counts[i] + '</span>') + '</div>').join('');
    const zoom = '<div class="scaleControl"><div>' + ic('tiles', 24, accent) + 'Размер плиток<b>' + scale + '%</b></div><div class="scaleBar"><div class="step">' + ic('minus', 22) + '</div><div class="scaleRail"><i style="width:' + ((scale - 10) / 90 * 100) + '%"></i></div><div class="step">' + ic('plus', 22) + '</div></div></div>';
    const sidebar = '<aside class="collections"><div class="collectionSearch">' + ic('search', 27) + '<span>' + esc(query || 'Поиск') + '</span></div><div class="collectionTabs">' + menu + '</div>' + zoom + '<div class="allStorage">' + driveSummary() + '</div></aside>';
    const tools = '<div class="libraryHeading"><h1>Библиотека</h1><span>' + totalGames + '</span>' + btn('Найти игры', 'scan') + btn('Добавить EXE', 'plus', 'bright') + '</div>';
    const cards = shown.map((g, i) => {
        const image = g.file ? poster(g) : '<div class="gridArt" style="background-position:' + g.art % 3 * 50 + '% ' + (g.art < 3 ? 0 : 75) + '%"></div>';
        const fav = prefState.stars.includes(g.id) ? '<div class="tileStar">' + ic('heart', Math.min(22, side * .23), accent) + '</div>' : '';
        return '<div class="gamecard" aria-label="' + esc(g.name) + '" title="' + esc(g.name) + '"><div class="poster ' + (g.file ? 'letter' : '') + '">' + image + fav + '</div></div>';
    }).join('');
    const grid = '<div class="shelf gridShelf" style="--tile:' + side + 'px;--radius:' + Math.min(17, Math.round(side * .1)) + 'px;--space:' + gap + 'px;--columns:' + cols + ';--ring:' + (scale <= 30 ? 2 : 3) + 'px">' + cards + '</div>';
    const empty = '<div class="empty shelfEmpty"><strong>Игры не найдены</strong>' + btn(query ? 'Очистить поиск' : filter ? 'Все игры' : 'Добавить EXE', query ? 'refresh' : filter ? 'pad' : 'plus', 'purple') + '</div>';
    const pages = Math.ceil(totalGames / capacity);
    const pager = pages > 1 ? '<div class="shelfPages"><div>' + ic('left', 25) + '</div><b>' + (Math.floor(offset / capacity) + 1) + ' / ' + pages + '</b><div>' + ic('arrow', 25) + '</div></div>' : '';
    const bar = '<div class="libraryBottom"><div class="gridSort">' + ic('sort', 24, accent) + sortModes[sortBy] + ic('down', 20) + '</div><div class="gridSelected"><b></b><span></span></div>' + pager + '</div>';
    return '<div class="library collectionView">' + sidebar + '<section class="collectionMain">' + tools + (list.length ? grid : empty) + bar + '</section></div>' + foot('Открыть', 'Запустить', 'Поиск');
}
function bindLibrary() {
    bind('.collectionSearch', 'search', () => textEdit('library', query));
    bind('.libraryHeading .btn', 'scan', () => show('sources', 'steam'));
    bind('.libraryHeading .btn:last-child', 'add', () => browse());
    all('.collectionRow').forEach((e, i) => bind(e, 'filter' + i, () => {
        if (i === 4) {
            show('groups', 'group0');
            return;
        }
        filter = i;
        sortBy = i === 3 ? 2 : prefState.libraryOrder;
        offset = 0;
        draw();
    }));
    bind('.scaleControl', 'tileScale', () => show('scalePicker', 'adjustSize'), changeScale);
    bind('.allStorage', 'storage', () => { diskPage = 0; requestStorage(); show('disks', 'close'); });
    bind('.gridSort', 'sort', () => show('libSort', 'order' + sortBy));
    bind('.shelfPages>div:first-child', 'gridPrev', () => pageStep(-1));
    bind('.shelfPages>div:last-child', 'gridNext', () => pageStep(1));
    all('.gamecard').forEach((el, i) => bind(el, 'item' + i, () => showGame(shown[i])));
    bind('.shelfEmpty .btn', 'empty', () => { if (query || filter) {
        query = '';
        offset = filter = 0;
        current = 'item0';
        draw();
    }
    else
        browse(); });
    libraryInfo(shown[0]);
}
let net = { address: '', code: '', fingerprint: '', addresses: [], guest: false, hosting: false, active: false };
let myId = '';
function suffix(id) { return id && /^\d{16}$/.test(id) ? '#' + id.slice(-4) : ''; }
function playerLabel(name, id) {
    const tag = suffix(id);
    return '<span class="playerLabel' + (name.length > 11 ? ' wideName' : '') + '"><bdi>' + esc(name) + '</bdi>' + (tag ? '<em>' + tag + '</em>' : '') + '</span>';
}
function copyMyId() { if (myId)
    send('copyId', { name: prefState.profile }); }
function pasteId() { send('pasteId', { purpose }); }
function isFriendHandle(text) { return /^[^\r\n]{1,16}#[0-9]{4}$/.test(text) && text.slice(0, -5) === text.slice(0, -5).trim(); }
function oldFriendCode(text) { return /^(?:\d{8}|\d{16})$/.test(text); }
let social, selectedPeer = '', deliveryTo = '', requestPage = 0, invitePage = 0, peoplePage = 0, chatOffset = 0;
let visibleFriends = [];
function socialSend(action, value = '', target = '') {
    if (!bridge) {
        notice('Откройте ШТОРМ для Windows');
        return;
    }
    send('friends', { action, value, target, name: prefState.profile, avatar: prefState.avatar });
}
const linkMode = 'storm-link';
let linkInfo = { state: 'Нужен профиль', configured: false, enabled: false, online: false, address: '', endpoint: '', stamp: 0, preview: null };
function linkSend(action, id = '') { if (!bridge) {
    notice('Запустите ШТОРМ для Windows');
    return;
} send('link', { action, id }); }
function openLinkGroup() {
    if (social && !social.mesh) {
        notice('Сначала отключите текущую сессию');
        return;
    }
    if (sync.active && sync.address !== linkMode) {
        show('switchLink', 'confirmLink');
        return;
    }
    meshLocal = linkMode;
    syncSend('status');
    show('mesh', sync.active ? 'meshAdd' : sync.configured ? 'meshResume' : 'meshCreate');
}
function linkReadout() {
    const r = linkInfo;
    return '<div class="wgReadout"><b>' + esc(r.state) + '</b><div>IP профиля <span>' + esc(r.address || '—') + '</span></div><div>Последний обмен ключами <span>' + (r.stamp ? new Date(r.stamp * 1000).toLocaleTimeString('ru-RU') : '—') + '</span></div></div>';
}
let sync = { labels: {}, configured: false, active: false, listening: false, address: '', addresses: [], peers: [], online: 0, known: 0, problem: '' };
let meshLocal = '', meshPage = 0;
function syncSend(action, value = '', address = '') {
    if (!bridge) {
        notice('Откройте приложение Windows');
        return;
    }
    send('sync', { action, value, address, name: prefState.profile, avatar: prefState.avatar });
}
function openMesh() { meshLocal = sync.address || (linkInfo.enabled ? linkMode : ''); syncSend('status'); show('mesh', sync.active ? 'meshAdd' : sync.configured ? 'meshResume' : 'meshCreate'); }
function socialAlert(text, visible = true) {
    if (!prefState.notifications || prefState.presence === 'dnd')
        return;
    if (visible)
        notice(text);
    send('notify', { text });
}
function socialEvent(m) {
    if (m.kind === 'socialStatus') {
        if (!m.error && net && JSON.stringify(net) === JSON.stringify(m) && (!social || m.active))
            return;
        const redraw = !!social || section === 2 || section === 3;
        net = m;
        if (!m.active) {
            if (social && ['requests', 'pickGame'].includes(modal)) {
                modal = '';
                current = 'startFriends';
            }
            endCall();
            if (modal.startsWith('voice') && modal !== 'voiceDevice')
                modal = '';
            social = undefined;
            selectedPeer = '';
            chatOffset = 0;
        }
        if (redraw)
            draw();
        if (m.error)
            notice(m.error);
    }
    else if (m.kind === 'socialError') {
        if (voiceWaiting) {
            voiceWaiting = undefined;
            draw();
        }
        notice(m.error);
    }
    else if (m.kind === 'social') {
        const first = !social;
        const old = social?.messages.at(-1)?.id;
        const invited = m.voice?.invites?.find((x) => !social?.voice?.invites.some(i => i.code === x.code));
        social = m;
        syncVoice();
        if (first) {
            friendTab = 1;
            peoplePage = 0;
            friendQuery = '';
            selectedPeer = '';
            // Never mix sample profiles or games with a connected session.
        }
        const latest = social.messages.at(-1);
        if (latest && latest.id !== old && latest.from === selectedPeer)
            chatOffset = 0;
        if (document.hidden && !panel)
            deferredView = true;
        else if (section === 2 || section === 0 || section === 3 || first || modal === 'requests' || modal.startsWith('voice'))
            draw();
        else
            voiceHeader();
        if (invited && !first)
            socialAlert(invited.from + ' приглашает в тусовку «' + invited.name + '»');
        if (social.note)
            notice(social.note);
        if (!first && latest && latest.id !== old && latest.from !== social.id) {
            const sender = social.friends.find(p => p.id === latest.from)?.name || 'Друг';
            socialAlert(latest.game ? sender + ' приглашает поиграть в ' + latest.game : 'Новое сообщение · ' + sender, !(section === 2 && latest.from === selectedPeer && !modal));
        }
    }
}
function onlineList() { return social?.friends.filter(f => f.online) || []; }
function personState(p) { return !p.online ? 'Не в сети' : p.presence === 'dnd' ? 'Не беспокоить' : p.game ? 'Играет в ' + p.game : 'В сети'; }
function invitationCard(m, mine, stamp) {
    const thumb = m.art && social?.covers?.[m.art];
    const match = local.find(g => g.name.toLowerCase() === m.game.toLowerCase());
    const url = thumb && thumb.length <= 8192 && /^\/9j\/[A-Za-z0-9+/]+={0,2}$/.test(thumb)
        ? 'data:image/jpeg;base64,' + thumb : artUrl(match?.cover) || artUrl(match?.hero);
    const pending = !mine && !m.answer;
    const art = '<div class="inviteArt">' + ic('pad', 39) + (url ? '<img alt="" src="' + url + '">' : '') + '</div>';
    const text = '<div class="inviteText">' + (mine ? 'Вы пригласили поиграть в' : 'Вас пригласили поиграть в') + '<b class="' + (m.game.length > 65 ? 'longName' : '') + '">' + esc(m.game) + '</b></div>';
    const controls = pending ? '<div class="inviteActions"><div>Принять</div><div>Отклонить</div></div>' :
        '<div class="inviteState">' + (m.answer === 'yes' ? 'Принято' : m.answer === 'no' ? 'Отклонено' : 'Отправлено') + '</div>';
    return '<div class="gameInvite ' + (pending ? 'pending' : m.answer === 'yes' ? 'accepted' : '') + '">' + art + text + controls + '<time>' + stamp + '</time></div>';
}
function bindFriends() {
    const me = social;
    const buttons = $('.titlebar .buttons');
    buttons.innerHTML = btn(me ? 'Синхронизация' : 'Подключение', 'net') + btn('Поиск', 'search') + btn('Заявки' + (me?.incoming.length ? ' <span class="badge">' + me.incoming.length + '</span>' : ''), 'mail') + btn('Добавить друга', 'userplus', 'bright');
    $('.total').textContent = me ? onlineList().length + ' в сети' : 'Без подключения';
    bind('.titlebar .btn', 'server', openMesh);
    bind('.titlebar .btn:nth-child(2)', 'searchFriends', () => textEdit('friends', friendQuery));
    bind('.titlebar .btn:nth-child(3)', 'requests', () => { if (!me) {
        openMesh();
        return;
    } requestPage = 0; show('requests', 'accept'); });
    bind('.titlebar .btn:nth-child(4)', 'addFriend', () => me ? textEdit('addContact') : openMesh());
    all('.fleft .tabs>div').forEach((el, i) => { el.classList.toggle('current', friendTab === i); bind(el, 'ft' + i, () => { friendTab = i; peoplePage = 0; selectedPeer = ''; chatOffset = 0; draw(); }); });
    visibleFriends = (me?.friends || []).filter(f => (friendTab === 1 || (friendTab === 0 ? f.online : f.star)) && (f.name + suffix(f.stormId)).toLowerCase().includes(friendQuery.toLowerCase()));
    const found = visibleFriends;
    if (peoplePage >= found.length)
        peoplePage = 0;
    const shown = found.slice(peoplePage, peoplePage + 6);
    const person = shown.find(p => p.id === selectedPeer) || shown[0];
    if (selectedPeer !== person?.id)
        chatOffset = 0;
    selectedPeer = person?.id || '';
    $('.flist').innerHTML = shown.map(p => '<div class="friend ' + (p.id === selectedPeer ? 'focus' : '') + '"><div class="pic">' + av(p.avatar, 66) + '<i class="' + (p.online ? p.game ? 'playing' : 'online' : 'absent') + '"></i></div><div class="fcopy"><b>' + playerLabel(p.name, p.stormId) + '</b><span>' + esc(personState(p)) + '</span></div>' + (p.star ? ic('heart', 25, accent) : p.id === selectedPeer ? ic('arrow', 26) : '') + '</div>').join('') || empty(me ? 'Список пуст' : 'Друзья', me ? (friendQuery ? 'Измените запрос поиска' : 'В этой группе пока никого нет') : 'Подключитесь к группе', 'friends');
    all('.friend').forEach((el, i) => bind(el, 'friend' + shown[i].id, () => { selectedPeer = shown[i].id; chatOffset = 0; current = 'compose'; draw(); }));
    if (!me || !person) {
        $('.dialogPanel').innerHTML = '<div class="empty socialEmpty">' + ic(me ? 'chat' : 'friends', 62, accent) + '<strong>' + (myId ? playerLabel(prefState.profile, myId) : me ? 'Ваш код друга · ' + esc(me.id) : 'Играйте вместе') + '</strong><span>' + (me ? 'Чтобы добавить друга, введите его ник и четыре цифры после #.' : 'Создайте группу синхронизации или войдите в группу друзей.') + '</span>' + btn(me ? 'Добавить друга' : 'Подключение', me ? 'userplus' : 'net', 'purple') + '</div>';
        bind('.socialEmpty .btn', 'startFriends', () => me ? textEdit('addContact') : openMesh());
        return;
    }
    const them = person.id;
    $('.nickname h2').innerHTML = playerLabel(person.name, person.stormId);
    $('.nickname>div').innerHTML = ic(person.online ? person.game ? 'pad' : 'person' : 'offline', 24, accent) + '<span>' + esc(personState(person)) + '</span>';
    $('.portraitNew').innerHTML = av(person.avatar, 76);
    $('.friends').classList.toggle('offline', !person.online);
    $('.heartBtn').innerHTML = ic(person.star ? 'heart' : 'outlineHeart', 34, accent);
    bind('.heartBtn', 'starFriend', () => socialSend('star', '', them));
    const history = me.messages.filter(m => m.from === them || m.to === them);
    const pending = history.filter(m => m.from === them && m.game && !m.answer);
    $('.day').innerHTML = '<span></span>' + (pending.length ? ic('pad', 25, accent) + 'Вас приглашают поиграть' + (pending.length > 1 ? ' · ' + pending.length : '') : history.length ? 'Переписка · ' + history.length : 'Личные сообщения') + '<span></span>';
    $('.bubbles').classList.add('chatLog');
    $('.bubbles').innerHTML = history.map(m => {
        const mine = m.from === me.id, date = new Date(m.sent);
        const stamp = (date.toDateString() === new Date().toDateString() ? '' : date.toLocaleDateString('ru-RU', { day: 'numeric', month: 'numeric' }) + ' ') + date.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
        const delivered = mine && me.mesh ? (m.delivered ? 'Доставлено' : 'В ожидании') + ' · ' : '';
        if (m.game)
            return '<div class="im ' + (mine ? 'mine' : 'theirs') + '">' + invitationCard(m, mine, delivered + stamp) + '</div>';
        return '<div class="im ' + (mine ? 'mine' : 'theirs') + '">' + (mine ? '' : av(person.avatar, 44)) + '<div class="bubble"><span>' + esc(m.text) + '</span><time>' + delivered + stamp + '</time></div>' + (mine ? av(prefState.avatar, 44) : '') + '</div>';
    }).join('') || '<div class="noLetters">Здесь появятся ваши сообщения</div>';
    all('.inviteArt img').forEach(img => img.onerror = () => img.remove());
    all('.gameInvite.pending').forEach((card, i) => {
        const m = pending[i];
        const actions = card.querySelectorAll('.inviteActions>div');
        const answer = (value) => {
            socialSend(value, m.id, them);
            point('compose');
        };
        bind(actions[0], 'yes-' + m.id, () => answer('yes'));
        bind(actions[1], 'no-' + m.id, () => answer('no'));
        card.onclick = e => { if (!e.target.closest('[data-id]'))
            point('yes-' + m.id); };
    });
    if (!modal && /^(yes|no)-/.test(current) && !commands.has(current))
        current = 'compose';
    const log = $('.bubbles');
    log.scrollTop = log.scrollHeight - log.clientHeight - chatOffset;
    log.onscroll = () => {
        if (!log.isConnected)
            return;
        chatOffset = Math.max(0, log.scrollHeight - log.clientHeight - log.scrollTop);
        const active = log.querySelector('.cursor')?.getBoundingClientRect(), bounds = log.getBoundingClientRect();
        if (active && (active.bottom <= bounds.top || active.top >= bounds.bottom))
            point('compose');
    };
    bind('.write', 'compose', () => { deliveryTo = them; textEdit('chat'); });
    bind('.invitations .btn', 'invite0', () => { if (!local.length) {
        notice('Сначала добавьте игру в библиотеку');
        return;
    } deliveryTo = them; invitePage = 0; show('pickGame', 'choice0'); });
    bind('.invitations .btn:last-child', 'invite1', () => inviteToParty(them));
    if (!current || current === 'startFriends' || current.startsWith('friend') && !commands.has(current))
        current = 'friend' + them;
}
let voiceHost = '';
let voiceDraft = { create: false, value: '', name: '', invite: '', incoming: false };
let voiceWaiting, voicePage = 0, deviceKind = 'audioinput';
function roomNow() { return social?.voice?.room; }
function voiceHeader() {
    if (!$('.party'))
        return;
    const others = roomNow()?.members.filter(m => m.id !== social?.id) || [];
    $('.party').classList.add('realVoice');
    $('.party').classList.toggle('gameSamples', !social && prefState.samples && (section === 0 || section === 1));
    $('.party').innerHTML = ic('wave', 26, accent) + others.map(m => av(m.avatar, 44).replace('class="av ', 'data-member="' + esc(m.id) + '" class="av ')).join('') +
        ('<div class="ghost">' + ic('person', 21) + '</div>').repeat(Math.max(0, 3 - others.length)) +
        (social?.voice?.invites.length ? '<b class="voiceBadge">' + social.voice.invites.length + '</b>' : '');
}
function endCall() {
    call?.close();
    call = undefined;
    voiceWaiting = undefined;
}
function syncVoice() {
    const room = roomNow(), me = room?.members.find(m => m.id === social?.id);
    if (!room || !me) {
        if (call)
            endCall();
        return;
    }
    if (call?.self.token !== me.token) {
        const start = voiceWaiting;
        endCall();
        if (!start) {
            send('voice', { action: 'voiceLeave', token: me.token });
            return;
        }
        try {
            call = new VoiceCall(me);
        }
        catch {
            send('voice', { action: 'voiceLeave', token: me.token });
            notice('Не удалось открыть аудиоустройство');
            return;
        }
        if (start.mic)
            call.toggle();
        if (start.invite)
            voiceSend('voiceInvite', '', start.invite);
        if (!modal && section === 3)
            current = 'mute';
    }
    call.sync(room);
}
function voiceReady() {
    if (!social) {
        openMesh();
        return false;
    }
    if (!social.voice) {
        notice('Обновите ШТОРМ на обоих ПК');
        return false;
    }
    if (voiceWaiting) {
        notice('Дождитесь подключения к каналу');
        return false;
    }
    return true;
}
function prepareChannel(create, invite = '') {
    if (!voiceReady())
        return;
    if (roomNow()) {
        notice('Сначала покиньте текущий канал');
        return;
    }
    voiceHost = '';
    voiceDraft = { create, invite, value: '', name: '', incoming: false };
    textEdit(create ? 'channelName' : 'channelCode');
}
function confirmVoice() { show('voiceConnect', prefState.mute ? 'listen' : 'withMic'); }
function joinVoice(mic) {
    if (!voiceReady() || roomNow())
        return;
    voiceWaiting = { mic, invite: voiceDraft.invite };
    const request = voiceWaiting;
    voiceSend(voiceDraft.create ? 'voiceCreate' : 'voiceJoin', voiceDraft.value, voiceHost);
    dismiss();
    if (section !== 3)
        nav(3);
    window.setTimeout(() => { if (voiceWaiting === request) {
        voiceWaiting = undefined;
        draw();
        notice('Канал не ответил. Повторите вход.');
    } }, 12000);
}
function inviteToParty(id = '') {
    if (!voiceReady())
        return;
    if (!roomNow()) {
        prepareChannel(true, id);
        return;
    }
    if (social?.mesh && roomNow()?.host !== social.id) {
        notice('Приглашения отправляет создатель канала');
        return;
    }
    if (id) {
        voiceSend('voiceInvite', '', id);
        return;
    }
    voicePage = 0;
    show('voiceFriends', 'vPick0');
}
function voiceInvitation(item) {
    if (roomNow()) {
        notice('Сначала покиньте текущий канал');
        return;
    }
    voiceHost = item.host || '';
    voiceDraft = { value: item.code, name: item.name, create: false, incoming: true, invite: '' };
    confirmVoice();
}
function liveMate(m) {
    const own = m.id === social?.id;
    return '<div class="mate ' + (own ? 'own' : '') + '" data-member="' + esc(m.id) + '"><div class="playerInfo">' + av(m.avatar, 73) +
        '<div class="gamer"><b>' + esc(m.name) + (own ? ' <em>(вы)</em>' : '') + '</b>' +
        (m.game ? '<span>' + ic('pad', 23, accent) + '<i>' + esc(m.game) + '</i></span>' : '') + '</div></div>' +
        '<div class="voiceStatus"></div>' + (own ? '<div></div>' : level(peerVolume(m.id))) + '<div class="micState"></div>' + (own ? '' : '<div class="peerMute' + (localMute(m.id) ? ' off' : '') + '" aria-pressed="' + localMute(m.id) + '" aria-label="' + (localMute(m.id) ? 'Включить звук' : 'Заглушить') + ' · ' + esc(m.name) + '">' + ic(localMute(m.id) ? 'speakerOff' : 'volume', 26) + '</div>') + '</div>';
}
function openSound() {
    audio = true;
    current = 'gain4';
    draw(true);
    void enumerateVoice();
}
navigator.mediaDevices?.addEventListener?.('devicechange', () => { if (audio)
    void enumerateVoice(); });
window.setInterval(() => { if (audio && section === 3 && !document.hidden && bridge)
    send('audio', { action: 'list' }); }, 2000);
function bindParty() {
    const room = roomNow(), invites = social?.voice?.invites || [];
    bind('.titlebar .btn', 'voiceCode', () => prepareChannel(false));
    bind('.titlebar .btn:last-child', 'voiceCreate', () => prepareChannel(true));
    function slider(el, id, get, set) {
        if (!el)
            return;
        el.classList.remove('adjusting');
        const update = () => { el.querySelector('b').textContent = get() + '%'; el.querySelector('.level i').style.width = get() + '%'; };
        update();
        bind(el, id, () => notice('Меняйте громкость кнопками влево и вправо'), dir => {
            set(Math.max(0, Math.min(100, get() + dir * 5)));
            call?.applyLevels();
            save();
            update();
        });
    }
    if (room && call) {
        $('.meetingTitle h2').textContent = room.name;
        $('.meetingTitle>span').innerHTML = ic('friends', 24) + room.members.length + ' / 4 · Код ' + esc(room.code);
        if (social?.mesh && room.host !== social.id)
            $('.meetingTitle .btn').remove();
        else
            bind('.meetingTitle .btn', 'invite', () => inviteToParty());
        const other = room.members.filter(m => m.id !== social.id);
        $('.people').innerHTML = [call.self, ...other].map(m => liveMate(room.members.find(x => x.id === m.id))).join('');
        all('.mate .gain').forEach((el, i) => {
            const id = other[i].id;
            slider(el, 'member' + id, () => peerVolume(id), n => { prefState.voiceLevels[peerKey(id)] = n; });
        });
        all('.mate .peerMute').forEach((el, i) => {
            const id = other[i].id;
            bind(el, 'silence' + id, () => { toggle(prefState.silenced, peerKey(id)); call?.applyLevels(); });
        });
        $('.overall .level').insertAdjacentHTML('beforebegin', '<div class="step">' + ic('minus', 22) + '</div>');
        $('.overall .level').insertAdjacentHTML('afterend', '<div class="step">' + ic('plus', 22) + '</div>');
        slider($('.overall'), 'gain3', () => prefState.vol[3], n => prefState.vol[3] = n);
        call.paint();
    }
    else {
        const hint = voiceWaiting ? 'Подключение…' : !social ? 'Для голосовой связи подключитесь к группе друзей.' : invites.length ? 'Выберите приглашение справа или введите код канала.' : 'Создайте канал для своей компании или войдите по коду.';
        $('.voicesBox').innerHTML = '<div class="empty voiceIdle">' + ic('headphones', 68, accent) + '<strong>' + (invites.length ? 'Вас приглашают в тусовку' : 'Голосовая связь') + '</strong><span>' + hint + '</span>' +
            (voiceWaiting ? '' : !social ? btn('Синхронизация', 'net', 'purple') : invites.length ? btn('Открыть приглашение', 'mail', 'purple') : btn('Создать канал', 'plus', 'purple')) + '</div>';
        bind('.voiceIdle .btn', 'startVoice', () => !social ? openMesh() : invites.length ? voiceInvitation(invites[0]) : prepareChannel(true));
    }
    if (audio) {
        bind('.soundOps .opHead', 'backSound', back);
        bind('.soundOps>.btn', 'done', back);
        slider($('.soundLevel .gain'), 'gain4', () => prefState.vol[4], n => prefState.vol[4] = n);
        all('.soundOps .audioAction').forEach((el, i) => {
            const id = i ? prefState.speaker : prefState.microphone;
            el.innerHTML = '<i>' + esc(audioLabel(id)) + '</i><span>' + ic('down') + '</span>';
            bind(el, 'device' + i, () => {
                deviceKind = i ? 'audiooutput' : 'audioinput';
                const at = availableAudio(deviceKind).findIndex(d => d.deviceId === id) + 1;
                voicePage = Math.floor(at / audioPageSize) * audioPageSize;
                show('voiceDevice', 'vPick' + at % audioPageSize);
                void enumerateVoice();
            });
        });
    }
    else {
        const live = !!call;
        const mic = $('.topActions .purple');
        mic.innerHTML = ic(call?.mic ? 'mute' : 'mic') + (call?.pending ? 'Отменить' : call?.mic ? 'Выключить микрофон' : live ? 'Включить микрофон' : prefState.mute ? 'Вход без микрофона' : 'Вход с микрофоном');
        bind(mic, 'mute', () => { if (call)
            call.toggle();
        else {
            prefState.mute = !prefState.mute;
            save();
            draw();
        } });
        if (live)
            bind('.topActions .danger', 'leave', () => { voiceSend('voiceLeave'); endCall(); current = 'startVoice'; draw(); });
        else
            $('.topActions .danger').remove();
        bind('.ops .audioAction', 'sound', openSound);
        all('.ops .channel').forEach(e => e.remove());
        $('.second .num').textContent = String(invites.length + (room ? 1 : 0));
        if (room)
            $('.ops').insertAdjacentHTML('beforeend', channel('<i>' + esc(room.name) + '</i>', room.members.length, false, true));
        const max = room ? 3 : 4;
        for (const inv of invites.slice(0, invites.length > max ? max - 1 : max))
            $('.ops').insertAdjacentHTML('beforeend', channel('<i>' + esc(inv.name) + ' · ' + esc(inv.from) + '</i>', inv.count, true, false));
        if (invites.length > max)
            $('.ops').insertAdjacentHTML('beforeend', channel('Все приглашения', invites.length, false, false));
        if (!room && !invites.length)
            $('.ops').insertAdjacentHTML('beforeend', '<div class="noChannels">Здесь появятся ваш канал и приглашения от друзей.</div>');
        all('.ops .channel').forEach((el, i) => {
            if (room && i === 0) {
                bind(el, 'roomInfo', () => show('voiceInfo', 'close'));
                return;
            }
            const index = i - (room ? 1 : 0);
            bind(el, 'channel' + index, () => { if (invites.length > max && index === max - 1) {
                voicePage = 0;
                show('voiceInbox', 'vPick0');
            }
            else
                voiceInvitation(invites[index]); });
        });
    }
    if (!modal && !commands.has(current))
        current = audio ? 'gain4' : call ? 'mute' : commands.has('startVoice') ? 'startVoice' : 'voiceCreate';
}
function selectVoiceDevice(id) {
    if (deviceKind === 'audioinput') {
        prefState.microphone = id;
        if (call?.mic || call?.pending) {
            call.stopMic();
            call.toggle();
        }
    }
    else if (call)
        void call.output(id);
    else
        prefState.speaker = id;
    save();
    dismiss();
}
function linkView() {
    if (sub === 'create')
        return create();
    if (sub === 'code')
        return code();
    if (sub === 'plan' && lobby.current)
        return manage();
    return hub();
}
let wg = { report: { installed: false, ip: '', state: 'Нет данных', ping: null, handshake: null, conflict: false },
    slot: 2, endpoint: '', port: 51820, router: false, pub: '', exported: false, note: '' };
function wireSend(action, field = '', value = '') {
    if (!bridge) {
        if (action !== 'status')
            notice('Откройте ШТОРМ для Windows');
        return;
    }
    send('wireguard', { action, field, value });
}
function openWG() { show('link', linkInfo.enabled ? 'linkGroup' : linkInfo.configured ? 'linkConnect' : 'linkImport'); linkSend('status'); }
function wgReadout() {
    const r = wg.report;
    return '<div class="wgReadout"><b>' + esc(r.state) + '</b><div>Адрес ПК <span>' + esc(r.ip || '—') + '</span></div><div>Пинг до сервера <span>' + (r.ping == null ? '—' : r.ping + ' мс') + '</span></div>' +
        (r.handshake != null ? '<div>Обмен ключами <span>' + r.handshake + ' с назад</span></div>' : '') + '</div>';
}
let detectedPorts = [];
const gamesByPort = [[25565, 'Minecraft Java', 'mc'], [7777, 'Terraria', 'terraria'], [19132, 'Minecraft Bedrock', 'bedrock'], [34197, 'Factorio', 'factorio'], [27015, 'Source', 'source'], [2456, 'Valheim', 'valheim']];
function protocol(port) { return port === 25565 || port === 7777 ? 'TCP' : 'UDP'; }
let lobby = { groupRoute: '', reconnecting: false, me: '', route: '', pending: false, code: '', gameAddress: '', peers: [], offers: [], current: null };
let roomPage = 0, memberPage = 0, choosePage = 0, showCode = false, chosenPeer = '', joiningHost = '';
function roomSend(action, extra = {}) {
    if (!bridge) {
        notice('Откройте ШТОРМ для Windows');
        return;
    }
    send('room', { action, ...extra });
}
function available() {
    if (lobby.route)
        return true;
    if (sync.active) {
        notice(sync.problem || 'Ждём соединения с группой');
        return false;
    }
    show('roomSetup', 'roomConnect');
    return false;
}
function enterRoom(peer, code = '') { if (!available())
    return; roomSend('join', { peer, code }); }
function choosePort() { detectedPorts = []; show('gamePort', 'noPort'); roomSend('detect'); }
function chooseHost() {
    if (!available())
        return;
    if (codeDigits.length !== 6) {
        notice('Нужно шесть цифр');
        return;
    }
    if (!lobby.peers.length) {
        notice('Нет друзей с активным STORM LINK');
        return;
    }
    choosePage = 0;
    show('chooseHost', 'rp0');
}
function openRoom() { sub = 'plan'; showCode = false; memberPage = 0; current = lobby.current?.host === lobby.me ? 'roomInvite' : 'roomLeave'; draw(true); }
function renderLobby(r) {
    const mine = r.host === lobby.me, gameAddr = lobby.gameAddress;
    $('.manage h1').textContent = r.name;
    $('.game').innerHTML = ic('pad') + esc(r.game) + '<i></i>' + ic('lock') + (r.hidden ? 'По коду' : 'Для друзей') + '<i></i>' + ic('net') + esc(lobby.route) + (r.port ? ' · ' + protocol(r.port) + ' ' + r.port : '');
    $('.manage .buttons').innerHTML = (mine ? btn('Пригласить', 'userplus', 'purple') : '') + (gameAddr ? btn(esc(gameAddr), 'copy', mine ? '' : 'purple') : '') + btn(mine ? 'Закрыть комнату' : 'Выйти', 'enter', 'danger');
    const actions = all('.manage .buttons .btn');
    if (mine)
        bind(actions.shift(), 'roomInvite', () => { choosePage = 0; show('roomInvite', 'rp0'); });
    if (gameAddr)
        bind(actions.shift(), 'copyGame', () => roomSend('copy'));
    bind(actions[0], 'roomLeave', () => show('leaveRoom', 'cancel'));
    $('.list .capacity').textContent = r.count + ' из ' + r.limit;
    if (mine) {
        $('.list .code').innerHTML = key('X') + (showCode ? esc(lobby.code) : 'Показать код');
        bind('.list .code', 'revealCode', () => { showCode = !showCode; draw(); });
    }
    else
        $('.list .code').remove();
    all('.list .row:not(.columns)').forEach(n => n.remove());
    memberPage = Math.min(memberPage, Math.max(0, Math.ceil(r.members.length / 3) - 1));
    const visible = r.members.slice(memberPage * 3, memberPage * 3 + 3);
    $('.columns').innerHTML = '<div>Игрок</div><div>Роль</div><div>IP в группе</div><div>Соединение</div><div>Пинг до хоста</div><div></div>';
    $('.columns').insertAdjacentHTML('afterend', visible.map(p => {
        const host = p.id === r.host;
        return '<div class="row roomPlayer"><div class="player">' + av(p.avatar, 56) + '<b>' + esc(p.name) + (p.id === lobby.me ? ' <span>(вы)</span>' : '') + '</b></div><div class="role">' + (host ? ic('crown', 24, accent) + 'Владелец' : 'Участник') + '</div><div>' + esc(p.address) + '</div><div>' + (lobby.reconnecting ? 'Ожидание' : esc(p.id === lobby.me ? lobby.route : p.path || lobby.groupRoute || lobby.route)) + '</div><div>' + (lobby.reconnecting || p.ping == null ? '—' : esc(p.ping) + ' мс') + '</div><div>' + (mine && !host ? ic('more', 29) : '') + '</div></div>';
    }).join(''));
    if (mine)
        all('.roomPlayer').forEach((n, i) => { const p = visible[i]; if (p.id !== r.host)
            bind(n, 'member' + i, () => { chosenPeer = p.id; show('roomKick', 'cancel'); }); });
    const info = lobby.reconnecting ? 'Восстанавливаем связь с группой…' : !r.port ? 'Комната для сбора команды. Игровой порт не открыт.' : mine ? 'Запустите сервер игры на этом ПК, чтобы друзья могли подключиться.' : 'В игре выберите прямое подключение и укажите адрес выше.';
    $('.list .note').innerHTML = ic('net', 22, accent) + info + (r.count > 3 ? '<span>' + key('LT') + ' ' + key('RT') + ' · ' + (memberPage + 1) + ' / ' + Math.ceil(r.count / 3) + '</span>' : '');
}
function bindLink() {
    if (sub === 'create') {
        $('.setup h1').textContent = 'Создать комнату';
        const values = [draft.name, draft.game + (draft.port ? ' · ' + draft.port : ''), draft.hidden ? 'По коду' : 'Для друзей', String(draft.limit)];
        all('.line').forEach((el, i) => {
            el.classList.remove('focus');
            const b = el.querySelector('b');
            b.innerHTML = (i < 2 ? '' : ic('left', 22)) + esc(values[i]) + ic(i < 2 ? 'edit' : 'arrow', 22);
            const slide = (n) => { if (i === 2)
                draft.hidden = !draft.hidden;
            else
                draft.limit = Math.min(16, Math.max(2, draft.limit + n)); draw(); };
            bind(el, 'field' + i, () => i === 0 ? textEdit('room', draft.name) : i === 1 ? choosePort() : slide(1), i >= 2 ? slide : undefined);
        });
        $('.hint').textContent = draft.port ? 'Участники получат доступ к порту ' + protocol(draft.port) + ' ' + draft.port + ' игры на вашем ПК.' : draft.hidden ? 'Друг сможет войти по коду или приглашению.' : 'Комната видна друзьям в вашей группе.';
        $('.sheet .btn').innerHTML = ic('plus') + 'Создать комнату';
        bind('.sheet .btn', 'plan', () => { if (available())
            roomSend('create', draft); });
        bind('.sheet .btn:last-child', 'cancel', back);
    }
    else if (sub === 'code') {
        $('.intro').textContent = 'Введите код из шести цифр и выберите друга';
        all('.digits>div').forEach((e, i) => { e.textContent = codeDigits[i] || ''; e.classList.toggle('current', i === codeDigits.length); });
        all('.cell').forEach((el, i) => {
            const num = i === 10 ? '0' : String(i + 1);
            el.classList.remove('focus');
            if (i === 11)
                el.classList.toggle('disabled', codeDigits.length < 6);
            bind(el, 'num' + i, () => {
                if (i === 11) {
                    chooseHost();
                    return;
                }
                codeDigits = i === 9 ? codeDigits.slice(0, -1) : (codeDigits + num).slice(0, 6);
                draw();
            });
        });
    }
    else if (sub === 'plan' && lobby.current) {
        renderLobby(lobby.current);
    }
    else {
        const rooms = lobby.offers.filter(r => r.id !== lobby.current?.id);
        roomPage = Math.min(roomPage, Math.max(0, Math.ceil(rooms.length / 3) - 1));
        $('.rooms .num').textContent = String(rooms.length) + (rooms.length > 3 ? ' · ' + (roomPage + 1) + ' / ' + Math.ceil(rooms.length / 3) : '');
        const list = rooms.slice(roomPage * 3, roomPage * 3 + 3);
        $('.roomlist').innerHTML = list.map(r => {
            const host = lobby.peers.find(p => p.id === r.host);
            return '<div class="room">' + av(host?.avatar ?? 0, 62) + '<div class="roomtext"><b>' + esc(r.name) + '</b><span>' + esc(r.game) + ' · ' + esc(host?.name || 'Друг') + (r.invited ? ' · Приглашение' : '') + '</span></div><div class="count">' + ic('friends', 24, accent) + r.count + ' / ' + r.limit + ic('arrow', 24) + '</div></div>';
        }).join('') || empty(lobby.route ? 'Нет открытых комнат' : 'Подключитесь к группе', lobby.route ? 'Создайте комнату или введите код друга' : 'Выберите «Друзья и синхронизация» в STORM LINK');
        all('.roomlist .room').forEach((el, i) => bind(el, 'offer' + i, () => {
            if (lobby.current) {
                notice('Сначала выйдите из текущей комнаты');
                return;
            }
            joiningHost = list[i].host;
            show('acceptRoom', 'joinNow');
        }));
        $('.preview').innerHTML = '<div class="heading">' + ic('net', 32, accent) + 'Подключение к WireGuard</div>' + linkReadout() + btn(linkInfo.enabled ? 'Управление связью' : 'Подключиться', 'net', 'purple');
        bind('.preview .btn', 'wgOpen', openWG);
        $('.hero p').textContent = 'Создавайте комнаты и играйте с друзьями по сети';
        $('.hero').insertAdjacentHTML('beforeend', '<div class="linknote">' + ic('net', 23, accent) + esc(lobby.reconnecting ? 'Восстанавливаем связь…' : lobby.pending ? 'Ожидаем ответа владельца' : lobby.current ? 'В комнате · ' + lobby.current.name : lobby.route ? lobby.route + ' · Друзей на связи: ' + lobby.peers.length : 'Группа синхронизации не подключена') + '</div>');
        $('.hero .btn').innerHTML = ic(lobby.current ? 'friends' : 'plus') + (lobby.current ? 'Моя комната' : lobby.pending ? 'Отменить вход' : 'Создать комнату');
        bind('.hero .btn', 'new', () => { if (lobby.current) {
            openRoom();
            return;
        } if (lobby.pending) {
            roomSend('leave');
            return;
        } sub = 'create'; current = 'field0'; draw(true); });
        $('.hero .btn:last-child').innerHTML = lobby.current ? ic('net') + 'Синхронизация' : ic('key') + 'Войти по коду';
        bind('.hero .btn:last-child', 'code', () => { if (lobby.current) {
            openMesh();
            return;
        } sub = 'code'; codeDigits = ''; current = 'num0'; draw(true); });
        $('.hero .buttons').insertAdjacentHTML('beforeend', btn('Сеть', 'net'));
        bind('.hero .btn:last-child', 'roomNetwork', () => { choosePage = 0; syncSend('status'); show('routes', 'routeLink'); });
        $('.refresh').innerHTML = key('Y') + 'Обновить';
        bind('.refresh', 'refresh', () => { roomSend('refresh'); linkSend('status'); });
        $('footer div').innerHTML = key('A') + 'Выбрать';
    }
}
let appVersion = '1.1.0';
let updateInfo = { enabled: true, installed: false, repo: '', note: '', available: '' };
const categories = [['display', 'Внешний вид и язык'], ['volume', 'Звук и микрофон'], ['net', 'Сеть'], ['pad', 'Управление'], ['power', 'Автозапуск'], ['bell', 'FPS и уведомления'], ['folder', 'Игры и загрузки']];
let autoStatus = 'unknown', autoBusy = false;
function readAutoStart() {
    if (bridge && !autoBusy)
        send('autoStart');
}
window.addEventListener('focus', () => { if (section === 5 && cat === 4)
    readAutoStart(); });
function changeAutoStart(enabled) {
    if (!bridge || autoBusy)
        return;
    autoBusy = true;
    send('autoStart', { enabled });
}
function autoRows() {
    const name = 'Запуск с Windows';
    if (!bridge)
        return [['power', name, 'В приложении Windows']];
    if (autoStatus === 'guest')
        return [['power', name, 'Только в основном профиле']];
    if (autoStatus === 'conflict')
        return [['power', name, 'Ярлык уже занят']];
    if (autoStatus === 'unknown')
        return [['power', name, 'Проверить', readAutoStart]];
    if (autoStatus === 'other')
        return [
            ['power', name, 'Обновить путь', () => changeAutoStart(true)],
            ['power', 'Прежняя версия', 'Отключить', () => changeAutoStart(false)]
        ];
    return [['power', name, autoStatus === 'on', () => changeAutoStart(autoStatus !== 'on')]];
}
function autoHint() {
    if (!bridge || autoStatus === 'guest')
        return '';
    if (autoStatus === 'other')
        return 'В автозагрузке указана другая копия ШТОРМ. Выберите «Обновить путь», чтобы запускать эту версию.';
    if (autoStatus === 'conflict')
        return 'Имя «ШТОРМ.lnk» в папке автозагрузки уже занято. ШТОРМ не изменит этот файл.';
    if (autoStatus === 'unknown')
        return 'Нажмите «Проверить», чтобы узнать состояние автозапуска.';
    return 'При включённом автозапуске ШТОРМ открывается после входа в вашу учётную запись Windows.' +
        (autoStatus === 'on' ? ' Если Windows блокирует запуск, проверьте раздел «Автозагрузка» в диспетчере задач.' : '');
}
let report, reportId = '', liveFps = null, frameTimeout = 0;
function openStats(id = '') {
    report = undefined;
    reportId = id;
    show('stats', 'close');
    send('report', { id });
}
function elapsed(seconds) {
    return seconds < 60 ? seconds + ' с' : (seconds >= 3600 ? Math.floor(seconds / 3600) + ' ч ' : '') + Math.floor(seconds % 3600 / 60) + ' мин';
}
function paintFps() {
    all('.liveFps').forEach(n => n.textContent = liveFps === null ? '' : liveFps + ' FPS');
}
function bindingValue(name) { return '<span class="shortcutValue">' + name + ic('edit', 22, accent) + '</span>'; }
function padLabel(mask = prefState.overlayPad) {
    const labels = ps ? ['×', '○', '□', '△', 'Create', 'PS', 'Options', 'L3', 'R3', 'L1', 'R1', '↑', '↓', '←', '→', 'L2', 'R2'] : ['A', 'B', 'X', 'Y', 'View', 'Xbox', 'Menu', 'LS', 'RS', 'LB', 'RB', '↑', '↓', '←', '→', 'LT', 'RT'];
    return [9, 10, 15, 16, 7, 8, 4, 5, 6, 0, 1, 2, 3, 11, 12, 13, 14].filter(id => mask & (1 << id)).map(id => labels[id]).join(' + ');
}
function kbLabel(key = prefState.overlayKey, mods = prefState.overlayMods) {
    const names = { 4: 'Колесо мыши', 5: 'Мышь 4', 6: 'Мышь 5', 9: 'Tab', 32: 'Пробел', 35: 'End', 36: 'Home', 45: 'Insert', 46: 'Delete', 192: '~' };
    const main = names[key] || (key >= 112 ? 'F' + (key - 111) : key >= 96 ? 'Num ' + (key - 96) : String.fromCharCode(key));
    return [mods & 2 ? 'Ctrl' : '', mods & 4 ? 'Shift' : '', mods & 1 ? 'Alt' : '', main].filter(Boolean).join(' + ');
}
function validKey(k, m) {
    return Number.isInteger(k) && Number.isInteger(m) && m >= 0 && m <= 7 &&
        ([4, 5, 6].includes(k) || [35, 36, 45, 46, 192].includes(k) || k >= 112 && k <= 122 || m !== 0 && (k >= 48 && k <= 57 || k >= 65 && k <= 90 || k >= 96 && k <= 105 || [9, 32].includes(k))) &&
        !((m & 1) && (k === 115 || k === 9));
}
function validPad(bits) { return Number.isInteger(bits) && bits > 0 && bits <= 0x1ffff && bits.toString(2).replace(/0/g, '').length <= 3; }
let bindingPad = false, recording = false, bindTimer = 0, newMask = 0, newKey = 0, newMods = 0;
function stopBind() {
    clearTimeout(bindTimer);
    if (bindingPad && recording)
        send('padCapture', { action: 'stop' });
    recording = false;
}
function startBind(gamepad) {
    bindingPad = gamepad;
    recording = true;
    show('bindInput', 'cancel');
    if (gamepad)
        send('padCapture', { action: 'start' });
    bindTimer = window.setTimeout(() => { if (modal === 'bindInput' && recording) {
        dismiss();
        notice('Время ожидания истекло. Кнопки не изменены.');
    } }, 20000);
}
function reviewBind(mask, key = 0, mods = 0) {
    stopBind();
    newMask = mask;
    newKey = key;
    newMods = mods;
    show('bindInput', 'bindSave');
}
function bindKB(e, k) {
    const mods = (e.altKey ? 1 : 0) | (e.ctrlKey ? 2 : 0) | (e.shiftKey ? 4 : 0);
    if (!e.metaKey && validKey(k, mods))
        reviewBind(0, k, mods);
    else
        notice('Используйте F1–F11, кнопку мыши или сочетание с Ctrl, Shift, Alt.');
}
document.addEventListener('mousedown', e => {
    if (modal !== 'bindInput' || bindingPad || !recording || ![1, 3, 4].includes(e.button))
        return;
    e.preventDefault();
    bindKB(e, e.button === 1 ? 4 : e.button === 3 ? 5 : 6);
});
function options() {
    const p = prefState;
    if (cat === 0)
        return [['globe', 'Язык интерфейса', 'Русский'], ['display', 'Режим экрана', modeNames[modes.indexOf(p.mode)], d => cycleMode(d)], ['moon', 'Цветовая тема', themeName(), () => show('palette', 'hue' + prefState.theme)], ['sun', 'Яркость свечения', `<div class="track"><div style="width:${p.glow}%"></div></div><b>${p.glow}%</b>`, d => p.glow = Math.max(0, Math.min(100, p.glow + d * 5))], ['wave', 'Анимации интерфейса', p.animation, () => p.animation = !p.animation], ['pad', 'Скрывать курсор в Big Picture', p.hide, () => p.hide = !p.hide]];
    if (cat === 1)
        return [['volume', 'Звуки интерфейса', p.sounds, () => p.sounds = !p.sounds], ['mic', 'Микрофон при входе', !p.mute, () => p.mute = !p.mute], ['mic', 'Шумоподавление', p.noise, () => { p.noise = !p.noise; call?.noise(); }], ['wave', 'Чувствительность', p.sensitivity + '%', d => { p.sensitivity = Math.min(180, Math.max(20, p.sensitivity + 10 * d)); call?.applyLevels(); }], ['headphones', 'Настройки звука', 'Открыть', () => { nav(3); openSound(); }]];
    if (cat === 2)
        return [['net', 'STORM LINK · WireGuard', linkInfo.state, openWG], ['globe', 'Синхронизация', sync.active ? 'Включена' : 'Открыть', openMesh], ['person', 'Статус в группе', { online: 'В сети', dnd: 'Не беспокоить', invisible: 'Невидимый' }[p.presence], d => { const modes = ['online', 'dnd', 'invisible']; p.presence = modes[(modes.indexOf(p.presence) + d + 3) % 3]; }], ['net', 'Прямое подключение P2P', p.direct, () => { if (p.direct)
                    p.direct = false;
                else
                    show('enableDirect', 'cancel'); }]];
    if (cat === 3)
        return [['pad', 'Контроллер', device || 'Не подключён'], ['pad', 'Подсказки', p.pad, d => p.pad = kinds[(kinds.indexOf(p.pad) + d + 3) % 3]], ['gear', 'SDL3', activeSDL ? 'Готово' : 'Недоступно'], ['menu', 'Как управлять', 'Открыть', () => show('help', 'close')],
            ['pad', 'Оверлей · Геймпад', bindingValue(padLabel()), () => startBind(true)],
            ['keyboard', 'Оверлей · Клавиатура и мышь', bindingValue(kbLabel()), () => startBind(false)]];
    if (cat === 4)
        return [...autoRows(), ['display', 'Режим при старте', modeNames[modes.indexOf(p.mode)], d => cycleMode(d)]];
    if (cat === 5)
        return [['display', 'Записывать FPS игры', p.fps, () => p.fps = !p.fps], ['bell', 'Уведомления друзей', p.notifications, () => p.notifications = !p.notifications], ['trophy', 'Игровая статистика', 'Открыть', () => openStats()], ['pad', 'Игровой оверлей', p.gamePanel, () => p.gamePanel = !p.gamePanel],
            ['refresh', 'Автообновление', updateInfo.enabled, () => send('updates', { action: 'toggle' })],
            ['globe', 'Версия ' + appVersion, updateInfo.available ? 'Доступно обновление' : updateInfo.note || (!updateInfo.installed ? 'Нужна установка' : 'Проверить обновления'), () => updateInfo.available ? show('installUpdate', 'applyUpdate') : send('updates', { action: 'check' })]];
    return [['folder', 'Мои игры', String(local.length)], ['scan', 'Найти игры', 'Открыть', () => show('sources', 'steam')], ['plus', 'Добавить EXE', 'Выбрать файл', () => browse()], ['refresh', 'Недостающие обложки', 'Найти', () => { show('saving'); send('refreshArt'); }]];
}
function settingsView() {
    const fields = options().map(([icon, title, value, act]) => act ? pref(icon, title, value) : `<div class="pref static">${ic(icon, 29, accent)}${title}<div class="val long">${esc(value)}</div></div>`).join('');
    return `<div class="settings">${title('Настройки', '', btn('Сбросить раздел', 'refresh'))}<div class="split">
 <section class="categories">${categories.map(([i, s], n) => `<div class="category ${n === cat ? 'here' : ''}">${ic(i, 30, accent)}${s}${n === cat ? ic('arrow', 24) : ''}</div>`).join('')}</section>
 <section class="prefs"><div class="heading">${categories[cat][1]}</div>${fields}${cat === 5 ? '<p class="hintText">Оверлей · ' + kbLabel() + ' или ' + padLabel() + '. Назначить кнопки можно в разделе «Управление».</p><div class="liveFps">' + (liveFps === null ? '' : liveFps + ' FPS') + '</div>' : ''}${cat === 4 && autoHint() ? '<p class="hintText">' + autoHint() + '</p>' : ''}</section></div></div>${foot('Изменить', 'Сбросить раздел', '')}`;
}
function bindSettings() {
    bind('.titlebar .btn', 'reset', () => show('reset', 'cancel'));
    all('.category').forEach((el, i) => bind(el, 'cat' + i, () => { cat = i; current = 'cat' + i; draw(); if (cat === 4)
        readAutoStart(); if (cat === 5)
        send('updates', { action: 'status' }); }));
    const rows = options();
    all('.pref').forEach((el, i) => {
        const act = rows[i][3];
        if (!act)
            return;
        if (cat === 4 && i < rows.length - 1) {
            bind(el, 'opt' + i, () => act(1));
            if (typeof rows[i][2] === 'boolean') {
                el.setAttribute('role', 'switch');
                el.setAttribute('aria-checked', String(rows[i][2]));
            }
            return;
        }
        const run = (d) => { act(d); save(); draw(); reveal(); };
        bind(el, 'opt' + i, () => run(1), cat === 0 && [1, 3].includes(i) || cat === 1 && i === 3 || cat === 2 && i === 2 || cat === 3 && i === 1 || cat === 4 && i === rows.length - 1 ? run : undefined);
    });
}
function reset() {
    if (cat === 0) {
        Object.assign(prefState, { theme: 270, mode: defaults.mode, glow: defaults.glow, animation: true, hide: true });
        send('mode', { value: prefState.mode });
    }
    if (cat === 1) {
        prefState.sensitivity = 100;
        prefState.noise = true;
        prefState.vol = [...defaults.vol];
        prefState.mute = false;
        prefState.silenced = [];
        prefState.sounds = true;
        prefState.voiceLevels = {};
        prefState.speaker = '';
        prefState.microphone = '';
        call?.applyLevels();
        if (call) {
            call.stopMic();
            void call.output('');
        }
    }
    if (cat === 2) {
        prefState.direct = false;
        prefState.presence = 'online';
    }
    if (cat === 5) {
        if (!updateInfo.enabled)
            send('updates', { action: 'toggle' });
        prefState.gamePanel = true;
        prefState.notifications = true;
        prefState.fps = false;
    }
    if (cat === 3)
        Object.assign(prefState, { pad: 'Авто', overlayPad: defaults.overlayPad, overlayKey: defaults.overlayKey, overlayMods: defaults.overlayMods });
    if (cat === 4) {
        if (autoBusy)
            return;
        if (bridge && autoStatus !== 'guest' && autoStatus !== 'conflict')
            changeAutoStart(false);
        prefState.mode = defaults.mode;
        send('mode', { value: prefState.mode });
    }
    save();
    dismiss();
    if (cat !== 4 || !autoBusy)
        notice('Настройки раздела сброшены');
}
function overlay() {
    const mount = $('#overlay');
    mount.innerHTML = '';
    if (!modal)
        return;
    let hints = key('B') + ' Назад';
    const hint = (keys, title) => '<span class="padHint">' + keys.map(key).join('') + title + '</span>';
    const actions = [];
    function button(id, label, cb, cls = '', icon = '') { actions.push([id, cb]); return btn(label, icon, cls); }
    let h = '', body = '', css = '';
    const done = () => button('close', 'Закрыть', dismiss, 'purple');
    const cancel = () => button('cancel', 'Отмена', dismiss);
    if (modal === 'installUpdate') {
        h = 'Доступно обновление';
        body = '<p>ШТОРМ ' + esc(updateInfo.available) + ' загружен. Лаунчер закроется, установит обновление и откроется снова. Библиотека и настройки сохранятся.</p>' +
            button('applyUpdate', 'Обновить и перезапустить', () => { dismiss(); send('updates', { action: 'install' }); }, 'purple', 'refresh') + button('later', 'Позже', dismiss);
    }
    else if (modal === 'bindInput') {
        h = bindingPad ? 'Оверлей · Геймпад' : 'Оверлей · Клавиатура и мышь';
        css = 'bindDialog';
        hints = recording ? 'Esc · Отмена' : hints;
        const label = bindingPad ? padLabel() : kbLabel();
        const instruction = bindingPad ? 'Нажмите и отпустите от одной до трёх кнопок одновременно. Доступны кнопка PS на DualSense, нажатия стиков и триггеры.' : 'Нажмите F1–F11, Home, End, Insert, Delete, ~ или сочетание с Ctrl, Shift или Alt. Можно нажать колесо или боковую кнопку мыши.';
        body = '<p>Сейчас · ' + label + '</p><div class="bindSample">' + ic(bindingPad ? 'pad' : 'keyboard', 40, accent) +
            (recording ? 'Ожидаю нажатие…' : bindingPad ? padLabel(newMask) : kbLabel(newKey, newMods)) + '</div><p>' +
            (recording ? instruction : 'Изменение вступит в силу при следующем запуске игры.') + '</p>';
        if (!recording)
            body += button('bindSave', 'Сохранить', () => {
                if (bindingPad)
                    prefState.overlayPad = newMask;
                else {
                    prefState.overlayKey = newKey;
                    prefState.overlayMods = newMods;
                }
                save();
                dismiss();
                if (!prefState.gamePanel)
                    notice('Кнопки сохранены. Оверлей выключен в разделе «FPS и уведомления».');
            }, 'purple', 'check') + button('again', 'Назначить заново', () => startBind(bindingPad));
        body += button('bindReset', 'По умолчанию', () => reviewBind(defaults.overlayPad, defaults.overlayKey, defaults.overlayMods), '', 'refresh') + cancel();
    }
    else if (modal === 'disks') {
        h = 'Все диски';
        css = 'diskDialog';
        const list = volumes || [];
        if (diskPage >= list.length)
            diskPage = 0;
        body = (list.length ? list.slice(diskPage, diskPage + 5).map(d => driveMeter(d, true)).join('') : '<p>' + (volumes ? 'Нет доступных дисков' : 'Читаем данные дисков…') + '</p>') +
            (list.length > 5 ? '<div class="buttons">' + button('diskBack', '← Назад', () => { diskPage = Math.max(0, diskPage - 5); draw(); }) + button('diskMore', 'Далее →', () => { if (diskPage + 5 < list.length)
                diskPage += 5; draw(); }) + '</div>' : '') + done();
    }
    else if (modal === 'libSort') {
        h = 'Сортировка';
        body = sortModes.map((name, i) => button('order' + i, name, () => { sortBy = prefState.libraryOrder = i; offset = 0; save(); dismiss(); }, i === sortBy ? 'purple' : '', i === sortBy ? 'check' : '')).join('') + cancel();
    }
    else if (modal === 'groups') {
        h = 'Группы игр';
        const list = games();
        body = groupNames.map((name, i) => button('group' + i, name + ' · ' + list.filter(g => gameGroup(g) === name).length, () => { filter = 4; platform = name; offset = 0; dismiss(); }, filter === 4 && platform === name ? 'purple' : '', 'stack')).join('') + cancel();
    }
    else if (modal === 'scalePicker') {
        h = 'Размер плиток';
        const { scale, cols, rows } = libraryGrid();
        body = '<p>' + cols + ' в ряд · ' + rows + ' рядов на экране</p><div class="buttons">' + button('smaller', '−', () => changeScale(-1)) + button('adjustSize', scale + '%', dismiss, 'purple') + button('bigger', '+', () => changeScale(1)) + '</div>' + done();
    }
    else if (modal === 'enableDirect') {
        h = 'Прямое подключение P2P';
        body = '<p>В комнате WireGuard ШТОРМ откроет TCP 42873 в локальной сети и Radmin VPN. Адреса получат участники. В режиме прямого IP включится поиск группы и комнат по UDP 42874. Включите на обоих ПК.</p><p>Если прямое подключение не удастся, игра пойдёт через WireGuard. Изменение применяется к новым подключениям.</p>' +
            '<div class="buttons">' + cancel() + button('allowP2P', 'Включить', () => { prefState.direct = true; save(); dismiss(); }, 'purple') + '</div>';
    }
    else if (modal === 'routes') {
        css = 'meshBox';
        h = 'Сеть для локальной игры';
        const select = (ip) => {
            if (social && !social.mesh) {
                notice('Сначала отключите текущую сессию');
                return;
            }
            if (sync.active && ip !== sync.address && lobby.current) {
                notice('Перед сменой сети выйдите из комнаты');
                return;
            }
            if (ip === linkMode && !linkInfo.enabled) {
                openWG();
                return;
            }
            meshLocal = ip;
            if (sync.active && ip !== sync.address) {
                show('roomNetworkConfirm', 'cancel');
                return;
            }
            show('mesh', sync.active ? 'meshAdd' : sync.configured ? 'meshResume' : 'meshCreate');
        };
        body = '<p class="small">Выберите одну сеть на обоих ПК. Для прямого подключения нужен доступный адрес друга. WireGuard работает внутри ШТОРМ.</p>' +
            button('routeLink', 'WireGuard · ' + esc(linkInfo.enabled ? linkInfo.address : 'Подключить'), () => select(linkMode), sync.address === linkMode ? 'purple' : '', 'net') +
            sync.addresses.slice(choosePage * 4, choosePage * 4 + 4).map((ip, i) => button('route' + i, esc((sync.labels?.[ip] || 'Прямой IP').slice(0, 22)) + ' · ' + esc(ip), () => select(ip), sync.address === ip ? 'purple' : '', 'net')).join('') +
            (sync.addresses.length > 4 ? button('routeMore', 'Другие адаптеры', () => { choosePage = (choosePage + 1) % Math.ceil(sync.addresses.length / 4); draw(); }) : '') + cancel();
    }
    else if (modal === 'roomNetworkConfirm') {
        h = 'Сменить сеть группы?';
        body = '<p>Соединение переключится на ' + esc(meshLocal === linkMode ? 'встроенный WireGuard' : meshLocal) + '. Проверьте адреса друзей в выбранной сети.</p>' +
            button('applyNetwork', 'Переключить', () => { syncSend('interface', '', meshLocal); show('mesh', 'meshAdd'); }, 'purple') + cancel();
    }
    else if (modal === 'gamePort') {
        h = 'Игра и подключение';
        css = 'portBox';
        body = '<p>' + (detectedPorts.length ? '● Порт занят на этом ПК. Проверьте название игры.' : 'Запустите сервер игры на этом ПК. ШТОРМ проверит известные порты.') + '</p>' +
            gamesByPort.map(([port, name, id]) => button(id, (detectedPorts.includes(port) ? '● ' : '') + name + ' · ' + protocol(port) + ' ' + port, () => { draft.game = name; draft.port = port; dismiss(); }, detectedPorts.includes(port) ? 'purple' : '', 'pad')).join('') +
            button('noPort', 'Другая игра · Только сбор команды', () => textEdit('game', draft.port ? '' : draft.game), '', 'edit') +
            '<div class="buttons">' + button('redetect', 'Проверить снова', () => roomSend('detect'), '', 'scan') + cancel() + '</div>';
    }
    else if (modal === 'roomSetup') {
        h = 'Подключитесь к группе';
        body = '<p>Для комнат нужна общая группа ШТОРМ. На обоих ПК добавьте адрес друга и примите заявку в друзья.</p>' +
            button('roomConnect', linkInfo.enabled ? 'Открыть группу STORM LINK' : 'Подключиться к WireGuard', linkInfo.enabled ? openLinkGroup : openWG, 'purple', 'net') +
            button('roomLocal', 'Синхронизация в локальной сети', openMesh, '', 'friends') + cancel();
    }
    else if (modal === 'chooseHost' || modal === 'roomInvite') {
        const pick = modal === 'chooseHost', choices = lobby.peers.filter(p => pick || !lobby.current?.members.some(m => m.id === p.id));
        h = pick ? 'Кто прислал код?' : 'Пригласить друга';
        choosePage = Math.min(choosePage, Math.max(0, Math.ceil(choices.length / 5) - 1));
        body = '<p>' + (pick ? 'Код получит только выбранный друг.' : 'Здесь видны друзья с активным подключением к группе.') + '</p>' +
            (choices.slice(choosePage * 5, choosePage * 5 + 5).map((p, i) => button('rp' + i, esc(p.name) + ' · ' + esc(p.address), () => {
                dismiss();
                if (pick)
                    enterRoom(p.id, codeDigits);
                else
                    roomSend('invite', { peer: p.id });
            }, '', 'person')).join('') || '<p>Сейчас нет доступных друзей.</p>') +
            (choices.length > 5 ? button('roomMore', 'Далее · ' + (choosePage + 1) + ' / ' + Math.ceil(choices.length / 5), () => { choosePage = (choosePage + 1) % Math.ceil(choices.length / 5); draw(); }) : '') + cancel();
    }
    else if (modal === 'acceptRoom') {
        const r = lobby.offers.find(v => v.host === joiningHost);
        h = esc(r?.name || 'Комната недоступна');
        body = (r ? '<p>' + esc(r.game) + ' · ' + r.count + ' из ' + r.limit + ' участников</p>' + button('joinNow', 'Войти в комнату', () => { dismiss(); enterRoom(joiningHost); }, 'purple', 'enter') : '') + cancel();
    }
    else if (modal === 'roomKick' || modal === 'leaveRoom') {
        const kick = modal === 'roomKick', owner = lobby.current?.host === lobby.me;
        h = kick ? 'Исключить участника?' : owner ? 'Закрыть комнату?' : 'Выйти из комнаты?';
        body = '<p>' + (kick ? esc(lobby.current?.members.find(m => m.id === chosenPeer)?.name || 'Игрок') + ' сможет вернуться только по приглашению.' : owner ? 'Соединения участников через эту комнату закроются.' : 'Соединение через эту комнату закроется.') + '</p>' +
            '<div class="buttons">' + cancel() + button('roomConfirm', 'Подтвердить', () => { dismiss(); roomSend(kick ? 'kick' : 'leave', { peer: chosenPeer }); }, 'danger') + '</div>';
    }
    else if (modal === 'link') {
        css = 'wgBox';
        h = 'Подключение к WireGuard';
        body = '<div class="wgStep">' + ic('net', 26, accent) + 'STORM LINK <span>Встроенный WireGuard</span></div>' + linkReadout() +
            '<p class="small">' + (linkInfo.enabled ? 'ШТОРМ сам поддерживает связь и подключается при запуске. Для обмена сообщениями выберите группу.' : 'Один раз выберите личный файл .conf от администратора сети. Отдельная установка WireGuard не нужна. Через туннель идут голос, сообщения и выбранное игровое подключение.') + '</p>' +
            (linkInfo.enabled ? button('linkGroup', 'Друзья и синхронизация', openLinkGroup, 'purple', 'friends') +
                button('linkStop', 'Отключить и выключить автоподключение', () => linkSend('disconnect'), 'danger') :
                (linkInfo.configured ? button('linkConnect', 'Подключиться автоматически', () => linkSend('connect'), 'purple', 'enter') : '') +
                    button('linkImport', linkInfo.configured ? 'Выбрать другой профиль' : 'Выбрать профиль WireGuard', () => browse('', 'link'), linkInfo.configured ? '' : 'purple', 'folder')) +
            button('linkAdvanced', 'Настроить отдельный туннель вручную', () => { show('wgPC', 'wgKeys'); wireSend('status'); }, '', 'gear');
    }
    else if (modal === 'linkPreview' && linkInfo.preview) {
        h = 'Подключить этот профиль?';
        css = 'wgBox';
        const r = linkInfo.preview;
        body = '<div class="wgReadout"><div>Сервер <span class="fileName">' + esc(r.endpoint) + '</span></div><div>IP профиля <span>' + esc(r.address) + '</span></div></div>' +
            '<p>Убедитесь, что профиль выдал администратор вашей сети. ШТОРМ сохранит его под защитой Windows и будет подключаться при каждом запуске.</p>' +
            '<p class="small">Исходный файл останется на диске. Он содержит закрытый ключ. Не используйте один профиль на нескольких устройствах.</p>' +
            button('linkAccept', 'Сохранить и подключиться', () => linkSend('import'), 'purple', 'enter') +
            button('cancel', 'Отмена', back);
    }
    else if (modal === 'leaveLink') {
        h = 'Сменить сеть синхронизации?';
        body = '<p>Друзья и сообщения будут синхронизироваться через ' + esc(meshLocal) + '. Встроенный туннель останется включённым.</p>' +
            button('confirmChange', 'Сменить сеть', () => { syncSend('interface', '', meshLocal); show('mesh', 'meshAdd'); }) +
            button('cancel', 'Оставить STORM LINK', () => { meshLocal = linkMode; show('mesh', 'meshAdd'); }, 'purple');
    }
    else if (modal === 'switchLink') {
        h = 'Перевести группу в STORM LINK?';
        body = '<p>Синхронизация будет работать только через встроенный туннель WireGuard. Адреса вне сети 192.168.60.0/24 останутся в списке без подключения.</p>' +
            button('confirmLink', 'Переключить группу', () => { syncSend('interface', '', linkMode); show('mesh', 'meshAdd'); }, 'purple') + cancel();
    }
    else if (modal.startsWith('wg')) {
        css = 'wgBox';
        const pc = '10.77.0.' + wg.slot;
        const step = ['wgPC', 'wgRouter', 'wgFile'].indexOf(modal);
        h = ['Ключ компьютера', 'Настройка WireGuard', 'Импорт в WireGuard'][step];
        body = '<div class="wgStep">' + ic('net', 26, accent) + 'STORM LINK <span>Шаг ' + (step + 1) + ' из 3</span></div>';
        if (step === 0) {
            body += '<p>Выберите свободный номер от 2 до 254. У каждого компьютера в группе должен быть свой номер.</p>' +
                button('wgSlot', 'Планируемый адрес ПК · ' + pc, () => textEdit('wgSlot', String(wg.slot)), '', 'edit') +
                '<p class="small">' + (wg.report.installed ? 'WireGuard для Windows найден. Закрытый ключ останется на этом ПК.' : 'Установите WireGuard для Windows и откройте мастер снова.') + '</p>' +
                button('wgKeys', wg.pub ? 'Скопировать открытый ключ ПК' : 'Создать ключи и скопировать открытый', () => wireSend('keys'), 'purple', 'copy') +
                (wg.pub ? '<div class="wgKey">' + esc(wg.pub) + '</div>' : '') +
                '<p class="small">Передайте открытый ключ и адрес администратору сети. Мастер не меняет настройки роутера.</p>' +
                '<div class="buttons">' + cancel() + button('wgNext', 'Далее', () => wg.pub ? show('wgRouter', 'wgEndpoint') : notice('Сначала создайте ключи ПК'), '', 'arrow') + '</div>';
        }
        else if (step === 1) {
            body += '<p>На сервере WireGuard создайте туннель STORM с адресом <strong>10.77.0.1/24</strong>. Для этого ПК добавьте открытый ключ и разрешённый адрес <strong>' + pc + '/32</strong>.</p>' +
                '<div class="buttons">' + button('wgEndpoint', 'IPv4 · ' + esc(wg.endpoint || 'Указать'), () => textEdit('wgEndpoint', wg.endpoint), '', 'edit') +
                button('wgPort', 'Порт UDP · ' + wg.port, () => textEdit('wgPort', String(wg.port)), '', 'edit') + '</div>' +
                '<p class="small">Введите внешний IPv4 и порт роутера. Скопируйте только открытый ключ сервера WireGuard. Закрытый ключ никому не передавайте.</p>' +
                button('wgRouterKey', wg.router ? 'Ключ роутера добавлен · Заменить' : 'Вставить открытый ключ роутера', () => wireSend('edit', 'router'), '', 'key') +
                '<div class="buttons">' + button('wgPrev', 'Назад', back) + button('wgNext', 'Далее', () => wg.router && wg.endpoint ? show('wgFile', 'wgExport') : notice('Укажите IPv4 и открытый ключ роутера'), 'purple', 'arrow') + '</div>';
        }
        else {
            body += wgReadout() + '<p class="small">Создайте STORM.conf. В WireGuard выберите импорт из файла, вставьте скопированный путь и включите туннель.</p>' +
                '<div class="buttons">' + button('wgExport', wg.exported ? 'Обновить файл' : 'Создать STORM.conf', () => wireSend('export'), 'purple', 'key') +
                button('wgLaunch', 'Открыть WireGuard', () => wireSend('launch'), '', 'enter') + '</div>' +
                '<p class="small">Файл содержит закрытый ключ. Удалите его после импорта. ШТОРМ удалит его через 10 минут или при выходе.</p>' +
                (wg.exported ? button('wgClear', 'Удалить временный файл', () => wireSend('clear'), 'danger') : '') +
                '<div class="buttons">' + button('wgCheck', 'Проверить связь', () => wireSend('check'), '', 'refresh') + done() + '</div>';
        }
    }
    else if (modal === 'mesh') {
        h = 'Синхронизация';
        css = 'meshBox';
        const options = [...(linkInfo.enabled ? [linkMode] : []), ...sync.addresses];
        const addr = sync.active ? sync.address : options.includes(meshLocal) ? meshLocal : options[0] || '';
        const choose = button('syncAddress', addr === linkMode ? 'STORM LINK · ' + esc(linkInfo.address) : 'Мой адрес · ' + esc(addr || 'Нет адаптера'), () => {
            if (lobby.current) {
                notice('Перед сменой сети выйдите из комнаты');
                return;
            }
            if (!options.length) {
                syncSend('status');
                notice('Подключите адаптер и обновите список');
                return;
            }
            meshLocal = options[(options.indexOf(addr) + 1) % options.length];
            if (sync.active && sync.address === linkMode && meshLocal !== linkMode) {
                show('leaveLink', 'cancel');
                return;
            }
            if (sync.active)
                syncSend('interface', '', meshLocal);
            draw();
        }, '', 'net');
        const requireAddress = () => { if (addr)
            return true; syncSend('status'); notice('Подключите WireGuard или выберите адрес локальной сети'); return false; };
        const info = sync.problem ? '<p class="syncWarn">' + esc(sync.problem) + '</p>' : '';
        if (sync.active) {
            body = '<div class="meshStats">' + ic('friends', 29, accent) + 'Профилей · ' + sync.known + '<span>На связи · ' + sync.online + '</span></div>' + info +
                choose + button('meshAdd', 'Добавить адрес друга', () => textEdit('meshIP'), 'purple', 'plus') +
                button('meshList', 'Адреса группы · ' + sync.peers.length, () => { meshPage = 0; show('meshPeers', 'peer0'); }, '', 'friends') +
                button('meshCopy', 'Скопировать ключ группы', () => syncSend('copy'), '', 'copy') +
                '<p class="small">Передавайте ключ только своим. После перезапуска обмен возобновится автоматически.</p>' +
                '<div class="buttons">' + button('meshPause', 'Отключить', () => { syncSend('pause'); dismiss(); }, 'danger') + done() + '</div>';
        }
        else {
            body = '<p>Выберите свой адрес в WireGuard или локальной сети. У каждого участника должна быть копия одного ключа группы.</p>' + info + choose +
                (sync.configured ? button('meshResume', 'Вернуться в группу', () => { if (requireAddress())
                    syncSend('resume', '', addr); }, 'purple', 'enter') : '') +
                button('meshCreate', 'Создать группу', () => { if (!requireAddress())
                    return; meshLocal = addr; show('meshConfirm', 'startGroup'); }, sync.configured ? '' : 'purple', 'plus') +
                button('meshJoin', 'Ввести ключ группы', () => { if (!requireAddress())
                    return; meshLocal = addr; textEdit('meshKey'); }, '', 'key') +
                '<p class="small">Участники видят имена и адресатов. Содержимое личных сообщений доступно только отправителю и получателю. Тусовки работают в этой же группе.</p>' + cancel();
        }
    }
    else if (modal === 'meshConfirm') {
        h = 'Создать группу?';
        body = '<p>ШТОРМ будет принимать соединения на ' + esc(meshLocal === linkMode ? 'встроенном туннеле STORM LINK' : meshLocal || 'выбранном адаптере') + ' по TCP 42872 и возобновлять обмен при запуске. Правила брандмауэра не меняются.</p><p>Скопируйте ключ группы после создания. Передайте его друзьям по защищённому каналу и добавьте их адреса.</p>' +
            (sync.configured ? '<p>Сохраните старый ключ для возврата к прежней переписке.</p>' : '') + button('startGroup', 'Создать группу', () => syncSend('create', '', meshLocal), 'purple') + cancel();
    }
    else if (modal === 'meshPeers') {
        h = 'Адреса группы';
        body = '<p>Укажите адреса ПК, с которыми будет идти обмен. Удаление адреса останавливает исходящие попытки связи с ним.</p>' +
            (sync.peers.slice(meshPage, meshPage + 5).map((ip, i) => button('peer' + i, 'Убрать · ' + esc(ip), () => { syncSend('remove', ip); current = 'close'; })).join('') || '<p>Адреса пока не добавлены.</p>') +
            (sync.peers.length > 5 ? button('morePeers', 'Следующая страница', () => { meshPage = meshPage + 5 < sync.peers.length ? meshPage + 5 : 0; draw(); }) : '') + done();
    }
    else if (modal === 'voiceConnect') {
        h = voiceDraft.create ? 'Создать канал' : 'Войти в канал';
        body = '<p>' + esc(voiceDraft.name || 'Код ' + voiceDraft.value) + '</p><p>До четырёх участников. Звук передаётся через компьютер создателя по выбранной сети группы.</p>' +
            button('withMic', 'С микрофоном', () => joinVoice(true), 'purple', 'mic') + button('listen', 'Только слушать', () => joinVoice(false), '', 'headphones') +
            (voiceDraft.incoming ? button('declineVoice', 'Отклонить', () => { voiceSend('voiceDecline', voiceDraft.value); dismiss(); }) : '') + cancel();
    }
    else if (modal === 'voiceInfo') {
        h = esc(roomNow()?.name || 'Голосовой канал');
        body = '<p>Код канала <strong>' + esc(roomNow()?.code || '—') + '</strong></p><p>Передавайте его только друзьям. Канал закроется, когда выйдет создатель.</p>' + done();
    }
    else if (['voiceHost', 'voiceFriends', 'voiceDevice', 'voiceInbox'].includes(modal)) {
        let choices = [];
        if (modal === 'voiceHost') {
            h = 'Кто создал канал?';
            choices = onlineList().map(p => ({ label: p.name, choose: () => { voiceHost = p.id; confirmVoice(); } }));
            if (!choices.length)
                body = '<p>Друзей на связи пока нет.</p>';
        }
        else if (modal === 'voiceDevice') {
            h = deviceKind === 'audioinput' ? 'Микрофон' : 'Устройство вывода';
            const devices = availableAudio(deviceKind);
            const chosen = deviceKind === 'audioinput' ? prefState.microphone : prefState.speaker;
            css = 'devicesBox';
            choices = [{ label: 'Системное устройство', choose: () => selectVoiceDevice('') }, ...devices.map((d, i) => {
                    const label = deviceName(d, i);
                    const ordinal = devices.slice(0, i + 1).filter(x => x.label === d.label).length;
                    return { label: label + (ordinal > 1 ? ' · ' + ordinal : ''), choose: () => selectVoiceDevice(d.deviceId) };
                })];
            if (!devices.length)
                body = '<p>' + (devicesReady ? 'Устройства не найдены. Проверьте подключение и параметры звука Windows.' : 'Ищем устройства…') + '</p>';
            else if (chosen && !devices.some(d => d.deviceId === chosen))
                body = '<p>Сохранённое устройство сейчас недоступно.</p>';
            const index = chosen ? devices.findIndex(d => d.deviceId === chosen) + 1 : 0;
            if (!chosen || index > 0)
                choices[index].label = '✓  ' + choices[index].label;
        }
        else if (modal === 'voiceInbox') {
            h = 'Приглашения в тусовку';
            choices = (social?.voice?.invites || []).map(inv => ({ label: inv.name + ' · ' + inv.from, choose: () => voiceInvitation(inv) }));
        }
        else {
            h = 'Пригласить в тусовку';
            choices = onlineList().filter(p => !roomNow()?.members.some(m => m.id === p.id)).map(p => ({ label: p.name, choose: () => { inviteToParty(p.id); dismiss(); } }));
            if (!choices.length)
                body = '<p>Нет доступных друзей в сети. Друзья на связи могут войти по коду канала.</p>';
        }
        const voiceLimit = modal === 'voiceDevice' ? audioPageSize : 5;
        if (voicePage >= choices.length)
            voicePage = 0;
        body += choices.slice(voicePage, voicePage + voiceLimit).map((v, i) => button('vPick' + i, esc(v.label), v.choose, 'gameChoice')).join('') +
            (choices.length > voiceLimit ? '<div class="buttons">' + button('voicePrev', '← Назад', () => { voicePage = Math.max(0, voicePage - voiceLimit); draw(); }) + button('voiceNext', 'Далее →', () => { if (voicePage + voiceLimit < choices.length)
                voicePage += voiceLimit; draw(); }) + '</div>' : '') + cancel();
    }
    else if (modal === 'requests' && social) {
        const requests = [...social.incoming, ...social.outgoing];
        requestPage = Math.max(0, Math.min(requestPage, requests.length - 1));
        const who = requests[requestPage], out = requestPage >= social.incoming.length;
        h = 'Заявки · ' + requests.length;
        if (!who)
            body = '<p>Заявок пока нет.</p>' + done();
        else {
            const decision = (action) => { socialSend(action, '', who.id); dismiss(); };
            body = '<div class="myIdentity">' + av(who.avatar, 74) + '<div>' + playerLabel(who.name, who.stormId) + '<small>' + (out ? 'Исходящая заявка' : 'Входящая заявка') + (suffix(who.stormId) ? '' : ' · ' + esc(who.id)) + '</small></div></div>' +
                (out ? button('cancelRequest', 'Отменить заявку', () => decision('cancel')) : '<div class="buttons">' + button('accept', 'Принять', () => decision('accept'), 'purple') + button('decline', 'Отклонить', () => decision('decline')) + '</div>') +
                (requests.length > 1 ? '<div class="buttons">' + button('previous', '← Назад', () => { requestPage = (requestPage + requests.length - 1) % requests.length; draw(); }) + button('next', 'Далее →', () => { requestPage = (requestPage + 1) % requests.length; draw(); }) + '</div>' : '') + done();
        }
    }
    else if (modal === 'pickGame') {
        h = 'Пригласить в игру';
        body = local.slice(invitePage, invitePage + 5).map((g, i) => button('choice' + i, esc(g.name), () => { socialSend('invite', g.id, deliveryTo); dismiss(); }, 'gameChoice', 'pad')).join('') +
            (local.length > 5 ? '<div class="buttons">' + button('prevGames', '← Назад', () => { invitePage = Math.max(0, invitePage - 5); draw(); }) + button('nextGames', 'Далее →', () => { if (invitePage + 5 < local.length)
                invitePage += 5; draw(); }) + '</div>' : '') + cancel();
    }
    else if (modal === 'stats') {
        css = 'statBox';
        h = reportId ? esc(game(reportId)?.name || 'Игра') : 'Игровая статистика';
        const r = report;
        body = (r ? '<div class="statTotals">' + [['За всё время', elapsed(r.total)], ['За 7 дней', elapsed(r.week)], ['Сеансы', r.count]].map(([title, value]) => '<div>' + title + '<strong>' + value + '</strong></div>').join('') + '</div><div class="statHead">Последние сеансы <span class="liveFps">' + (liveFps === null ? '' : liveFps + ' FPS') + '</span></div>' +
            (r.recent.map(row => '<div class="statEntry"><b>' + esc(row.name) + '</b><span>' + new Date(row.start).toLocaleString('ru-RU', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' }) + '</span><span>' + elapsed(row.seconds) + '</span><span>' + esc(row.fps != null ? row.fps + ' FPS' : row.capture || '—') + '</span></div>').join('') || '<p>Здесь появятся завершённые игровые сеансы.</p>') : '<p>Загрузка статистики…</p>') + done();
    }
    else if (modal === 'quick') {
        h = 'Быстрое меню';
        body = '<p>ШТОРМ ' + appVersion + ' · ' + (social ? 'Группа синхронизации' : 'Локальный режим') + '</p>' +
            button('resume', 'Продолжить', dismiss, 'purple', 'play') +
            button('profile', 'Мой профиль', () => show('profile', 'name'), '', 'person') +
            button('mode', modeNames[modes.indexOf(prefState.mode)], () => cycleMode(), '', 'display') +
            button('syncQuick', 'Синхронизация', () => openMesh(), '', 'net') +
            button('help', 'Управление', () => show('help', 'close'), '', 'menu') +
            '<div class="buttons">' + button('mini', 'Свернуть', () => { dismiss(); send('minimize'); }) + button('exit', 'Выйти', () => show('exit', 'cancel'), 'danger', 'power') + '</div>';
    }
    else if (modal === 'profile') {
        h = 'Мой профиль';
        css = 'accountBox';
        const profileName = av(prefState.avatar, 98) + '<div><small>' + (myId ? 'STORM ID' : 'Имя игрока') + '</small><b>' + playerLabel(prefState.profile, myId) + '</b></div>' + ic('edit', 29);
        const editName = button('name', profileName, () => textEdit('profile', prefState.profile), 'profileName');
        const identity = myId ? button('copyId', ic('copy', 24) + 'Копировать', copyMyId, 'idPanel') :
            '<p class="idWarning">' + (bridge ? 'STORM ID недоступен. Проверьте профиль Windows. Данные не перезаписаны.' : 'STORM ID доступен в приложении для Windows.') + '</p>';
        body = '<div class="profileStrip">' + editName + (myId ? identity : '') + '</div>' + (myId ? '' : identity) +
            '<div class="avatarLabel">Аватар</div><div class="miniUsers">' + Array.from({ length: 9 }, (_, i) => button('avatar' + i, av(i, 70), () => { prefState.avatar = i; save(); if (social)
            socialSend('profile', prefState.profile); draw(); }, i === prefState.avatar ? 'chosenAvatar' : '')).join('') + '</div>' + button('close', 'Готово', dismiss, 'purple', 'check');
    }
    else if (modal === 'help') {
        h = 'Управление';
        const guide = (keys, action, keyboard) => '<div class="guideRow">' + keys.map(key).join('') + action + '<span>' + keyboard + '</span></div>';
        body = '<p>Крестовина или левый стик перемещают выделение. Для громкости нажимайте влево и вправо.</p>' +
            guide(['A'], 'Выбрать', 'Enter') + guide(['B'], 'Назад', 'Esc') +
            guide(['LB', 'RB'], 'Разделы', 'Q / E') + guide(['LT', 'RT'], 'Прокрутка', 'Page Up / Page Down') +
            guide(['≡'], 'Быстрое меню', 'F1') + '<p>Полный экран — F11 или Alt + Enter.</p><strong>Экранная клавиатура</strong>' +
            guide(['LB', 'RB'], 'Переместить курсор', '← / →') + guide(['LT'], 'Переключить регистр', 'Page Up') + guide(['RT'], 'Отправить в чате', 'Page Down') +
            guide(['X'], 'Удалить символ', 'Backspace') + guide(['Y'], 'Готово', 'Enter') + done();
    }
    else if (modal === 'exit' || modal === 'reset') {
        h = modal === 'exit' ? 'Выйти из ШТОРМ?' : 'Сбросить настройки раздела?';
        body = '<div class="buttons">' + cancel() + button('confirm', modal === 'exit' ? 'Выйти' : 'Сбросить', () => modal === 'exit' ? send('close') : reset(), 'danger') + '</div>';
    }
    else if (modal === 'info' || modal === 'launch' || modal === 'remove') {
        const g = game(target);
        if (!g) {
            dismiss();
            return;
        }
        css = 'gameInfo';
        h = esc(g.name);
        body = '<p>' + (g.file ? (g.steamId ? 'Steam · ' + esc(g.steamId) + '<br>' : g.epicId ? 'Epic Games Launcher<br>' : '') + esc(g.file) : 'Демонстрационная обложка. Для запуска добавьте EXE своей игры.') + '</p>';
        if (modal === 'launch')
            body += '<p>Запускайте только знакомые файлы из надёжных источников.</p><div class="buttons">' + button('confirm', 'Запустить', () => { dismiss(); send('launch', { id: g.id }); }, 'purple', 'play') + cancel() + '</div>';
        else if (modal === 'remove')
            body += '<p>Убрать запись из библиотеки? Файлы останутся на диске.</p><div class="buttons">' + cancel() + button('remove', 'Убрать', () => send('remove', { id: g.id }), 'danger') + '</div>';
        else
            body += button('main', g.file ? 'Играть' : 'Добавить EXE', () => g.file ? showGame(g, true) : browse(), 'purple', g.file ? 'play' : 'plus') +
                button('star', prefState.stars.includes(g.id) ? 'Убрать из избранного' : 'В избранное', () => toggle(prefState.stars, g.id), '', 'heart') +
                (g.file ? button('stats', 'Статистика', () => openStats(g.id), '', 'trophy') +
                    button('artwork', 'Выбрать обложку', () => { artSlot = 'cover'; show('artwork', 'pickCover'); }, '', 'folder') +
                    button('rename', 'Изменить название', () => textEdit('rename', g.name), '', 'edit') +
                    button('remove', 'Убрать из библиотеки', () => show('remove', 'cancel'), 'danger') : '') + button('cancel', 'Назад', dismiss);
    }
    else if (modal === 'palette') {
        h = 'Цветовая тема';
        css = 'palette';
        body = '<p>Выберите цвет подсветки, кнопок и панелей для своего профиля.</p><div class="tones">' + tones.map(([hue, name]) => button('hue' + hue, '<i style="--tone:' + hue + '"></i>' + name + (prefState.theme === hue ? ic('check', 24) : ''), () => { prefState.theme = hue; save(); dismiss(); }, 'tone')).join('') + '</div>' + button('cancel', 'Назад', dismiss);
    }
    else if (modal === 'artwork') {
        const g = game(target);
        if (!g?.file) {
            dismiss();
            return;
        }
        css = 'artPicker';
        h = 'Оформление игры';
        const background = artUrl(g.hero);
        body = '<p class="artGame">' + esc(g.name) + '</p><div class="artChoices">' +
            '<div><h3>Значок игры</h3><p>Библиотека и недавние игры</p>' +
            '<div class="artPreview squareArt">' + poster(g) + '</div><small>1:1 · 100 × 100 пикс. или больше</small>' +
            button('pickCover', 'Выбрать', () => pickArt('cover'), '', 'folder') + '</div>' +
            '<div><h3>Фон главной</h3><p>Большое изображение за названием игры</p>' +
            '<div class="artPreview wideArt"><img alt="Фон главной" src="' + (background || 'art0.png') + '"></div>' +
            '<small>16:9 · Рекомендуем 1920 × 1080 пикс.</small>' +
            button('pickHero', 'Выбрать', () => pickArt('hero'), '', 'folder') + '</div></div>' +
            button('cancel', 'Назад', back);
    }
    else if (modal === 'sources') {
        h = 'Найти игры';
        css = 'sources';
        body = '<p>Выберите источник. Перед добавлением можно проверить каждую игру.</p>' +
            button('catalog', 'Все источники · Steam, Epic и GOG', () => startScan('catalog'), '', 'scan') +
            button('steam', 'Библиотеки Steam', () => startScan('steam'), '', 'pad') +
            button('epic', 'Epic Games', () => startScan('epic'), '', 'pad') +
            button('folder', 'Выбрать папку с играми', () => browse('', 'folder'), '', 'folder') +
            (lastFolder ? button('recentFolder', 'Повторить поиск в папке', () => startScan('recent'), '', 'refresh') + '<p class="fileName lastFolder">' + esc(lastFolder) + '</p>' : '') + cancel();
    }
    else if (['scanning', 'saving', 'waiting'].includes(modal)) {
        h = modal === 'scanning' ? 'Ищем игры…' : modal === 'saving' ? 'Сохраняем игры…' : 'Ждём запуска в ' + waitingFor;
        body = modal === 'scanning' ? button('cancelScan', 'Отменить поиск', back) : modal === 'waiting' ? '<p>Можно прекратить ожидание. Игра продолжит запускаться через ' + waitingFor + ' без учёта времени.</p>' + button('cancelWait', 'Прекратить ожидание', back) : '<p>Подождите немного…</p>';
    }
    else if (modal === 'results') {
        css = 'results';
        h = (source === 'catalog' ? 'Все источники' : source === 'steam' ? 'Steam' : source === 'epic' ? 'Epic Games' : 'Игры в папке') + ' · ' + candidates.length;
        body = '<p>' + (candidates.length ? 'Отметьте игры для добавления' : 'Новых игр не найдено') + (skipped ? ' · Уже в библиотеке — ' + skipped : '') + (partial ? ' · Поиск выполнен частично' : '') + '</p>';
        if (candidates.length) {
            body += '<div class="picks">' + candidates.slice(pageStart, pageStart + 6).map((g, i) => '<div class="pick ' + (marked.has(g.id) ? 'picked' : '') + '" data-pick="' + i + '"><div class="tick">' + (marked.has(g.id) ? '✓' : '') + '</div><div class="pickText"><b>' + esc(g.name) + '</b><span>' + esc(g.file) + '</span></div>' + (g.poster ? '<em>Обложка</em>' : '') + '</div>').join('') + '</div>';
            if (candidates.length > 6)
                body += '<div class="buttons">' + button('prevPage', '← Назад', () => pageStep(-1)) + '<span>' + Math.floor(pageStart / 6 + 1) + ' / ' + Math.ceil(candidates.length / 6) + '</span>' + button('nextPage', 'Далее →', () => pageStep(1)) + '</div>';
            body += '<div class="buttons">' + button('allPicks', marked.size === candidates.length ? 'Снять выбор' : 'Выбрать все', () => { marked = marked.size === candidates.length ? new Set() : new Set(candidates.map(g => g.id)); draw(); }) +
                button('commit', 'Добавить · ' + marked.size, importSelected, 'purple', 'plus') + '</div>';
        }
        else
            body += (source === 'epic' ? '<p>Если игра установлена в другом месте, выберите её папку с каталогом .egstore.</p>' + button('epicFolder', 'Выбрать папку игры', () => browse('', 'folder'), 'purple', 'folder') : '') + button('again', 'Другой источник', () => show('sources', source === 'epic' ? 'epic' : 'steam')) + done();
    }
    else if (modal === 'browser') {
        h = browseMode === 'link' ? 'Профиль WireGuard · .conf' : browseMode === 'folder' ? 'Папка с играми' : browseMode === 'cover' ? (artSlot === 'hero' ? 'Фон главной' : 'Значок игры') + ' · JPG или PNG' : 'Выбрать EXE';
        css = 'files';
        body = '<p class="fileName">' + esc(folder || 'Диски и папки') + '</p>' + '<div class="buttons">' + button('parent', folder ? 'На уровень выше' : 'Закрыть', back, '', 'back') + (browseMode === 'folder' && folder && folder.length > 3 ? button('here', 'Искать здесь', () => startScan('folder'), 'purple', 'scan') : '') + '</div>';
        body += files.slice(firstFile, firstFile + 7).map((f, i) => `<div class="fileitem" data-file="${i}">${ic(f.dir ? 'folder' : 'pad', 25, accent)}<span class="fileName">${esc(f.label)}</span>${ic('arrow', 21)}</div>`).join('');
        if (!files.length)
            body += '<p>Нет подходящих файлов или подпапок.</p>';
        if (files.length > 7)
            body += '<div class="buttons">' + button('pgup', '← Назад', () => pageStep(-1)) + button('pgdn', 'Далее →', () => pageStep(1)) + '</div>';
        body += '<p>Показано ' + Math.min(files.length, firstFile + 7) + ' из ' + files.length + ' · ' + hint(['LT', 'RT'], 'Страницы') + '</p>';
    }
    else if (modal === 'text') {
        css = 'typing';
        h = { rename: 'Изменить название', wgSlot: 'Номер ПК · 2–254', wgPort: 'Порт UDP · 1–65535', wgEndpoint: 'Внешний IPv4 роутера', meshIP: 'Адрес друга · IPv4', meshKey: 'Ключ группы · 32 символа', channelName: 'Название канала', channelCode: 'Код канала · 8 цифр', profile: 'Имя профиля', library: 'Поиск игр', friends: 'Поиск друзей', chat: 'Сообщение', addContact: 'Добавить друга', room: 'Название комнаты', game: 'Игра' }[purpose];
        const networkField = purpose.startsWith('wg') || purpose === 'meshIP';
        const digitsOnly = ['channelCode', 'wgSlot', 'wgPort'].includes(purpose);
        if (digitsOnly)
            css += ' digitsOnly';
        const chars = purpose === 'meshKey' ? '0123456789ABCDEF' : digitsOnly ? '1234567890' : ['meshIP', 'wgEndpoint'].includes(purpose) ? '1234567890.' : keyboardChars();
        const friendInput = purpose === 'addContact', secret = purpose === 'meshKey';
        const letters = !secret && !networkField && !digitsOnly;
        const extra = (friendInput || purpose === 'friends') ? '#' : '';
        hints = hint(['B'], 'Назад') + hint(['LB', 'RB'], 'Курсор') + (letters ? hint(['LT'], '<span class="shiftHint">' + (upperCase ? 'Строчные' : 'Заглавные') + '</span>') : '') + hint(['X'], 'Удалить') +
            (purpose === 'chat' ? hint(['RT'], 'Отправить') : hint(['Y'], purpose === 'rename' ? 'Сохранить' : 'Готово'));
        body = (secret ? '<p class="small">Вставьте ключ доверенной группы. После входа обмен через TCP 42872 будет возобновляться при запуске. Сохраните прежний ключ для возврата.</p>' : friendInput ? '<p class="tagHint">Введите STORM ID друга, например <strong>Ник#1675</strong></p>' : '') +
            '<div class="typed"><span class="caret" aria-hidden="true"></span></div><div class="keyboard">' + Array.from(chars).map((c, i) => button('letter' + i, c, () => type(c))).join('') +
            (letters ? '</div><div class="keyboard typingTools">' + (extra ? button('hash', '#', () => type('#')) : '') +
                button('shift', shiftLabel(), () => { upperCase = !upperCase; refreshLetters(); }, upperCase ? 'uppercase' : '') : '') +
            (secret ? button('meshPaste', 'Вставить', () => syncSend('paste'), 'double') : friendInput ? button('pasteId', 'Вставить', pasteId, 'double') : '') +
            (secret || networkField ? '' : digitsOnly ? button('pasteId', 'Вставить', pasteId, 'double') : button('lang', language === 'ru' ? 'EN' : 'РУ', () => { language = language === 'ru' ? 'en' : 'ru'; refreshLetters(); }, 'double')) +
            (secret || networkField ? '' : digitsOnly ? button('idHelp', 'Где взять код?', () => notice('Код отображается рядом с названием голосового канала.'), 'wide') : button('space', 'Пробел', () => type(' '), 'wide')) + button('erase', '', () => type('del'), 'double', 'backspace') +
            button('clear', 'Стереть', () => { buffer = ''; caret = 0; refreshBuffer(); }, 'double') + button('apply', purpose === 'chat' ? 'Отправить' : purpose === 'rename' ? 'Сохранить' : 'Готово', applyText, 'purple double') + '</div>';
    }
    mount.innerHTML = `<section class="box ${css}"><h2>${h}</h2>${body}<div class="backhint">${hints}</div></section>`;
    all('.box .btn').forEach((el, i) => { const [id, cb] = actions[i]; bind(el, id, cb); });
    all('[data-pick]').forEach((el, i) => bind(el, 'pick' + i, () => { const id = candidates[pageStart + i].id; if (marked.has(id))
        marked.delete(id);
    else
        marked.add(id); draw(); }));
    all('[data-file]').forEach((el, i) => bind(el, 'file' + i, () => { const f = files[firstFile + i]; if (f.dir)
        browse(f.id);
    else if (browseMode === 'link')
        linkSend('preview', f.id);
    else if (browseMode === 'cover')
        send('artwork', { id: target, entry: f.id, slot: artSlot });
    else
        send('add', { id: f.id }); }));
    if ($('.typed')) {
        $('.typed').onclick = placeCaret;
        refreshBuffer();
    }
}
function type(c) {
    if (c === 'del' || c === 'delete') {
        const start = c === 'del' ? adjacentCaret(-1) : caret;
        const end = c === 'del' ? caret : adjacentCaret(1);
        buffer = buffer.slice(0, start) + buffer.slice(end);
        caret = start;
    }
    else {
        const limits = { channelCode: 8, wgSlot: 3, wgPort: 5, wgEndpoint: 15, meshIP: 15, meshKey: 32, addContact: 21, chat: 400, profile: 16, rename: 96 };
        if (buffer.length + c.length > (limits[purpose] ?? 24) || /[\x00-\x1F\x7F]/.test(c))
            return;
        if (['channelCode', 'wgSlot', 'wgPort'].includes(purpose) && !/^\d$/.test(c))
            return;
        if (['wgEndpoint', 'meshIP'].includes(purpose) && !/^[0-9.]$/.test(c))
            return;
        if (purpose === 'meshKey') {
            if (!/^[a-f0-9]$/i.test(c))
                return;
            c = c.toUpperCase();
        }
        buffer = buffer.slice(0, caret) + c + buffer.slice(caret);
        caret += c.length;
    }
    refreshBuffer();
}
function applyText() {
    const val = buffer.trim();
    if (purpose === 'rename') {
        if (!val || val.length > 96) {
            notice('Введите название от 1 до 96 символов');
            return;
        }
        if (val === game(target)?.name) {
            back();
            return;
        }
        send('rename', { id: target, name: val });
        return;
    }
    if (purpose.startsWith('wg')) {
        wireSend('edit', purpose.slice(2).toLowerCase(), val);
        show(previousModal, purpose);
        return;
    }
    if (purpose === 'meshKey' || purpose === 'meshIP') {
        if (purpose === 'meshKey' && !/^[A-F0-9]{32}$/.test(val)) {
            notice('Введите ключ группы целиком');
            return;
        }
        syncSend(purpose === 'meshKey' ? 'join' : 'add', val, meshLocal);
        buffer = '';
        show('mesh', 'meshAdd');
        return;
    }
    if (purpose === 'channelName' || purpose === 'channelCode') {
        if (!val) {
            notice('Введите название или код');
            return;
        }
        if (purpose === 'channelCode' && !/^\d{8}$/.test(val)) {
            notice('Введите восемь цифр');
            return;
        }
        voiceDraft.value = val;
        voiceDraft.name = voiceDraft.create ? val : '';
        if (social?.mesh && !voiceDraft.create) {
            voicePage = 0;
            show('voiceHost', 'vPick0');
            return;
        }
        confirmVoice();
        return;
    }
    if (purpose === 'profile') {
        prefState.profile = val || 'Phantom';
        save();
        if (social)
            socialSend('profile', prefState.profile);
    }
    if (purpose === 'room')
        draft.name = val || draft.name;
    if (purpose === 'game') {
        draft.game = val || 'Своя игра';
        draft.port = 0;
    }
    if (purpose === 'library') {
        query = val;
        offset = 0;
        lastBefore = 'item0';
    }
    if (purpose === 'friends') {
        friendQuery = val;
        peoplePage = 0;
    }
    if (purpose === 'addContact') {
        if (!isFriendHandle(val) && !oldFriendCode(val)) {
            notice('Укажите ник и четыре цифры, например Ник#1675');
            return;
        }
        if (val === myId || val === social?.id || myId && val.toLowerCase() === (prefState.profile + suffix(myId)).toLowerCase()) {
            notice('Это ваш собственный профиль');
            return;
        }
        socialSend('request', '', val);
    }
    if (purpose === 'chat') {
        if (!val) {
            notice('Введите сообщение');
            return;
        }
        chatOffset = 0;
        socialSend('message', val, deliveryTo);
    }
    if (previousModal === 'profile')
        show('profile', 'name');
    else
        dismiss();
}
function draw(animate = false) {
    applyTheme();
    const nextPS = prefState.pad === 'PlayStation' || (prefState.pad === 'Авто' && autoPS);
    // Background presence updates must not replace the keyboard under the cursor.
    if (modal === 'text' && $('.typing') && ps === nextPS) {
        voiceHeader();
        return;
    }
    ps = nextPS;
    document.body.classList.toggle('still', !prefState.animation);
    document.body.style.setProperty('--glow', String(prefState.glow / 85));
    $('.art').removeAttribute('style');
    delete $('.art').dataset.hero;
    delete $('.art').dataset.game;
    $('.art').classList.remove('enhanced');
    commands.clear();
    sliders.clear();
    const view = $('#view');
    view.classList.remove('appear');
    view.innerHTML = header(section, !!panel) + [panel ? sessionView : home, libraryView, () => updatedFriends(false), () => partyV3(audio), linkView, settingsView][section]();
    if (animate) {
        void view.offsetWidth;
        view.classList.add('appear');
    }
    $('.me').innerHTML = av(prefState.avatar, 54, 'profile');
    voiceHeader();
    if (panel)
        bindPanelHeader();
    else
        all('nav>div').forEach((el, i) => bind(el, 'nav' + i, () => nav(i)));
    bind('.party', 'party', () => nav(3));
    bind('.me .av', 'profile', () => show('profile', 'name'));
    bind('footer>div:last-child', 'menu', () => panel ? send('gameBack') : show('quick', 'resume'));
    [panel ? bindSession : drawHome, bindLibrary, bindFriends, bindParty, bindLink, bindSettings][section]();
    overlay();
    point(current);
    clock();
}
function back() {
    if (modal === 'waiting') {
        send('cancelWait');
        return;
    }
    if (modal === 'saving')
        return;
    if (modal === 'scanning' || modal === 'results') {
        send('stopScan');
        show('sources', source === 'epic' ? 'epic' : 'steam');
        return;
    }
    if (modal === 'artwork') {
        show('info', 'artwork');
        return;
    }
    if (modal === 'text' && purpose === 'rename') {
        show('info', 'rename');
        return;
    }
    if (modal === 'browser' && folder) {
        browse('parent');
        return;
    }
    if (modal === 'browser' && browseMode === 'cover') {
        show('artwork', artSlot === 'hero' ? 'pickHero' : 'pickCover');
        return;
    }
    if (modal === 'linkPreview') {
        linkSend('cancel');
        show('link', 'linkImport');
        return;
    }
    if (modal === 'browser' && browseMode === 'link') {
        show('link', 'linkImport');
        return;
    }
    if (modal === 'text' && previousModal.startsWith('wg')) {
        show(previousModal, purpose);
        return;
    }
    if (modal === 'wgPC') {
        show('link', 'linkAdvanced');
        return;
    }
    if (modal === 'wgFile') {
        show('wgRouter', 'wgNext');
        return;
    }
    if (modal === 'wgRouter') {
        show('wgPC', 'wgNext');
        return;
    }
    if (modal === 'meshPeers' || modal === 'meshConfirm') {
        show('mesh', sync.active ? 'meshList' : 'meshCreate');
        return;
    }
    if (modal === 'text' && previousModal === 'mesh') {
        buffer = '';
        show('mesh', 'meshAdd');
        return;
    }
    if (modal === 'text' && previousModal === 'profile') {
        show('profile', 'name');
        return;
    }
    if (modal) {
        dismiss();
        return;
    }
    if (panel && !audio) {
        if (section === 0)
            send('gameBack');
        else
            panelNav(0);
        return;
    }
    if (section === 2 && $('.gameInvite .cursor')) {
        point('compose');
        return;
    }
    if (sub === 'plan') {
        sub = '';
        current = 'new';
        showCode = false;
        draw();
        return;
    }
    if (sub) {
        sub = '';
        current = historyIds[4];
        draw();
        return;
    }
    if (audio) {
        audio = false;
        current = 'sound';
        draw();
        return;
    }
    if (section === 5 && current.startsWith('opt')) {
        point('cat' + cat);
        return;
    }
    if (section === 1 && query) {
        query = '';
        offset = 0;
        draw();
        return;
    }
    if (section === 2 && friendQuery) {
        friendQuery = '';
        draw();
        return;
    }
    if (section !== 0)
        nav(0);
    else
        show('quick', 'resume');
}
function pageStep(d) {
    if (!modal && !panel && section === 0) {
        stepRecent(d);
        return;
    }
    if (!modal && section === 4) {
        if (sub === 'plan' && lobby.current) {
            memberPage = Math.max(0, Math.min(Math.ceil(lobby.current.members.length / 3) - 1, memberPage + d));
            draw();
        }
        else if (!sub) {
            roomPage = Math.max(0, Math.min(Math.ceil(lobby.offers.length / 3) - 1, roomPage + d));
            draw();
            if (commands.has('offer0'))
                point('offer0');
        }
        return;
    }
    if (!modal && section === 2) {
        if (current.startsWith('friend') && visibleFriends.length > 6) {
            peoplePage = Math.max(0, Math.min(Math.floor((visibleFriends.length - 1) / 6) * 6, peoplePage + d * 6));
            selectedPeer = visibleFriends[peoplePage].id;
            current = 'friend' + selectedPeer;
            chatOffset = 0;
            draw();
        }
        else if ($('.chatLog'))
            $('.chatLog').scrollBy({ top: d * 220, behavior: 'smooth' });
        return;
    }
    if (modal === 'results') {
        pageStart = Math.max(0, Math.min(Math.floor((candidates.length - 1) / 6) * 6, pageStart + d * 6));
        current = 'pick0';
        draw();
        return;
    }
    if (modal === 'browser') {
        firstFile = Math.min(Math.floor(Math.max(0, files.length - 1) / 7) * 7, Math.max(0, firstFile + d * 7));
        current = 'file0';
        draw();
        return;
    }
    if (!modal && section === 1) {
        const { capacity } = libraryGrid();
        if (d < 0)
            offset = Math.max(0, offset - capacity);
        else if (offset + capacity < totalGames)
            offset += capacity;
        current = 'item0';
        draw();
        return;
    }
    const list = nodes().filter(el => modal || !el.closest('header'));
    const i = list.findIndex(e => e.dataset.id === current);
    point(list[Math.max(0, Math.min(list.length - 1, i + 4 * d))]?.dataset.id || '');
}
function move(dir) {
    if (!modal && !panel && section === 0) {
        const picked = $('.strip .picked')?.dataset.id;
        if (current.startsWith('recent')) {
            if (dir === 'left' || dir === 'right')
                stepRecent(dir === 'left' ? -1 : 1);
            else
                point(dir === 'up' ? 'nav0' : 'play');
            return;
        }
        if (dir === 'down' && $('.cursor')?.closest('header')) {
            point(picked || 'play');
            return;
        }
        if ((current === 'play' || current === 'info') && dir === 'up') {
            point(picked || 'nav0');
            return;
        }
        if (current === 'menu' && dir === 'up') {
            point('info');
            return;
        }
        if (dir === 'down' && (current === 'play' || current === 'info')) {
            point('menu');
            return;
        }
        if (current === 'play' && dir === 'left') {
            stepRecent(-1);
            return;
        }
        if (current === 'info' && dir === 'right') {
            stepRecent(1);
            return;
        }
    }
    if (modal === 'artwork') {
        if (dir === 'down' && current !== 'cancel') {
            artSlot = current === 'pickHero' ? 'hero' : 'cover';
            point('cancel');
        }
        else if (dir === 'up' && current === 'cancel')
            point(artSlot === 'hero' ? 'pickHero' : 'pickCover');
        else if (current !== 'cancel' && (dir === 'left' || dir === 'right'))
            point(dir === 'left' ? 'pickCover' : 'pickHero');
        return;
    }
    if (!modal && section === 3 && current.startsWith('silence') && dir === 'left') {
        point('member' + current.slice(7));
        return;
    }
    if (!modal && section === 2) {
        const cards = all('.gameInvite.pending'), active = $('.cursor')?.closest('.gameInvite');
        const enter = (index) => point(cards[index]?.querySelector('[data-id]')?.dataset.id || (index < 0 ? 'starFriend' : 'compose'));
        if (cards.length && current === 'compose' && dir === 'up') {
            enter(cards.length - 1);
            return;
        }
        if (cards.length && current === 'starFriend' && dir === 'down') {
            enter(0);
            return;
        }
        if (active) {
            if (dir === 'up' || dir === 'down')
                enter(cards.indexOf(active) + (dir === 'up' ? -1 : 1));
            else if (dir === 'left' && current.startsWith('yes-'))
                point('friend' + selectedPeer);
            else
                point(active.querySelectorAll('[data-id]')[dir === 'left' ? 0 : 1].dataset.id);
            return;
        }
    }
    if (!modal && section === 2 && current.startsWith('friend') && visibleFriends.length > 6) {
        const i = visibleFriends.findIndex(p => 'friend' + p.id === current);
        if (dir === 'down' && i === peoplePage + 5 && i + 1 < visibleFriends.length) {
            pageStep(1);
            return;
        }
        if (dir === 'up' && i === peoplePage && peoplePage) {
            pageStep(-1);
            point('friend' + visibleFriends[i - 1].id);
            return;
        }
    }
    if (!modal && section === 1) {
        const { cols, capacity } = libraryGrid();
        if (current.startsWith('item')) {
            const i = Number(current.slice(4)), col = i % cols;
            if (dir === 'left' && col === 0) {
                point('filter' + filter);
                return;
            }
            if (dir === 'up' && i < cols) {
                if (offset) {
                    pageStep(-1);
                    point('item' + (capacity - cols + col));
                }
                else
                    point(col < cols - 1 ? 'scan' : 'add');
                return;
            }
            if (dir === 'down' && i + cols >= shown.length) {
                if (offset + capacity < totalGames) {
                    pageStep(1);
                    point('item' + Math.min(col, shown.length - 1));
                }
                else if (Math.floor(i / cols) < Math.floor((shown.length - 1) / cols))
                    point('item' + (shown.length - 1));
                else
                    point('sort');
                return;
            }
            if (dir === 'right' && i === shown.length - 1) {
                if (offset + capacity < totalGames)
                    pageStep(1);
                else
                    point('sort');
                return;
            }
            cue();
            point('item' + (i + ({ right: 1, left: -1, up: -cols, down: cols }[dir] || 0)));
            return;
        }
        if (current === 'gridPrev' && dir === 'left') {
            point('sort');
            return;
        }
        if (current === 'sort' && dir === 'right' && commands.has('gridPrev')) {
            point('gridPrev');
            return;
        }
        if (current === 'sort' && dir === 'down') {
            point('menu');
            return;
        }
        if (current === 'menu' && dir === 'up') {
            point('sort');
            return;
        }
        if (current === 'sort' && dir === 'up') {
            point(shown.length ? 'item' + Math.floor((shown.length - 1) / cols) * cols : 'empty');
            return;
        }
        if (current === 'sort' && dir === 'left') {
            point('storage');
            return;
        }
        if (current === 'storage' && dir === 'right') {
            point('sort');
            return;
        }
        if (current.startsWith('filter') && dir === 'right') {
            point(shown.length ? 'item0' : 'empty');
            return;
        }
        if (['scan', 'add'].includes(current) && dir === 'down') {
            point(shown.length ? 'item' + Math.min(shown.length - 1, current === 'scan' ? 0 : cols - 1) : 'empty');
            return;
        }
    }
    const horiz = dir === 'left' || dir === 'right', sign = dir === 'left' || dir === 'up' ? -1 : 1;
    if (horiz && modal === 'scalePicker' && current === 'adjustSize') {
        changeScale(sign);
        return;
    }
    if (horiz && modal) {
        const row = $('.cursor')?.closest('.buttons');
        if (row) {
            const siblings = nodes().filter(n => n.parentElement === row);
            const next = siblings[siblings.findIndex(n => n.dataset.id === current) + sign];
            if (next)
                point(next.dataset.id);
            return;
        }
    }
    if (horiz && sliders.has(current)) {
        sliders.get(current)(sign);
        return;
    }
    const a = $('.cursor')?.getBoundingClientRect();
    if (!a)
        return;
    if (modal === 'browser' && ((dir === 'down' && current === 'file6' && firstFile + 7 < files.length) || (dir === 'up' && current === 'file0' && firstFile))) {
        pageStep(sign);
        return;
    }
    let best = '', score = Infinity;
    for (const el of nodes()) {
        if (el.dataset.id === current)
            continue;
        if (el.closest('.gameInvite'))
            continue;
        const b = el.getBoundingClientRect();
        const dx = b.left + b.width / 2 - a.left - a.width / 2, dy = b.top + b.height / 2 - a.top - a.height / 2;
        const along = (horiz ? dx : dy) * sign, across = Math.abs(horiz ? dy : dx);
        if (along < 3)
            continue;
        const gap = horiz ? Math.max(a.top - b.bottom, b.top - a.bottom, 0) : Math.max(a.left - b.right, b.left - a.right, 0);
        const dist = along + across * .42 + gap * 4;
        if (dist < score) {
            best = el.dataset.id;
            score = dist;
        }
    }
    if (best) {
        if (best !== current && !modal)
            cue();
        point(best);
    }
}
function handle(k) {
    if (panel && k === 'menu' && !modal) {
        send('gameBack');
        return;
    }
    if (panel && !modal && (k === 'prev' || k === 'next')) {
        panelNav([0, 2, 3][([0, 2, 3].indexOf(section) + (k === 'prev' ? 2 : 1)) % 3]);
        return;
    }
    if (modal === 'saving')
        return;
    if (modal === 'waiting') {
        if (['ok', 'back', 'menu'].includes(k))
            back();
        return;
    }
    if (k === 'menu' && modal === 'scanning') {
        back();
        return;
    }
    if (k === 'menu') {
        if (modal)
            dismiss();
        else
            show('quick', 'resume');
        return;
    }
    if (k === 'back') {
        back();
        return;
    }
    if (k === 'ok') {
        if (section === 3 && !modal && current.startsWith('member') && commands.has('silence' + current.slice(6))) {
            point('silence' + current.slice(6));
            return;
        }
        commands.get(current)?.();
        return;
    }
    if (['up', 'down', 'left', 'right'].includes(k)) {
        move(k);
        return;
    }
    if (modal === 'text' && ['pageup', 'prev', 'pagedown', 'next'].includes(k)) {
        if (k === 'prev' || k === 'next')
            moveCaret(k === 'prev' ? -1 : 1);
        else if (k === 'pageup')
            commands.get('shift')?.();
        else if (purpose === 'chat')
            applyText();
        return;
    }
    if (panel && !section && !modal && k === 'x') {
        commands.get('panelMic')?.();
        return;
    }
    if (k === 'pageup' || k === 'pagedown') {
        pageStep(k === 'pageup' ? -1 : 1);
        return;
    }
    if (modal) {
        if (modal === 'text' && k === 'x')
            type('del');
        if (modal === 'text' && k === 'y')
            applyText();
        return;
    }
    if (k === 'prev' || k === 'next') {
        nav(section + (k === 'next' ? 1 : -1));
        return;
    }
    if (!panel && section === 0) {
        if (k === 'x') {
            commands.get('info')?.();
            return;
        }
        if (k === 'y') {
            nav(1);
            textEdit('library', query);
            return;
        }
    }
    if (k === 'x') {
        if (section === 4 && sub === 'plan')
            commands.get('revealCode')?.();
        if (section === 1 && current.startsWith('item'))
            showGame(shown[Number(current.slice(4))], true);
        if (section === 2)
            commands.get('compose')?.();
        if (section === 3) {
            if (call)
                call.toggle();
            else
                commands.get('mute')?.();
        }
        if (section === 5)
            commands.get('reset')?.();
    }
    if (k === 'y') {
        if (section === 1)
            textEdit('library', query);
        if (section === 2)
            textEdit('friends', friendQuery);
        if (section === 3)
            inviteToParty();
        if (section === 4 && !sub)
            commands.get('refresh')?.();
    }
}
document.addEventListener('wheel', e => {
    if (!modal && !panel && section === 0 && e.target.closest('.strip') && e.deltaY)
        stepRecent(Math.sign(e.deltaY));
    if (!modal && section === 1 && e.target.closest('.gridShelf') && e.deltaY) {
        const direction = Math.sign(e.deltaY);
        if (direction < 0 ? offset > 0 : offset + libraryGrid().capacity < totalGames)
            pageStep(direction);
    }
}, { passive: true });
// Pointer holds use the same delay as SDL. The release click is consumed only after a repeat.
let pointerTimer = 0, repeatedButton;
function stopTypingHold() { window.clearTimeout(pointerTimer); }
document.addEventListener('pointerdown', e => {
    stopTypingHold();
    repeatedButton = undefined;
    const button = e.target.closest('.typing [data-id]');
    if (!button || !e.isPrimary || e.button !== 0 || !repeatableLetter(button.dataset.id))
        return;
    const id = button.dataset.id;
    const repeat = () => {
        if (modal !== 'text' || !button.isConnected || !button.matches(':hover'))
            return;
        if (!repeatedButton) {
            repeatedButton = button;
            point(id);
            commands.get(id)?.();
        }
        commands.get(id)?.();
        pointerTimer = window.setTimeout(repeat, 135);
    };
    pointerTimer = window.setTimeout(repeat, 390);
});
window.addEventListener('pointerup', stopTypingHold, true);
window.addEventListener('pointercancel', stopTypingHold, true);
window.addEventListener('blur', () => { stopTypingHold(); heldText.clear(); });
document.addEventListener('click', e => {
    const hit = e.target.closest('[data-id]');
    if (!hit || !nodes().includes(hit))
        return;
    if (hit === repeatedButton) {
        repeatedButton = undefined;
        return;
    }
    if (!modal && hit.matches('.gameMini,.gamecard'))
        cue();
    point(hit.dataset.id);
    if (current === 'tileScale' && e.target.closest('.scaleRail')) {
        const r = $('.scaleRail').getBoundingClientRect();
        changeScale(Math.round((e.clientX - r.left) * 9 / r.width) + 1 - libraryGrid().scale / 10);
        return;
    }
    const step = e.target.closest('.step');
    if (step && sliders.has(current))
        sliders.get(current)(step === hit.querySelector('.step') ? -1 : 1);
    else
        commands.get(current)?.();
});
onkeydown = e => {
    if (modal === 'bindInput' && recording) {
        e.preventDefault();
        if (e.key === 'Escape') {
            dismiss();
            return;
        }
        if (e.key === 'Tab' && !e.altKey && !e.ctrlKey) {
            point(current === 'cancel' ? 'bindReset' : 'cancel');
            return;
        }
        if (e.key === 'Enter' && !e.repeat) {
            commands.get(current)?.();
            return;
        }
        if (e.repeat || bindingPad || [16, 17, 18, 91, 92].includes(e.keyCode))
            return;
        bindKB(e, e.keyCode);
        return;
    }
    if (modal === 'text' && purpose === 'meshKey' && e.ctrlKey && e.code === 'KeyV') {
        e.preventDefault();
        syncSend('paste');
        return;
    }
    if (modal === 'text' && commands.has('pasteId') && e.ctrlKey && e.code === 'KeyV') {
        e.preventDefault();
        pasteId();
        return;
    }
    if (e.ctrlKey || e.metaKey)
        return;
    if (e.key === 'F11' || e.altKey && e.key === 'Enter') {
        e.preventDefault();
        setMode(prefState.mode === 'fullscreen' ? 'window' : 'fullscreen');
        return;
    }
    if (modal === 'text' && ['ArrowLeft', 'ArrowRight', 'Home', 'End', 'Delete'].includes(e.key)) {
        e.preventDefault();
        if (e.key === 'Delete')
            type('delete');
        else if (e.key === 'Home' || e.key === 'End') {
            caret = e.key === 'Home' ? 0 : buffer.length;
            refreshBuffer();
        }
        else
            moveCaret(e.key === 'ArrowLeft' ? -1 : 1);
        return;
    }
    if (modal === 'text' && (e.key.length === 1 || e.key === 'Backspace')) {
        e.preventDefault();
        current = 'apply';
        type(e.key === 'Backspace' ? 'del' : e.key);
        return;
    }
    if (e.key === 'Enter') {
        e.preventDefault();
        if (acceptPress('ok', e.repeat))
            handle('ok');
        return;
    }
    if (!modal && sub === 'code' && (/^[0-9]$/.test(e.key) || e.key === 'Backspace')) {
        e.preventDefault();
        commands.get('num' + (e.key === 'Backspace' ? 9 : e.key === '0' ? 10 : Number(e.key) - 1))?.();
        return;
    }
    if (e.key === 'Tab') {
        e.preventDefault();
        let list = nodes();
        if (!list.length)
            return;
        point(list[(list.findIndex(n => n.dataset.id === current) + (e.shiftKey ? -1 : 1) + list.length) % list.length].dataset.id);
        return;
    }
    const k = { ArrowUp: 'up', ArrowDown: 'down', ArrowLeft: 'left', ArrowRight: 'right', Enter: 'ok', NumpadEnter: 'ok', Space: 'ok', Escape: 'back', Backspace: 'back', KeyQ: 'prev', KeyE: 'next', PageUp: 'pageup', PageDown: 'pagedown', F1: 'menu', KeyX: 'x', KeyY: 'y' };
    if (k[e.code]) {
        e.preventDefault();
        if (!e.repeat || e.code.startsWith('Arrow'))
            handle(k[e.code]);
    }
};
// A held button must never confirm a dialog, launch a game or submit twice.
// Remember its original action, including when the first press opened the editor.
const heldText = new Map();
function repeatableLetter(id) { return /^(letter\d+|space|hash|erase)$/.test(id); }
function acceptPress(key, repeat) {
    if (key !== 'ok' && key !== 'prev' && key !== 'next')
        return true;
    const action = modal !== 'text' ? '' : key !== 'ok' ? key : repeatableLetter(current) ? current : '';
    if (!repeat) {
        heldText.set(key, action);
        return true;
    }
    return !!action && heldText.get(key) === action;
}
const textTrigger = { pageup: false, pagedown: false };
function receive(m) {
    if (m.kind === 'padBind') {
        if (modal === 'bindInput' && bindingPad && recording) {
            const mask = m.mask;
            if (validPad(mask))
                reviewBind(mask);
            else {
                stopBind();
                startBind(true);
                notice('Выберите до трёх кнопок.');
            }
        }
        return;
    }
    if (m.kind === 'updates') {
        updateInfo = m;
        if (section === 5 && cat === 5 && !modal)
            draw();
        return;
    }
    if (m.kind === 'panelKey') {
        if (panel && m.key)
            handle(m.key);
        return;
    }
    if (m.kind === 'gamePanel') {
        panelChange(m);
        return;
    }
    if (m.kind === 'panelBusy') {
        socialAlert('Не удалось назначить ' + kbLabel() + '. Для оверлея нажмите ' + padLabel() + '.');
        return;
    }
    if (m.kind === 'covers') {
        local = m.games || [];
        dismiss();
        notice('Обновлено игр · ' + m.count);
        return;
    }
    if (m.kind === 'fps') {
        liveFps = m.fps;
        paintFps();
        clearTimeout(frameTimeout);
        frameTimeout = window.setTimeout(() => { liveFps = null; paintFps(); }, 3000);
        return;
    }
    if (m.kind === 'report') {
        if (modal === 'stats' && m.id === reportId) {
            report = m;
            draw();
        }
        return;
    }
    if (m.kind === 'servers') {
        detectedPorts = m.ports;
        if (modal === 'gamePort')
            draw();
        return;
    }
    if (m.kind === 'autoStart') {
        const response = m;
        autoStatus = response.status;
        autoBusy = false;
        if (section === 5 && cat === 4)
            draw();
        if (response.error)
            notice(response.error);
        else if (response.changed)
            notice(autoStatus === 'on' ? 'Автозапуск включён' : 'Автозапуск выключен');
        return;
    }
    if (m.kind === 'rooms') {
        const old = lobby;
        lobby = m;
        if (section === 4) {
            if (old.current && !lobby.current) {
                if (['roomInvite', 'leaveRoom', 'roomKick'].includes(modal))
                    modal = '';
                sub = '';
                current = 'new';
                showCode = false;
            }
            if (!old.current && lobby.current && !modal)
                openRoom();
            else if (!modal && (!sub || sub === 'plan') || ['roomInvite', 'chooseHost', 'acceptRoom'].includes(modal)) {
                const stable = (data) => JSON.stringify(data, (k, v) => k === 'ping' || k === 'note' ? undefined : v);
                if (stable(old) !== stable(lobby))
                    draw();
                else if (sub === 'plan' && lobby.current)
                    all('.roomPlayer').forEach((row, i) => {
                        const ping = lobby.current?.members[memberPage * 3 + i]?.ping;
                        row.children[4].textContent = lobby.reconnecting || ping == null ? '—' : ping + ' мс';
                    });
            }
        }
        if (m.note) {
            const note = String(m.note);
            if (note.endsWith('приглашает в комнату'))
                socialAlert(note);
            else
                notice(note);
        }
        return;
    }
    if (m.kind === 'linkState') {
        const before = linkInfo;
        linkInfo = m;
        if (linkInfo.preview && modal === 'browser' && browseMode === 'link') {
            show('linkPreview', 'linkAccept');
            return;
        }
        if (modal === 'linkPreview' && !linkInfo.preview) {
            show('link', linkInfo.enabled ? 'linkGroup' : 'linkConnect');
            return;
        }
        if (modal === 'link' && before.enabled !== linkInfo.enabled)
            current = linkInfo.enabled ? 'linkGroup' : 'linkConnect';
        if (JSON.stringify(before) !== JSON.stringify(linkInfo) && (modal === 'link' || modal === 'mesh' || !modal && (section === 4 && !sub || section === 5 && cat === 2)))
            draw();
        return;
    }
    if (m.kind === 'wgState' || m.kind === 'wgCleared') {
        const old = wg.exported;
        if (m.kind === 'wgCleared')
            wg.exported = false;
        else
            wg = m;
        if (modal === 'wgFile' && old && !wg.exported && current === 'wgClear')
            current = 'wgCheck';
        if (modal.startsWith('wg') || (!modal && (section === 4 && !sub || section === 5 && cat === 2)))
            draw();
        if (m.kind === 'wgState' && wg.note)
            notice(wg.note);
        return;
    }
    if (m.kind === 'syncState') {
        const starting = !sync.active && m.active;
        sync = m;
        sync.addresses = sync.addresses.filter(ip => !/^ethernet(?:\s|$)/i.test(sync.labels?.[ip]?.trim() || ''));
        if (starting && ['meshConfirm', 'mesh'].includes(modal)) {
            modal = 'mesh';
            current = 'meshAdd';
        }
        if (['mesh', 'meshPeers', 'routes'].includes(modal) || section === 4 && !modal)
            draw();
        return;
    }
    if (m.kind === 'syncNote') {
        notice(m.text);
        return;
    }
    if (m.kind === 'syncPasted') {
        if (modal === 'text' && purpose === 'meshKey') {
            buffer = m.value.toUpperCase();
            caret = buffer.length;
            current = 'apply';
            refreshBuffer();
        }
        return;
    }
    if (m.kind === 'idCopied') {
        notice('STORM ID скопирован');
        return;
    }
    if (m.kind === 'idPasted') {
        if (modal === 'text' && commands.has('pasteId')) {
            if (!m.stormId || !(oldFriendCode(m.stormId) || purpose === 'addContact' && isFriendHandle(m.stormId))) {
                notice('Скопируйте STORM ID или восьмизначный код');
                return;
            }
            if (purpose !== 'addContact' && m.stormId.length !== 8) {
                notice('Нужен код из восьми цифр');
                return;
            }
            buffer = m.stormId;
            caret = buffer.length;
            current = 'apply';
            refreshBuffer();
        }
        return;
    }
    if (m.kind === 'storage') {
        volumes = m.disks;
        if (section === 1 && modal === 'disks')
            draw();
        else if (section === 1 && $('.allStorage'))
            $('.allStorage').innerHTML = driveSummary();
        return;
    }
    if (m.kind === 'audioDevices') {
        windowsAudio = m.items || [];
        refreshDeviceList();
        return;
    }
    if (m.kind === 'audioOutput') {
        const reply = m;
        if (call && reply.token === call.self.token)
            void call.nativeOutput(reply.device, reply.ok);
        return;
    }
    if (m.kind === 'pcm') {
        const f = m;
        if (call && f.token === call.self.token)
            call.playPCM(f.id, f.data);
        return;
    }
    if (m.kind === 'voiceSignal') {
        void call?.accept(m);
        return;
    }
    if (m.kind === 'micAccess') {
        if (call && call.self.token === m.token)
            void call.startMic();
        return;
    }
    if (['social', 'socialStatus', 'socialError', 'certificate'].includes(m.kind)) {
        socialEvent(m);
        return;
    }
    if (m.lastFolder)
        lastFolder = m.lastFolder;
    if (m.kind === 'state') {
        if (m.version && /^\d+\.\d+\.\d+$/.test(m.version))
            appVersion = m.version;
        myId = suffix(m.stormId) ? m.stormId : '';
        if (m.prefs)
            try {
                Object.assign(prefState, JSON.parse(m.prefs));
            }
            catch {
                notice('Сброшены повреждённые настройки');
            }
        prefState.samples = !!m.test && prefState.samples === true;
        if (!validPad(prefState.overlayPad))
            prefState.overlayPad = defaults.overlayPad;
        if (!validKey(prefState.overlayKey, prefState.overlayMods)) {
            prefState.overlayKey = defaults.overlayKey;
            prefState.overlayMods = defaults.overlayMods;
        }
        if (Number.isInteger(prefState.libraryOrder) && sortModes[prefState.libraryOrder])
            sortBy = prefState.libraryOrder;
        if (m.guest && !m.prefs) {
            prefState.profile = 'Гость';
            prefState.avatar = 1;
            prefState.samples = false;
        }
        if (m.test || m.guest)
            prefState.mode = 'window';
        device = m.name || '';
        activeSDL = !!m.ready;
        autoPS = !!m.ps;
        local = m.games || [];
        current = selected() ? 'recent0' : 'play';
        send('mode', { value: prefState.mode });
        draw();
        reveal();
        const boot = $('#boot');
        if (m.nativeSplash) {
            // The first native frame already contains the brand. Expose the web view only
            // after its content has been composed at the final window size.
            boot?.remove();
            const present = () => {
                let sent = false;
                const finish = () => { if (!sent) {
                    sent = true;
                    send('painted');
                } };
                requestAnimationFrame(() => requestAnimationFrame(finish));
                // WebView2 can throttle animation frames while covered or minimized.
                window.setTimeout(finish, 650);
            };
            const ready = document.fonts.ready;
            void Promise.race([ready, new Promise(resolve => setTimeout(resolve, 350))]).then(present);
        }
        else if (boot) {
            const done = () => { boot.classList.add('done'); window.setTimeout(() => boot.remove(), 350); };
            if (!prefState.animation || m.test)
                boot.remove();
            else
                window.setTimeout(done, Math.max(0, 850 - performance.now()));
        }
        if (m.interrupted)
            notice('Предыдущий сеанс прерван. Лишнее время не начислено.');
    }
    else if (m.kind === 'input') {
        const changed = device !== m.name || autoPS !== m.ps;
        device = m.name || '';
        autoPS = !!m.ps;
        if (changed)
            draw();
        if (m.key === 'device')
            heldText.clear();
        if (!acceptPress(m.key, !!m.repeat))
            return;
        if (m.key === 'pageup' || m.key === 'pagedown') {
            if (!m.repeat)
                textTrigger[m.key] = modal === 'text';
            else if (textTrigger[m.key] || modal === 'text')
                return;
        }
        if (m.key !== 'device') {
            if (prefState.hide && prefState.mode !== 'window')
                document.body.classList.add('invisible');
            handle(m.key);
        }
    }
    else if (m.kind === 'found') {
        if (modal !== 'scanning')
            return;
        candidates = m.candidates || [];
        marked = new Set();
        skipped = m.skipped || 0;
        partial = !!m.partial;
        pageStart = 0;
        show('results', candidates.length ? 'pick0' : 'again');
    }
    else if (m.kind === 'waiting') {
        waitingFor = m.epic ? 'Epic Games Launcher' : 'Steam';
        show('waiting', 'cancelWait');
    }
    else if (m.kind === 'gameStarted') {
        if (modal === 'waiting')
            dismiss();
    }
    else if (m.kind === 'waitStopped') {
        dismiss();
        notice('Ожидание запуска прекращено');
    }
    else if (m.kind === 'browse') {
        folder = m.path || '';
        files = m.items || [];
        firstFile = 0;
        show('browser', files.length ? 'file0' : 'parent');
    }
    else if (m.kind === 'games') {
        local = m.games || [];
        const edited = m.renamed || m.artwork;
        if (edited) {
            const active = target === edited && (m.renamed ? modal === 'text' && purpose === 'rename' : modal === 'browser' && browseMode === 'cover');
            if (!active) {
                if (!modal)
                    draw();
                return;
            }
            modal = '';
            current = lastBefore;
            if (section === 1) {
                if (m.renamed && query && !libraryList().some(g => g.id === edited))
                    query = '';
                focusGame(edited);
            }
            else
                draw();
            if (m.renamed)
                show('info', 'rename');
            else
                show('artwork', artSlot === 'hero' ? 'pickHero' : 'pickCover');
            return;
        }
        modal = '';
        if (m.imported !== undefined) {
            requestStorage();
            query = '';
            offset = 0;
            filter = 1;
            section = 1;
            if (m.focus) {
                prefState.last = m.focus;
                save();
            }
            focusGame(m.focus || '');
            notice('Добавлено игр — ' + m.imported + (m.omitted ? ' · Пропущено — ' + m.omitted : ''));
            return;
        }
        if (m.added || m.returned) {
            const id = m.added || m.returned;
            prefState.last = id;
            save();
            if (m.returned && section === 1)
                focusGame(id);
            else {
                current = 'play';
                nav(0);
                point('play');
            }
            if (m.added)
                notice('Игра добавлена в библиотеку');
        }
        else {
            prefState.stars = prefState.stars.filter(id => id.startsWith('demo') || local.some(g => g.id === id));
            save();
            current = section === 0 ? 'play' : 'item0';
            draw();
            notice('Игра удалена из библиотеки. Файлы сохранены.');
        }
    }
    else if (m.kind === 'error') {
        if (['scanning', 'saving', 'waiting'].includes(modal))
            dismiss();
        notice(m.error || 'Ошибка Windows');
    }
}
if (bridge) {
    bridge.addEventListener('message', (event) => receive(event.data));
    send('ready');
}
else
    receive({ kind: 'state', prefs: localStorage.getItem('prefs') || '' });
