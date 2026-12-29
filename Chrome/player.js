(() => {
  if (globalThis.amwinYtm) return;
  globalThis.amwinYtm = true;
  const clean = s => (s || '').replace(/\s+/g, ' ').trim();
  function videoId(src) {
    try {
      const u = new URL(src);
      if (u.origin !== 'https://i.ytimg.com' || u.username || u.password) return null;
      return /^\/vi(?:_webp)?\/([A-Za-z0-9_-]{11})\//.exec(u.pathname)?.[1] ?? null;
    } catch { return null; }
  }
  let confirmed, retired = [], suspended = false;
  // Missing metadata during a transition must not erase the last known
  // artist or album for this video, including IDs resolved by the worker.
  function remember({song, artist, album}, id, loading=false) {
    const previous = confirmed?.id === id && confirmed.song === song ? confirmed : undefined;
    confirmed = {song, artist:artist || previous?.artist, album:album || previous?.album, id, loading};
    // Artwork and the watch URL may briefly revert after a worker lookup
    // or a fresh page update. An actual return can reuse its own ID.
    if (retired.some(t => t.id === id)) retired = retired.filter(t => t.id !== id);
    return {title:song, id};
  }
  function track() {
    const bar = document.querySelector('ytmusic-player-bar');
    const media = navigator.mediaSession?.metadata;
    const video = document.querySelector('video.html5-main-video') || document.querySelector('video');
    if (!bar || !media || !video || video.paused || video.ended) return null;
    const title = clean(bar.querySelector('.title')?.textContent);
    const song = clean(media.title);
    const base = t => t.replace(/\s+[(（](?:合作演出[：:]|feat\.?\s|ft\.?\s|featuring\s)[^()（）]+[)）]$/i,'');
    if (!song || song.length > 512 || !(title === song || title.endsWith(' - ' + song) ||
        base(title) === song || title === base(song) || base(title).endsWith(' - ' + song))) return null;
    const artist = clean(media.artist), album = clean(media.album);
    // Artwork size changes and late metadata do not establish a new track.
    if (confirmed && (confirmed.song !== song ||
        (artist && confirmed.artist && artist !== confirmed.artist) ||
        (album && confirmed.album && album !== confirmed.album))) {
      // Rapid skips can leave both artwork and URL several tracks behind.
      // Keep only a small document-local history, never a playback log.
      retired.unshift(confirmed);
      if (retired.length > 4) retired.pop();
      confirmed = null;
    }
    // A worker lookup can finish before artist or album metadata arrives.
    // Fill missing fields even when the next native heartbeat is not due.
    if (confirmed) {
      confirmed.artist ||= artist;
      confirmed.album ||= album;
    }
    const stale = retired.filter(t => t.song !== song ||
      (t.artist && artist !== t.artist) || (t.album && album !== t.album)).map(t => t.id);
    const ids = new Set(media.artwork.map(i => videoId(i.src)).filter(Boolean));
    for (const image of bar.querySelectorAll('img')) {
      const id = videoId(image.currentSrc);
      if (id && !stale.includes(id) && ids.has(id) && ids.size === 1) return remember({song, artist, album}, id);
    }
    // Album art on other Google image hosts may not contain a video ID.
    const watch = new URL(location.href);
    const videos = watch.searchParams.getAll('v');
    const id = videos.length === 1 ? videos[0] : null;
    if (!stale.includes(id) && watch.pathname === '/watch' && /^[\w-]{11}$/.test(id || '') &&
        ids.size === 0 && clean(document.title) === title + ' | YouTube Music') {
      return remember({song, artist, album}, id);
    }
    if (confirmed && !confirmed.loading && !videos.length && ids.size === 0) return {title:song, id:confirmed.id};
    // A playing track can have album artwork but no trusted video URL.
    return {title:song, id:'', staleId:stale[0], staleIds:stale.length > 1 ? stale : undefined};
  }
  let bar, last = '', due = 0, busy = false, dirty = false, wake, retries = 0;
  const observer = new MutationObserver(check);
  function check() {
    if (suspended) return;
    if (!chrome.runtime?.id) { observer.disconnect(); clearInterval(timer); return; }
    const node = document.querySelector('ytmusic-player-bar');
    if (node !== bar) {
      observer.disconnect(); bar = node;
      if (node) observer.observe(node, {subtree:true, childList:true, characterData:true,
        attributes:true, attributeFilter:['title','src','srcset']});
    }
    if (busy) { dirty = true; return; }
    const song = track();
    const message = song || {title:'', id:''};
    const key = JSON.stringify(message);
    if (song && wake !== undefined) {
      clearTimeout(wake);
      wake = undefined;
    }
    if (!last && !song) return;
    if (key === last && Date.now() < due) return;
    // Coalesce transient mismatches while title, player image and media session change.
    if (!song && last && key !== last) {
      // Mutations while paused must not keep postponing the first deadline.
      if (wake === undefined) wake = setTimeout(() => {
        wake = undefined;
        if (suspended) return;
        if (track()) check();
        else send(message, key);
      }, 1200);
    } else send(message, key);
  }
  function send(message, key) {
    if (suspended || !chrome.runtime?.id || busy) return;
    if (last !== key) retries = 0;
    busy = true; last = key;
    const meta = navigator.mediaSession?.metadata;
    const identity = {song:message.title, artist:clean(meta?.artist), album:clean(meta?.album)};
    const lookup = message.title && !message.id;
    function retryClear() {
      // A failed native clear can leave the previous track cached. Limit
      // retries while paused. The regular poll re-reads playback first.
      due = retries < 3 ? Date.now() + [8000, 16000, 24000][retries++] : Infinity;
    }
    chrome.runtime.sendMessage(lookup ? {...message, reportId:true} : message).then(ok => {
      // Remember worker-only IDs for exclusion on an artist/album change.
      // Never use them as homepage evidence or send artist metadata to Chrome.
      if (lookup && !suspended && last === key && typeof ok?.resolvedId === 'string' &&
          /^[A-Za-z0-9_-]{11}$/.test(ok.resolvedId)) {
        remember(identity, ok.resolvedId, true);
        retries = 0;
      }
      if (ok === 'pending' && retries < 3) {
        const wait = [800, 1600, 3200][retries++];
        due = Date.now() + wait;
        setTimeout(check, wait + 10);
        return;
      }
      if (!message.title && ok !== true) return retryClear();
      if (ok === true) retries = 0;
      due = message.title ? Date.now() + (ok ? 20000 : 8000) : Infinity;
    }, () => {
      if (!message.title) return retryClear();
      due = Date.now() + 15000;
    }).finally(() => {
      busy = false;
      // Changes observed during a slow native acknowledgement are coalesced.
      // Re-read the current player, never replay a queued payload.
      if (dirty) { dirty = false; check(); }
    });
  }
  // Active playback already reports the worker version with every heartbeat.
  // Paused tabs can pick up an update without sending any song metadata.
  function checkVersion() {
    if (!chrome.runtime?.id) { clearInterval(idle); return; }
    if (!track()) chrome.runtime.sendMessage({check:true}).catch(() => {});
  }
  const idle = setInterval(checkVersion, 120000);
  checkVersion();
  const timer = setInterval(check, 1800);
  document.addEventListener('visibilitychange', () => { if (last && !document.hidden) due = 0; check(); });
  // During reload retain the old identity for comparison, but disable homepage reuse.
  document.addEventListener('loadstart', e => { if (e.target?.tagName === 'VIDEO' && confirmed) confirmed.loading = true; }, true);
  window.addEventListener('pagehide', () => {
    suspended = true;
    dirty = false;
    clearTimeout(wake);
    wake = undefined;
    confirmed = undefined;
    retired = [];
    if (chrome.runtime?.id && last) chrome.runtime.sendMessage({title:'',id:''}).catch(() => {});
    last = '';
  });
  window.addEventListener('pageshow', () => { suspended = false; check(); });
  check();
})();
