const svg = p => `<svg class="brand" viewBox="0 0 24 24" aria-hidden="true">${p}</svg>`;
const fill = 'fill="currentColor" stroke="none"';

const MARKS = {
  youtube: `<rect x="2" y="5" width="20" height="14" rx="4.5"/><path d="M10 9.3v5.4l4.6-2.7Z" fill="currentColor" stroke-width="1.2"/>`,
  ytmusic: `<circle cx="12" cy="12" r="9.5"/><circle cx="12" cy="12" r="4.8"/><path d="M10.9 10.3v3.4l2.8-1.7Z" fill="currentColor" stroke-width="1"/>`,
  x: `<path d="M4.5 4h4.3l10.7 16h-4.3Z"/><path d="M19 4l-5.5 6.3M10.5 13.7 5 20"/>`,
  instagram: `<rect x="3" y="3" width="18" height="18" rx="5.5"/><circle cx="12" cy="12" r="4.2"/><path d="M17.3 6.7h.01" stroke-width="2.6"/>`,
  tiktok: `<path d="M13.5 3v12.3a3.8 3.8 0 1 1-3.8-3.8"/><path d="M13.5 3c.4 2.7 2.4 4.7 5 4.9"/>`,
  facebook: `<circle cx="12" cy="12" r="9.5"/><path d="M15.5 7.8h-1.4c-1.4 0-2.4 1-2.4 2.4v11.3M9 13h6"/>`,
  vimeo: `<path d="M3 9.2 4.6 8c1.3-.9 2.2-.4 2.6 1.1l1.9 7.5c.4 1.4 1.3 1.6 2.2.6 2.7-3 5-6.5 5.6-8.8.6-2.3-1-3.4-3.2-2.1"/>`,
  soundcloud: `<path d="M11 18V8.5a5.5 5.5 0 0 1 7.9 3.7A3 3 0 1 1 19.5 18Z"/><path d="M2.5 14.5V17M5.3 12v6M8.1 10v8"/>`,
  twitch: `<path d="M4.5 3H20v11l-4.5 4.5H12l-3 3v-3H4.5Z"/><path d="M11 7.5V12M15.5 7.5V12"/>`,
  reddit: `<ellipse cx="12" cy="14.5" rx="8.5" ry="6"/><path d="M12 8.5 13.4 3.6l4.1 1"/><circle cx="18.8" cy="5" r="1.4"/><path d="M9 13.8h.01M15 13.8h.01" stroke-width="2.6"/><path d="M9.2 17.1c1.7 1 3.9 1 5.6 0"/>`,
  dailymotion: `<rect x="3" y="3" width="18" height="18" rx="5"/><circle cx="11" cy="13.8" r="3"/><path d="M14 7.5v9.3"/>`,
  bilibili: `<rect x="2.5" y="6.5" width="19" height="14" rx="3.5"/><path d="m7.5 2.8 2.8 3.4M16.5 2.8l-2.8 3.4M8 12.2l2.3.8M16 12.2l-2.3.8"/>`,
  bandcamp: `<path d="M2.5 17.5 8.3 6.5h13.2l-5.8 11Z" ${fill}/>`,
  mixcloud: `<path d="M3 17v-5.3a3 3 0 0 1 6 0V17M9 11.7a3 3 0 0 1 6 0V17"/><path d="M18 9.3a5.4 5.4 0 0 1 0 7.4M20.6 7a8.8 8.8 0 0 1 0 12"/>`,
  kick: `<path d="M4 3h5.5v5H11V6h2V4h2V3h5v5.5h-2v2h-2v3h2v2h2V21h-5v-1h-2v-2h-2v-2.5H9.5V21H4Z" ${fill}/>`,
  rumble: `<path d="M8.7 5.3C6.8 4.1 4.5 5.4 4.5 7.6v8.8c0 2.2 2.3 3.5 4.2 2.3l7.4-4.4c1.9-1.1 1.9-3.6 0-4.7Z"/><path d="M9 9.9v4.2l3.5-2.1Z" fill="currentColor" stroke-width="1"/>`,
  bluesky: `<path d="M12 10.6C10.4 7.6 6.8 3.7 4.3 3.7c-1.3 0-1.8 1-1.8 2.2 0 1.6.9 5 2 6 1.3 1.1 3.5 1.2 5.2.6-2.6.6-4.7 1.8-3.5 4.3 1.3 2.5 3.8 2.8 5.8-2.7 2 5.5 4.5 5.2 5.8 2.7 1.2-2.5-.9-3.7-3.5-4.3 1.7.6 3.9.5 5.2-.6 1.1-1 2-4.4 2-6 0-1.2-.5-2.2-1.8-2.2-2.5 0-6.1 3.9-7.7 6.9Z"/>`,
  pinterest: `<circle cx="12" cy="12" r="9.5"/><path d="M9.6 10.4c0-2.2 1.7-3.6 3.6-3.6 2.1 0 3.4 1.5 3.4 3.4 0 2.3-1.4 4.1-3.3 4.1-1 0-1.6-.5-1.8-1.1M12.2 10.1 9.8 21"/>`,
  tumblr: `<path d="M11 3.5v12.3c0 2 1.2 3.2 3.2 3.2H17M7.5 9H16"/>`,
  vk: `<path d="M2.5 7.5 6 16.5l3.5-9M13 7.5v9M20.5 7.5 13 12.3l7.5 4.2"/>`,
  niconico: `<rect x="3" y="7.5" width="18" height="13" rx="3"/><path d="m8.5 3 3.5 4.5L15.5 3"/>`,
  ted: `<path d="M2.5 8h5.5M5.25 8v8.5M14.5 8h-4v8.5h4M10.5 12.25h3.5M16.5 8v8.5h1.6a4.25 4.25 0 0 0 0-8.5Z"/>`,
  threads: `<path d="M16.9 8.7C16.1 6.4 14.3 5 11.9 5 8.3 5 6 7.9 6 12s2.3 7 6.1 7c3.1 0 5.3-1.7 5.3-4.2 0-2.2-1.7-3.5-4.2-3.5-2 0-3.4 1-3.4 2.4 0 1.2 1 2 2.4 2 2.5 0 3.4-2.2 3.2-5.6"/>`,
  linkedin: `<rect x="3" y="3" width="18" height="18" rx="4"/><path d="M8 10.5V17M8 7.4v.01M12 17v-6.5M12 13.4c0-1.7 1.1-2.9 2.5-2.9s2.5 1 2.5 2.7V17"/>`,
  dropbox: `<path d="m7 3.5-4.5 3 4.5 3 5-3ZM17 3.5l-5 3 5 3 4.5-3ZM2.5 12.5l4.5 3 5-3-5-3ZM21.5 12.5l-4.5 3-5-3 5-3ZM7.5 17.5l4.5 3 4.5-3"/>`,
  drive: `<path d="M8.5 3.5h7L22 14.8l-3.5 5.7h-13L2 14.8Z"/><path d="m8.5 3.5 6.8 11.3M15.5 3.5 8.7 14.8M2 14.8h20"/>`,
  globe: `<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>`,
};

