import { $, esc, I, api, store, emit, subscribe, loadStatus, toast, fmtBytes, confirmBox } from './core.js';

let settings = null, open = false;

export async function openSettings(focus) {
  try { settings = await api('/settings'); store.settings = settings; } catch (e) { toast(e.message, 'err'); return; }
  await loadStatus();
  open = true;
  render();
  $('#settingsModal').hidden = false;
  const body = $('#settingsBody').parentElement;
  body.scrollTop = 0;
  if (focus) {
    const sec = $(`#settingsBody [data-sec="${focus}"]`);
    if (sec) { sec.scrollIntoView({ block: 'start' }); body.scrollTop -= 70; }
  }
}

function close() { $('#settingsModal').hidden = true; open = false; }

const sw = (k, title, desc) => `<div class="set-row" data-key="${k}"><div class="tx"><b>${title}</b><span>${desc}</span></div><span class="switch ${settings[k] ? 'on' : ''}"></span></div>`;
const line = (title, desc, ctl) => `<div class="set-line"><div class="tx"><b>${title}</b><span>${desc}</span></div><div class="ctl">${ctl}</div></div>`;
const select = (key, items) => `<select class="select" data-sel="${key}">${items.map(([v, l]) => `<option value="${v}" ${settings[key] === v ? 'selected' : ''}>${l}</option>`).join('')}</select>`;

function render() {
  const s = settings, st = store.status || {};
  $('#settingsBody').innerHTML = `
    <div class="set-sec" data-sec="download">İndirme</div>
    <div class="set-line col"><div class="tx"><b>İndirme klasörü</b><span>İndirilen dosyalar buraya kaydedilir.</span></div>
      <div class="path"><code title="${esc(s.downloadDir)}">${esc(s.downloadDir)}</code><button class="btn sm" data-act="pick">${I.folder}Değiştir</button><button class="btn sm ghost" data-act="open">Aç</button></div></div>
    ${sw('subfolders', 'Türe göre alt klasör', 'Videolar “Video”, sesler “Ses” klasörüne kaydedilir.')}
    ${sw('playlistFolder', 'Oynatma listesi klasörü', 'Listeden indirilenler, liste adıyla açılan bir klasöre kaydedilir.')}
    ${line('Aynı anda indirme', 'Aynı anda çalışan en fazla indirme sayısı.', `<div class="seg" data-seg="maxConcurrent">${[1, 2, 3, 4, 5].map(n => `<button data-v="${n}" class="${s.maxConcurrent === n ? 'active' : ''}">${n}</button>`).join('')}</div>`)}
    ${line('Dosya adı', 'Kaydedilen dosyaların adlandırılması.', select('filenameTemplate', [['title', 'Başlık'], ['title_id', 'Başlık [ID]'], ['uploader_title', 'Kanal - Başlık'], ['custom', 'Özel şablon']]))}
    ${s.filenameTemplate === 'custom' ? line('Özel şablon', 'yt-dlp çıktı şablonu, ör. <code>%(uploader)s/%(title)s</code>', `<input class="input" data-text="customTemplate" value="${esc(s.customTemplate)}" placeholder="%(title)s">`) : ''}

    <div class="set-sec" data-sec="quality">Kalite ve dosya</div>
    ${sw('compatMode', 'Uyumluluk modu', 'MP4 indirirken aynı çözünürlükte H.264 / AAC seçilir, böylece her cihazda oynar.')}
    ${sw('embedThumbnail', 'Kapak resmini göm', 'Varsayılan olarak açık gelir; her indirmede ayrıca değiştirilebilir.')}
    ${sw('embedMetadata', 'Bilgileri göm', 'Başlık, kanal / sanatçı, tarih ve açıklama dosyaya yazılır.')}
    ${sw('embedChapters', 'Bölüm işaretlerini göm', 'Videodaki bölümler oynatıcıda görünür.')}
    ${sw('sponsorBlock', 'SponsorBlock', 'YouTube videolarındaki sponsorlu ve tanıtım kısımları çıkarılır.')}

    <div class="set-sec" data-sec="network">Bağlantı ve giriş</div>
    ${line('Tarayıcı çerezleri', 'Giriş gerektiren içerikler (gizli hesaplar, yaş sınırlı videolar, “bot değilim” doğrulaması) için siteye giriş yaptığın tarayıcı.',
      select('cookiesBrowser', [['', 'Kullanma'], ['firefox', 'Firefox'], ['chrome', 'Chrome'], ['edge', 'Microsoft Edge'], ['brave', 'Brave'], ['opera', 'Opera'], ['vivaldi', 'Vivaldi'], ['chromium', 'Chromium']]))}
    ${s.cookiesBrowser ? `<div class="note">${I.info}<span>Çerezler yalnızca indirme sırasında ilgili siteye gönderilir, başka bir yere aktarılmaz. Chrome ve Edge açıkken çerezleri okunamayabilir; en sorunsuz sonuç Firefox ile alınır.</span></div>` : ''}
    ${line('Hız sınırı', 'Boş bırakırsan sınır yok. Ör: 500K, 5M', `<input class="input" data-text="rateLimit" value="${esc(s.rateLimit)}" placeholder="Sınırsız">`)}
    ${line('Proxy', 'Bölgesel kısıtlamalar için. Ör: socks5://127.0.0.1:1080', `<input class="input" data-text="proxy" value="${esc(s.proxy)}" placeholder="Kullanma">`)}

    <div class="set-sec" data-sec="app">Uygulama</div>
    ${sw('clipboardWatch', 'Kopyalanan bağlantıları yakala', 'Bir bağlantı kopyaladığında panelde tek tıkla indirme önerilir.')}
    ${sw('notifications', 'Bildirimler', 'İndirme bitince ya da başarısız olunca bildirim gösterilir.')}
    ${sw('autoResume', 'Kaldığı yerden devam et', 'Uygulama açılınca yarım kalan indirmeler sürer.')}
    ${sw('startWithWindows', 'Windows ile başlat', 'Bilgisayar açılınca uygulama arka planda başlar.')}

    <div class="set-sec" data-sec="engine">İndirme motoru</div>
    ${sw('autoUpdate', 'Otomatik güncelle', 'yt-dlp günde bir kez güncellenir. Siteler sık değiştiği için açık kalması önerilir.')}
    <div data-engine>${engineBlock()}</div>
    <p class="muted" style="margin:16px 0 0;font-size:12px">LR Media Downloader ${esc(st.version || '')} · <a href="#" data-act="data" style="color:var(--blue-light)">Veri klasörünü aç</a></p>`;
}

