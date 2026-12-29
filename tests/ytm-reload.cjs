// Native host unavailable while the new worker starts. No browser or media required.
const assert = require('node:assert/strict'), fs = require('node:fs'), vm = require('node:vm');
const source = fs.readFileSync(require.resolve('../Chrome/worker.js'), 'utf8');
const version = require('../Chrome/manifest.json').version;
const flush = () => new Promise(resolve => setImmediate(resolve));
async function trial(event, results, expected, reloads = 0, overlap = false) {
  const calls = [], delays = [], queue = [];
  let startup, installed, reload = 0;
  const runtime = {
    id: 'qa', getManifest: () => ({version}),
    onStartup: {addListener(fn) { startup = fn; }},
    onInstalled: {addListener(fn) { installed = fn; }},
    onMessage: {addListener() {}},
    reload() { reload++; },
    async sendNativeMessage(host, message) {
      calls.push([host, {...message}]);
      const result = results.shift();
      if (result === 'fail') throw Error('host unavailable');
      return result;
    }
  };
  vm.runInNewContext(source, {chrome: {runtime, tabs: {query: async () => []}},
    setTimeout(fn, delay) { delays.push(delay); queue.push(fn); }});
  if (event === 'startup') startup(); else installed();
  if (overlap) startup();
  await flush();
  while (queue.length && calls.length <= 5) {queue.shift()();await flush();}
  assert.equal(calls.length, expected, event+' attempts');
  for (const [host, message] of calls) {
    assert.equal(host,'com.kkbox2a.musicpresence');
    assert.deepEqual(message,{check:true,version});
  }
  assert.equal(reload, reloads);
  assert.deepEqual(delays,[1000,3000].slice(0,expected-1));
  console.log(event,expected,'attempts',reload,'reloads PASS');
}
(async () => {
  await trial('installed',['fail',true],2);
  await trial('startup',[false,'fail',true],3);
  await trial('installed',['fail','fail','fail'],3);
  await trial('startup',[true],1);
  await trial('installed',['reload'],1,1);
  await trial('installed',['fail','reload'],2,1,true);
})().catch(e=>{console.error(e);process.exitCode=1});
