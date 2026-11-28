import {
  $, esc, I, api, store, subscribe, frame, cardHead, empty, thumb, thumbUrl, thumbShape, engineCard, engineReady, clipBanner,
  linkBox, parseInput, readClipboard, toast, openUrl, fmtBytes, fmtDur, fmtNum, fmtDay, shortPath, norm, siteName, brandIcon,
} from './core.js';
import { openSettings } from './settings.js';
import { TrimEditor, fmtCut } from './trim.js';

const STD = [4320, 2160, 1440, 1080, 720, 480, 360, 240, 144];
const NICK = { 4320: '8K', 2160: '4K UHD', 1440: '2K QHD', 1080: 'Full HD', 720: 'HD', 480: 'SD', 360: 'Düşük', 240: 'Çok düşük', 144: 'En düşük' };
const PRESETS = [2160, 1440, 1080, 720, 480, 360];
const CONTAINERS = [['mp4', 'MP4'], ['mkv', 'MKV'], ['webm', 'WEBM'], ['original', 'Orijinal']];
const CONTAINER_NOTE = {
  mp4: 'Telefon, TV ve tüm oynatıcılarda açılır.',
  mkv: 'Her kodeği ve birden fazla altyazıyı taşır. Bazı TV ve telefonlar açmayabilir.',
  webm: 'VP9 / AV1 görüntü ve Opus ses. Uyumsuz kaynaklar MKV olarak kaydedilir.',
  original: 'Site hangi biçimde veriyorsa öyle kaydedilir, dönüştürme yapılmaz.',
};
const AUDIO_FORMATS = [
  ['mp3', 'MP3', 'Her cihazda çalışır'],
  ['m4a', 'M4A', 'AAC · Apple uyumlu'],
  ['opus', 'OPUS', 'Küçük dosya, yüksek kalite'],
  ['flac', 'FLAC', 'Kayıpsız kap'],
  ['wav', 'WAV', 'Sıkıştırılmamış'],
  ['original', 'Orijinal', 'Dönüştürmeden'],
];
const AUDIO_Q = [['0', 'En iyi'], ['320', '320 kbps'], ['256', '256 kbps'], ['192', '192 kbps'], ['128', '128 kbps']];

const OPT_DEFAULTS = {
  video: { quality: 'best', container: 'mp4', subs: 'off', subLang: '', autoSubs: false },
  audio: { format: 'mp3', aq: '0' },
};
function loadOpts(mode) {
  let saved = {};
  try { saved = JSON.parse(localStorage.getItem('lr.opts.' + mode) || '{}') || {}; } catch (e) { }
  return Object.assign({}, OPT_DEFAULTS[mode], saved, { cut: false, start: '', end: '' });
}
function saveOpts(s) {
  const { cut, start, end, embedThumbnail, embedMetadata, embedChapters, sponsorBlock, ...keep } = s.opts;
  try { localStorage.setItem('lr.opts.' + s.mode, JSON.stringify(keep)); } catch (e) { }
}
const fresh = mode => ({ mode, input: '', kind: null, info: null, urls: [], loading: false, waiting: false, error: null, req: 0, sel: new Set(), q: '', fmt: null, showFmt: false, trim: null, opts: loadOpts(mode) });
const cutActive = s => !!(s.trim && s.info && s.info.duration && (s.trim.start > 0.05 || s.trim.end < s.info.duration - 0.05));
const S = { video: fresh('video'), audio: fresh('audio') };

function flag(s, k) {
  if (s.opts[k] != null) return s.opts[k];
  const st = store.settings || {};
  return k === 'sponsorBlock' ? !!st.sponsorBlock : st[k] !== false;
}

function codec(c) {
  c = String(c || '').toLowerCase();
  if (!c || c === 'none') return '';
  if (c.startsWith('avc') || c.startsWith('h264')) return 'H.264';
  if (c.startsWith('hev') || c.startsWith('hvc') || c.startsWith('h265')) return 'H.265';
  if (c.startsWith('vp09') || c.startsWith('vp9')) return 'VP9';
  if (c.startsWith('vp8')) return 'VP8';
  if (c.startsWith('av01')) return 'AV1';
  if (c.startsWith('mp4a') || c === 'aac') return 'AAC';
  if (c.startsWith('opus')) return 'Opus';
  if (c.startsWith('vorbis')) return 'Vorbis';
  if (c.startsWith('mp3')) return 'MP3';
  if (c.startsWith('flac')) return 'FLAC';
  if (c.startsWith('ac-3') || c === 'ac3') return 'AC-3';
  if (c.startsWith('ec-3') || c === 'eac3') return 'E-AC-3';
  return c.split('.')[0].toUpperCase();
}
const sizeOf = (f, dur) => f.size > 0 ? f.size : ((f.tbr || ((f.vbr || 0) + (f.abr || 0))) && dur ? (f.tbr || ((f.vbr || 0) + (f.abr || 0))) * 125 * dur : 0);
const snap = r => { for (const s of STD) if (Math.abs(r - s) / s < 0.07) return s; return Math.round(r); };
function bestAudio(info, preferAac) {
  const a = (info.formats || []).filter(f => f.hasA && !f.hasV);
  if (!a.length) return null;
  const score = f => (preferAac && /mp4a|aac/i.test(f.ac) ? 1e6 : 0) + (/default|original/i.test(f.note) ? 1e5 : 0) + (f.abr || f.tbr || 0);
  return a.slice().sort((x, y) => score(y) - score(x))[0];
}
function fmtFps(f) { return f > 30 ? `<i>${Math.round(f)} FPS</i>` : ''; }

