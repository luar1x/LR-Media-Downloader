import { brandIcon, isYtMusic } from './brands.js';

export const $ = (s, r = document) => r.querySelector(s);
export const $$ = (s, r = document) => Array.from(r.querySelectorAll(s));
const ESC = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
const escRx = /[&<>"']/g;
export const esc = s => s == null ? '' : String(s).replace(escRx, c => ESC[c]);
export const pad = n => String(n).padStart(2, '0');
export const norm = s => String(s || '').toLocaleLowerCase('tr');

export function fmtBytes(b) {
  if (!b || b <= 0) return '0 B';
  const u = ['B', 'KB', 'MB', 'GB', 'TB'];
  let i = 0;
  while (b >= 1024 && i < u.length - 1) { b /= 1024; i++; }
  return (i === 0 ? b.toFixed(0) : b < 10 ? b.toFixed(1) : b.toFixed(0)).replace('.', ',') + ' ' + u[i];
}
const fmtSpeed = s => s > 0 ? fmtBytes(s) + '/sn' : '';
export function fmtDur(sec) {
  if (sec == null || isNaN(sec)) return '';
  sec = Math.max(0, Math.round(sec));
  const h = Math.floor(sec / 3600), m = Math.floor((sec % 3600) / 60), s = sec % 60;
  return h ? `${h}:${pad(m)}:${pad(s)}` : `${m}:${pad(s)}`;
}
function fmtEta(sec) {
  if (!(sec > 0)) return '';
  sec = Math.round(sec);
  if (sec < 60) return sec + ' sn';
  if (sec < 3600) return Math.floor(sec / 60) + ' dk ' + pad(sec % 60) + ' sn';
  return Math.floor(sec / 3600) + ' sa ' + pad(Math.floor((sec % 3600) / 60)) + ' dk';
}
const compact = new Intl.NumberFormat('tr-TR', { notation: 'compact', maximumFractionDigits: 1 });
export const fmtNum = n => n == null ? '' : compact.format(n);
export function fmtDay(yyyymmdd, ts) {
  let d = null;
  if (yyyymmdd && /^\d{8}$/.test(yyyymmdd)) d = new Date(+yyyymmdd.slice(0, 4), +yyyymmdd.slice(4, 6) - 1, +yyyymmdd.slice(6, 8));
  else if (ts) d = new Date(ts * 1000);
  return d ? d.toLocaleDateString('tr-TR', { day: 'numeric', month: 'short', year: 'numeric' }) : '';
}
const fmtWhen = ms => ms ? new Date(ms).toLocaleString('tr-TR', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '';
export function host(u) { try { return new URL(u).hostname.replace(/^www\./, ''); } catch (e) { return ''; } }
const SITE_NAMES = { Youtube: 'YouTube', YoutubeTab: 'YouTube', YoutubeSearch: 'YouTube', YoutubeMusicSearchURL: 'YouTube Music', Twitter: 'X (Twitter)', TwitterBroadcast: 'X (Twitter)', Instagram: 'Instagram', InstagramStory: 'Instagram', InstagramUser: 'Instagram', TikTok: 'TikTok', TikTokUser: 'TikTok', Facebook: 'Facebook', FacebookReel: 'Facebook', Vimeo: 'Vimeo', Soundcloud: 'SoundCloud', SoundcloudPlaylist: 'SoundCloud', SoundcloudSet: 'SoundCloud', TwitchVod: 'Twitch', TwitchClips: 'Twitch', TwitchStream: 'Twitch', Reddit: 'Reddit', DailyMotion: 'Dailymotion', BiliBili: 'Bilibili', Bandcamp: 'Bandcamp', BandcampAlbum: 'Bandcamp', Pinterest: 'Pinterest', Kick: 'Kick', KickVOD: 'Kick', KickClips: 'Kick', Rumble: 'Rumble', Bluesky: 'Bluesky', Tumblr: 'Tumblr', VK: 'VK', Mixcloud: 'Mixcloud', Streamable: 'Streamable', Imgur: 'Imgur', Threads: 'Threads', LinkedIn: 'LinkedIn', Dropbox: 'Dropbox', GoogleDrive: 'Google Drive' };
export const siteName = (site, url) => isYtMusic(url) ? 'YouTube Music' : !site || site === 'Generic' ? (host(url) || 'Web') : (SITE_NAMES[site] || site.replace(/(Tab|Playlist|User|Search)$/, ''));
const siteLabel = (site, url) => `${brandIcon(site, url)}<span>${esc(siteName(site, url))}</span>`;
export { brandIcon };
const fileName = p => String(p || '').split(/[\\/]/).pop();
export function shortPath(p, keep = 2) {
  const parts = String(p || '').split(/[\\/]/).filter(Boolean);
  return parts.length > keep ? '…\\' + parts.slice(-keep).join('\\') : String(p || '');
}

const svg = p => `<svg viewBox="0 0 24 24">${p}</svg>`;
export const I = {
  download: svg('<path d="M12 4v11M7 10l5 5 5-5M5 20h14"/>'),
  video: svg('<rect x="3" y="6" width="13" height="12" rx="2"/><path d="m16 10 5-3v10l-5-3"/>'),
  music: svg('<path d="M9 18V5l11-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="17" cy="16" r="3"/>'),
  link: svg('<path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/>'),
  globe: svg('<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>'),
  folder: svg('<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2Z"/>'),
  paste: svg('<rect x="8" y="3" width="8" height="4" rx="1"/><path d="M16 5h2a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2h2"/>'),
  external: svg('<path d="M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>'),
  sliders: svg('<path d="M4 6h9M17 6h3M4 12h3M11 12h9M4 18h11M19 18h1"/><circle cx="15" cy="6" r="2"/><circle cx="9" cy="12" r="2"/><circle cx="17" cy="18" r="2"/>'),
  film: svg('<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M7 3v18M17 3v18M3 8h4M3 16h4M17 8h4M17 16h4M3 12h18"/>'),
  captions: svg('<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M10.5 10.2a2.2 2.2 0 1 0 0 3.6M17.5 10.2a2.2 2.2 0 1 0 0 3.6"/>'),
  scissors: svg('<circle cx="6" cy="6" r="3"/><circle cx="6" cy="18" r="3"/><path d="M8.1 8.1 20 20M8.1 15.9 20 4"/>'),
  user: svg('<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>'),
  zap: svg('<path d="M13 2 4 14h7l-1 8 9-12h-7Z"/>'),
  drive: svg('<path d="M22 12H2M5.5 5h13L22 12v6a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2v-6Z"/><path d="M6 16h.01M10 16h.01"/>'),
  layers: svg('<path d="M12 3 3 8l9 5 9-5-9-5Z"/><path d="m3 13 9 5 9-5"/>'),
  wave: svg('<path d="M3 12h2M7 8v8M11 5v14M15 9v6M19 7v10M21 12h0"/>'),
  shield: svg('<path d="M12 3 4 6v6c0 5 3.5 8 8 9 4.5-1 8-4 8-9V6Z"/>'),
  clock: svg('<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>'),
  check: svg('<path d="m5 12 5 5 9-10"/>'),
  play: svg('<path d="M7 5v14l12-7z" fill="currentColor" stroke="none"/>'),
  pause: svg('<path d="M8 5v14M16 5v14"/>'),
  stop: svg('<rect x="6" y="6" width="12" height="12" rx="1.5"/>'),
  trash: svg('<path d="M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3"/>'),
  eye: svg('<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12Z"/><circle cx="12" cy="12" r="3"/>'),
  x: svg('<path d="M6 6l12 12M18 6 6 18"/>'),
  alert: svg('<path d="M12 9v4M12 17h.01"/><path d="M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0Z"/>'),
  info: svg('<circle cx="12" cy="12" r="9"/><path d="M12 16v-4M12 8h.01"/>'),
  chevR: svg('<path d="m9 6 6 6-6 6"/>'),
  chevL: svg('<path d="m15 6-6 6 6 6"/>'),
  chevD: svg('<path d="m6 9 6 6 6-6"/>'),
  calendar: svg('<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M3 10h18M8 3v4M16 3v4"/>'),
  list: svg('<path d="M8 6h13M8 12h13M8 18h13M3 6h.01M3 12h.01M3 18h.01"/>'),
  search: svg('<circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/>'),
  refresh: svg('<path d="M21 12a9 9 0 1 1-2.6-6.4M21 4v5h-5"/>'),
  plus: svg('<path d="M12 5v14M5 12h14"/>'),
  more: svg('<circle cx="5" cy="12" r="1"/><circle cx="12" cy="12" r="1"/><circle cx="19" cy="12" r="1"/>'),
  spark: svg('<path d="M12 3v4M12 17v4M3 12h4M17 12h4M5.6 5.6l2.8 2.8M15.6 15.6l2.8 2.8M5.6 18.4l2.8-2.8M15.6 8.4l2.8-2.8"/>'),
  volume: svg('<path d="M11 5 6 9H3v6h3l5 4V5Z"/><path d="M15.5 8.5a5 5 0 0 1 0 7M18.5 5.5a9 9 0 0 1 0 13"/>'),
  mute: svg('<path d="M11 5 6 9H3v6h3l5 4V5Z"/><path d="m22 9-6 6M16 9l6 6"/>'),
  markIn: svg('<path d="M6 4v16M6 4h3M6 20h3"/><path d="M12 12h8M16 8l4 4-4 4"/>'),
  markOut: svg('<path d="M18 4v16M18 4h-3M18 20h-3"/><path d="M12 12H4M8 8l-4 4 4 4"/>'),
};
export const GEAR = '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1Z"/></svg>';

export async function api(path, method = 'GET', body) {
  const r = await fetch('/api' + path, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: body ? JSON.stringify(body) : undefined,
  });
  let j = {};
  try { j = await r.json(); } catch (e) {  }
  if (!r.ok) {
    const err = new Error((j && j.error) || ('HTTP ' + r.status));
    err.hint = j && j.hint;
    throw err;
  }
  return j;
}
export const openUrl = url => api('/open-url', 'POST', { url }).catch(e => toast(e.message, 'err'));

export const store = { status: null, settings: null, jobs: [], jobsLoaded: false };
const listeners = new Set();
export const subscribe = fn => { listeners.add(fn); return () => listeners.delete(fn); };
export const emit = what => listeners.forEach(fn => { try { fn(what); } catch (e) { console.error(e); } });

export async function loadStatus() {
  try { store.status = await api('/status'); } catch (e) { store.status = null; }
  emit('status');
}
async function loadSettings() {
  try { store.settings = await api('/settings'); } catch (e) { }
  emit('settings');
}

const sleep = ms => new Promise(r => setTimeout(r, ms));
let rev = 0, st = '', polling = false;
function applyJobs(d) {
  const byId = new Map(store.jobs.map(j => [j.id, j]));
  for (const j of d.jobs) byId.set(j.id, j);
  store.jobs = (d.ids || store.jobs.map(j => j.id)).map(id => byId.get(id)).filter(Boolean);
  rev = d.rev;
  store.jobsLoaded = true;
  emit('jobs');
}
async function poll() {
  if (polling) return;
  polling = true;
  while (!document.hidden) {
    const t = Date.now();
    try {
      const r = await api(`/poll?rev=${rev}&st=${st}`);
      st = r.st;
      if (r.status) { store.status = r.status; emit('status'); }
      if (r.jobs) { applyJobs(r.jobs); await sleep(400 - (Date.now() - t)); }
    } catch (e) { await sleep(1500); }
  }
  polling = false;
}
export function startPolling() {
  loadSettings();
  poll();
  document.addEventListener('visibilitychange', () => { if (!document.hidden) poll(); });
}
const isActive = j => j.status === 'downloading' || j.status === 'processing';
export const isPending = j => isActive(j) || j.status === 'queued';
export const jobsOf = mode => store.jobs.filter(j => !mode || j.mode === mode);
export const engineReady = () => !!(store.status && store.status.tools && store.status.tools.ready);

export function frame(el, { icon, title, sub = '', tabs = [], right = '', back = '#/', backLabel = 'Ana Menü' }) {
  el.innerHTML = `<div class="page">
      <div class="pagehead">
        <button class="btn back-btn" data-back-btn title="Geri (Alt + ←)">${I.chevL}<span data-back-label>${esc(backLabel)}</span></button>
        <div class="ph-main"><h1 class="ph-title"><span class="ph-icon">${icon}</span>${esc(title)}</h1>${sub ? `<div class="ph-sub">${sub}</div>` : ''}</div>
        <div class="ph-actions" data-actions>${right}${tabs.length ? `<nav class="seg" data-tabs>${tabs.map(t => `<a href="${t.href}" class="${t.active ? 'active' : ''}">${esc(t.label)}<span class="n" ${t.n ? '' : 'hidden'}>${t.n || ''}</span></a>`).join('')}</nav>` : ''}</div>
      </div>
      <div class="stack" data-body></div>
    </div>`;
  $('[data-back-btn]', el).addEventListener('click', () => {
    const target = typeof back === 'function' ? back() : back;
    if (typeof target === 'string') location.hash = target;
  });
  return $('[data-body]', el);
}

export function setTabCount(el, index, n) {
  const a = $$('[data-tabs] a', el)[index];
  const c = a && $('.n', a);
  if (c) { c.textContent = n || ''; c.hidden = !n; }
}

export const empty = (icon, title, text = '', extra = '') =>
  `<div class="empty"><span class="card-icon">${icon}</span><b>${esc(title)}</b>${text}${extra ? `<div style="margin-top:14px">${extra}</div>` : ''}</div>`;

export const cardHead = (icon, title, sub = '', right = '', cls = 'panel-head') =>
  `<div class="${cls}"><span class="card-icon blue">${icon}</span><span class="card-titles"><span class="card-title">${esc(title)}</span>${sub ? `<span class="card-sub">${sub}</span>` : ''}</span>${right}</div>`;

export const thumbUrl = key => `/thumb/${encodeURIComponent(key)}?v=3`;
const shapes = new Map();
window.lrThumbShape = img => {
  const r = img.naturalWidth / img.naturalHeight;
  if (!(r > 0)) return;
  img.parentElement.style.setProperty('--ar', r.toFixed(4));
  shapes.set(img.dataset.k, r);
};
export const thumbShape = key => shapes.has(key) ? ` style="--ar:${shapes.get(key).toFixed(4)}"` : '';

export function thumb(key, fallbackIcon = I.video) {
  const ph = `<div class="ph">${fallbackIcon}</div>`;
  if (!key) return ph;
  return ph + `<img class="thumb-fg" src="${esc(thumbUrl(key))}" data-k="${esc(key)}" alt="" loading="lazy" decoding="async" onload="lrThumbShape(this)" onerror="this.remove()">`;
}

export function linkBox(ta, onSubmit) {
  const grow = () => { ta.style.height = 'auto'; ta.style.height = Math.min(168, Math.max(46, ta.scrollHeight + 2)) + 'px'; };
  ta.addEventListener('input', grow);
  ta.addEventListener('keydown', e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); onSubmit(); } });
  requestAnimationFrame(grow);
  return grow;
}
export function parseInput(text) {
  const t = String(text || '').trim();
  const urls = [...new Set((t.match(/https?:\/\/[^\s"'<>]+/gi) || []).map(u => u.replace(/[),.;]+$/, '')))];
  return { urls, query: urls.length ? '' : t };
}
export async function readClipboard() {
  try { const r = await api('/clipboard'); return (r.text || '').trim(); } catch (e) { return ''; }
}
export function clipBanner(currentUrl) {
  const c = store.status && store.status.clip;
  if (!c || !c.url || c.url === currentUrl) return '';
  return `<div class="banner info" data-clip>${I.paste}<span class="grow">Kopyalanan bağlantı: <b title="${esc(c.url)}">${esc(c.url)}</b></span>
    <button class="btn sm" data-clip-use="video">${I.video}Video</button><button class="btn sm" data-clip-use="audio">${I.music}Ses</button>
    <button class="icon-btn sm" data-clip-x title="Gizle">${I.x}</button></div>`;
}
document.addEventListener('click', e => {
  const use = e.target.closest('[data-clip-use]');
  const c = store.status && store.status.clip;
  if (use && c) { location.hash = `#/${use.dataset.clipUse}/u/${encodeURIComponent(c.url)}`; return; }
  if (e.target.closest('[data-clip-x]')) {
    api('/clipboard', 'POST', {}).catch(() => { });
    if (store.status) store.status.clip = null;
    $$('[data-clip]').forEach(x => x.remove());
  }
});

export function engineCard() {
  const t = store.status && store.status.tools;
  if (!t || (t.ready && !t.busy && t.deno && t.deno.ready)) return '';
  if (t.busy) {
    const pct = t.total > 0 ? Math.round(t.done / t.total * 100) : -1;
    return `<div class="card setup"><span class="card-icon blue">${I.download}</span>
      <div class="grow"><b>İndirme motoru kuruluyor</b><span>${esc(t.step || 'Hazırlanıyor')}${t.total > 0 ? ` · ${fmtBytes(t.done)} / ${fmtBytes(t.total)}` : ''} — yalnızca ilk açılışta, bir kez yapılır.</span>
      <div class="progress ${pct < 0 ? 'indet' : ''}"><i style="width:${Math.max(0, pct)}%"></i></div></div></div>`;
  }
  if (t.error) {
    return `<div class="card setup err"><span class="card-icon red">${I.alert}</span>
      <div class="grow"><b>İndirme motoru kurulamadı</b><span>${esc(t.error)}</span></div>
      <button class="btn primary" data-setup>${I.refresh}Tekrar dene</button></div>`;
  }
  const missing = [!t.ytdlp.ready && 'yt-dlp', !t.ffmpeg.ready && 'ffmpeg', !t.deno.ready && 'Deno'].filter(Boolean);
  return `<div class="card setup"><span class="card-icon blue">${I.download}</span>
    <div class="grow"><b>${t.ready ? 'Bir bileşen eksik' : 'İndirme motoru kurulmalı'}</b><span>Eksik: ${missing.join(', ')}. Resmi GitHub sürümlerinden bir kez indirilir (~${t.ffmpeg.ready ? 60 : 120} MB).</span></div>
    <button class="btn primary" data-setup>${I.download}Kur</button></div>`;
}
document.addEventListener('click', async e => {
  if (!e.target.closest('[data-setup]')) return;
  try { store.status = await api('/tools/setup', 'POST', {}); emit('status'); } catch (err) { toast(err.message, 'err'); }
});

export function confirmBox(title, text, yesLabel) {
  return new Promise(res => {
    $('#confirmTitle').textContent = title;
    $('#confirmText').textContent = text;
    $('#confirmYes').textContent = yesLabel || 'Onayla';
    const m = $('#confirmModal');
    m.hidden = false;
    const done = v => {
      m.hidden = true;
      $('#confirmYes').onclick = $('#confirmNo').onclick = m.onclick = null;
      document.removeEventListener('keydown', key);
      res(v);
    };
    const key = e => { if (e.key === 'Escape') done(false); if (e.key === 'Enter') done(true); };
    $('#confirmYes').onclick = () => done(true);
    $('#confirmNo').onclick = () => done(false);
    m.onclick = e => { if (e.target === m) done(false); };
    document.addEventListener('keydown', key);
    setTimeout(() => $('#confirmYes').focus(), 0);
  });
}

export function toast(msg, kind) {
  const t = document.createElement('div');
  t.className = 'toast ' + (kind || '');
  t.innerHTML = (kind === 'err' ? I.alert : I.check) + `<span>${esc(msg)}</span>`;
  $('#toasts').appendChild(t);
  setTimeout(() => { t.style.transition = 'opacity .3s'; t.style.opacity = '0'; setTimeout(() => t.remove(), 300); }, kind === 'err' ? 5500 : 3200);
}

const STATUS_LABEL = { queued: 'Sırada', downloading: 'İndiriliyor', processing: 'İşleniyor', paused: 'Duraklatıldı', completed: 'Tamamlandı', failed: 'Başarısız', canceled: 'İptal edildi' };

const meta = (icon, html, title) => `<span class="meta"${title ? ` title="${title}"` : ''}>${icon}${html}</span>`;

function progressCell(j) {
  const pct = j.percent >= 0 ? j.percent : -1;
  const bar = (cls, w) => `<div class="progress ${cls}"><i style="width:${w}%"></i></div>`;
  switch (j.status) {
    case 'downloading': {
      const total = j.total > 0 ? (j.totalApprox ? '≈ ' : '') + fmtBytes(j.total) : '';
      const right = [j.speed > 0 ? meta(I.zap, fmtSpeed(j.speed)) : '', j.eta > 0 ? meta(I.clock, fmtEta(j.eta) + ' kaldı') : ''].filter(Boolean).join('');
      return bar(pct < 0 ? 'indet' : '', Math.max(0, pct)) +
        `<div class="nums"><span>${j.downloaded > 0 ? meta(I.drive, `<b>${fmtBytes(j.downloaded)}</b>${total ? ' / ' + total : ''}`) : esc(j.stage || 'Hazırlanıyor')}</span><span class="metas">${right || (pct >= 0 ? '%' + Math.floor(pct) : '')}</span></div>
         ${j.downloaded > 0 ? `<div class="sub">${esc(j.stage || '')}${pct >= 0 ? ` · <b>%${Math.floor(pct)}</b>` : ''}</div>` : ''}`;
    }
    case 'processing':
      return bar('indet', 0) + `<div class="nums"><span><b>${esc(j.stage || 'İşleniyor')}</b></span><span>${j.total > 0 ? meta(I.drive, fmtBytes(j.total)) : ''}</span></div>`;
    case 'queued':
      return bar('gray', Math.max(0, pct)) + `<div class="nums"><span>${esc(j.stage || 'Sırada bekliyor')}</span><span>${pct > 0 ? '%' + Math.floor(pct) : ''}</span></div>`;
    case 'paused':
      return bar('gray', Math.max(0, pct)) + `<div class="nums"><span>${j.downloaded > 0 ? meta(I.drive, `Duraklatıldı · <b>${fmtBytes(j.downloaded)}</b>`) : 'Duraklatıldı'}</span><span>${pct >= 0 ? '%' + Math.floor(pct) : ''}</span></div>`;
    case 'completed':
      return `<div class="done">${I.check}<span title="${esc(j.file)}">${j.file ? esc(fileName(j.file)) : 'Tamamlandı'}</span></div>
        <div class="nums"><span class="metas">${j.size > 0 ? meta(I.drive, `<b>${fmtBytes(j.size)}</b>`, 'Dosya boyutu') : ''}${j.duration > 0 ? meta(I.clock, fmtDur(j.duration), 'Süre') : ''}</span><span>${meta(I.calendar, fmtWhen(j.finishedAt * 1000), 'İndirilme tarihi')}</span></div>`;
    case 'failed':
      return `<div class="fail">${I.alert}<span>${esc(j.hint || j.error || 'İndirme başarısız')}${j.hint && j.error ? `<small title="${esc(j.error)}">${esc(j.error)}</small>` : ''}</span></div>`;
    default:
      return `<div class="sub">İptal edildi</div>`;
  }
}

function actions(j, open) {
  const b = (act, icon, title, cls = '') => `<button class="icon-btn sm ${cls}" data-act="${act}" title="${title}">${icon}</button>`;
  let a = '';
  if (j.status === 'downloading' || j.status === 'queued') a += b('pause', I.pause, 'Duraklat') + b('cancel', I.stop, 'İptal et', 'danger');
  else if (j.status === 'processing') a += b('cancel', I.stop, 'İptal et', 'danger');
  else if (j.status === 'paused') a += b('resume', I.play, 'Devam et') + b('cancel', I.stop, 'İptal et', 'danger');
  else if (j.status === 'completed') a += b('open', I.play, 'Aç / oynat') + b('folder', I.folder, 'Klasörde göster') + b('remove', I.trash, 'Listeden kaldır (dosya silinmez)', 'danger');
  else a += b('retry', I.refresh, 'Tekrar dene') + b('remove', I.trash, 'Listeden kaldır', 'danger');
  a += b('details', I.more, 'Ayrıntılar', open ? 'on' : '');
  return `<div class="run-actions">${a}</div>`;
}

export class JobList {
  constructor(opts) {
    this.o = Object.assign({ filter: () => true, empty: empty(I.download, 'Henüz indirme yok'), query: () => '' }, opts);
    this.open = new Set();
    this.logs = new Map();
    this.cache = new WeakMap();
  }
  mount(el) {
    this.el = el;
    el.addEventListener('click', e => this.onClick(e));
    this.render();
  }
  list() {
    const q = norm(this.o.query().trim());
    return store.jobs.filter(this.o.filter).filter(j => !q || norm(j.title + ' ' + j.site + ' ' + j.url + ' ' + (j.playlist || '')).includes(q));
  }
  render() {
    const el = this.el;
    if (!el || !el.isConnected) return;
    if (!store.jobsLoaded) { el.innerHTML = `<div class="loading-line"><span class="spinner"></span>Liste yükleniyor…</div>`; return; }
    const list = this.list();
    if (!list.length) { if (!el.querySelector('.empty') || el.dataset.empty !== this.o.empty) { el.innerHTML = this.o.empty; el.dataset.empty = this.o.empty; } return; }
    if (el.querySelector('.empty, .loading-line')) el.innerHTML = '';
    const rows = new Map($$(':scope > .dl-row', el).map(r => [r.dataset.job, r]));
    let prev = null;
    for (const j of list) {
      let row = rows.get(j.id);
      if (!row || row._thumb !== (j.thumb || '')) {
        const fresh = document.createElement('div');
        fresh.className = 'dl-row';
        fresh.dataset.job = j.id;
        fresh._thumb = j.thumb || '';
        fresh.innerHTML = `<div class="dl-thumb"${thumbShape(j.thumb)}>${thumb(j.thumb, j.mode === 'audio' ? I.music : I.video)}<span class="kind">${j.mode === 'audio' ? I.music : I.video}</span></div><div class="dl-body"></div>`;
        fresh._body = fresh.lastChild;
        if (row) row.replaceWith(fresh);
        row = fresh;
      }
      rows.delete(j.id);
      const open = this.open.has(j.id), log = open ? this.logs.get(j.id) : undefined;
      let c = this.cache.get(j);
      if (!c || c.open !== open || c.log !== log) { c = { open, log, html: this.body(j) }; this.cache.set(j, c); }
      if (row._h !== c.html) { row._body.innerHTML = c.html; row._h = c.html; }
      row.classList.toggle('open', open);
      const want = prev ? prev.nextSibling : el.firstChild;
      if (want !== row) el.insertBefore(row, want);
      prev = row;
    }
    rows.forEach(r => r.remove());
  }
  body(j) {
    const open = this.open.has(j.id);
    const title = j.title || j.url;
    let html = `<div class="run-title"><b title="${esc(title)}">${esc(title)}</b><div class="badges">
        <span class="badge ${j.status}">${STATUS_LABEL[j.status] || j.status}</span>
        ${j.label ? `<span class="badge">${esc(j.label)}</span>` : ''}
        <span class="badge tag site">${siteLabel(j.site, j.url)}</span>
        ${j.playlist ? `<span class="badge tag" title="${esc(j.playlist)}">${I.layers}<span>${esc(j.playlist)}</span></span>` : ''}
      </div></div>
      <div class="run-prog">${progressCell(j)}</div>
      ${actions(j, open)}`;
    if (open) {
      const log = this.logs.get(j.id);
      html += `<div class="dl-details">
        <div><h4>Bilgiler</h4><dl class="kv">
          <dt>Kaynak</dt><dd><a data-src="${esc(j.url)}">${esc(j.url)}</a>${j.index ? ` · ${j.index}. öğe` : ''}</dd>
          <dt>Klasör</dt><dd>${esc(j.dir)}</dd>
          ${j.file ? `<dt>Dosya</dt><dd>${esc(fileName(j.file))}</dd>` : ''}
          <dt>Biçim</dt><dd>${esc(j.label || '—')}</dd>
          ${j.duration > 0 ? `<dt>Süre</dt><dd>${fmtDur(j.duration)}</dd>` : ''}
          <dt>Eklenme</dt><dd>${fmtWhen(j.createdAt)}</dd>
          ${j.error ? `<dt>Hata</dt><dd>${esc(j.error)}</dd>` : ''}
        </dl></div>
        <div><h4>Kayıt</h4><div class="logs">${log == null ? 'Yükleniyor…' : esc(log || 'Bu oturumda kayıt yok.')}</div></div>
      </div>`;
    }
    return html;
  }
  async loadLog(id) {
    try { const r = await api(`/downloads/${id}/log`); this.logs.set(id, r.log); } catch (e) { this.logs.set(id, ''); }
    this.render();
    const box = this.el && this.el.querySelector(`[data-job="${id}"] .logs`);
    if (box) box.scrollTop = box.scrollHeight;
  }
  async onClick(e) {
    const src = e.target.closest('[data-src]');
    if (src) { openUrl(src.dataset.src); return; }
    const b = e.target.closest('[data-act]');
    if (!b) return;
    const id = b.closest('[data-job]').dataset.job;
    const act = b.dataset.act;
    if (act === 'details') {
      if (this.open.has(id)) this.open.delete(id); else { this.open.add(id); this.logs.delete(id); this.loadLog(id); }
      this.render();
      return;
    }
    if (act === 'cancel') {
      const j = store.jobs.find(x => x.id === id);
      if (j && !await confirmBox('İndirme iptal edilsin mi?', `${j.title || j.url} iptal edilecek ve yarım kalan dosyalar silinecek.`, 'İptal et')) return;
    }
    b.disabled = true;
    try { await api(`/downloads/${id}/${act}`, 'POST', {}); } catch (err) { toast(err.message, 'err'); }
    b.disabled = false;
  }
  tickLogs() {
    for (const id of this.open) {
      const j = store.jobs.find(x => x.id === id);
      if (j && isActive(j)) this.loadLog(id);
    }
  }
}

export async function bulk(action, mode) {
  const pick = {
    pause: isPending,
    resume: j => j.status === 'paused',
    cancel: j => isPending(j) || j.status === 'paused',
    retry: j => j.status === 'failed',
    clear: j => j.status === 'completed' || j.status === 'canceled' || j.status === 'failed',
  }[action];
  const targets = store.jobs.filter(j => (!mode || j.mode === mode) && pick(j));
  if (!targets.length) {
    toast({ pause: 'Duraklatılacak indirme yok', resume: 'Duraklatılmış indirme yok', cancel: 'İptal edilecek indirme yok', retry: 'Başarısız indirme yok', clear: 'Temizlenecek indirme yok' }[action]);
    return;
  }
  if (action === 'cancel' && !await confirmBox('Tüm indirmeler iptal edilsin mi?', `${targets.length} indirme iptal edilecek ve yarım kalan dosyaları silinecek.`, 'Tümünü iptal et')) return;
  try {
    if (!mode) await api('/downloads/bulk/' + action, 'POST', {});
    else for (const j of targets) await api(`/downloads/${j.id}/${action === 'clear' ? 'remove' : action}`, 'POST', {}).catch(() => { });
  } catch (e) { toast(e.message, 'err'); }
}
