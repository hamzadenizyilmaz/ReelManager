import { test } from 'node:test';
import assert from 'node:assert/strict';
import { api, ApiError } from '../src/services/api.ts';

globalThis.localStorage = {getItem: () => 'tr'};
globalThis.window = new EventTarget();
test('cookie request includes client marker, language and payload', async () => {
  globalThis.fetch = async (path, options) => {
    assert.equal(path, '/api/stock/in');
    assert.equal(options.method, 'POST');
    assert.equal(options.credentials, 'include');
    assert.equal(options.headers['Accept-Language'], 'tr');
    assert.equal(options.headers['X-ReelManager-Client'], 'web');
    assert.deepEqual(JSON.parse(options.body), {quantity: 3});
    return Response.json({success:true,data:{id:7}});
  };
  assert.deepEqual(await api.post('/api/stock/in',{quantity:3}),{id:7});
});
test('errors retain code, correlation and detail', async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({code:'INSUFFICIENT_STOCK',correlationId:'trace',detail:'Stok yetersiz.'}),
    {status:409,headers:{'Content-Type':'application/problem+json'}});
  await assert.rejects(api.get('/api/stock'),err=>err instanceof ApiError && err.status===409 &&
    err.message==='Stok yetersiz.' && err.correlationId==='trace' && err.code==='INSUFFICIENT_STOCK');
});
test('401 clears the session', async () => {
  let count=0;
  window.addEventListener('rm:unauthorized',()=>count++,{once:true});
  globalThis.fetch = async () => new Response('',{status:401});
  await assert.rejects(api.get('/api/account'),ApiError);
  assert.equal(count,1);
});
test('SPA HTML, invalid JSON and reported failures cannot become successes', async () => {
  for(const response of [new Response('<html>'),new Response('{',{headers:{'content-type':'application/json'}}),Response.json({success:false})]){
    globalThis.fetch=async()=>response;
    await assert.rejects(api.post('/api/components',{}),ApiError);
  }
});
test('pre-cancelled requests preserve cancellation', async () => {
  globalThis.fetch=async (_,opts)=>{opts.signal.throwIfAborted();};
  await assert.rejects(api.get('/api/stock',AbortSignal.abort()),{name:'AbortError'});
});
test('204 responses have no JSON body', async () => {
  globalThis.fetch=async()=>new Response(null,{status:204});
  assert.equal(await api.delete('/api/api-keys/1'),null);
});

test('multipart requests preserve the browser boundary and file', async () => {
  const form = new FormData();
  form.set('file',new Blob(['x']),'parts.csv');
  globalThis.fetch=async (_,opts)=>{
    assert.ok(!('Content-Type' in opts.headers));
    assert.equal(opts.body,form);
    return Response.json({success:true,data:{imported:1}});
  };
  assert.equal((await api.post('/api/import/components',form)).imported,1);
});
