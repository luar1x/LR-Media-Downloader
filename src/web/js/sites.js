import { $, esc, I, api, frame, cardHead, empty, norm, engineReady, subscribe } from './core.js';
import { brandKey, brandIcon } from './brands.js';

const POPULAR = [
  ['YouTube', 'youtube', 'Video, Shorts, canlı yayın, liste, kanal'],
  ['YouTube Music', 'youtube', 'Şarkı, albüm, çalma listesi'],
  ['Instagram', 'instagram', 'Reels, gönderi, hikâye'],
  ['X (Twitter)', 'twitter', 'Gönderi videoları, Spaces'],
  ['TikTok', 'tiktok', 'Video, profil'],
  ['Facebook', 'facebook', 'Video, Reels, canlı yayın'],
  ['Twitch', 'twitch', 'Yayın kaydı, klip'],
  ['Vimeo', 'vimeo', 'Video, kanal, albüm'],
  ['SoundCloud', 'soundcloud', 'Parça, set, profil'],
  ['Reddit', 'reddit', 'Gönderi videoları'],
  ['Dailymotion', 'dailymotion', 'Video, oynatma listesi'],
  ['Bilibili', 'bilibili', 'Video, liste'],
  ['Bandcamp', 'bandcamp', 'Parça, albüm'],
  ['Mixcloud', 'mixcloud', 'Miks, profil'],
  ['Kick', 'kick', 'Yayın, klip'],
  ['Rumble', 'rumble', 'Video, kanal'],
  ['Bluesky', 'bluesky', 'Gönderi videoları'],
  ['Pinterest', 'pinterest', 'Video pinler'],
  ['Tumblr', 'tumblr', 'Gönderi videoları'],
  ['VK', 'vk', 'Video, klip'],
  ['Streamable', 'streamable', 'Video'],
  ['Niconico', 'niconico', 'Video, liste'],
  ['Odysee', 'lbry', 'Video, kanal'],
  ['TED', 'ted', 'Konuşmalar'],
];

let data = null, q = '', unsub = null, cache = null;

function groups() {
  if (cache && cache.data === data) return cache.list;
  const map = new Map();
  for (const [name, broken] of data.names) {
    const base = name.split(':')[0];
    const key = norm(base);
    if (key === 'generic') continue;
    const g = map.get(key) || { name: base, subs: 0, broken: true };
    if (name.includes(':')) g.subs++; else g.name = base;
    if (!broken) g.broken = false;
    map.set(key, g);
  }
  const coll = new Intl.Collator('tr');
  const list = [...map.values()].sort((a, b) => coll.compare(a.name, b.name));
  for (const g of list) {
    g.key = norm(g.name);
    g.html = `<div class="${g.broken ? 'broken' : ''}" title="${g.broken ? 'Şu an çalışmıyor olarak işaretli' : ''}">${siteMark(g.name)}${esc(g.name)}${g.subs ? `<span class="sub">+${g.subs}</span>` : ''}</div>`;
  }
  cache = { data, list, have: [...new Set(data.names.map(([n]) => norm(n.split(':')[0])))], all: `<div class="site-list">${list.map(g => g.html).join('')}</div>` };
  return list;
}

function renderPopular(el) {
  if (data && data.names) groups();
  const have = data && data.names ? cache.have : null;
  el.innerHTML = POPULAR.map(([name, key, what]) => {
    const ok = !have || have.some(h => h.startsWith(key));
    const mark = brandIcon(name === 'YouTube Music' ? 'YoutubeMusic' : key);
    return `<div class="pop" ${ok ? '' : 'style="opacity:.45" title="Bu sürümde bulunamadı"'}><span class="av">${mark}</span><div><b>${esc(name)}</b><span>${esc(what)}</span></div></div>`;
  }).join('');
}

const siteMark = name => brandKey(name) ? brandIcon(name) : brandIcon('').replace('class="brand"', 'class="brand other"');

function renderList(root) {
  const el = $('[data-list]', root), cnt = $('[data-count]', root);
  if (!data) { el.innerHTML = `<div class="loading-line"><span class="spinner"></span>Site listesi alınıyor…</div>`; return; }
  if (data.error) { el.innerHTML = empty(I.alert, 'Site listesi alınamadı', `<div>${esc(data.error)}</div>`); return; }
  const all = groups();
  const nq = norm(q.trim());
  const list = nq ? all.filter(g => g.key.includes(nq)) : all;
  cnt.textContent = nq ? `${list.length} / ${all.length} site` : `${all.length} site · ${data.names.length} çıkarıcı`;
  el.innerHTML = list.length
    ? (nq ? `<div class="site-list">${list.map(g => g.html).join('')}</div>` : cache.all)
    : empty(I.search, 'Eşleşen site yok', '<div>Listede yoksa bile sayfadaki gömülü video çoğu zaman “genel” yöntemle indirilebilir. Bağlantıyı yapıştırıp dene.</div>');
}

let loading = false;
async function load(root) {
  if ((data && !data.error) || loading) return;
  if (!engineReady()) { data = null; renderList(root); return; }
  loading = true;
  try { data = await api('/sites'); } catch (e) { data = { error: e.message }; }
  loading = false;
  if (!root.isConnected) return;
  const total = data && data.names ? groups().length : 0;
  const sub = $('.ph-sub', root);
  if (sub && total) sub.textContent = `İndirme motoru yt-dlp ${data.version} ile ${total.toLocaleString('tr-TR')} site ve platform desteklenir. Liste, motor güncellendikçe büyür.`;
  renderPopular($('[data-pop]', root));
  renderList(root);
}

export default {
  mount(el) {
    if (data && data.error) data = null;
    const body = frame(el, {
      icon: I.globe, title: 'Desteklenen siteler',
      sub: 'İndirme motoru yt-dlp ile 1.300’den fazla site ve platform desteklenir. Liste, motor güncellendikçe büyür.',
    });
    body.innerHTML = `
      <div class="panel">${cardHead(I.spark, 'Popüler platformlar', 'En çok kullanılanlar')}<div class="panel-body"><div class="pop-grid" data-pop></div></div></div>
      <div class="card info-card"><span class="card-icon blue">${I.info}</span><span><b>Listede olmayan siteler:</b> Sayfaya gömülü videolar ve doğrudan medya bağlantıları (.mp4, .m3u8, .mp3…) genel yöntemle indirilebilir. Giriş gerektiren içerikler için Ayarlar → Bağlantı ve giriş bölümünden tarayıcı çerezlerini seç.</span></div>
      <div class="panel">
        ${cardHead(I.list, 'Tüm siteler', '<span data-count></span>')}
        <div class="pl-toolbar"><label class="search">${I.search}<input type="search" data-q placeholder="Site ara… (ör. vimeo, twitch)" value="${esc(q)}"></label></div>
        <div data-list></div>
      </div>`;
    renderPopular($('[data-pop]', body));
    $('[data-q]', body).addEventListener('input', e => { q = e.target.value; renderList(el); });
    renderList(el);
    load(el);
    unsub = subscribe(what => { if (what === 'status' && !data && engineReady()) load(el); });
  },
  unmount() { if (unsub) unsub(); unsub = null; },
};