function qualities(s) {
  const info = s.info, dur = info.duration || 0;
  const compat = s.opts.container === 'mp4' && !(store.settings && store.settings.compatMode === false);
  const aud = bestAudio(info, compat);
  const audSize = aud ? sizeOf(aud, dur) : 0;
  const groups = new Map();
  const separate = (info.formats || []).some(f => f.hasV && !f.hasA && f.res);
  for (const f of info.formats || []) {
    if (!f.hasV || !f.res || (separate && f.hasA)) continue;
    const r = snap(f.res);
    const sc = (f.fps || 0) * 1000 + (compat && /avc|h264/i.test(f.vc) ? 500 : 0) + (/m3u8|dash/i.test(f.proto) ? 0 : 200) + (f.size > 0 ? 50 : 0) + (f.tbr || 0) / 1000;
    const g = groups.get(r) || { r, max: 0, f: null, sc: -1, fps: 0, hdr: false };
    g.max = Math.max(g.max, f.res);
    g.fps = Math.max(g.fps, f.fps || 0);
    if (f.dr && f.dr !== 'SDR') g.hdr = true;
    if (sc > g.sc) { g.sc = sc; g.f = f; }
    groups.set(r, g);
  }
  const list = [...groups.values()].sort((a, b) => b.r - a.r).map(g => {
    const size = sizeOf(g.f, dur) + (g.f.hasA ? 0 : audSize);
    return { key: String(Math.round(g.max)), r: g.r, label: g.r + 'p', fps: g.fps, hdr: g.hdr, size, sub: (NICK[g.r] || '') + (size ? (NICK[g.r] ? ' · ' : '') + '≈ ' + fmtBytes(size) : '') };
  });
  const top = list[0];
  return [{ key: 'best', label: 'En iyi', fps: 0, hdr: false, size: top ? top.size : 0, sub: top ? `${top.label}${top.fps > 30 ? Math.round(top.fps) : ''}${top.size ? ' · ≈ ' + fmtBytes(top.size) : ''}` : 'Otomatik' }, ...list];
}
const effQuality = (s, qs) => qs.some(q => q.key === s.opts.quality) ? s.opts.quality : 'best';

let root = null, unsub = null, mode = 'video', trimEd = null, plqTimer = 0;
const dropTrim = () => { if (trimEd) { trimEd.destroy(); trimEd = null; } };
const cur = () => S[mode];
const live = s => root && root.isConnected && S[mode] === s;

function renderFrame() {
  frame(root, {
    icon: mode === 'video' ? I.video : I.music,
    title: mode === 'video' ? 'Video Downloader' : 'Audio Downloader',
    sub: mode === 'video'
      ? 'YouTube, Instagram, X ve 1.300’den fazla siteden videoları istediğin çözünürlükte indir.'
      : 'Videoların sesini ve müzikleri istediğin biçim ve kalitede, kapak resmi ve etiketleriyle indir.',
  });
}

function renderNew() {
  const s = cur();
  const body = $('[data-body]', root);
  body.innerHTML = `
    <div data-setupcard></div>
    <div class="panel">
      ${cardHead(I.link, 'Bağlantı', mode === 'video' ? 'Video, oynatma listesi ya da kanal bağlantısını yapıştır' : 'Video, şarkı ya da oynatma listesi bağlantısını yapıştır — veya şarkı adı yazıp ara')}
      <div class="panel-body">
        <form class="url-bar" data-form>
          <label class="url-field">${I.link}<textarea data-url rows="1" spellcheck="false" placeholder="${mode === 'video' ? 'https://www.youtube.com/watch?v=…' : 'https://… ya da sanatçı - şarkı adı'}"></textarea></label>
          <button type="button" class="btn lg" data-paste title="Panodan yapıştır">${I.paste}Yapıştır</button>
          <button type="submit" class="btn primary lg" data-analyze>${I.search}İncele</button>
        </form>
        <div class="url-hint">${I.info}<span>Bağlantı yerine bir ad yazarsan YouTube’da aranır. Birden fazla bağlantıyı alt alta yapıştırarak toplu indirebilirsin.</span></div>
      </div>
      <div data-clipslot></div>
    </div>
    <div class="stack" data-result></div>`;
  const ta = $('[data-url]', body);
  ta.value = s.input;
  const grow = linkBox(ta, () => submit());
  const submit = () => { s.input = ta.value.trim(); if (!s.input) { ta.focus(); return; } analyze(s); };
  $('[data-form]', body).addEventListener('submit', e => { e.preventDefault(); submit(); });
  ta.addEventListener('input', () => { s.input = ta.value; });
  $('[data-paste]', body).addEventListener('click', async () => {
    const t = await readClipboard();
    if (!t) { toast('Panoda metin yok', 'err'); return; }
    ta.value = t; grow(); submit();
  });
  const result = $('[data-result]', body);
  result.addEventListener('click', onResultClick);
  result.addEventListener('input', onResultInput);
  result.addEventListener('change', onResultChange);
  updateTop();
  renderResult();
  if (!s.input) ta.focus();
}

function updateTop() {
  if (!root) return;
  const sc = $('[data-setupcard]', root), card = engineCard();
  if (sc && sc.dataset.h !== card) { sc.innerHTML = card; sc.dataset.h = card; }
  const cs = $('[data-clipslot]', root), ta = $('[data-url]', root);
  if (cs && ta) { const clip = clipBanner(ta.value.trim()); if (cs.dataset.h !== clip) { cs.innerHTML = clip; cs.dataset.h = clip; } }
  const b = $('[data-analyze]', root);
  if (b) b.disabled = !engineReady() && !cur().loading;
}

async function analyze(s, playlist = false) {
  const { urls, query } = parseInput(s.input);
  Object.assign(s, { error: null, info: null, fmt: null, showFmt: false, sel: new Set(), q: '', kind: null, waiting: false, trim: null });
  if (urls.length > 1) { s.kind = 'bulk'; s.urls = urls; s.loading = false; if (live(s)) renderResult(); return; }
  if (!urls.length && !query) return;
  if (!engineReady()) { s.waiting = true; s.pendingPlaylist = playlist; if (live(s)) renderResult(); return; }
  s.loading = true;
  const req = ++s.req;
  if (live(s)) { renderResult(); updateTop(); }
  try {
    const info = await api('/analyze', 'POST', urls.length ? { url: urls[0], playlist } : { query });
    if (req !== s.req) return;
    s.info = info;
    s.kind = info.type;
    if (info.type === 'video' && info.duration > 1 && !info.live) s.trim = { open: false, start: 0, end: info.duration };
    if (info.type === 'playlist' && !info.search) s.sel = new Set(info.entries.filter(e => e.kind === 'media').map(e => e.index));
  } catch (e) {
    if (req !== s.req) return;
    s.error = { msg: e.message, hint: e.hint };
  }
  s.loading = false;
  if (live(s)) { renderResult(); updateTop(); }
}

