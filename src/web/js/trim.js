import { $, $$, esc, I, pad, thumbUrl } from './core.js';

const MIN = 1;

export function fmtCut(sec) {
  const tenths = Math.round(Math.max(0, sec) * 10);
  const h = Math.floor(tenths / 36000), m = Math.floor((tenths % 36000) / 600), s = Math.floor((tenths % 600) / 10), d = tenths % 10;
  return (h ? h + ':' + pad(m) : m) + ':' + pad(s) + (d ? '.' + d : '');
}
function parseCut(t) {
  t = String(t || '').trim().replace(',', '.');
  if (!/^\d{1,3}(:\d{1,2}){0,2}(\.\d+)?$/.test(t)) return NaN;
  return t.split(':').reduce((a, p) => a * 60 + parseFloat(p), 0);
}
const clamp = (v, a, b) => Math.min(b, Math.max(a, v));

function tickStep(dur, width) {
  const steps = [1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200];
  const max = Math.max(2, Math.floor(width / 90));
  return steps.find(s => dur / s <= max) || 7200;
}

export class TrimEditor {
  constructor(el, opts) {
    this.el = el;
    this.o = opts;
    this.kind = opts.plan ? opts.plan.kind : null;
    this.dur = opts.duration;
    this.sel = opts.sel;
    this.cur = this.sel.start;
    this.offset = 0;
    this.loaded = false;
    this.wantPlay = false;
    this.stopAt = null;
    this.raf = 0;
    this.peaks = null;
    this.render();
    this.loadPeaks();
    if (this.o.plan) this.load(this.cur, !!opts.autoplay);
  }

  get video() { return !!(this.o.plan && this.o.plan.video && this.o.mode === 'video'); }

  render() {
    const o = this.o, hasPlan = !!o.plan;
    const src = o.thumb ? esc(thumbUrl(o.thumb)) : '';
    const cover = src ? `<img src="${src}" alt="" onload="this.parentElement.style.setProperty('--ar', this.naturalWidth / this.naturalHeight)" onerror="this.remove()">` : '';
    this.el.innerHTML = `<div class="trim">
      <div class="trim-stage ${this.video ? 'is-video' : 'is-audio'}" data-stage ${this.video && o.ar ? `style="--ar:${o.ar}"` : ''}>
        ${this.video ? `<video data-media playsinline preload="auto" ${this.kind === 'dual' ? 'muted' : ''}></video>${this.kind === 'dual' ? '<audio data-aux preload="auto"></audio>' : ''}`
          : `${src ? `<div class="trim-bg" style="background-image:url('${src}')"></div>` : ''}<div class="trim-cover">${cover || `<div class="ph">${I.music}</div>`}</div><audio data-media preload="auto"></audio>`}
        ${hasPlan ? `<button class="trim-big" data-tp="play" title="Oynat">${I.play}</button>` : ''}
        <div class="trim-msg" data-msg ${hasPlan ? 'hidden' : ''}>${hasPlan ? '' : `${I.info}<span>Bu kaynak için uygulama içi önizleme yok. Bölümü zaman çizelgesinden yine de seçebilirsin.</span>`}</div>
      </div>
      <div class="trim-bar">
        <button class="icon-btn bordered" data-tp="play" title="Oynat / duraklat (Boşluk)" ${hasPlan ? '' : 'disabled'}>${I.play}</button>
        <button class="icon-btn bordered" data-tp="mute" title="Sesi kapat / aç" ${hasPlan ? '' : 'disabled'}>${I.volume}</button>
        <span class="trim-clock"><b data-cur>${fmtCut(this.cur)}</b> / ${fmtCut(this.dur)}</span>
        <span class="grow"></span>
        <button class="btn sm" data-tp="setStart" title="Başlangıcı oynatma konumuna al ( I )" ${hasPlan ? '' : 'disabled'}>${I.markIn}Başlangıç burası</button>
        <button class="btn sm" data-tp="setEnd" title="Bitişi oynatma konumuna al ( O )" ${hasPlan ? '' : 'disabled'}>${I.markOut}Bitiş burası</button>
        <button class="btn sm primary" data-tp="playSel" ${hasPlan ? '' : 'disabled'}>${I.play}Seçimi oynat</button>
      </div>
      <div class="trim-track" data-track>
        <div class="trim-ticks" data-ticks></div>
        <div class="trim-lane" data-lane>
          <canvas class="trim-wave" data-wave></canvas>
          <span class="trim-wave-msg" data-wavemsg>${o.key ? '<span class="spinner"></span>Ses dalgası hazırlanıyor…' : ''}</span>
          <div class="trim-out" data-out="l"></div><div class="trim-out r" data-out="r"></div>
          <div class="trim-sel" data-sel title="Seçimi kaydırmak için sürükle"></div>
          <div class="trim-h start" data-h="start" tabindex="0" role="slider" aria-label="Başlangıç"><i></i><span data-hl="start"></span></div>
          <div class="trim-h end" data-h="end" tabindex="0" role="slider" aria-label="Bitiş"><i></i><span data-hl="end"></span></div>
          <div class="trim-head" data-head></div>
        </div>
      </div>
      <div class="trim-foot">
        <label>Başlangıç <input class="input sm" data-tin="start" spellcheck="false"></label>
        <label>Bitiş <input class="input sm" data-tin="end" spellcheck="false"></label>
        <span>Seçilen süre <b data-len></b></span>
        <span class="grow"></span>
        <button class="btn sm ghost" data-tp="reset">${I.refresh}Tümünü seç</button>
      </div>
    </div>`;
    const q = s => $(s, this.el);
    this.media = q('[data-media]');
    this.aux = q('[data-aux]');
    this.stage = q('[data-stage]');
    this.lane = q('[data-lane]');
    this.ui = {
      head: q('[data-head]'), cur: q('[data-cur]'), msg: q('[data-msg]'), wave: q('[data-wave]'), ticks: q('[data-ticks]'),
      hs: q('[data-h="start"]'), he: q('[data-h="end"]'), sel: q('[data-sel]'), outL: q('[data-out="l"]'), outR: q('[data-out="r"]'),
      hls: q('[data-hl="start"]'), hle: q('[data-hl="end"]'), len: q('[data-len]'), tin: { start: q('[data-tin="start"]'), end: q('[data-tin="end"]') },
    };
    this.bind();
    this.drawTicks();
    this.update();
  }

