const audioPageSize = 7;
let call, voiceDevices = [], windowsAudio = [], webAudioDevices = [];
let devicesReady = false;
function availableAudio(kind) { return voiceDevices.filter(d => d.kind === kind); }
function refreshDeviceList() {
    const next = ['audioinput', 'audiooutput'].flatMap(kind => {
        const local = windowsAudio.filter(d => d.kind === kind);
        return local.length ? local : webAudioDevices.filter(d => d.kind === kind && d.deviceId && !['communications', 'default'].includes(d.deviceId));
    });
    const changed = !devicesReady || JSON.stringify(next) !== JSON.stringify(voiceDevices);
    devicesReady = true;
    if (!changed)
        return;
    const oldIndex = modal === 'voiceDevice' && current.startsWith('vPick') ? voicePage + Number(current.slice(5)) - 1 : -1;
    const focus = availableAudio(deviceKind)[oldIndex]?.deviceId;
    voiceDevices = next;
    if (section === 3 && audio && (!modal || modal === 'voiceDevice')) {
        if (focus) {
            const index = availableAudio(deviceKind).findIndex(d => d.deviceId === focus) + 1;
            voicePage = Math.floor(index / audioPageSize) * audioPageSize;
            current = 'vPick' + index % audioPageSize;
        }
        draw();
    }
}
function audioLabel(id) {
    if (!id)
        return 'Системное устройство';
    const selected = [...voiceDevices, ...webAudioDevices].find(d => d.deviceId === id);
    if (selected)
        return deviceName(selected);
    const saved = id.match(/^sdl:audio(?:input|output):\d+:(.*)$/);
    return saved ? (devicesReady ? 'Недоступно · ' : '') + saved[1] : 'Выбранное устройство';
}
function matchMicrophone(id, items) {
    const native = id.match(/^sdl:audioinput:(\d+):(.*)$/);
    if (!native)
        return id;
    const clean = (v) => v.replace(/\s*\([\da-f]{4}:[\da-f]{4}\)$/i, '').trim().toLowerCase();
    const matches = items.filter(d => d.kind === 'audioinput' && d.deviceId && !['default', 'communications'].includes(d.deviceId) && clean(d.label) === clean(native[2]));
    return matches[Number(native[1])]?.deviceId || '';
}
function voiceSend(action, value = '', target = '', peer = '') {
    send('voice', { action, value, target, peer, token: call?.self.token || '' });
}
function peerKey(id) { return (social?.mesh ? 'group' : net.fingerprint || net.address) + '/' + id; }
function localMute(id) { return prefState.silenced.includes(peerKey(id)); }
function peerVolume(id) {
    return prefState.voiceLevels[peerKey(id)] ?? 80;
}
async function enumerateVoice() {
    send('audio', { action: 'list' });
    try {
        webAudioDevices = (await navigator.mediaDevices.enumerateDevices()).filter(d => d.kind !== 'videoinput').map(({ kind, deviceId, label }) => ({ kind, deviceId, label }));
    }
    catch {
        webAudioDevices = [];
    }
    if (!bridge || webAudioDevices.some(d => d.label) || devicesReady)
        refreshDeviceList();
}
function deviceName(device, index = 0) {
    return device?.label || (!device || device.deviceId === 'default' ? 'Системное устройство' : (device.kind === 'audioinput' ? 'Микрофон ' : 'Выход ') + (index + 1));
}
function analyse(source) {
    const meter = source.context.createAnalyser();
    meter.fftSize = 1024;
    source.connect(meter);
    return meter;
}
const signalBuffer = new Float32Array(1024);
function speaking(meter, until) {
    if (!meter)
        return 0;
    meter.getFloatTimeDomainData(signalBuffer);
    let sum = 0;
    for (const x of signalBuffer)
        sum += x * x;
    return sum / signalBuffer.length > 0.00025 ? performance.now() + 360 : until;
}
class VoiceCall {
    self;
    ctx = new AudioContext({ sampleRate: 48000 });
    outgoing = this.ctx.createMediaStreamDestination();
    input = this.ctx.createGain();
    mix = this.ctx.createGain();
    routed = '';
    routeNode;
    routeRequest = 0;
    resolvedMic = '';
    meter = analyse(this.input);
    source;
    mic;
    pending = false;
    request = 0;
    until = 0;
    links = new Map();
    timer = 0;
    closed = false;
    constructor(self) {
        this.self = self;
        this.input.connect(this.outgoing);
        this.applyLevels();
        void this.ctx.resume().catch(() => notice('Воспроизведение звука заблокировано'));
        if (prefState.speaker)
            void this.output(prefState.speaker);
        else
            this.mix.connect(this.ctx.destination);
        this.timer = window.setInterval(() => this.paint(), 120);
    }
    stopOutput() {
        this.mix.disconnect();
        if (this.routeNode) {
            if ('port' in this.routeNode)
                this.routeNode.port.close();
            else
                this.routeNode.onaudioprocess = null;
            this.routeNode.disconnect();
            this.routeNode = undefined;
        }
        if (this.routed)
            send('audio', { action: 'stop', token: this.self.token });
        this.routed = '';
    }
    async output(id) {
        const request = ++this.routeRequest;
        this.stopOutput();
        try {
            if (id.startsWith('sdl:audiooutput:')) {
                this.routed = id;
                send('audio', { action: 'open', device: id, token: this.self.token });
                return;
            }
            if (this.ctx.setSinkId)
                await this.ctx.setSinkId(id);
            else if (id)
                throw Error();
            if (this.closed || request !== this.routeRequest)
                return;
            this.mix.connect(this.ctx.destination);
            prefState.speaker = id;
            save();
            if (section === 3 || panel && section === 0)
                draw();
        }
        catch {
            if (!this.closed && request === this.routeRequest)
                this.outputError();
        }
    }
    outputError() {
        this.stopOutput();
        this.mix.connect(this.ctx.destination);
        notice('Выход недоступен. Проверьте устройство в настройках звука.');
    }
    async nativeOutput(id, ok) {
        if (this.closed || !id || id !== this.routed)
            return;
        if (!ok) {
            this.outputError();
            return;
        }
        const request = this.routeRequest;
        const write = (data) => {
            if (!this.closed && request === this.routeRequest && this.routed === id)
                send('audio', { action: 'play', device: id, token: this.self.token, data: btoa(String.fromCharCode(...new Uint8Array(data))) });
        };
        try {
            await this.ctx.audioWorklet.addModule('playback.js?v=121');
            if (this.closed || request !== this.routeRequest || this.routed !== id)
                return;
            const node = new AudioWorkletNode(this.ctx, 'storm-playback', { channelCount: 1, channelCountMode: 'explicit' });
            node.port.onmessage = e => write(e.data);
            this.routeNode = node;
        }
        catch {
            if (this.closed || request !== this.routeRequest || this.routed !== id)
                return;
            const node = this.ctx.createScriptProcessor(1024, 1, 1);
            node.onaudioprocess = e => {
                const samples = e.inputBuffer.getChannelData(0);
                if (samples.some(x => x !== 0))
                    write(Int16Array.from(samples, x => Math.round(Math.max(-1, Math.min(1, x)) * 32767)).buffer);
            };
            this.routeNode = node;
        }
        this.mix.connect(this.routeNode).connect(this.ctx.destination);
        prefState.speaker = id;
        save();
        if (section === 3 || panel && section === 0)
            draw();
    }
    noise() {
        const track = this.mic?.getAudioTracks()[0];
        if (track)
            void track.applyConstraints({ noiseSuppression: prefState.noise, echoCancellation: true, autoGainControl: false }).catch(() => notice('Шумоподавление применится при следующем входе'));
    }
    applyLevels() {
        this.input.gain.setTargetAtTime(prefState.vol[4] * prefState.sensitivity / 10000, this.ctx.currentTime, .015);
        for (const link of this.links.values())
            if (link.gain)
                link.gain.gain.setTargetAtTime(localMute(link.member.id) ? 0 : peerVolume(link.member.id) * prefState.vol[3] / 10000, this.ctx.currentTime, .01);
    }
    toggle() {
        if (this.mic || this.pending)
            this.stopMic();
        else {
            this.pending = true;
            voiceSend('micAccess');
            const request = ++this.request;
            window.setTimeout(() => { if (this.pending && this.request === request) {
                this.stopMic();
                notice('Микрофон не ответил. Проверьте разрешения Windows.');
            } }, 15000);
        }
        if (section === 3 || panel && section === 0)
            draw();
    }
    capture;
    captureReady;
    async captureMesh() {
        if (!this.captureReady)
            this.captureReady = (async () => {
                const transmit = (data) => {
                    if (!this.closed && this.mic && this.links.size)
                        voiceSend('pcm', btoa(String.fromCharCode(...new Uint8Array(data))));
                };
                const filter = this.ctx.createBiquadFilter();
                filter.type = 'lowpass';
                filter.frequency.value = 6800;
                try {
                    await this.ctx.audioWorklet.addModule('capture.js?v=91');
                    if (this.closed)
                        return;
                    const node = this.capture = new AudioWorkletNode(this.ctx, 'storm-capture', { channelCount: 1, channelCountMode: 'explicit' });
                    node.port.onmessage = e => transmit(e.data);
                }
                catch {
                    // Some WebView2 runtimes cannot resolve a worklet through local virtual-host mapping.
                    if (this.closed)
                        return;
                    const node = this.capture = this.ctx.createScriptProcessor(1024, 1, 1);
                    const frame = new Int16Array(640);
                    let phase = 0, pos = 0;
                    node.onaudioprocess = e => {
                        for (const x of e.inputBuffer.getChannelData(0)) {
                            if (++phase !== 3)
                                continue;
                            phase = 0;
                            frame[pos++] = Math.round(Math.max(-1, Math.min(1, x)) * 32767);
                            if (pos === 640) {
                                transmit(frame.buffer);
                                pos = 0;
                            }
                        }
                    };
                }
                this.input.connect(filter).connect(this.capture).connect(this.ctx.destination);
            })();
        await this.captureReady;
    }
    playPCM(id, encoded) {
        const link = this.links.get(id);
        if (!link || link.pc || !link.gain || this.closed || localMute(id) || encoded.length !== 1708)
            return;
        const bytes = Uint8Array.from(atob(encoded), c => c.charCodeAt(0));
        if (bytes.length !== 1280)
            return;
        const samples = new Int16Array(bytes.buffer);
        const buffer = this.ctx.createBuffer(1, 640, 16000);
        const channel = buffer.getChannelData(0);
        for (let i = 0; i < 640; i++)
            channel[i] = samples[i] / 32768;
        const now = this.ctx.currentTime;
        if ((link.next || 0) > now + .24)
            return;
        const at = link.next && link.next >= now ? link.next : now + .075;
        const src = this.ctx.createBufferSource();
        src.buffer = buffer;
        src.connect(link.gain);
        src.start(at);
        link.next = at + .04;
    }
    async startMic() {
        if (!this.pending || this.closed)
            return;
        const request = this.request;
        try {
            if (social?.mesh)
                await this.captureMesh();
            if (this.closed || request !== this.request)
                return;
            let id = this.resolvedMic || prefState.microphone;
            this.resolvedMic = '';
            if (id.startsWith('sdl:audioinput:')) {
                let exact = matchMicrophone(id, await navigator.mediaDevices.enumerateDevices());
                if (!exact) {
                    // Only after explicit mic activation in a live room. Never connect this track to the voice graph.
                    if (this.closed || request !== this.request)
                        return;
                    const permission = await navigator.mediaDevices.getUserMedia({ video: false, audio: true });
                    try {
                        for (const t of permission.getTracks())
                            t.enabled = false;
                        exact = matchMicrophone(id, await navigator.mediaDevices.enumerateDevices());
                    }
                    finally {
                        permission.getTracks().forEach(t => t.stop());
                    }
                    if (this.closed || request !== this.request)
                        return;
                    if (!exact)
                        throw Error('Selected microphone missing');
                    this.resolvedMic = exact;
                    voiceSend('micAccess');
                    return;
                }
                id = exact;
            }
            if (this.closed || request !== this.request)
                return;
            const stream = await navigator.mediaDevices.getUserMedia({ video: false, audio: {
                    ...(id ? { deviceId: { exact: id } } : {}), echoCancellation: true, noiseSuppression: prefState.noise, autoGainControl: false
                } });
            if (this.closed || request !== this.request) {
                stream.getTracks().forEach(t => t.stop());
                return;
            }
            this.mic = stream;
            this.source = this.ctx.createMediaStreamSource(stream);
            const high = this.ctx.createBiquadFilter();
            high.type = 'highpass';
            high.frequency.value = 80;
            const limiter = this.ctx.createDynamicsCompressor();
            limiter.threshold.value = -12;
            limiter.knee.value = 10;
            limiter.ratio.value = 4;
            limiter.attack.value = .005;
            limiter.release.value = .18;
            this.source.connect(high).connect(limiter).connect(this.input);
            stream.getAudioTracks()[0].onended = () => { if (this.mic === stream) {
                this.stopMic();
                notice('Микрофон отключён');
                if (section === 3 || panel && section === 0)
                    draw();
            } };
            this.pending = false;
            voiceSend('voiceMute', 'on');
            await enumerateVoice();
        }
        catch (error) {
            console.warn('Audio input:', String(error));
            if (request !== this.request)
                return;
            this.stopMic();
            notice('Микрофон недоступен. Проверьте устройство и разрешения Windows. Вы можете слушать.');
        }
        if (!this.closed && section === 3)
            draw();
    }
    stopMic() {
        this.resolvedMic = '';
        this.pending = false;
        this.request++;
        this.until = 0;
        this.source?.disconnect();
        this.source = undefined;
        if (this.mic) {
            this.mic.getTracks().forEach(t => t.stop());
            this.mic = undefined;
            if (!this.closed)
                voiceSend('voiceMute', 'off');
        }
    }
    remove(link) {
        this.links.delete(link.member.id);
        clearTimeout(link.timeout);
        if (link.pc) {
            link.pc.ontrack = null;
            link.pc.onconnectionstatechange = null;
            link.pc.close();
        }
        link.source?.disconnect();
        link.gain?.disconnect();
        if (link.player) {
            link.player.pause();
            link.player.srcObject = null;
        }
    }
    close() {
        this.closed = true;
        this.stopOutput();
        if (this.capture && 'port' in this.capture)
            this.capture.port.close();
        this.capture?.disconnect();
        clearInterval(this.timer);
        this.stopMic();
        for (const link of this.links.values())
            this.remove(link);
        this.outgoing.stream.getTracks().forEach(t => t.stop());
        void this.ctx.close();
    }
    sync(room) {
        for (const link of this.links.values())
            if (!room.members.some(m => m.token === link.member.token))
                this.remove(link);
        for (const m of room.members) {
            if (m.id === this.self.id)
                continue;
            const old = this.links.get(m.id);
            if (old) {
                old.member = m;
                continue;
            }
            if (social?.mesh) {
                const gain = this.ctx.createGain();
                gain.connect(this.mix);
                this.links.set(m.id, { member: m, gain, meter: analyse(gain), failed: false, until: 0, timeout: 0 });
                this.applyLevels();
                continue;
            }
            const pc = new RTCPeerConnection({ iceServers: [], bundlePolicy: 'max-bundle' });
            const link = { pc, member: m, failed: false, until: 0, timeout: 0 };
            this.links.set(m.id, link);
            link.timeout = window.setTimeout(() => { if (pc.connectionState !== 'connected') {
                link.failed = true;
                this.paint();
            } }, 20000);
            pc.addTrack(this.outgoing.stream.getAudioTracks()[0], this.outgoing.stream);
            pc.ontrack = event => {
                if (event.track.kind !== 'audio' || this.closed || this.links.get(m.id) !== link)
                    return;
                const stream = new MediaStream([event.track]);
                // Keep Chromium's remote audio renderer active. Only Web Audio sends audio to the speakers.
                const player = link.player = new Audio();
                player.muted = true;
                player.srcObject = stream;
                void player.play().catch(() => { });
                link.source = this.ctx.createMediaStreamSource(stream);
                link.meter = analyse(link.source);
                link.gain = this.ctx.createGain();
                this.applyLevels();
                link.source.connect(link.gain).connect(this.mix);
            };
            pc.onconnectionstatechange = () => {
                if (pc.connectionState === 'connected') {
                    clearTimeout(link.timeout);
                    link.failed = false;
                }
                this.paint();
            };
            if (this.self.id < m.id)
                void this.negotiate(link);
        }
    }
    async accept(signal) {
        const link = this.links.get(signal.from);
        if (!link || link.member.token !== signal.token || this.self.token !== signal.toToken)
            return;
        if ((signal.type === 'offer') !== (signal.from < this.self.id))
            return;
        if (!signal.sdp.includes('\nm=audio ') || signal.sdp.split('\nm=').length !== 2)
            return;
        await this.negotiate(link, signal);
    }
    async negotiate(link, remote) {
        const pc = link.pc;
        if (!pc)
            return;
        try {
            if (remote) {
                await pc.setRemoteDescription({ type: remote.type, sdp: remote.sdp });
                if (remote.type === 'answer')
                    return;
            }
            await pc.setLocalDescription(remote ? await pc.createAnswer() : await pc.createOffer());
            if (pc.iceGatheringState !== 'complete')
                await new Promise(resolve => {
                    const end = () => { clearTimeout(timer); pc.onicegatheringstatechange = null; resolve(); };
                    const timer = window.setTimeout(end, 4500);
                    pc.onicegatheringstatechange = () => { if (pc.iceGatheringState === 'complete')
                        end(); };
                });
            if (this.closed || this.links.get(link.member.id) !== link)
                return;
            const sdp = pc.localDescription.sdp;
            if (!sdp.includes('a=candidate:') || sdp.length > 16384)
                throw Error();
            voiceSend(remote ? 'voiceAnswer' : 'voiceOffer', sdp, link.member.id, link.member.token);
        }
        catch {
            link.failed = true;
            this.paint();
        }
    }
    paint() {
        if (this.closed)
            return;
        const now = performance.now();
        this.until = this.mic ? speaking(this.meter, this.until) : 0;
        const paintMember = (id, label, talk, muted) => {
            const row = $('.mate[data-member="' + id + '"]');
            const icon = $('.party [data-member="' + id + '"]');
            icon?.classList.toggle('speaking', talk);
            if (!row || row.dataset.status === label)
                return;
            row.dataset.status = label;
            row.classList.toggle('actual', talk);
            row.classList.toggle('silent', muted);
            row.querySelector('.voiceStatus').innerHTML = (talk ? ic('wave', 27, '#c997ff') : '') + label;
            row.querySelector('.micState').innerHTML = ic(muted ? 'mute' : 'mic', 27);
        };
        paintMember(this.self.id, this.pending ? 'Подключение…' : !this.mic ? 'Микрофон выкл.' : this.until > now ? 'Говорит' : 'Микрофон вкл.', this.until > now, !this.mic);
        for (const link of this.links.values()) {
            const state = link.pc?.connectionState, m = link.member;
            if (localMute(m.id)) {
                link.until = 0;
                paintMember(m.id, 'Звук отключён', false, m.muted);
                continue;
            }
            const ready = !link.pc || state === 'connected' && !!link.source;
            link.until = ready && !m.muted ? speaking(link.meter, link.until) : 0;
            const failed = link.failed || state === 'failed' || state === 'disconnected';
            const label = failed ? 'Нет связи' : !ready ? 'Подключение…' : m.muted ? 'Микрофон выкл.' : link.until > now ? 'Говорит' : 'Слушает';
            paintMember(m.id, label, link.until > now, m.muted);
        }
    }
}
window.addEventListener('pagehide', () => call?.close());
