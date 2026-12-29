// Out-of-order updates across the worker, browser address and artwork.
const assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs');
const src=fs.readFileSync(require.resolve('../Chrome/player.js'),'utf8');
const tick=()=>new Promise(r=>setImmediate(r));
const a='1234567890A',b='1234567890B',home='https://music.youtube.com/';
async function trial(kind,field,revert,rapid=false){
 const c='1234567890C';
 let resolved=b;
 let now=0,poll,history=[];
 let meta={title:'Track',artist:'One',album:'Alpha',artwork:[]}, location={href:home};
 let bar={querySelector:()=>({textContent:meta.title}),querySelectorAll:()=>meta.artwork.map(x=>({currentSrc:x.src}))};
 const set=(id)=>{if(kind==='image')meta.artwork=[{src:'https://i.ytimg.com/vi/'+id+'/default.jpg'}];else location.href=home+'watch?v='+id};
 set(a);
 const doc={get title(){return meta.title+' | YouTube Music'},querySelector:s=>s==='ytmusic-player-bar'?bar:{paused:false},addEventListener(){}};
 let handler;
 const sender={id:'qa',origin:'https://music.youtube.com',frameId:0,tab:{id:1},documentId:'doc'};
 const runtime={id:'qa',getManifest:()=>require('../Chrome/manifest.json'),
   onMessage:{addListener:f=>handler=f},onStartup:{addListener(){}},onInstalled:{addListener(){}},
   sendMessage:m=>new Promise(r=>handler(m,sender,r)),
   async sendNativeMessage(_,m){history.push(m.id);return true}};
 const chrome={runtime,scripting:{async executeScript(){return [{documentId:'doc',frameId:0,result:resolved}]}}};
 vm.runInNewContext(fs.readFileSync(require.resolve('../Chrome/worker.js'),'utf8'),{chrome});
 vm.runInNewContext(src,{URL,location,navigator:{mediaSession:{metadata:meta}},window:{addEventListener(){}},document:doc,Date:{now:()=>now},
  chrome,
  setInterval(f,ms){if(ms===1800)poll=f},setTimeout(){},clearTimeout(){},MutationObserver:class{observe(){}disconnect(){}}});
 await tick();
 meta[field]+=' (Live)';
 async function step(){now+=1800;poll();await tick()}
 if(rapid){
   // A -> B -> C before the artwork or watch URL catches up. Even a
   // same-title worker lookup can be two selections behind.
   await step();
   assert.equal(history.at(-1),b);
   meta[field]+=' II';
   resolved=revert?a:c;
   await step();
   assert.equal(history.at(-1),revert?'':c,'two tracks behind: '+kind+' '+field);
   resolved=c;
   set(c);await step();
   assert.equal(history.at(-1),c);
   set(a);await step();
   assert.equal(history.at(-1),c);
   meta[field]=meta[field].replace(' II','');
   resolved=b;set(b);await step();
   assert.equal(history.at(-1),b);
   meta[field]=meta[field].replace(' (Live)','');
   resolved=a;set(a);await step();
   assert.equal(history.at(-1),a);
   return;
 }
 await step();await step();await step();
 set(b);await step();
 if(revert){set(a);await step();set(b);await step()}
 const middle=history.slice(1);
 meta[field]=meta[field].replace(' (Live)','');
 set(a);await step();
 console.log(kind,field,revert,history);
 assert.equal(history[0],a); assert.equal(history.at(-1),a); assert.ok(middle.length && middle.every(id=>id===b),'stale ID or missing new track');
}
(async()=>{
 for(const kind of ['image','watch'])for(const key of ['artist','title','album'])
   for(const revert of [false,true])for(const rapid of [false,true]){
     try{await trial(kind,key,revert,rapid)}
     catch(e){console.error(e.message);process.exitCode=1}
   }
})();
