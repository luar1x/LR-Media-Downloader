import {
  $, esc, I, GEAR, store, subscribe, isPending, jobsOf, cardHead, empty, engineCard, clipBanner,
  linkBox, readClipboard, parseInput, JobList, toast,
} from './core.js';
import { openSettings } from './settings.js';

let unsub = null, list = null;

const MODULES = [
  {
    href: '#/video', icon: I.video, title: 'Video Downloader', tr: 'Video İndirme',
    text: 'Videoları istediğin çözünürlükte (4K’ya kadar) MP4, MKV veya WEBM olarak indir. Oynatma listeleri ve altyazılar dahil.',
    live: () => { const n = jobsOf('video').filter(isPending).length; return n ? `<span class="badge running">${n} video indiriliyor</span>` : ''; },
  },
  {
    href: '#/audio', icon: I.music, title: 'Audio Downloader', tr: 'Ses ve Müzik İndirme',
    text: 'Videoların sesini ve müzikleri MP3, M4A, OPUS, FLAC veya WAV olarak, kapak resmi ve etiketleriyle indir.',
    live: () => { const n = jobsOf('audio').filter(isPending).length; return n ? `<span class="badge running">${n} ses indiriliyor</span>` : ''; },
  },
  {
    href: '#/downloads', icon: I.download, title: 'Download Manager', tr: 'İndirme Yönetimi',
    text: 'Tüm indirmelerini gör: duraklat, devam ettir, tekrar dene, dosyayı aç ya da klasörde göster.',
    live: () => {
      const done = store.jobs.filter(j => j.status === 'completed').length, fail = store.jobs.filter(j => j.status === 'failed').length;
      return (done ? `<span class="badge completed">${done} tamamlandı</span>` : '') + (fail ? `<span class="badge failed">${fail} başarısız</span>` : '');
    },
  },
];

function render(el) {
  el.innerHTML = `<div class="page">
    <div class="pagehead">
      <div class="ph-main brand"><h1 class="ph-title"><span class="ph-icon logo"><img src="/img/logo.png" alt=""></span>LR Media Downloader</h1>
        <div class="ph-sub">YouTube, Instagram, X ve 1.300’den fazla siteden video, ses ve müzik indir.</div></div>
      <div class="ph-actions home-actions">
        <a class="icon-btn home-settings" href="#/sites" title="Desteklenen siteler" aria-label="Desteklenen siteler">${I.globe}</a>
        <button class="icon-btn home-settings" data-settings title="Ayarlar" aria-label="Ayarlar">${GEAR}</button>
        <button class="acct" data-engine title="İndirme motoru ayarları"></button>
      </div>
    </div>
    <div data-setupcard></div>
    <div class="panel quick">
      ${cardHead(I.link, 'Hızlı indirme', 'Bir bağlantı yapıştır ya da şarkı / video adı yazıp ara')}
      <div class="panel-body">
        <form class="url-bar" data-quick>
          <label class="url-field">${I.link}<textarea data-url rows="1" spellcheck="false" placeholder="Bağlantı yapıştır ya da şarkı / video adı yaz"></textarea></label>
          <button type="button" class="btn lg" data-paste title="Panodan yapıştır">${I.paste}Yapıştır</button>
          <button type="button" class="btn primary lg" data-go="video">${I.video}Video</button>
          <button type="button" class="btn primary lg" data-go="audio">${I.music}Ses</button>
        </form>
        <div class="url-hint">${I.info}<span>Birden fazla bağlantıyı alt alta yapıştırarak toplu indirebilirsin. Bağlantıyı pencereye sürükleyip bırakmak ya da sayfada <b>Ctrl + V</b> yapmak da çalışır.</span></div>
      </div>
      <div data-clipslot></div>
    </div>
    <div class="modules">
      ${MODULES.map((m, i) => `<a class="module" href="${m.href}">
        <div class="card-head"><span class="card-icon">${m.icon}</span><span class="card-titles"><span class="card-title">${m.title}</span><span class="card-sub">${m.tr}</span></span><span class="go">${I.chevR}</span></div>
        <p>${m.text}</p>
        <div class="live" data-live="${i}"></div>
      </a>`).join('')}
    </div>
    <div class="panel">
      ${cardHead(I.download, 'Aktif indirmeler', 'Şu an indirilen ve sırada bekleyenler', `<a class="btn sm" href="#/downloads">Tümünü gör${I.chevR}</a>`)}
      <div data-active></div>
    </div>
  </div>`;
  $('[data-settings]', el).addEventListener('click', () => openSettings());
  $('[data-engine]', el).addEventListener('click', () => openSettings('engine'));
  const ta = $('[data-url]', el);
  const go = mode => {
    const text = ta.value.trim();
    if (!text) { ta.focus(); toast('Önce bir bağlantı yapıştır ya da arama yaz', 'err'); return; }
    const { urls } = parseInput(text);
    location.hash = `#/${mode}/u/${encodeURIComponent(urls.length ? urls.join('\n') : text)}`;
  };
  const grow = linkBox(ta, () => go('video'));
  $('[data-quick]', el).addEventListener('click', async e => {
    const b = e.target.closest('[data-go]');
    if (b) go(b.dataset.go);
    if (e.target.closest('[data-paste]')) {
      const t = await readClipboard();
      if (!t) { toast('Panoda metin yok', 'err'); return; }
      ta.value = t; grow(); ta.focus();
    }
  });
  list = new JobList({
    filter: isPending,
    empty: empty(I.download, 'Şu an indirilen bir şey yok', '<div>Yukarıya bir bağlantı yapıştırarak başla.</div>'),
  });
  list.mount($('[data-active]', el));
  update(el);
}

function engineChip() {
  const t = store.status && store.status.tools;
  let dot = 'off', text = 'Bağlanılıyor…';
  if (t) {
    if (t.busy) { dot = 'warn'; text = 'Kuruluyor' + (t.total > 0 ? ' · %' + Math.round(t.done / t.total * 100) : ''); }
    else if (t.updating) { dot = 'warn'; text = 'Güncelleniyor'; }
    else if (t.ready) { dot = ''; text = 'Hazır · yt-dlp ' + (t.ytdlp.version || ''); }
    else text = 'Kurulum gerekli';
  }
  return `<span class="ico">${I.download}</span><div><b>İndirme motoru</b><span><i class="dot ${dot}"></i>${esc(text)}</span></div>`;
}

function update(el) {
  const eng = $('[data-engine]', el);
  if (!eng) return;
  const h = engineChip();
  if (eng.innerHTML !== h) eng.innerHTML = h;
  const sc = $('[data-setupcard]', el), card = engineCard();
  if (sc.dataset.h !== card) { sc.innerHTML = card; sc.dataset.h = card; }
  const cs = $('[data-clipslot]', el), clip = clipBanner($('[data-url]', el).value.trim());
  if (cs.dataset.h !== clip) { cs.innerHTML = clip; cs.dataset.h = clip; }
  MODULES.forEach((m, i) => { const x = $(`[data-live="${i}"]`, el); if (x) { const v = m.live(); if (x.innerHTML !== v) x.innerHTML = v; x.hidden = !v; } });
}

export default {
  mount(el) {
    render(el);
    unsub = subscribe(what => { update(el); if (what === 'jobs') list.render(); });
  },
  unmount() { if (unsub) unsub(); unsub = null; list = null; },
};
