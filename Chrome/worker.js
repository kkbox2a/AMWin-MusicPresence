// Also attach to existing tabs and installed PWA windows without reloading playback.
chrome.runtime.onInstalled.addListener(async () => {
  for (const t of await chrome.tabs.query({url:'https://music.youtube.com/*'})) {
    try { await chrome.scripting.executeScript({target:{tabId:t.id},files:['player.js']}); } catch {}
  }
});
chrome.runtime.onMessage.addListener((m,s,reply) => {
  if (s.id !== chrome.runtime.id || s.origin !== 'https://music.youtube.com' || s.frameId !== 0 ||
      !s.tab || !s.documentId || typeof m?.title !== 'string' || m.title.length > 512 ||
      typeof m.id !== 'string' || !(m.id === '' && !m.title || /^[A-Za-z0-9_-]{11}$/.test(m.id) && m.title)) return;
  chrome.runtime.sendNativeMessage('com.kkbox2a.musicpresence',
    {source:s.documentId,title:m.title,id:m.id}).then(r => reply(r === true), () => reply(false));
  return true;
});
