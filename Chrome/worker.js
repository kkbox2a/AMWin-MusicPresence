const version = chrome.runtime.getManifest().version;
let reloading = false;
async function notify(payload) {
  try {
    const result = await chrome.runtime.sendNativeMessage('com.kkbox2a.musicpresence',
      {...payload, version});
    if (result === 'reload' && !reloading) {
      reloading = true;
      chrome.runtime.reload();
    }
    return result === true;
  } catch { return false; }
}
const checkVersion = () => notify({check:true});
chrome.runtime.onStartup.addListener(checkVersion);

// Also attach to existing tabs and installed PWA windows without reloading playback.
chrome.runtime.onInstalled.addListener(async () => {
  void checkVersion();
  for (const t of await chrome.tabs.query({url:'https://music.youtube.com/*'})) {
    try { await chrome.scripting.executeScript({target:{tabId:t.id},files:['player.js']}); } catch {}
  }
});
chrome.runtime.onMessage.addListener((m,s,reply) => {
  if (s.id !== chrome.runtime.id || s.origin !== 'https://music.youtube.com' || s.frameId !== 0 ||
      !s.tab || !s.documentId) return;
  if (m?.check === true) {
    checkVersion().then(reply);
    return true;
  }
  if (typeof m?.title !== 'string' || m.title.length > 512 ||
      typeof m.id !== 'string' || !(m.id === '' && !m.title || /^[A-Za-z0-9_-]{11}$/.test(m.id) && m.title)) return;
  notify({source:s.documentId,title:m.title,id:m.id}).then(reply);
  return true;
});