function renderResult() {
  const s = cur();
  const r = root && $('[data-result]', root);
  if (!r) return;
  dropTrim();
  if (s.waiting) {
    r.innerHTML = `<div class="panel"><div class="loading-line"><span class="spinner"></span>İndirme motoru hazırlanıyor… <span class="muted">Hazır olunca bağlantı otomatik incelenecek.</span></div></div>`;
    return;
  }
  if (s.loading) {
    r.innerHTML = `<div class="panel"><div class="loading-line"><span class="spinner"></span>Bağlantı inceleniyor… <span class="muted">Site ve içerik türüne göre birkaç saniye sürebilir.</span></div>
      <div class="sk-media"><div class="sk t"></div><div class="lines"><div class="sk l1"></div><div class="sk l2"></div></div></div></div>`;
    return;
  }
  if (s.error) {
    const cookie = /çerez|giriş|doğrulama/i.test(s.error.hint || '');
    r.innerHTML = `<div class="card err-card"><span class="card-icon">${I.alert}</span><div class="body">
      <b>Bağlantı açılamadı</b><p>${esc(s.error.hint || 'İçerik okunamadı. Bağlantıyı kontrol edip tekrar dene.')}</p>
      <code>${esc(s.error.msg)}</code>
      <div class="acts"><button class="btn" data-retry>${I.refresh}Tekrar dene</button>
      ${cookie ? `<button class="btn" data-cookies>${I.shield}Çerez ayarları</button>` : ''}
      <button class="btn ghost" data-update>${I.download}Motoru güncelle</button></div></div></div>`;
    return;
  }
  if (s.kind === 'video') return renderVideo(s, r);
  if (s.kind === 'playlist') return renderPlaylist(s, r);
  if (s.kind === 'bulk') return renderBulk(s, r);
  r.innerHTML = `<div class="card info-card"><span class="card-icon blue">${I.globe}</span><div class="grow"><b>1.300’den fazla site desteklenir</b>
      <div class="plats">${PLATFORMS.map(([name, site]) => `<span>${brandIcon(site)}${esc(name)}</span>`).join('')}<em>ve daha fazlası</em></div>
      <span class="muted">Listede olmayan sayfalardaki gömülü videolar da çoğu zaman indirilebilir.</span></div><a class="btn sm" href="#/sites">Tüm siteler${I.chevR}</a></div>`;
}
const PLATFORMS = [['YouTube', 'Youtube'], ['YouTube Music', 'YoutubeMusic'], ['Instagram', 'Instagram'], ['X (Twitter)', 'Twitter'], ['TikTok', 'TikTok'], ['Facebook', 'Facebook'], ['Twitch', 'Twitch'], ['Vimeo', 'Vimeo'], ['SoundCloud', 'Soundcloud'], ['Reddit', 'Reddit'], ['Dailymotion', 'DailyMotion'], ['Bilibili', 'BiliBili']];

function mediaHeader(info, canPreview) {
  const date = fmtDay(info.date, info.timestamp);
  const isList = info.type === 'playlist';
  const src = info.thumb ? esc(thumbUrl(info.thumb)) : '';
  const cover = src ? `<img src="${src}" data-k="${esc(info.thumb)}" alt="" onload="lrThumbShape(this)" onerror="this.remove()">` : '';
  return `<section class="gh">
    ${src ? `<div class="gh-bg" style="background-image:url('${src}')"></div>` : ''}
    <div class="gh-thumb"${info.thumb ? thumbShape(info.thumb) : ''}><div class="ph">${isList ? I.layers : mode === 'audio' ? I.music : I.video}</div>${cover}${info.duration ? `<span class="dur">${fmtDur(info.duration)}</span>` : ''}
      ${canPreview ? `<button class="gh-play" data-trim-open data-autoplay title="${mode === 'audio' ? 'Dinle' : 'İzle'} ve bölüm seç"><span>${I.play}</span></button>` : ''}</div>
    <div class="gh-main"><h2 title="${esc(info.title)}">${esc(info.search ? '“' + info.title + '” için sonuçlar' : info.title || 'Başlıksız')}</h2><div class="gh-stats">
      <span class="site">${brandIcon(info.site, info.url)}<b>${esc(siteName(info.site, info.url))}</b></span>
      ${info.uploader ? `<span title="${esc(info.uploader)}">${I.user}${esc(info.uploader)}</span>` : ''}
      ${isList ? `<span>${I.layers}<b>${info.entries.length}</b>${info.count > info.entries.length ? ' / ' + info.count : ''} öğe</span>` : ''}
      ${info.views != null ? `<span>${I.eye}<b>${fmtNum(info.views)}</b> görüntülenme</span>` : ''}
      ${date ? `<span>${I.calendar}${date}</span>` : ''}
      ${info.live ? `<span class="live">● Canlı yayın</span>` : ''}
    </div></div>
    ${info.search ? '' : `<div class="gh-actions"><button class="btn sm" data-open-src>${I.external}Kaynağı aç</button></div>`}
  </section>`;
}

function renderVideo(s, r) {
  const info = s.info;
  r.innerHTML = mediaHeader(info, !!(s.trim && info.preview)) + cookieNotice(info) +
    (info.playlistHint ? `<div class="banner info">${I.layers}<span class="grow">Bu bağlantı bir oynatma listesine ait.</span><button class="btn sm" data-load-list>Listenin tamamını aç</button></div>` : '') +
    (info.live ? `<div class="banner warn">${I.alert}<span class="grow">Canlı yayın: indirme yayın bitene ya da sen durdurana kadar sürer.</span></div>` : '') +
    (s.trim ? '<div class="panel" data-trimpanel></div>' : '') +
    `<div class="panel">${cardHead(I.sliders, 'İndirme seçenekleri', mode === 'video' ? 'Kalite, dosya biçimi ve ekstralar' : 'Ses biçimi, kalite ve etiketler')}<div data-optrows></div></div>
     ${(info.formats || []).length ? '<div class="panel" data-fmtpanel></div>' : ''}
     <div class="actionbar" data-bar></div>`;
  renderTrim(s);
  renderOpts(s);
  renderFmtPanel(s);
  renderBar(s);
}

const cookieNotice = info => info.cookieWarning
  ? `<div class="banner warn">${I.shield}<span class="grow" title="${esc(info.cookieWarning)}">${esc(info.cookieWarning)}</span><button class="btn sm" data-cookies>Çerez ayarları</button></div>` : '';

function trimSub(s) {
  if (cutActive(s)) return `Seçili bölüm: <b>${fmtCut(s.trim.start)} – ${fmtCut(s.trim.end)}</b> · ${fmtCut(s.trim.end - s.trim.start)} indirilecek`;
  return mode === 'video'
    ? 'Videoyu uygulama içinde izle, indirmek istediğin kısmı zaman çizelgesinde sürükleyerek seç'
    : 'Sesi uygulama içinde dinle, indirmek istediğin kısmı zaman çizelgesinde sürükleyerek seç';
}

