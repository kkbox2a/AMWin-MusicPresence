// Simulate content-script timing without a browser, music or native host.
const fs = require('node:fs'), vm = require('node:vm'), assert = require('node:assert/strict');
const code = fs.readFileSync(require.resolve('../Chrome/player.js'),'utf8');
const flush = () => new Promise(r => setImmediate(r));
async function trial(mode) {
  let now=0, poll, release, paused=false, name='A';
  const events=[], timers=[], hooks={};
  const image=()=> 'https://i.ytimg.com/vi/'+name.repeat(11)+'/hqdefault.jpg';
  const bar={querySelector:()=>({textContent:name}),querySelectorAll:()=>[{currentSrc:image()}]};
  const ctx={URL,location:{href:'https://music.youtube.com/'},Date:{now:()=>now},
    document:{querySelector:s=>s==='ytmusic-player-bar'?bar:{paused},addEventListener(){}},
    window:{addEventListener(n,f){hooks[n]=f}},
    navigator:{mediaSession:{get metadata(){return {title:name,artwork:[{src:image()}]}}}},
    chrome:{runtime:{id:'test',async sendMessage(m){
      events.push(m.title);
      if(events.length===1 && !mode.startsWith('pause')) await new Promise(r=>{release=r});
      if (!m.title && mode==='pause-down') return false;
      if (!m.title && events.length===2 && mode.startsWith('pause-')) {
        if (mode==='pause-reject') throw Error('disconnected');
        return false;
      }
      return true;
    }}},
    MutationObserver:class{observe(){}disconnect(){}},
    setInterval(f,ms){if(ms===1800)poll=f},
    setTimeout(f,ms){const t={f,at:now+ms};timers.push(t);return t},
    clearTimeout(t){if(t)t.cancelled=true}};
  const advance=async ms=>{now+=ms;for(const t of timers)if(!t.cancelled && t.at<=now){t.cancelled=true;t.f()}await flush()};
  vm.runInNewContext(code,ctx);await flush();
  if(mode.startsWith('pause')){
    paused=true;poll();
    for(let i=0;i<5;i++){await advance(300);poll()}
    assert.deepEqual(events,['A','']);
    await advance(7600);poll();await flush();
    assert.deepEqual(events,['A','']);
    if(mode==='pause-resume'){
      paused=false;name='B';poll();await flush();await advance(9000);poll();await flush();
      assert.deepEqual(events,['A','','B']);
      return;
    }
    for(let i=0;i<6;i++){await advance(8000);poll();await flush()}
    const expected=['A',...Array(mode==='pause'?1:mode==='pause-down'?4:2).fill('')];
    assert.deepEqual(events,expected);
    paused=false;poll();await flush();assert.deepEqual(events,[...expected,'A']);
    return;
  }
  name='B';poll();name='C';poll();
  if(mode!=='rapid') hooks.pagehide();
  if(mode==='restore') hooks.pageshow();
  release();await flush();await flush();
  assert.deepEqual(events,mode==='rapid'?['A','C']:mode==='restore'?['A','','C']:['A','']);
}
(async()=>{for(const mode of ['rapid','hidden','restore','pause','pause-false','pause-reject','pause-resume','pause-down']){
 try{await trial(mode);console.log(mode,'PASS')}catch(e){console.log(mode,'FAIL',e.actual,e.expected);process.exitCode=1}
}})();