function toolRow(name, t, what) {
  t = t || {};
  return `<div class="tool-row"><span class="${t.ready ? 'ok' : 'no'}">${t.ready ? I.check : I.x}</span><b>${name}</b>
    <code title="${esc(t.path || '')}">${t.ready ? esc(t.path) : 'Kurulu değil'} · ${what}</code><span class="v">${esc(t.version || '')}</span></div>`;
}

function engineBlock() {
  const t = (store.status && store.status.tools) || {};
  const pct = t.total > 0 ? Math.round(t.done / t.total * 100) : -1;
  return `<div class="set-info">
    ${toolRow('yt-dlp', t.ytdlp, 'indirme, 1.300+ site')}
    ${toolRow('ffmpeg', t.ffmpeg, 'birleştirme, dönüştürme')}
    ${toolRow('Deno', t.deno, 'YouTube doğrulamaları')}
    ${t.busy ? `<div class="note"><span class="spinner"></span><span>${esc(t.step || 'Kuruluyor')}${t.total > 0 ? ` · ${fmtBytes(t.done)} / ${fmtBytes(t.total)} (%${pct})` : ''}</span></div>` : ''}
    ${t.error && !t.busy ? `<div class="note err">${I.alert}<span>${esc(t.error)}</span></div>` : ''}
    ${t.updateMsg ? `<div class="note">${t.updating ? '<span class="spinner"></span>' : I.info}<span>${esc(t.updateMsg)}</span></div>` : ''}
    <div class="row">
      <div class="seg" data-seg="updateChannel"><button data-v="stable" class="${settings.updateChannel !== 'nightly' ? 'active' : ''}">Kararlı</button><button data-v="nightly" class="${settings.updateChannel === 'nightly' ? 'active' : ''}">Nightly</button></div>
      <button class="btn sm primary" data-act="update" ${t.busy || t.updating || !t.ytdlp || !t.ytdlp.ready ? 'disabled' : ''}>${I.refresh}${t.updating ? 'Güncelleniyor…' : 'Şimdi güncelle'}</button>
      <button class="btn sm" data-act="reinstall" ${t.busy || t.updating ? 'disabled' : ''}>${I.download}Araçları yeniden kur</button>
    </div>
    <div class="note" style="margin-top:12px">${I.info}<span>Bir site indirmeyi reddederse önce güncellemeyi dene. <b>Nightly</b> kanalı site değişikliklerine karşı düzeltmeleri daha erken alır.</span></div>
  </div>`;
}

