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
// A newly installed worker can start before AMWin's pipe is listening.
// Retry the version only. Never replay track metadata or issue another reload.
let starting = false;
async function announceVersion() {
  if (starting || reloading) return;
  starting = true;
  try {
    for (const delay of [0, 1000, 3000]) {
      if (delay) await new Promise(resolve => setTimeout(resolve, delay));
      if (reloading || !chrome.runtime.id || await checkVersion()) return;
      if (reloading) return;
    }
  } finally { starting = false; }
}
chrome.runtime.onStartup.addListener(announceVersion);

// Also attach to existing tabs and installed PWA windows without reloading playback.
chrome.runtime.onInstalled.addListener(async () => {
  void announceVersion();
  for (const t of await chrome.tabs.query({url:'https://music.youtube.com/*'})) {
    try { await chrome.scripting.executeScript({target:{tabId:t.id},files:['player.js']}); } catch {}
  }
});
// Ask only the sending YouTube Music document for the current video.
// No remote script, cookies, storage, session tokens, or arbitrary URLs.
function playerVideo(expected) {
  const player = document.querySelector('#movie_player');
  const data = player?.getVideoData?.();
  const title = data?.title?.replace(/\s+/g, ' ').trim();
  const base = t => t.replace(/\s+[(（](?:合作演出[：:]|feat\.?\s|ft\.?\s|featuring\s)[^()（）]+[)）]$/i,'');
  if (player?.getPlayerState?.() !== 1 || !title ||
      !(title === expected || title.endsWith(' - ' + expected) || base(title) === expected ||
        title === base(expected) || base(title).endsWith(' - ' + expected))) return '';
  return typeof data.video_id === 'string' ? data.video_id : '';
}
async function resolveVideo(message, sender) {
  if (message.id || !message.title) return message.id;
  try {
    const [item] = await chrome.scripting.executeScript({
      target:{tabId:sender.tab.id,documentIds:[sender.documentId]},
      world:'MAIN',func:playerVideo,args:[message.title]
    });
    if (item?.documentId === sender.documentId && item.frameId === 0 &&
        item.result !== message.staleId && !(Array.isArray(message.staleIds) && message.staleIds.includes(item.result)) &&
        typeof item.result === 'string' && /^[A-Za-z0-9_-]{11}$/.test(item.result)) return item.result;
  } catch {}
  return '';
}

// Supersede pending lookups on pagehide. Serialize native sends for one document
// so a slow old acknowledgement cannot put a cleared song back in the cache.
const documents = new Map();
chrome.runtime.onMessage.addListener((m,s,reply) => {
  if (s.id !== chrome.runtime.id || s.origin !== 'https://music.youtube.com' || s.frameId !== 0 ||
      !s.tab || !s.documentId) return;
  if (m?.check === true) {
    checkVersion().then(reply);
    return true;
  }
  if (typeof m?.title !== 'string' || m.title.length > 512 ||
      typeof m.id !== 'string' || !(m.id === '' || /^[A-Za-z0-9_-]{11}$/.test(m.id) && m.title)) return;
  const source = s.documentId;
  const task = {sending:documents.get(source)?.sending};
  documents.set(source, task);
  resolveVideo(m,s).then(async id => {
    if (task.sending) await task.sending;
    if (documents.get(source) !== task) return false;
    task.sending = notify({source,title:m.title,id});
    const accepted = await task.sending;
    if (accepted && id && !m.id && m.reportId === true) return {resolvedId:id};
    return accepted && m.title && !id ? 'pending' : accepted;
  }).then(reply, () => reply(false)).finally(() => {
    if (documents.get(source) === task) documents.delete(source);
  });
  return true;
});
