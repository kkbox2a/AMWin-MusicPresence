const vm=require('node:vm'),fs=require('node:fs'),assert=require('node:assert/strict');
const code=fs.readFileSync(require.resolve('../Chrome/player.js'),'utf8');
async function trial(mode){
 const home='https://music.youtube.com/',a='1234567890A',b='ABCDEFGHIJK';
 let now=0,check,load,events=[],hooks={};
 let location={href:home+'watch?v='+a},meta={title:'Same',artist:'one',album:'A',artwork:[{src:'https://example.org/album1'}]};
 let bar={querySelector:()=>({textContent:meta.title}),querySelectorAll:()=>[]};
 let document={title:'Same | YouTube Music',querySelector:s=>s==='ytmusic-player-bar'?bar:{paused:false},addEventListener(name,fn){if(name==='loadstart')load=fn}};
 vm.runInNewContext(code,{location,URL,document,navigator:{mediaSession:{metadata:meta}},window:{addEventListener(name,fn){hooks[name]=fn}},
 chrome:{runtime:{id:'test',async sendMessage(m){events.push([now,m.title,m.id]);return true}}},
 MutationObserver:class{observe(){} disconnect(){}},setInterval(f,ms){if(ms===1800)check=f},clearTimeout(){},
 setTimeout(){}, Date:{now:()=>now}});
 const step=async t=>{now=t;check();await new Promise(r=>setImmediate(r))};
 await new Promise(r=>setImmediate(r));
 assert.deepEqual(events[0],[0,'Same',a]);
 if(mode==='ambiguous-url'){
  location.href=home+'watch?v='+a+'&v='+b;
  await step(1800);
  assert.deepEqual(events.at(-1),[1800,'Same','']);
  location.href=home+'watch?list=test&v='+b+'#player';
  await step(3600);
  assert.deepEqual(events.at(-1),[3600,'Same',b]);
  return;
 }
 if(mode==='artist-gap'||mode==='album-gap'){
  const field=mode==='artist-gap'?'artist':'album';
  meta[field]='';
  await step(900);
  meta[field]='changed';
  await step(1800);
  assert.deepEqual(events.at(-1),[1800,'Same',''],mode);
  location.href=home+'watch?v='+b;
  await step(3600);
  assert.deepEqual(events.at(-1),[3600,'Same',b]);
  return;
 }
 if(mode==='return'){
  meta.title='Same (Live)';document.title=meta.title+' | YouTube Music';
  await step(1000);
  assert.deepEqual(events.at(-1),[1000,'Same (Live)','']);
  meta.title='Same';document.title='Same | YouTube Music';
  await step(2000);
  assert.deepEqual(events.at(-1),[2000,'Same',a]);
  return;
 }
 if(mode==='variants'){
  for (const [stepNo,label] of ['Same (Live)','Same (Remix)','Same Extended','夏 & 雨 👩‍🎤'].entries()){
   const old=location.href.split('v=')[1],fresh='X123456789'+stepNo;
   meta.title=label;document.title=label+' | YouTube Music';
   await step(10000*stepNo+1000);
   assert.deepEqual(events.at(-1).slice(1),[label,''],'old watch URL attached to '+label);
   meta.artwork[0].src=bar.src='https://i.ytimg.com/vi/'+old+'/default.jpg';
   bar.querySelectorAll=()=>[{currentSrc:bar.src}];
   await step(10000*stepNo+2000);
   assert.deepEqual(events.at(-1).slice(1),[label,''],'old artwork attached to '+label);
   meta.artwork[0].src=bar.src='https://i.ytimg.com/vi/'+fresh+'/default.jpg';
   location.href=home+'watch?v='+fresh;
   await step(10000*stepNo+3000);
   assert.deepEqual(events.at(-1).slice(1),[label,fresh]);
   meta.artwork[0].src='https://example.org/album';
  }
  return;
 }
 if(mode==='restore'){
  hooks.pagehide();
  await step(22000);
  assert.deepEqual(events.slice(1),[[0,'','']]);
  hooks.pageshow();
  await step(23000);
  assert.deepEqual(events.at(-1),[22000,'Same',a]);
  return;
 }
 if(mode==='resize'){
  meta.artwork[0].src+='?size=large';
  await step(1800);
  assert.equal(events.length,1);
  return;
 }
 if(mode==='reload')load({target:{tagName:'VIDEO'}});
 meta.artist='two';meta.album='B';meta.artwork[0].src='https://example.org/album2';
 if(mode==='home')location.href=home;
 if(mode==='fresh')location.href=home+'watch?v='+b;
 await step(1800);
 location.href=home;document.title='YouTube Music';
 await step(3600);await step(21600);await step(43200);
 const expected = mode === 'fresh' ? b : '';
 assert.deepEqual(events.slice(1), [[1800,'Same',expected],[43200,'Same',expected]]);
}

{
const code=fs.readFileSync(require.resolve('../Chrome/worker.js'),'utf8');
let handler,finish,log;
const runtime={id:'qa',getManifest:()=>require('../Chrome/manifest.json'),onStartup:{addListener(){}},onInstalled:{addListener(){}},
 onMessage:{addListener(fn){handler=fn}},async sendNativeMessage(host,m){log.push([m.title,m.id]);return true}};
vm.runInNewContext(code,{chrome:{runtime,scripting:{executeScript(){return new Promise(r=>{finish=()=>r([{documentId:'doc',frameId:0,result:'ABCDEFGHIJK'}])})}}}});
const sender={id:'qa',origin:'https://music.youtube.com',frameId:0,tab:{id:3},documentId:'doc'};
let ask=m=>new Promise(r=>handler(m,sender,r));
async function ordering(){
 for(let n=1;n<=3;n++)for(const closeEarly of [false,true]){
 log=[];
 const pending=ask({title:'First',id:''});
 if(closeEarly)await ask({title:'',id:''});
 finish();await pending;
 if(!closeEarly)await ask({title:'',id:''});
 assert.deepEqual(log,closeEarly ? [['','']] : [['First','ABCDEFGHIJK'],['','']]);
 }

 log=[];
 const stale=ask({title:'Same',id:'',staleId:'ABCDEFGHIJK'});
 finish();
 assert.equal(await stale,'pending');
 assert.deepEqual(log,[['Same','']]);
}
(async()=>{
 for(const mode of ['return','variants','home','fresh','stale','reload','restore','resize','artist-gap','album-gap','ambiguous-url']) await trial(mode);
 await ordering();
 console.log('YouTube Music transitions passed');
})().catch(e=>{console.error(e);process.exitCode=1});
}