  async loadPeaks() {
    const msg = $('[data-wavemsg]', this.el);
    if (!this.o.key) return;
    for (let i = 0; i < 1200; i++) {
      let j;
      try { j = await (await fetch(`/preview/${this.o.key}/peaks`)).json(); } catch (e) { break; }
      if (!this.el.isConnected) return;
      if (j.peaks.length && (!this.peaks || j.peaks.length !== this.peaks.length || j.done)) {
        this.peaks = j.peaks;
        this.total = j.total;
        this.peaksDone = j.done;
        if (msg.innerHTML) msg.innerHTML = '';
        this.lane.classList.add('has-wave');
        this.drawWave();
      }
      if (j.done) break;
      await new Promise(r => setTimeout(r, 200));
    }
    if (this.el.isConnected && !this.peaks) { msg.innerHTML = 'Ses dalgası alınamadı'; this.lane.classList.remove('has-wave'); }
  }

  drawWave() {
    const c = this.ui.wave;
    if (!this.peaks || !this.el.isConnected) return;
    const dpr = window.devicePixelRatio || 1;
    const w = this.lane.clientWidth, h = this.lane.clientHeight;
    if (!w || !h) return;
    c.width = Math.round(w * dpr);
    c.height = Math.round(h * dpr);
    const g = c.getContext('2d');
    g.clearRect(0, 0, c.width, c.height);
    const bar = Math.max(1, Math.round(2 * dpr)), gap = Math.max(1, Math.round(dpr)), step = bar + gap;
    const have = this.peaks.length, n = Math.max(have, this.total || 0), mid = c.height / 2, room = c.height / 2 - 4 * dpr;
    g.fillStyle = 'rgba(179, 209, 255, 0.62)';
    for (let x = 0; x < c.width; x += step) {
      const a = Math.floor(x / c.width * n), b = Math.max(a + 1, Math.floor((x + step) / c.width * n));
      if (a >= have && !this.peaksDone) break;
      let v = 0;
      for (let i = a; i < b && i < have; i++) if (this.peaks[i] > v) v = this.peaks[i];
      const hh = Math.max(1 * dpr, v / 255 * room);
      g.fillRect(x, mid - hh, bar, hh * 2);
    }
  }

