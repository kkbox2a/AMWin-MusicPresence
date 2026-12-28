// Offline player + service worker. Only anonymous fixture data reaches the mock native host.
const fs=require('node:fs'), vm=require('node:vm'), assert=require('node:assert/strict');
const code=file=>fs.readFileSync(require.resolve('../Chrome/'+file+'.js'),'utf8');
const manifest=require('../Chrome/manifest.json');
const tick=()=>new Promise(r=>setImmediate(r));
const first='1234567890A', second='1234567890B';
const origin='https://music.youtube.com';
const records=[];
async function trial(mode,field,late,index) {
  let now=0, poll, receive, id=first;
  const sender={id:'qa',origin,frameId:0,tab:{id:index},documentId:'00000000-0000-4000-8000-'+String(index).padStart(12,'0')};
  const title='雨 & 星 👩‍🎤 '+index;
  const meta={title,artist:'artist1',album:'album1',artwork:[]};
  if(late) meta[field]='';
  const location={href:origin+'/'}, packets=[];
  const bar={querySelector:()=>({textContent:title}),querySelectorAll:()=>meta.artwork.map(i=>({currentSrc:i.src}))};
  const player={getPlayerState:()=>1,getVideoData:()=>({title,video_id:id})};
  const runtime={id:sender.id,getManifest:()=>manifest,onStartup:{addListener(){}},onInstalled:{addListener(){}},
    onMessage:{addListener(f){receive=f}},
    sendMessage:m=>new Promise(resolve=>receive(m,sender,resolve)),
    async sendNativeMessage(_,m){packets.push(m);return true}};
  const chrome={runtime,scripting:{async executeScript(p){
    return [{frameId:0,documentId:sender.documentId,result:p.func(...p.args)}];
  }}};
  vm.runInNewContext(code('worker'),{chrome,document:{querySelector:()=>player}});
  function setID(value) {
    id=value;
    if(mode==='url') location.href=origin+'/watch?list=example&v='+value+'#player';
    if(mode==='image') meta.artwork=[{src:'https://i.ytimg.com/vi/'+value+'/default.jpg'}];
  }
  setID(first);
  const hooks={};
  const context={chrome,URL,location,Date:{now:()=>now},navigator:{mediaSession:{metadata:meta}},
    window:{addEventListener(k,f){hooks[k]=f}},
    document:{title:title+' | YouTube Music',querySelector:s=>s==='ytmusic-player-bar'?bar:{paused:false},addEventListener(){}},
    MutationObserver:class{observe(){}disconnect(){}},
    setInterval(f,ms){if(ms===1800)poll=f},setTimeout(){},clearTimeout(){}};
  vm.runInNewContext(code('player'),context);
  await tick();
  const step=async ms=>{now+=ms;poll();await tick()};
  function expect(expected) {
    const m=packets.at(-1);
    assert.equal(m.title,title);
    assert.equal(m.id,expected);
    assert.equal(m.version,manifest.version);
    assert.ok(!('artist' in m)&&!('album' in m));
    records.push({packet:m,title,expected});
  }
  expect(first);
  meta[field]=field+'1';await step(1800);
  meta[field]='';await step(late?1800:21000);
  meta[field]=field+'2';await step(1800);
  expect('');
  setID(second);await step(2000);expect(second);
  hooks.pagehide();await tick();
  assert.equal(packets.at(-1).title,'');
  records.push({packet:packets.at(-1),title,expected:null});
}
(async()=>{
  let n=0;
  for(const mode of ['url','image','worker']) for(const field of ['artist','album']) for(const late of [false,true]){
    const label=[mode,field,late?'late':'gap'].join(' ');
    try {await trial(mode,field,late,++n);console.log(label,'PASS')}
    catch(e){console.log(label,'FAIL',e.actual,e.expected);process.exitCode=1}
  }
  if(process.argv[2]&&!process.exitCode)fs.writeFileSync(process.argv[2],JSON.stringify(records));
})();