function renderTrim(s, autoplay) {
  const el = root && $('[data-trimpanel]', root);
  if (!el || !s.trim) return;
  dropTrim();
  const t = s.trim, info = s.info, p = info.preview;
  const right = t.open
    ? `<button class="btn sm" data-trim-close>${I.x}Kapat</button>`
    : `${cutActive(s) ? `<button class="btn sm ghost" data-trim-clear>${I.x}Seçimi kaldır</button>` : ''}<button class="btn sm primary" data-trim-open>${p ? I.play : I.scissors}${p ? (mode === 'audio' ? 'Dinle ve bölüm seç' : 'İzle ve bölüm seç') : 'Bölüm seç'}</button>`;
  el.innerHTML = cardHead(I.scissors, 'Önizle ve kırp', `<span data-trimsub>${trimSub(s)}</span>`, right) + (t.open ? '<div data-trimhost></div>' : '');
  if (!t.open) return;
  const big = (info.formats || []).filter(f => f.hasV && f.w > 0 && f.h > 0).sort((a, b) => b.w * b.h - a.w * a.h)[0];
  trimEd = new TrimEditor($('[data-trimhost]', el), {
    key: p && p.key, plan: p ? (mode === 'audio' ? p.audio : p.video) : null, mode,
    duration: info.duration, thumb: info.thumb, sel: t, autoplay, ar: big ? big.w / big.h : null,
    onChange: () => { const sub = $('[data-trimsub]', el); if (sub) sub.innerHTML = trimSub(s); renderBar(s); },
  });
}

const row = (icon, title, sub, body) => `<div class="form-row"><div class="lbl"><span class="card-icon">${icon}</span><div><b>${title}</b><span>${sub}</span></div></div><div>${body}</div></div>`;
const seg = (attr, items, active, disabled = () => false) => `<div class="seg" ${attr}>${items.map(([v, l]) => `<button type="button" data-v="${v}" class="${v === active ? 'active' : ''}" ${disabled(v) ? 'disabled' : ''}>${l}</button>`).join('')}</div>`;
const toggle = (key, on, title, sub = '', disabled = false) => `<label class="toggle-line" data-flag="${key}" ${disabled ? 'style="opacity:.45;pointer-events:none"' : ''}><span class="switch ${on && !disabled ? 'on' : ''}"></span><span>${title}${sub ? `<span>${sub}</span>` : ''}</span></label>`;

function renderOpts(s) {
  const el = root && $('[data-optrows]', root);
  if (!el) return;
  const info = s.info, single = s.kind === 'video';
  let html = '';
  if (mode === 'video') {
    if (single) {
      const qs = qualities(s), q = effQuality(s, qs);
      html += row(I.film, 'Kalite', 'Çözünürlüğü seç. Boyutlar yaklaşıktır.',
        `<div class="qgrid">${qs.map(o => `<button type="button" class="qopt ${!s.fmt && o.key === q ? 'active' : ''}" data-q="${o.key}"><b>${esc(o.label)}${fmtFps(o.fps)}${o.hdr ? '<i>HDR</i>' : ''}</b><span>${esc(o.sub)}</span></button>`).join('')}</div>
         ${qs.length === 1 ? `<div class="note">${I.info}<span>Bu kaynak çözünürlük bilgisi vermiyor; en iyi kalite indirilir.</span></div>` : ''}
         ${s.fmt ? `<div class="note">${I.info}<span>Tüm formatlar listesinden <b>${esc(s.fmt.id)}</b> seçili. Yukarıdan bir kalite seçersen bu seçim kalkar.</span></div>` : ''}`);
    } else {
      const presets = [['best', 'En iyi', 'Mevcut en yüksek'], ...PRESETS.map(p => [String(p), p + 'p', NICK[p] + ' veya altı'])];
      html += row(I.film, 'Kalite', 'Her öğe için bu çözünürlük ya da altındaki en iyisi indirilir.',
        `<div class="qgrid">${presets.map(([k, l, sub]) => `<button type="button" class="qopt ${k === s.opts.quality || (k === 'best' && !presets.some(p => p[0] === s.opts.quality)) ? 'active' : ''}" data-q="${k}"><b>${l}</b><span>${sub}</span></button>`).join('')}</div>`);
    }
    html += row(I.layers, 'Dosya biçimi', 'Videonun kaydedileceği kap.',
      `${seg('data-cont', CONTAINERS, s.opts.container)}
       <div class="note">${I.info}<span>${CONTAINER_NOTE[s.opts.container]}${s.opts.container === 'mp4' && !(store.settings && store.settings.compatMode === false) ? ' Aynı çözünürlükte H.264 / AAC tercih edilir.' : ''}</span></div>`);
    if (single && ((info.subs || []).length || (info.autoSubs || []).length)) {
      const langs = s.opts.autoSubs ? mergeLangs(info.subs, info.autoSubs) : (info.subs || []);
      const lang = pickLang(s, langs);
      html += row(I.captions, 'Altyazı', `${(info.subs || []).length} dil${(info.autoSubs || []).length ? ` · ${(info.autoSubs || []).length} otomatik` : ''}`,
        `<div class="field-line">${seg('data-subs', [['off', 'Yok'], ['embed', 'Videoya göm'], ['file', 'Ayrı dosya (.srt)']], s.opts.subs)}
          ${s.opts.subs !== 'off' ? `<select class="select" data-sublang>${langs.length ? langs.map(([c, n]) => `<option value="${esc(c)}" ${c === lang ? 'selected' : ''}>${esc(n)}${n !== c ? ' (' + esc(c) + ')' : ''}</option>`).join('') : '<option value="">Dil yok</option>'}</select>` : ''}
        </div>
        ${s.opts.subs !== 'off' && (info.autoSubs || []).length ? `<div style="margin-top:10px">${toggle('autoSubs', s.opts.autoSubs, 'Otomatik (makine) altyazıları da listele')}</div>` : ''}
        ${s.opts.subs === 'embed' && (s.opts.container === 'webm' || s.opts.container === 'original') ? `<div class="note warn">${I.alert}<span>Altyazı gömmek için MP4 ya da MKV seçmen önerilir.</span></div>` : ''}`);
    }
    const yt = /youtube/i.test((info && info.site) || '') || (s.kind === 'bulk' && s.urls.some(u => /youtu\.?be/i.test(u)));
    const thumbOk = s.opts.container === 'mp4' || s.opts.container === 'mkv';
    html += row(I.spark, 'Ekstralar', 'Dosyaya eklenecek bilgiler.',
      `<div class="toggles">
        ${toggle('embedThumbnail', flag(s, 'embedThumbnail'), 'Kapak resmi', thumbOk ? 'Dosya simgesi olarak görünür' : 'Yalnızca MP4 ve MKV’de', !thumbOk)}
        ${toggle('embedMetadata', flag(s, 'embedMetadata'), 'Bilgiler', 'Başlık, kanal, tarih, açıklama')}
        ${!single || info.chapters > 0 ? toggle('embedChapters', flag(s, 'embedChapters'), 'Bölüm işaretleri', single ? info.chapters + ' bölüm' : 'Varsa') : ''}
        ${yt ? toggle('sponsorBlock', flag(s, 'sponsorBlock'), 'SponsorBlock', 'Sponsorlu kısımları çıkar') : ''}
      </div>`);
  } else {
    html += row(I.music, 'Ses biçimi', 'Dosyanın kaydedileceği ses biçimi.',
      `<div class="qgrid wide">${AUDIO_FORMATS.map(([v, l, sub]) => `<button type="button" class="qopt ${v === s.opts.format ? 'active' : ''}" data-af="${v}"><b>${l}</b><span>${sub}</span></button>`).join('')}</div>`);
    const lossy = s.opts.format === 'mp3' || s.opts.format === 'm4a' || s.opts.format === 'opus';
    const src = single ? (s.fmt && s.fmt.hasA ? s.fmt : bestAudio(info, false)) : null;
    const srcKbps = src && (src.abr || src.tbr) ? Math.round(src.abr || src.tbr) : 0;
    let note = '';
    if (!lossy) note = s.opts.format === 'original'
      ? `${I.info}<span>Ses dönüştürülmeden kaydedilir${src ? ` (<b>${codec(src.ac) || src.ext}</b>${srcKbps ? ' · ' + srcKbps + ' kbps' : ''})` : ''}. Kalite kaybı olmaz.</span>`
      : `${I.info}<span>Kayıpsız biçim kaynağın kalitesini artırmaz, yalnızca dönüştürme kaybını önler. Dosya büyük olur.</span>`;
    else if (srcKbps && s.opts.aq !== '0' && +s.opts.aq > srcKbps * 1.15)
      note = `${I.alert}<span>Kaynak ses yaklaşık <b>${srcKbps} kbps</b>. Daha yüksek bir değer kaliteyi artırmaz, yalnızca dosyayı büyütür.</span>`;
    else if (src) note = `${I.info}<span>Kaynak ses: <b>${codec(src.ac) || src.ext}</b>${srcKbps ? ' · ' + srcKbps + ' kbps' : ''}. “En iyi” değişken bit hızıyla en yüksek kaliteyi verir.</span>`;
    html += row(I.wave, 'Kalite', 'Bit hızı yükseldikçe kalite ve dosya boyutu artar.',
      `${seg('data-aq', AUDIO_Q, lossy ? s.opts.aq : '', () => !lossy)}${note ? `<div class="note ${note.startsWith(I.alert) ? 'warn' : ''}">${note}</div>` : ''}`);
    html += row(I.spark, 'Ekstralar', 'Müzik çalarlarda görünen bilgiler.',
      `<div class="toggles">
        ${toggle('embedThumbnail', flag(s, 'embedThumbnail'), 'Albüm kapağı', s.opts.format === 'wav' ? 'WAV desteklemiyor' : 'Videonun kapak resmi', s.opts.format === 'wav')}
        ${toggle('embedMetadata', flag(s, 'embedMetadata'), 'Etiketler', 'Başlık, sanatçı, albüm, tarih')}
      </div>`);
  }
  el.innerHTML = html;
}