  src(part) {
    const base = `/preview/${this.o.key}/${this.o.mode}`;
    return this.kind === 'dual' ? base + '/' + part : base;
  }

  load(t, play) {
    if (!this.o.plan) return;
    t = clamp(t, 0, Math.max(0, this.dur - 0.2));
    this.loaded = true;
    this.offset = this.kind === 'ffmpeg' ? t : 0;
    this.pendingSeek = this.kind !== 'ffmpeg' && t > 0.05 ? t : null;
    this.wantPlay = play;
    this.busy(true);
    if (this.kind === 'ffmpeg') this.live(t);
    else {
      this.media.src = this.src('v');
      if (this.aux) this.aux.src = this.src('a');
    }
    if (play) { this.setPlaying(true); this.playElements(); }
  }

  live(t) {
    this.endLive();
    const ms = new MediaSource(), run = this.run = { stop: false, id: Math.random().toString(36).slice(2) };
    const base = `/preview/${this.o.key}/${this.o.mode}/live?id=${run.id}&t=${t.toFixed(2)}&n=`;
    const wait = ms => new Promise(r => setTimeout(r, ms));
    this.media.src = URL.createObjectURL(ms);
    ms.addEventListener('sourceopen', async () => {
      URL.revokeObjectURL(this.media.src);
      let sb;
      try { sb = ms.addSourceBuffer(this.o.plan.mime); } catch (e) { this.fail(); return; }
      for (let n = 0; !run.stop; n++) {
        while (!run.stop && this.media.buffered.length && this.bufferedEnd() - this.media.currentTime > 30) await wait(400);
        if (run.stop) return;
        let r, buf;
        try { r = await fetch(base + n); buf = r.ok ? await r.arrayBuffer() : null; } catch (e) { r = null; }
        if (run.stop) return;
        if (r && r.status === 204) { if (ms.readyState === 'open') ms.endOfStream(); return; }
        if (r && r.status === 410) { this.load(this.time(), this.wantPlay); return; }
        if (!buf) { this.fail(); return; }
        if (!buf.byteLength) continue;
        try {
          sb.appendBuffer(buf);
          await new Promise((res, rej) => { sb.addEventListener('updateend', res, { once: true }); sb.addEventListener('error', rej, { once: true }); });
        } catch (e) { if (!run.stop) this.fail(); return; }
      }
    }, { once: true });
  }

  endLive() {
    if (!this.run) return;
    this.run.stop = true;
    fetch(`/preview/${this.o.key}/${this.o.mode}/live?id=${this.run.id}&stop=1`).catch(() => { });
    this.run = null;
  }

  playElements() {
    this.media.play().catch(() => { });
    if (this.aux) { this.aux.play().catch(() => { }); }
  }

  time() { return this.loaded && this.pendingSeek == null ? this.offset + (this.media.currentTime || 0) : this.cur; }

  bufferedEnd() {
    const b = this.media.buffered;
    return b && b.length ? b.end(b.length - 1) : 0;
  }

  seek(t, { soft = false } = {}) {
    t = clamp(t, 0, this.dur);
    this.cur = t;
    this.drawHead();
    if (!this.o.plan) return;
    if (!this.loaded) { if (!soft) this.load(t, false); return; }
    if (this.kind !== 'ffmpeg') {
      if (this.media.readyState >= 1) this.media.currentTime = t; else this.pendingSeek = t;
      if (this.aux && this.aux.readyState >= 1) this.aux.currentTime = t;
      return;
    }
    const local = t - this.offset;
    if (local >= 0 && local <= this.bufferedEnd() + 0.25) this.media.currentTime = local;
    else if (!soft) this.load(t, this.wantPlay);
  }

