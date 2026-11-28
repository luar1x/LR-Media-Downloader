import { $, $$, I, api, store, subscribe, frame, setTabCount, cardHead, empty, JobList, bulk, isPending, toast } from './core.js';

const FILTERS = [
  ['all', 'Tümü', () => true],
  ['active', 'Aktif', j => isPending(j) || j.status === 'paused'],
  ['done', 'Tamamlanan', j => j.status === 'completed'],
  ['failed', 'Hatalı', j => j.status === 'failed' || j.status === 'canceled'],
];
const BULK = [
  ['resume', I.play, 'Tümünü sürdür', j => j.status === 'paused', ''],
  ['pause', I.pause, 'Tümünü duraklat', isPending, ''],
  ['retry', I.refresh, 'Hatalıları tekrar dene', j => j.status === 'failed', ''],
  ['clear', I.trash, 'Bitenleri temizle', j => j.status === 'completed' || j.status === 'canceled' || j.status === 'failed', ''],
  ['cancel', I.stop, 'Tümünü iptal et', j => isPending(j) || j.status === 'paused', 'danger'],
];

function jobPanel(body, mode) {
  const key = 'lr.dl.f.' + (mode || 'all');
  let filter = 'all', q = '';
  try { filter = sessionStorage.getItem(key) || 'all'; } catch (e) { }
  if (!FILTERS.some(f => f[0] === filter)) filter = 'all';
  const mine = () => store.jobs.filter(j => !mode || j.mode === mode);
  const title = mode === 'video' ? 'Video indirmeleri' : mode === 'audio' ? 'Ses indirmeleri' : 'İndirmeler';
  const icon = mode === 'video' ? I.video : mode === 'audio' ? I.music : I.download;

  body.innerHTML = `<div class="panel">
      ${cardHead(icon, title, 'İndirilen, sırada bekleyen ve biten dosyalar', `<span class="grow"></span><div class="ph-actions" data-bulkbar>${BULK.map(([a, ic, l, , cls]) => `<button class="btn sm ${cls}" data-bulk="${a}" hidden>${ic}${l}</button>`).join('')}</div>`)}
      <div class="dl-toolbar">
        <div class="chips">${FILTERS.map(([k, l]) => `<button class="chip ${k === filter ? 'active' : ''}" data-f="${k}">${l}<span class="n" data-n="${k}" hidden></span></button>`).join('')}</div>
        <label class="search">${I.search}<input type="search" data-q placeholder="İndirmelerde ara…"></label>
      </div>
      <div data-list></div>
    </div>`;
  const emptyFor = () => filter === 'all'
    ? empty(I.download, 'Henüz indirme yok', '<div>Bir bağlantı yapıştırıp indirmeyi başlattığında burada görünür.</div>',
      mode ? `<a class="btn primary" href="#/${mode}">${I.plus}Yeni indirme</a>` : `<a class="btn primary" href="#/video">${I.video}Video indir</a> <a class="btn" href="#/audio">${I.music}Ses indir</a>`)
    : empty(I.search, 'Bu filtrede indirme yok');
  const list = new JobList({
    filter: j => (!mode || j.mode === mode) && FILTERS.find(f => f[0] === filter)[2](j),
    query: () => q,
    empty: emptyFor(),
  });
  list.mount($('[data-list]', body));

  body.addEventListener('click', e => {
    const c = e.target.closest('.chip[data-f]');
    if (c) {
      filter = c.dataset.f;
      try { sessionStorage.setItem(key, filter); } catch (err) { }
      $$('.chip[data-f]', body).forEach(x => x.classList.toggle('active', x === c));
      list.o.empty = emptyFor();
      list.render();
      return;
    }
    const b = e.target.closest('[data-bulk]');
    if (b) bulk(b.dataset.bulk, mode);
  });
  $('[data-q]', body).addEventListener('input', e => { q = e.target.value; list.render(); });

  const counts = () => {
    const all = mine();
    FILTERS.forEach(([k, , fn]) => {
      const n = all.filter(fn).length, el = $(`[data-n="${k}"]`, body);
      if (el) { el.textContent = n; el.hidden = !n || k === 'all'; }
    });
    BULK.forEach(([a, , , fn]) => { const b = $(`[data-bulk="${a}"]`, body); if (b) b.hidden = !all.some(fn); });
  };
  counts();
  const timer = setInterval(() => list.tickLogs(), 3000);
  return {
    render() { counts(); list.render(); },
    destroy() { clearInterval(timer); },
  };
}

let unsub = null, panel = null, origin = null;
const SECTION = { video: 'Video Downloader', audio: 'Audio Downloader' };

export default {
  mount(el, params) {
    const mode = params[0] === 'video' || params[0] === 'audio' ? params[0] : null;
    const count = m => store.jobs.filter(j => (!m || j.mode === m) && isPending(j)).length;
    if (SECTION[store.prevView]) origin = store.prevView;
    else if (store.prevView !== 'downloads') origin = null;
    frame(el, {
      back: origin ? '#/' + origin : '#/', backLabel: origin ? SECTION[origin] : 'Ana Menü',
      icon: I.download, title: 'Download Manager',
      sub: 'Tüm video ve ses indirmelerin tek yerde: duraklat, sürdür, tekrar dene ya da dosyayı aç.',
      right: `<button class="btn" data-openfolder>${I.folder}İndirme klasörü</button>`,
      tabs: [
        { href: '#/downloads', label: 'Tümü', n: count(null) || null, active: !mode },
        { href: '#/downloads/video', label: 'Video', n: count('video') || null, active: mode === 'video' },
        { href: '#/downloads/audio', label: 'Ses', n: count('audio') || null, active: mode === 'audio' },
      ],
    });
    $('[data-openfolder]', el).addEventListener('click', () => api('/open-folder', 'POST', {}).catch(e => toast(e.message, 'err')));
    panel = jobPanel($('[data-body]', el), mode);
    unsub = subscribe(what => {
      if (what !== 'jobs') return;
      setTabCount(el, 0, count(null)); setTabCount(el, 1, count('video')); setTabCount(el, 2, count('audio'));
      panel.render();
    });
  },
  unmount() { if (unsub) unsub(); unsub = null; if (panel) panel.destroy(); panel = null; },
};