function mergeLangs(a, b) {
  const seen = new Set((a || []).map(x => x[0]));
  return [...(a || []), ...(b || []).filter(x => !seen.has(x[0])).map(([c, n]) => [c, n + ' · otomatik'])];
}
function pickLang(s, langs) {
  const codes = langs.map(l => l[0]);
  if (codes.includes(s.opts.subLang)) return s.opts.subLang;
  const pref = ['tr', 'tr-TR', 'en', 'en-US', 'en-GB', 'en-orig'];
  for (const p of pref) if (codes.includes(p)) return p;
  return codes[0] || '';
}

function renderFmtPanel(s) {
  const el = root && $('[data-fmtpanel]', root);
  if (!el) return;
  const info = s.info, dur = info.duration || 0;
  let fs = (info.formats || []).slice();
  if (mode === 'audio') fs = fs.filter(f => f.hasA);
  const kindRank = f => mode === 'audio' ? (f.hasV ? 1 : 0) : (f.hasV ? 0 : 1);
  fs.sort((a, b) => kindRank(a) - kindRank(b) || (b.res || 0) - (a.res || 0) || (b.fps || 0) - (a.fps || 0) || (b.tbr || b.abr || 0) - (a.tbr || a.abr || 0));
  const kind = f => f.hasV && f.hasA ? `<span class="kind">${I.video}Görüntü + ses</span>` : f.hasV ? `<span class="kind">${I.video}Yalnız görüntü</span>` : `<span class="kind">${I.music}Yalnız ses</span>`;
  el.innerHTML = cardHead(I.list, 'Tüm formatlar', `${fs.length} akış · belirli bir akışı kendin seçmek için (gelişmiş)`,
    `<button class="btn sm" data-fmt-toggle>${s.showFmt ? 'Gizle' : 'Göster'}${I.chevD}</button>`) +
    (s.showFmt ? `<div class="fmt-wrap"><table class="fmt-table"><thead><tr><th></th><th>ID</th><th>Tür</th><th>Çözünürlük</th><th>FPS</th><th>Görüntü</th><th>Ses</th><th class="num">Bit hızı</th><th class="num">Boyut</th><th>Uzantı</th><th>Not</th></tr></thead><tbody>
      ${fs.map(f => {
        const size = sizeOf(f, dur);
        return `<tr data-fid="${esc(f.id)}" class="${s.fmt && s.fmt.id === f.id ? 'on' : ''}">
          <td><span class="radio"></span></td><td class="id">${esc(f.id)}</td><td>${kind(f)}</td>
          <td>${f.hasV ? (f.w && f.h ? `${f.w}×${f.h}` : f.h ? f.h + 'p' : '—') : '—'}${f.dr && f.dr !== 'SDR' ? ' ' + esc(f.dr) : ''}</td>
          <td>${f.hasV && f.fps ? Math.round(f.fps) : '—'}</td>
          <td>${esc(codec(f.vc)) || '—'}</td><td>${esc(codec(f.ac)) || '—'}${f.lang ? ' · ' + esc(f.lang) : ''}</td>
          <td class="num">${f.tbr || f.abr ? Math.round(f.tbr || f.abr) + ' kbps' : '—'}</td>
          <td class="num">${size ? (f.size > 0 && !f.approx ? '' : '≈ ') + fmtBytes(size) : '—'}</td>
          <td>${esc(f.ext)}</td><td class="muted">${esc(f.note || f.proto || '')}</td></tr>`;
      }).join('')}</tbody></table></div>` : '');
}

