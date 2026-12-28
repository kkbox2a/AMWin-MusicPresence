// Exercise player and worker together. No network, IPC, uploads or browser.
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const code=n=>fs.readFileSync(require.resolve('../Chrome/'+n+'.js'),'utf8');
const version=require('../Chrome/manifest.json').version;
let handler, polls, timeline=[], documentTitle='首頁', id='', title='A & 星 👩‍🎤', label=title, artist='one';
const sender={id:'qa',origin:'https://music.youtube.com',frameId:0,tab:{id:7},documentId:'a'};
const runtime={id:'qa',getManifest:()=>({version}),onStartup:{addListener(){}},onInstalled:{addListener(){}},
 onMessage:{addListener(f){handler=f}},async sendNativeMessage(_,packet){timeline.push({time:Date.now(),...packet});return true}};
const fakePlayer={getPlayerState:()=>1,getVideoData:()=>({title:documentTitle,video_id:id})};
const chrome={runtime,scripting:{async executeScript(p){
 assert.equal(p.target.documentIds[0],sender.documentId);
 return [{documentId:sender.documentId,frameId:0,result:p.func(...p.args)}]
}}};
vm.runInNewContext(code('worker'),{chrome,document:{querySelector:()=>fakePlayer}});
runtime.sendMessage=m=>new Promise(resolve=>handler(m,sender,resolve));
const bar={querySelector:()=>({textContent:label}),querySelectorAll:()=>[]};
const context={URL,chrome,location:{href:sender.origin+'/'},window:{addEventListener(){}},
 document:{title:'YouTube Music',querySelector:s=>s==='ytmusic-player-bar'?bar:{paused:false},addEventListener(){}},
 navigator:{mediaSession:{get metadata(){return {title,artist,album:'A',artwork:[]}}}},
 MutationObserver:class{observe(){}disconnect(){}},setTimeout,clearTimeout,
 setInterval(f,ms){if(ms===1800)polls=f}};
const tick=()=>new Promise(r=>setImmediate(r));
(async()=>{
 vm.runInNewContext(code('player'),context);
 await tick();const start=timeline[0].time;
 if(!process.argv.includes('--quick')) {
 for(let n=0;n<28;n++){await new Promise(r=>setTimeout(r,1000));polls();await tick()}
 assert.ok(timeline.at(-1).time-start>=20000);
 assert.ok(timeline.every(m=>m.title===title && m.id==='' && m.version===version));
 console.log('missing ID heartbeat ms',timeline.map(m=>m.time-start));
 }
 title='Song';label='Song (合作演出：Artist)';documentTitle=label;id='1234567890A';polls();await tick();
 assert.equal(timeline.at(-1).id,id);
 console.log('collaboration suffix PASS');
 title=label='Song (Live)';polls();await tick();
 assert.equal(timeline.at(-1).id,'');
 documentTitle=title;id='ABCDEFGHIJK';await new Promise(r=>setTimeout(r,1100));
 assert.equal(timeline.at(-1).id,id);
 console.log('late ID after live version PASS');
 // Simulate a heartbeat while artist metadata is temporarily empty.
 context.Date={now:()=>Date.now()+21000};
 artist='';polls();await tick();
 assert.equal(timeline.at(-1).id,id);
 artist='two';polls();await tick();
 assert.equal(timeline.at(-1).id,'','worker must reject the previous artist ID');
 id='ABCDEFGHIJ2';await new Promise(r=>setTimeout(r,1100));
 assert.equal(timeline.at(-1).id,id);
 assert.ok(timeline.every(m=>!('artist' in m) && !('album' in m)));
 console.log('same title, new artist after worker lookup PASS');
})().catch(e=>{console.error(e);process.exitCode=1});