  play() {
    if (!this.o.plan) return;
    if (!this.loaded) { this.load(this.cur, true); return; }
    if (this.time() >= this.dur - 0.15) this.seek(this.sel.start);
    this.wantPlay = true;
    this.setPlaying(true);
    this.playElements();
  }
  pause() {
    this.wantPlay = false;
    this.stopAt = null;
    this.media.pause();
    if (this.aux) this.aux.pause();
    this.setPlaying(false);
  }
  toggle() { if (this.wantPlay) this.pause(); else this.play(); }
  playSelection() { this.stopAt = this.sel.end; this.seek(this.sel.start); this.play(); }

  busy(on) {
    const m = this.ui.msg;
    if (m.dataset.err) return;
    m.hidden = !on;
    if (on) m.innerHTML = `<span class="spinner"></span><span>${this.kind === 'ffmpeg' ? 'Önizleme hazırlanıyor…' : 'Yükleniyor…'}</span>`;
  }

  fail() {
    const m = this.ui.msg;
    m.hidden = false;
    m.dataset.err = '1';
    m.innerHTML = `${I.alert}<span>Önizleme yüklenemedi. Bölümü zaman çizelgesinden yine de seçebilirsin.</span><button class="btn sm" data-tp="retry">${I.refresh}Tekrar dene</button>`;
    this.endLive();
    this.pause();
  }

  sync() {
    const v = this.media, a = this.aux;
    if (!a || !this.wantPlay || v.paused || a.paused || a.readyState < 2) return;
    if (Math.abs(a.currentTime - v.currentTime) > 0.3) a.currentTime = v.currentTime;
  }

  tick() {
    cancelAnimationFrame(this.raf);
    const step = () => {
      if (!this.el.isConnected) return;
      if (this.loaded && this.pendingSeek == null && !this.dragging) {
        this.cur = this.time();
        if (this.stopAt != null && this.cur >= this.stopAt) { this.pause(); this.cur = this.stopAt; }
        this.drawHead();
      }
      if (this.wantPlay) this.raf = requestAnimationFrame(step);
    };
    this.raf = requestAnimationFrame(step);
  }

  pct(t) { return (this.dur > 0 ? t / this.dur * 100 : 0) + '%'; }

  drawTicks() {
    const box = this.ui.ticks;
    const width = this.lane.clientWidth || 800;
    const step = tickStep(this.dur, width);
    let html = '';
    for (let t = 0; t <= this.dur + 0.001; t += step) html += `<span style="left:${this.pct(t)}">${fmtCut(t)}</span>`;
    box.innerHTML = html;
  }

  drawHead() {
    const u = this.ui, left = this.pct(this.cur), text = fmtCut(this.cur);
    if (u.headLeft !== left) { u.head.style.left = left; u.headLeft = left; }
    if (u.curText !== text) { u.cur.textContent = text; u.curText = text; }
  }

  update(fromInput) {
    const { start, end } = this.sel, u = this.ui, fs = fmtCut(start), fe = fmtCut(end);
    u.hs.style.left = this.pct(start);
    u.he.style.left = this.pct(end);
    u.sel.style.left = this.pct(start);
    u.sel.style.width = this.pct(end - start);
    u.outL.style.width = this.pct(start);
    u.outR.style.width = this.pct(this.dur - end);
    u.hls.textContent = fs;
    u.hle.textContent = fe;
    u.hs.setAttribute('aria-valuetext', fs);
    u.he.setAttribute('aria-valuetext', fe);
    u.len.textContent = fmtCut(end - start);
    for (const k of ['start', 'end']) {
      const i = u.tin[k];
      if (fromInput !== k) { i.value = fmtCut(this.sel[k]); i.classList.remove('invalid'); }
    }
    this.drawHead();
    if (this.o.onChange) this.o.onChange(this.sel);
  }

  setRange(start, end, moved) {
    start = clamp(start, 0, this.dur - MIN);
    end = clamp(end, start + MIN, this.dur);
    if (moved === 'end' && end - start < MIN) start = Math.max(0, end - MIN);
    this.sel.start = Math.round(start * 10) / 10;
    this.sel.end = Math.round(end * 10) / 10;
    this.update();
  }