function targetDir(s) {
  const st = store.settings || {};
  let d = (store.status && store.status.downloadDir) || st.downloadDir || '';
  if (st.subfolders) d += '\\' + (mode === 'audio' ? 'Ses' : 'Video');
  if (s.kind === 'playlist' && !s.info.search && st.playlistFolder !== false) d += '\\' + ((s.info.title || 'Liste').replace(/[<>:"/\\|?*\x00-\x1f]/g, '_').trim() || 'Liste');
  return d;
}

function selection(s) {
  if (s.kind === 'video') return [s.info];
  if (s.kind === 'playlist') return s.info.entries.filter(e => e.kind === 'media' && s.sel.has(e.index));
  if (s.kind === 'bulk') return s.urls;
  return [];
}

function label(s) {
  if (mode === 'audio') {
    if (s.fmt) return 'Format ' + s.fmt.id + (s.opts.format !== 'original' ? ' → ' + s.opts.format.toUpperCase() : '');
    const f = AUDIO_FORMATS.find(x => x[0] === s.opts.format);
    const lossy = ['mp3', 'm4a', 'opus'].includes(s.opts.format);
    return s.opts.format === 'original' ? 'Orijinal ses' : f[1] + (lossy ? ' · ' + (s.opts.aq === '0' ? 'En iyi' : s.opts.aq + ' kbps') : '');
  }
  if (s.fmt) return 'Format ' + s.fmt.id;
  const c = s.opts.container === 'original' ? 'Orijinal' : s.opts.container.toUpperCase();
  if (s.kind === 'video') {
    const qs = qualities(s), q = qs.find(x => x.key === effQuality(s, qs));
    const shown = q.key === 'best' && qs[1] ? qs[1] : q;
    return c + ' · ' + (shown.key === 'best' ? 'En iyi' : shown.label + (shown.fps > 30 ? Math.round(shown.fps) : ''));
  }
  return c + ' · ' + (s.opts.quality === 'best' || !PRESETS.includes(+s.opts.quality) ? 'En iyi' : s.opts.quality + 'p');
}

function estimate(s) {
  if (s.kind !== 'video') return 0;
  const info = s.info, dur = info.duration || 0;
  let size = 0;
  if (mode === 'video') {
    if (s.fmt) size = sizeOf(s.fmt, dur) + (s.fmt.hasV && !s.fmt.hasA ? (sizeOf(bestAudio(info, false) || {}, dur)) : 0);
    else { const qs = qualities(s); size = qs.find(x => x.key === effQuality(s, qs)).size; }
  } else {
    const src = s.fmt || bestAudio(info, false);
    const f = s.opts.format, q = s.opts.aq;
    if (f === 'wav') size = 1411 * 125 * dur;
    else if (f === 'flac') size = 850 * 125 * dur;
    else if (f === 'original') size = src ? sizeOf(src, dur) : 0;
    else size = (q === '0' ? (f === 'mp3' ? 245 : f === 'opus' ? 160 : 230) : +q) * 125 * dur;
  }
  if (cutActive(s)) size = size * (s.trim.end - s.trim.start) / dur;
  return size;
}

function validate(s) {
  if (!engineReady()) return 'İndirme motoru henüz hazır değil.';
  const items = selection(s);
  if (!items.length) return s.kind === 'playlist' ? 'İndirmek için en az bir öğe seç.' : 'İndirilecek bir şey yok.';
  if (cutActive(s) && s.trim.end - s.trim.start < 1) return 'Seçilen bölüm en az 1 saniye olmalı.';
  return '';
}

function renderBar(s) {
  const el = root && $('[data-bar]', root);
  if (!el) return;
  const items = selection(s), err = validate(s), size = estimate(s), n = items.length;
  const dir = targetDir(s);
  const cut = cutActive(s) ? `${fmtCut(s.trim.start)} – ${fmtCut(s.trim.end)}` : '';
  const subs = mode === 'video' && s.kind === 'video' && s.opts.subs !== 'off' && $('[data-sublang]', root) ? $('[data-sublang]', root).value : '';
  el.innerHTML = `<div class="summary">
      ${s.kind !== 'video' ? `<span>${I.check}<b>${n}</b>${s.kind === 'bulk' ? 'bağlantı' : 'öğe seçildi'}</span>` : ''}
      <span class="${s.fmt ? 'fmt' : ''}">${mode === 'audio' ? I.music : I.film}<b>${esc(label(s))}</b>${s.fmt ? `<button class="x" data-fmt-clear title="Format seçimini kaldır">${I.x}</button>` : ''}</span>
      ${size > 0 ? `<span>${I.drive}≈ <b>${fmtBytes(size)}</b></span>` : ''}
      ${subs ? `<span>${I.captions}<b>${esc(subs)}</b>altyazı</span>` : ''}
      ${cut ? `<span>${I.scissors}<b>${esc(cut)}</b></span>` : ''}
      <button class="btn sm ghost folder-btn" data-folder title="${esc(dir)}">${I.folder}<span>${esc(shortPath(dir, 2))}</span></button>
      ${err ? `<div class="err">${I.alert}${esc(err)}</div>` : ''}
    </div>
    <button class="btn primary lg" data-dl ${err ? 'disabled' : ''}>${I.download}${s.kind === 'video' ? 'İndir' : n > 1 ? n + ' öğeyi indir' : 'İndir'}</button>`;
}

function renderPlaylist(s, r) {
  const info = s.info;
  r.innerHTML = mediaHeader(info) + cookieNotice(info) +
    `<div class="panel">${cardHead(I.sliders, 'İndirme seçenekleri', 'Seçilen tüm öğelere uygulanır')}<div data-optrows></div></div>
     <div class="panel">
       ${cardHead(I.list, info.search ? 'Arama sonuçları' : 'Öğeler', `${info.entries.length} öğe${info.count > info.entries.length ? ` (listede toplam ${info.count})` : ''}`)}
       <div class="pl-toolbar">
         <label class="search">${I.search}<input type="search" data-plq placeholder="Listede ara…" value="${esc(s.q)}"></label>
         <button class="btn sm" data-all>${I.check}Tümünü seç</button><button class="btn sm ghost" data-none>Seçimi temizle</button>
         <span class="count" data-plcount></span>
       </div>
       <div class="pl-list" data-pllist></div>
     </div>
     <div class="actionbar" data-bar></div>`;
  renderOpts(s);
  renderEntries(s);
  renderBar(s);
}

function visibleEntries(s) {
  const q = norm(s.q.trim());
  return s.info.entries.filter(e => !q || norm(e.title + ' ' + e.uploader).includes(q));
}

function renderEntries(s, selOnly) {
  const el = root && $('[data-pllist]', root);
  if (!el) return;
  $('[data-plcount]', root).textContent = `${s.sel.size} / ${s.info.entries.filter(e => e.kind === 'media').length} seçili`;
  if (selOnly && el._info === s.info) {
    for (const row of el.querySelectorAll(':scope > .pl-row:not(.list)')) {
      const on = s.sel.has(+row.dataset.idx);
      if (row.classList.contains('on') !== on) { row.classList.toggle('on', on); row.firstElementChild.classList.toggle('on', on); }
    }
    return;
  }
  el._info = s.info;
  const list = visibleEntries(s);
  el.innerHTML = list.length ? list.map(e => e.kind === 'list'
    ? `<div class="pl-row list" data-idx="${e.index}"><span></span><span class="idx">${e.index}</span><div class="th"${thumbShape(e.thumb)}>${thumb(e.thumb, I.layers)}</div>
        <div class="t"><b title="${esc(e.title)}">${esc(e.title)}</b><span>Alt liste</span></div>
        <div class="d">${e.url ? `<button class="btn sm" data-open-list="${esc(e.url)}">${I.layers}Listeyi aç</button>` : ''}</div></div>`
    : `<div class="pl-row ${s.sel.has(e.index) ? 'on' : ''}" data-idx="${e.index}"><span class="check ${s.sel.has(e.index) ? 'on' : ''}">${I.check}</span>
        <span class="idx">${e.index}</span><div class="th"${thumbShape(e.thumb)}>${thumb(e.thumb, mode === 'audio' ? I.music : I.video)}</div>
        <div class="t"><b title="${esc(e.title)}">${esc(e.title)}</b><span>${esc(e.uploader || '')}</span></div>
        <div class="d">${e.live ? '<span class="badge live">Canlı</span>' : ''}${e.duration ? fmtDur(e.duration) : ''}</div></div>`).join('')
    : empty(I.search, 'Eşleşen öğe yok');
}

function renderBulk(s, r) {
  r.innerHTML = `<div class="panel">
      ${cardHead(I.list, `${s.urls.length} bağlantı`, 'Her biri ayrı ayrı indirilir; başlıklar indirme sırasında alınır', `<button class="btn sm ghost" data-clear-urls>${I.x}Temizle</button>`)}
      <div data-urls>${s.urls.map((u, i) => `<div class="url-row"><span class="n">${i + 1}</span><span class="u" title="${esc(u)}">${esc(u)}</span><button class="icon-btn sm" data-rm-url="${i}" title="Çıkar">${I.x}</button></div>`).join('')}</div>
    </div>
    <div class="panel">${cardHead(I.sliders, 'İndirme seçenekleri', 'Tüm bağlantılara uygulanır')}<div data-optrows></div></div>
    <div class="actionbar" data-bar></div>`;
  renderOpts(s);
  renderBar(s);
}

function buildOpts(s) {
  const o = { mode, embedThumbnail: flag(s, 'embedThumbnail'), embedMetadata: flag(s, 'embedMetadata'), embedChapters: flag(s, 'embedChapters'), sponsorBlock: mode === 'video' && flag(s, 'sponsorBlock') };
  if (mode === 'video') {
    o.container = s.opts.container;
    if (s.fmt) { o.quality = 'fmt:' + s.fmt.id; o.fmtHasVideo = s.fmt.hasV; o.fmtHasAudio = s.fmt.hasA; }
    else o.quality = s.kind === 'video' ? effQuality(s, qualities(s)) : s.opts.quality;
    if (s.kind === 'video' && s.opts.subs !== 'off') {
      const sel = $('[data-sublang]', root);
      if (sel && sel.value) { o.subs = s.opts.subs; o.subLangs = sel.value; o.autoSubs = !!s.opts.autoSubs; }
    }
  } else {
    o.quality = s.fmt ? 'fmt:' + s.fmt.id : 'best';
    o.audioFormat = s.opts.format;
    o.audioQuality = s.opts.aq;
  }
  if (s.kind === 'video' && cutActive(s)) {
    o.start = s.trim.start > 0.05 ? fmtCut(s.trim.start) : '';
    o.end = s.trim.end < s.info.duration - 0.05 ? fmtCut(s.trim.end) : '';
  }
  if (s.info && s.info.impersonate) o.impersonate = true;
  if (s.info && s.info.noCookies) o.noCookies = true;
  return o;
}

async function startDownload(s, btn) {
  const err = validate(s);
  if (err) { toast(err, 'err'); return; }
  const lbl = label(s), info = s.info;
  let items, playlist = null;
  if (s.kind === 'video') items = [{ url: info.url, title: info.title, site: info.site, uploader: info.uploader, duration: info.duration, thumb: info.thumb, label: lbl }];
  else if (s.kind === 'playlist') {
    items = selection(s).map(e => ({ url: e.url, src: e.url ? null : info.url, index: e.index, title: e.title, site: info.site, uploader: e.uploader, duration: e.duration, thumb: e.thumb, label: lbl }));
    if (!info.search) playlist = info.title;
  } else items = s.urls.map(u => ({ url: u, label: lbl }));
  btn.disabled = true;
  try {
    const r = await api('/downloads', 'POST', { items, opts: buildOpts(s), playlist });
    toast(r.created > 1 ? `${r.created} indirme sıraya eklendi` : 'İndirme başladı');
    location.hash = '#/downloads/' + mode;
  } catch (e) { toast(e.message, 'err'); btn.disabled = false; }
}

async function pickFolder() {
  try {
    const r = await api('/pick-folder', 'POST', { initial: store.status && store.status.downloadDir });
    if (!r.path) return;
    store.settings = await api('/settings', 'POST', { downloadDir: r.path });
    if (store.status) store.status.downloadDir = store.settings.downloadDir;
    toast('İndirme klasörü değiştirildi');
    renderBar(cur());
  } catch (e) { toast(e.message, 'err'); }
}

function rerenderOptions(s) { renderOpts(s); if (s.kind === 'video') renderFmtPanel(s); renderBar(s); }

function onResultClick(e) {
  const s = cur(), t = e.target;
  if (t.closest('[data-retry]')) { analyze(s); return; }
  if (t.closest('[data-cookies]')) { openSettings('network'); return; }
  if (t.closest('[data-update]')) { api('/tools/update', 'POST', {}).then(() => { toast('Motor güncellemesi başlatıldı'); openSettings('engine'); }).catch(x => toast(x.message, 'err')); return; }
  if (t.closest('[data-open-src]')) { openUrl(s.info.url); return; }
  if (t.closest('[data-load-list]')) { analyze(s, true); return; }
  const to = t.closest('[data-trim-open]');
  if (to && s.trim) {
    s.trim.open = true;
    renderTrim(s, to.hasAttribute('data-autoplay'));
    const p = $('[data-trimpanel]', root);
    if (p) p.scrollIntoView({ behavior: 'smooth', block: 'start' });
    return;
  }
  if (t.closest('[data-trim-close]')) { s.trim.open = false; renderTrim(s); return; }
  if (t.closest('[data-trim-clear]')) { s.trim.start = 0; s.trim.end = s.info.duration; renderTrim(s); renderBar(s); return; }
  if (t.closest('.trim')) return;
  const ol = t.closest('[data-open-list]');
  if (ol) { s.input = ol.dataset.openList; const ta = $('[data-url]', root); if (ta) ta.value = s.input; analyze(s, true); return; }
  const q = t.closest('[data-q]');
  if (q) { s.opts.quality = q.dataset.q; s.fmt = null; saveOpts(s); rerenderOptions(s); return; }
  const af = t.closest('[data-af]');
  if (af) { s.opts.format = af.dataset.af; saveOpts(s); rerenderOptions(s); return; }
  const sb = t.closest('[data-cont] button, [data-subs] button, [data-aq] button');
  if (sb && !sb.disabled) {
    const key = sb.parentElement.hasAttribute('data-cont') ? 'container' : sb.parentElement.hasAttribute('data-subs') ? 'subs' : 'aq';
    s.opts[key] = sb.dataset.v; saveOpts(s); rerenderOptions(s); return;
  }
  const fl = t.closest('[data-flag]');
  if (fl) {
    e.preventDefault();
    const k = fl.dataset.flag;
    if (k === 'autoSubs') { s.opts.autoSubs = !s.opts.autoSubs; saveOpts(s); }
    else s.opts[k] = !flag(s, k);
    rerenderOptions(s);
    return;
  }
  if (t.closest('[data-fmt-toggle]')) { s.showFmt = !s.showFmt; renderFmtPanel(s); return; }
  const fr = t.closest('[data-fid]');
  if (fr) {
    const f = s.info.formats.find(x => x.id === fr.dataset.fid);
    s.fmt = s.fmt && s.fmt.id === f.id ? null : f;
    rerenderOptions(s);
    return;
  }
  if (t.closest('[data-fmt-clear]')) { s.fmt = null; rerenderOptions(s); return; }
  if (t.closest('[data-folder]')) { pickFolder(); return; }
  const dl = t.closest('[data-dl]');
  if (dl) { startDownload(s, dl); return; }
  if (t.closest('[data-all]')) { visibleEntries(s).filter(x => x.kind === 'media').forEach(x => s.sel.add(x.index)); renderEntries(s, true); renderBar(s); return; }
  if (t.closest('[data-none]')) { s.sel.clear(); renderEntries(s, true); renderBar(s); return; }
  const pr = t.closest('.pl-row[data-idx]');
  if (pr && !pr.classList.contains('list')) {
    const i = +pr.dataset.idx;
    if (s.sel.has(i)) s.sel.delete(i); else s.sel.add(i);
    pr.classList.toggle('on', s.sel.has(i));
    $('.check', pr).classList.toggle('on', s.sel.has(i));
    $('[data-plcount]', root).textContent = `${s.sel.size} / ${s.info.entries.filter(x => x.kind === 'media').length} seçili`;
    renderBar(s);
    return;
  }
  const rm = t.closest('[data-rm-url]');
  if (rm) { s.urls.splice(+rm.dataset.rmUrl, 1); if (!s.urls.length) s.kind = null; renderResult(); return; }
  if (t.closest('[data-clear-urls]')) { s.urls = []; s.kind = null; s.input = ''; const ta = $('[data-url]', root); if (ta) ta.value = ''; renderResult(); }
}

function onResultInput(e) {
  const s = cur(), t = e.target;
  if (t.matches('[data-plq]')) {
    s.q = t.value;
    clearTimeout(plqTimer);
    if (s.info.entries.length > 300) plqTimer = setTimeout(() => { if (live(s)) renderEntries(s); }, 150);
    else renderEntries(s);
  }
}

function onResultChange(e) {
  const s = cur();
  if (e.target.matches('[data-sublang]')) { s.opts.subLang = e.target.value; saveOpts(s); renderBar(s); }
}

export function section(m) {
  return {
    mount(el, params) {
      mode = m;
      root = el;
      if (params[0] === 'list') { location.replace('#/downloads/' + mode); return; }
      if (engineReady()) api('/warm', 'POST', {}).catch(() => { });
      const s = cur();
      if (params[0] === 'u' && params[1]) {
        let text = params.slice(1).join('/');
        try { text = decodeURIComponent(text); } catch (e) { }
        history.replaceState(null, '', '#/' + mode);
        s.input = text;
        analyze(s);
      }
      renderFrame();
      renderNew();
      unsub = subscribe(what => {
        if (what === 'status') {
          updateTop();
          const st = cur();
          if (st.waiting && engineReady()) analyze(st, st.pendingPlaylist);
          else if (st.kind && !st.loading && $('[data-dl]', root)) { const b = $('[data-dl]', root); const dis = !!validate(st); if (b.disabled !== dis) renderBar(st); }
        }
        if (what === 'settings' && cur().kind) { const st = cur(); renderOpts(st); renderBar(st); }
      });
    },
    unmount() { dropTrim(); if (unsub) unsub(); unsub = null; root = null; },
    take(text) {
      const s = cur();
      s.input = text;
      const ta = $('[data-url]', root);
      if (ta) { ta.value = text; ta.dispatchEvent(new Event('input')); }
      analyze(s);
    },
  };
}