const RULES = [
  ['ytmusic', /^youtubemusic/i, /(^|\.)music\.youtube\.com$/],
  ['youtube', /^youtube/i, /(^|\.)(youtube\.com|youtu\.be|youtube-nocookie\.com)$/],
  ['x', /^twitter/i, /(^|\.)(x\.com|twitter\.com)$/],
  ['instagram', /^instagram/i, /(^|\.)instagram\.com$/],
  ['tiktok', /^tiktok/i, /(^|\.)tiktok\.com$/],
  ['facebook', /^facebook/i, /(^|\.)(facebook\.com|fb\.watch|fb\.com)$/],
  ['vimeo', /^vimeo/i, /(^|\.)vimeo\.com$/],
  ['soundcloud', /^soundcloud/i, /(^|\.)soundcloud\.com$/],
  ['twitch', /^twitch/i, /(^|\.)twitch\.tv$/],
  ['reddit', /^reddit/i, /(^|\.)(reddit\.com|redd\.it)$/],
  ['dailymotion', /^dailymotion/i, /(^|\.)(dailymotion\.com|dai\.ly)$/],
  ['bilibili', /^bili/i, /(^|\.)(bilibili\.com|bilibili\.tv|b23\.tv)$/],
  ['bandcamp', /^bandcamp/i, /(^|\.)bandcamp\.com$/],
  ['mixcloud', /^mixcloud/i, /(^|\.)mixcloud\.com$/],
  ['kick', /^kick(vod|clips?)?$/i, /(^|\.)kick\.com$/],
  ['rumble', /^rumble/i, /(^|\.)rumble\.com$/],
  ['bluesky', /^bluesky/i, /(^|\.)bsky\.app$/],
  ['pinterest', /^pinterest/i, /(^|\.)(pinterest\.[a-z.]+|pin\.it)$/],
  ['tumblr', /^tumblr/i, /(^|\.)tumblr\.com$/],
  ['vk', /^vk/i, /(^|\.)(vk\.com|vkvideo\.ru|vk\.ru)$/],
  ['niconico', /^nico/i, /(^|\.)(nicovideo\.jp|nico\.ms)$/],
  ['ted', /^ted/i, /(^|\.)ted\.com$/],
  ['threads', /^threads/i, /(^|\.)threads\.(net|com)$/],
  ['linkedin', /^linkedin/i, /(^|\.)linkedin\.com$/],
  ['dropbox', /^dropbox/i, /(^|\.)dropbox\.com$/],
  ['drive', /^googledrive/i, /(^|\.)drive\.google\.com$/],
];

function hostOf(url) { try { return new URL(url).hostname.toLowerCase(); } catch (e) { return ''; } }

export function brandKey(site, url) {
  const h = hostOf(url);
  if (h) for (const [k, , host] of RULES) if (host.test(h)) return k;
  const s = String(site || '').replace(/[^a-z0-9]/gi, '');
  if (s && !/^generic$/i.test(s)) for (const [k, name] of RULES) if (name.test(s)) return k;
  return null;
}

export function brandIcon(site, url) {
  return svg(MARKS[brandKey(site, url) || 'globe']);
}

export const isYtMusic = url => /(^|\.)music\.youtube\.com$/.test(hostOf(url));