  setPlaying(on) {
    this.stage.classList.toggle('playing', on);
    $$('[data-tp="play"]', this.el).forEach(b => { b.innerHTML = on ? I.pause : I.play; b.title = on ? 'Duraklat' : 'Oynat'; });
    if (on) this.tick();
  }

  timeAt(clientX) {
    const r = this.lane.getBoundingClientRect();
    return clamp((clientX - r.left) / r.width, 0, 1) * this.dur;
  }

  bind() {
    const m = this.media, a = this.aux;
    if (m) {
      m.volume = 0.85;
      m.addEventListener('loadedmetadata', () => {
        if (this.pendingSeek != null) { m.currentTime = this.pendingSeek; if (a && a.readyState >= 1) a.currentTime = this.pendingSeek; this.pendingSeek = null; }
        if (this.video && m.videoWidth && m.videoHeight) this.stage.style.setProperty('--ar', m.videoWidth / m.videoHeight);
      });
      m.addEventListener('playing', () => {
        this.busy(false);
        if (a && this.wantPlay) {
          if (Math.abs(a.currentTime - m.currentTime) > 0.3) a.currentTime = m.currentTime;
          if (a.paused) a.play().catch(() => { });
        }
      });
      m.addEventListener('waiting', () => { this.busy(true); if (a) a.pause(); });
      m.addEventListener('canplay', () => this.busy(false));
      m.addEventListener('seeked', () => { this.busy(false); if (!this.dragging) { this.cur = this.time(); this.drawHead(); } });
      m.addEventListener('timeupdate', () => {
        this.sync();
        if (this.dragging || this.pendingSeek != null) return;
        this.cur = this.time();
        if (this.stopAt != null && this.cur >= this.stopAt) { this.pause(); this.cur = this.stopAt; }
        this.drawHead();
      });
      m.addEventListener('error', () => { if (m.getAttribute('src')) this.fail(); });
      m.addEventListener('ended', () => {
        const t = this.time();
        if (this.kind === 'ffmpeg' && t < this.dur - 1.5 && this.wantPlay) this.load(t, true);
        else this.pause();
      });
      if (this.video) m.addEventListener('click', () => this.toggle());
      const sound = a || m;
      sound.addEventListener('volumechange', () => { const b = $('[data-tp="mute"]', this.el); if (b) b.innerHTML = sound.muted ? I.mute : I.volume; });
    }
    if (a) {
      a.volume = 0.85;
      a.addEventListener('loadedmetadata', () => { a.currentTime = this.time(); });
      a.addEventListener('waiting', () => { if (this.wantPlay) { this.heldByAudio = true; m.pause(); this.busy(true); } });
      a.addEventListener('playing', () => { if (this.heldByAudio && this.wantPlay) { this.heldByAudio = false; m.play().catch(() => { }); } });
      a.addEventListener('canplay', () => { if (this.heldByAudio && this.wantPlay) { this.heldByAudio = false; this.busy(false); this.playElements(); } });
      a.addEventListener('error', () => { if (a.getAttribute('src')) this.fail(); });
      this.syncTimer = setInterval(() => this.sync(), 500);
    }

    this.el.addEventListener('click', e => {
      const b = e.target.closest('[data-tp]');
      if (!b || b.disabled) return;
      const act = b.dataset.tp;
      if (act === 'play') this.toggle();
      if (act === 'mute') { const s = a || m; s.muted = !s.muted; }
      if (act === 'playSel') this.playSelection();
      if (act === 'setStart') this.setRange(Math.min(this.time(), this.sel.end - MIN), this.sel.end, 'start');
      if (act === 'setEnd') this.setRange(this.sel.start, Math.max(this.time(), this.sel.start + MIN), 'end');
      if (act === 'reset') this.setRange(0, this.dur);
      if (act === 'retry') { delete this.ui.msg.dataset.err; this.load(this.cur, true); }
    });

    this.el.addEventListener('input', e => {
      const i = e.target.closest('[data-tin]');
      if (!i) return;
      const v = parseCut(i.value);
      const k = i.dataset.tin;
      const ok = !isNaN(v) && (k === 'start' ? v >= 0 && v <= this.sel.end - MIN : v >= this.sel.start + MIN && v <= this.dur + 0.05);
      i.classList.toggle('invalid', !ok);
      if (!ok) return;
      this.sel[k] = Math.min(v, this.dur);
      this.update(k);
    });
    this.el.addEventListener('change', e => { if (e.target.closest('[data-tin]')) this.update(); });

    const track = $('[data-track]', this.el);
    track.addEventListener('pointerdown', e => {
      if (e.button !== 0) return;
      const h = e.target.closest('[data-h]');
      const onSel = e.target.closest('[data-sel]');
      const t0 = this.timeAt(e.clientX);
      const what = h ? h.dataset.h : onSel ? 'move' : 'seek';
      const s0 = this.sel.start, e0 = this.sel.end;
      this.dragging = what;
      track.setPointerCapture(e.pointerId);
      track.classList.add('dragging', 'drag-' + what);
      let last = 0;
      const preview = (t, force) => {
        const now = performance.now();
        if (force || now - last > 90) { last = now; this.seek(t, { soft: !force }); }
        else { this.cur = t; this.drawHead(); }
      };
      const move = ev => {
        const t = this.timeAt(ev.clientX);
        if (what === 'start') { this.setRange(t, this.sel.end, 'start'); preview(this.sel.start); }
        else if (what === 'end') { this.setRange(this.sel.start, t, 'end'); preview(this.sel.end); }
        else if (what === 'move') {
          const d = clamp(t - t0, -s0, this.dur - e0);
          this.setRange(s0 + d, e0 + d, 'move');
          preview(this.sel.start);
        } else preview(t);
      };
      const up = ev => {
        track.removeEventListener('pointermove', move);
        track.removeEventListener('pointerup', up);
        track.removeEventListener('pointercancel', up);
        track.classList.remove('dragging', 'drag-' + what);
        this.dragging = null;
        const t = what === 'start' || what === 'move' ? this.sel.start : what === 'end' ? this.sel.end : this.timeAt(ev.clientX);
        preview(t, true);
      };
      track.addEventListener('pointermove', move);
      track.addEventListener('pointerup', up);
      track.addEventListener('pointercancel', up);
      if (what === 'seek') move(e);
      e.preventDefault();
    });

    this.onKey = e => {
      if (!this.el.isConnected) return;
      const inField = e.target.closest && e.target.closest('input, textarea, select');
      const h = e.target.closest && e.target.closest('[data-h]');
      if (h && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) {
        e.preventDefault();
        const d = (e.key === 'ArrowLeft' ? -1 : 1) * (e.shiftKey ? 10 : e.altKey ? 0.1 : 1);
        if (h.dataset.h === 'start') { this.setRange(this.sel.start + d, this.sel.end, 'start'); this.seek(this.sel.start); }
        else { this.setRange(this.sel.start, this.sel.end + d, 'end'); this.seek(this.sel.end); }
        return;
      }
      if (inField || !this.el.contains(document.activeElement) && document.activeElement !== document.body) return;
      if (!this.o.plan) return;
      if (e.key === ' ') { e.preventDefault(); this.toggle(); }
      else if (e.key === 'i' || e.key === 'I') this.setRange(Math.min(this.time(), this.sel.end - MIN), this.sel.end, 'start');
      else if (e.key === 'o' || e.key === 'O') this.setRange(this.sel.start, Math.max(this.time(), this.sel.start + MIN), 'end');
    };
    document.addEventListener('keydown', this.onKey);
    this.onResize = () => { this.drawTicks(); this.drawWave(); };
    window.addEventListener('resize', this.onResize);
  }

  destroy() {
    this.endLive();
    cancelAnimationFrame(this.raf);
    clearInterval(this.syncTimer);
    document.removeEventListener('keydown', this.onKey);
    window.removeEventListener('resize', this.onResize);
    for (const m of [this.media, this.aux]) {
      if (!m) continue;
      try { m.pause(); m.removeAttribute('src'); m.load(); } catch (e) { }
    }
    this.el.innerHTML = '';
  }
}
