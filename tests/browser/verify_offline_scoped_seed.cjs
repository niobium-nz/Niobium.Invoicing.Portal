'use strict';
// Intercept the actual optional TEST seed script, no browser, live service,
// client credentials, local user data or external requests.
const {readFileSync} = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');
const assert = require('node:assert/strict');
const source = readFileSync(path.join(__dirname,'verify_test_scoped_items.py'),'utf8');
const match = source.match(/SEED_FIXTURE_SCRIPT = '''([\s\S]*?)'''/);
assert.ok(match,'Missing exact synthetic seed script');
const owner='11111111-1111-4111-8111-111111111111';
const app='22222222-2222-4222-8222-222222222222';
const billee='33333333-3333-4333-8333-333333333333';
const input={api:'https://fixture.invalid',owner,app,billee,invoice:123456,created:'2026-01-01T00:00:00Z',marker:'fictional'};
const details={name:'Synthetic Portal billee',culture:'en-NZ',currency:'NZD',timeZone:'Pacific/Auckland',country:'NZ'};
const version='fictional-version';
const response=(status,body,cache='no-store')=>({status,headers:{get:()=>cache},json:async()=>body});
const create=()=>response(200,{billeeId:billee,version});
const lookup=()=>response(200,{billeeId:billee,version,details});
const issued=()=>response(200,{});
function fixture(replies,claims={sid:owner,groupsid:app}) {
  const requests=[];
  const token='fictional.'+Buffer.from(JSON.stringify(claims)).toString('base64url')+'.fixture';
  const run=vm.runInNewContext('('+match[1]+')',{
    atob,localStorage:{getItem:name=>name==='accessToken'?token:null},
    fetch:async(url,options)=>{
      assert.equal(new URL(url).origin,input.api);
      assert.equal(options.method,'POST');
      assert.equal(options.cache,'no-store');
      assert.equal(options.redirect,'error');
      assert.equal(options.headers['Content-Type'],'application/json');
      const index=requests.length;
      requests.push({path:new URL(url).pathname,body:JSON.parse(options.body)});
      assert.ok(index<replies.length,'Unexpected additional request');
      const value=replies[index];
      if(value instanceof Error) throw value;
      return value;
    }
  });
  return {requests,run:()=>run(input)};
}
const paths=f=>f.requests.map(r=>r.path);
test('one exact owned create and version lookup before existing no-notify invoice',async()=>{
  const f=fixture([create(),lookup(),issued()]);
  const result=await f.run();
  assert.deepEqual(JSON.parse(JSON.stringify(result)),{create:200,lookup:200,issued:200});
  assert.deepEqual(paths(f),['/billees/create','/billees/get','/invoices']);
  assert.deepEqual(f.requests[0].body,{billeeId:billee,details});
  assert.deepEqual(f.requests[1].body,{billeeId:billee});
  assert.equal(f.requests[2].body.billerID,owner);
  assert.equal(f.requests[2].body.tenant,app);
  assert.equal(f.requests[2].body.billeeID,billee);
  assert.equal(f.requests[2].body.notifyBillee,false);
});
test('definite and uncertain create failure never reads or issues',async()=>{
  const rejected=fixture([response(409,{})]);
  assert.equal((await rejected.run()).create,409);
  assert.deepEqual(paths(rejected),['/billees/create']);
  const uncertain=fixture([new Error('fictional transport failure')]);
  await assert.rejects(uncertain.run());
  assert.deepEqual(paths(uncertain),['/billees/create']);
});
test('invalid create receipt or response contract is not accepted',async()=>{
  for(const reply of [response(200,{billeeId:owner,version}),
                       response(200,{billeeId:billee,version:'*'}),
                       response(200,{billeeId:billee,version:' '}),
                       response(200,{billeeId:billee,version,disabledAt:'fictional'}),
                       response(200,{billeeId:billee,version},'public')]) {
    const f=fixture([reply]);
    await assert.rejects(f.run());
    assert.deepEqual(paths(f),['/billees/create']);
  }
});
test('unconfirmed or changed readback never issues or retries',async()=>{
  const rejected=fixture([create(),response(404,{})]);
  assert.equal((await rejected.run()).lookup,404);
  assert.deepEqual(paths(rejected),['/billees/create','/billees/get']);
  for(const reply of [new Error('fictional lost read'),
                       response(200,{billeeId:owner,version,details}),
                       response(200,{billeeId:billee,version:'other',details}),
                       response(200,{billeeId:billee,version,details:{...details,country:'AU'}}),
                       response(200,{billeeId:billee,version,details,disabledAt:'fictional'})]) {
    const f=fixture([create(),reply]);
    await assert.rejects(f.run());
    assert.deepEqual(paths(f),['/billees/create','/billees/get']);
  }
});
test('wrong synthetic owner or group does not dispatch any request',async()=>{
  for(const claims of [{sid:app,groupsid:app},{sid:owner,groupsid:billee}]) {
    const f=fixture([],claims);
    await assert.rejects(f.run());
    assert.deepEqual(paths(f),[]);
  }
});
test('uncertain existing invoice submission is not retried',async()=>{
  const f=fixture([create(),lookup(),new Error('fictional lost issue response')]);
  await assert.rejects(f.run());
  assert.deepEqual(paths(f),['/billees/create','/billees/get','/invoices']);
});
