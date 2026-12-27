const vm = require('node:vm');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const code = fs.readFileSync('Chrome/player.js','utf8');
function exercise(title, href, id, paused=false, barTitle='Song') {
  const src = id ? 'https://i.ytimg.com/vi/'+id+'/hqdefault.jpg' : 'https://example.org/album';
  const sent = [];
  const bar = {querySelector:()=>({textContent:barTitle}),querySelectorAll:()=>[{currentSrc:src}]};
  vm.runInNewContext(code,{
    location:{href},URL, document:{title,querySelector:k=>k==='ytmusic-player-bar'?bar:{paused},addEventListener(){}},
    navigator:{mediaSession:{metadata:{title:'Song',artwork:[{src}]}}},
    window:{addEventListener(){}}, chrome:{runtime:{id:'test',async sendMessage(msg){if (msg.title) sent.push([msg.title,msg.id]);return true;}}},
    MutationObserver:class{observe(){} disconnect(){}},setInterval(){},clearTimeout(){}
  });
  return sent;
}
const home='https://music.youtube.com/',id='1234567890A';
for(const title of ['YouTube Music','Song | YouTube Music','']) {
  assert.deepEqual(exercise(title,home,id),[['Song',id]]);
  assert.deepEqual(exercise(title,home,null),[['Song','']]);
}
assert.deepEqual(exercise('Song | YouTube Music',home+'watch?v='+id,id),[['Song',id]]);
assert.deepEqual(exercise('YouTube Music',home,id,true),[]);
assert.deepEqual(exercise('YouTube Music',home,id,false,'Previous'),[]);
const context = {chrome:{runtime:{getManifest:()=>({version:'1'}), onStartup:{addListener(){}},
  onInstalled:{addListener(){}}, onMessage:{addListener(){}}}}};
vm.runInNewContext(fs.readFileSync('Chrome/worker.js','utf8'),context);
let title='Song';
context.document={querySelector:()=>({getVideoData:()=>({title,video_id:id}),getPlayerState:()=>1})};
assert.equal(context.playerVideo('Song'),id);
title='Song (合作演出：Flo Rida)';
assert.equal(context.playerVideo('Song'),id);
assert.deepEqual(exercise('YouTube Music',home,id,false,title),[['Song',id]]);
for(const label of ['Song (Live)','Song (Remix)','Song Extended']){
  assert.deepEqual(exercise('YouTube Music',home,id,false,label),[]);
}
title='Next';
assert.equal(context.playerVideo('Song'),'');
console.log('YouTube Music foreground, homepage, no ID, pause, track mismatch passed');
