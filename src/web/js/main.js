import { $, store, startPolling, parseInput } from './core.js';
import home from './home.js';
import { section } from './download.js';
import downloads from './downloads.js';
import sites from './sites.js';
import './settings.js';

const views = { home, video: section('video'), audio: section('audio'), downloads, sites };
let current = null, currentName = 'home';

function parse() {
  const parts = location.hash.replace(/^#\/?/, '').split('/').filter(Boolean);
  const name = views[parts[0]] ? parts[0] : 'home';
  return { name, params: parts.slice(1) };
}

function route() {
  const { name, params } = parse();
  if (current && current.unmount) current.unmount();
  const el = $('#view');
  el.innerHTML = '';
  store.prevView = currentName;
  current = views[name];
  currentName = name;
  current.mount(el, params);
  window.scrollTo(0, 0);
}

function take(text) {
  const { urls, query } = parseInput(text);
  if (!urls.length) return false;
  const joined = urls.join('\n');
  if ((currentName === 'video' || currentName === 'audio') && current.take) current.take(joined);
  else location.hash = '#/video/u/' + encodeURIComponent(joined);
  return true;
}

window.addEventListener('hashchange', route);
document.addEventListener('keydown', e => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'f') {
    const s = $('#view input[data-q], #view input[data-plq], #view textarea[data-url]');
    if (s) { e.preventDefault(); s.focus(); s.select(); }
  }
  if (e.altKey && e.key === 'ArrowLeft') {
    const b = $('#view [data-back-btn]');
    if (b) { e.preventDefault(); b.click(); }
  }
});
document.addEventListener('paste', e => {
  const t = e.target;
  if (t && (t.tagName === 'INPUT' || t.tagName === 'TEXTAREA' || t.isContentEditable)) return;
  const text = e.clipboardData && e.clipboardData.getData('text');
  if (text && take(text)) e.preventDefault();
});

let dragDepth = 0;
const hint = $('#dropHint');
const hasLink = e => e.dataTransfer && [...e.dataTransfer.types].some(t => t === 'text/uri-list' || t === 'text/plain');
document.addEventListener('dragenter', e => { if (!hasLink(e)) return; dragDepth++; hint.hidden = false; });
document.addEventListener('dragleave', () => { if (--dragDepth <= 0) { dragDepth = 0; hint.hidden = true; } });
document.addEventListener('dragover', e => { e.preventDefault(); if (!hasLink(e) && e.dataTransfer) e.dataTransfer.dropEffect = 'none'; });
document.addEventListener('drop', e => {
  dragDepth = 0; hint.hidden = true;
  if (!e.dataTransfer) return;
  e.preventDefault();
  const text = e.dataTransfer.getData('text/uri-list') || e.dataTransfer.getData('text/plain');
  if (text) take(text.split('\n').filter(l => !l.startsWith('#')).join('\n'));
});

route();
startPolling();