async function save(patch) {
  try {
    settings = await api('/settings', 'POST', patch);
    store.settings = settings;
    emit('settings');
    render();
    return true;
  } catch (err) { toast(err.message, 'err'); render(); return false; }
}

$('#settingsModal').addEventListener('click', async e => {
  const m = $('#settingsModal');
  if (e.target === m || e.target.closest('[data-close]')) { close(); return; }
  const row = e.target.closest('.set-row');
  if (row) { save({ [row.dataset.key]: !settings[row.dataset.key] }); return; }
  const segb = e.target.closest('[data-seg] button');
  if (segb) {
    const key = segb.parentElement.dataset.seg, v = key === 'maxConcurrent' ? +segb.dataset.v : segb.dataset.v;
    if (settings[key] === v) return;
    if (await save({ [key]: v }) && key === 'updateChannel') {
      try { await api('/tools/update', 'POST', {}); toast(v === 'nightly' ? 'Nightly sürüme geçiliyor' : 'Kararlı sürüme geçiliyor'); } catch (err) { toast(err.message, 'err'); }
      loadStatus();
    }
    return;
  }
  const a = e.target.closest('[data-act]');
  if (!a) return;
  e.preventDefault();
  const act = a.dataset.act;
  if (act === 'pick') {
    try {
      const r = await api('/pick-folder', 'POST', { initial: settings.downloadDir });
      if (r.path && await save({ downloadDir: r.path })) { if (store.status) store.status.downloadDir = settings.downloadDir; toast('İndirme klasörü değiştirildi'); }
    } catch (err) { toast(err.message, 'err'); }
  }
  if (act === 'open') api('/open-folder', 'POST', {}).catch(err => toast(err.message, 'err'));
  if (act === 'data') api('/open-data', 'POST', {});
  if (act === 'update') {
    try { store.status = await api('/tools/update', 'POST', {}); emit('status'); } catch (err) { toast(err.message, 'err'); }
  }
  if (act === 'reinstall') {
    if (!await confirmBox('Araçlar yeniden kurulsun mu?', 'yt-dlp, ffmpeg ve Deno resmi sürümlerinden yeniden indirilecek (~120 MB). Sorun yaşıyorsan işe yarar.', 'Yeniden kur')) return;
    try { store.status = await api('/tools/reinstall', 'POST', {}); emit('status'); } catch (err) { toast(err.message, 'err'); }
  }
});
$('#settingsModal').addEventListener('change', e => {
  const sel = e.target.closest('[data-sel]');
  if (sel) { save({ [sel.dataset.sel]: sel.value }); return; }
  const txt = e.target.closest('[data-text]');
  if (txt && settings[txt.dataset.text] !== txt.value.trim()) save({ [txt.dataset.text]: txt.value.trim() });
});
$('#settingsModal').addEventListener('keydown', e => { if (e.key === 'Enter' && e.target.matches('[data-text]')) e.target.blur(); });
document.addEventListener('keydown', e => { if (e.key === 'Escape' && open) close(); });

subscribe(what => {
  if (!open || what !== 'status') return;
  const el = $('#settingsBody [data-engine]');
  if (!el) return;
  const h = engineBlock();
  if (el.dataset.h !== h) { el.innerHTML = h; el.dataset.h = h; }
});
