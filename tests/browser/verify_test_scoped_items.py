#!/usr/bin/env python3
"""TEST synthetic owner fixture only. No credentials or response bodies logged."""
import argparse, json, os, sys, uuid
from datetime import datetime, timezone, timedelta
from pathlib import Path
from urllib.parse import urlsplit, unquote
from verify_test_portal import APP, IDENTITY, INVOICE, TEST_TABLE, read_row, read_code, endpoint, owned_application_query
from playwright.sync_api import sync_playwright
from browser_channel import add_browser_channel_argument

API='https://'+INVOICE

SEED_FIXTURE_SCRIPT = '''async x=>{
              const token=localStorage.getItem('accessToken');
              if(!token) throw new Error('Missing synthetic app token');
              let part=token.split('.')[1].replace(/-/g,'+').replace(/_/g,'/'); const claims=JSON.parse(atob(part.padEnd(Math.ceil(part.length/4)*4,'=')));
              const sid=claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/sid'] ?? claims.sid;
              const group=claims['http://schemas.microsoft.com/ws/2008/06/identity/claims/groupsid'] ?? claims.groupsid;
              if(!sid||!group||sid.toLowerCase()!==x.owner || group.toLowerCase()!==x.app) throw new Error('Unexpected synthetic owner/group');
              const hdr={Authorization:'Bearer '+token,'Content-Type':'application/json'};
              const post=(path,body)=>fetch(x.api+path,{method:'POST',headers:hdr,cache:'no-store',redirect:'error',body:JSON.stringify(body)});
              const noStore=r=>(r.headers.get('cache-control')||'').split(',').some(v=>v.trim().toLowerCase()==='no-store');
              const details={name:'Synthetic Portal billee',culture:'en-NZ',currency:'NZD',timeZone:'Pacific/Auckland',country:'NZ'};
              // One create-only attempt. The private receipt already records exact
              // intended IDs; any uncertain outcome stops with no issue or replay.
              const created=await post('/billees/create',{billeeId:x.billee,details});
              if(created.status!==200) return {create:created.status};
              if(!noStore(created)) throw new Error('Unexpected fixture create cache contract');
              const receipt=await created.json();
              if(receipt.billeeId!==x.billee || typeof receipt.version!=='string' || !receipt.version.trim()
                 || receipt.version.trim()!==receipt.version || receipt.version==='*' || receipt.disabledAt!=null)
                  throw new Error('Unexpected fixture create receipt');
              const found=await post('/billees/get',{billeeId:x.billee});
              if(found.status!==200) return {create:created.status,lookup:found.status};
              if(!noStore(found)) throw new Error('Unexpected fixture lookup cache contract');
              const record=await found.json();
              if(record.billeeId!==x.billee || record.version!==receipt.version || record.disabledAt!=null
                 || !record.details || !Object.entries(details).every(([key,value])=>record.details[key]===value))
                  throw new Error('Unexpected exact owned fixture readback');
              const payload={tenant:x.app,billerID:x.owner,billeeID:x.billee,invoiceID:x.invoice,terms:'Synthetic test terms',paymentInstructions:'No payment requested',
                 invoiceItems:[{invoice:x.created,id:2,subject:x.marker+' second',description:'Synthetic second line',unitPriceCurrency:'NZD',unitPriceCents:1234,quantity:2,lineTotalCurrency:'NZD',lineTotalCents:2468},
                               {invoice:x.created,id:1,subject:x.marker+' first',description:'Synthetic first line',unitPriceCurrency:'NZD',unitPriceCents:1000,quantity:1,lineTotalCurrency:'NZD',lineTotalCents:1000}],
                 notifyBillee:false};
              const issued=await post('/invoices',payload);
              return {create:created.status,lookup:found.status,issued:issued.status}
            }'''


def seed_route_action(url,method,origin,owner,seed_active,seed_requests):
    u=urlsplit(url)
    secure=u.scheme=='https' and u.port in (None,443)
    path=unquote(u.path).rstrip('/').casefold()
    legacy=u.hostname==TEST_TABLE or u.hostname==INVOICE and path=='/rsas'
    if legacy:
        return 'legacy-storage'
    if u.username or u.password:
        return 'unexpected-host'
    if not ((u.scheme,u.hostname,u.port)==(origin.scheme,origin.hostname,origin.port) or
            secure and u.hostname in (IDENTITY,INVOICE)):
        return 'unexpected-host'
    # Allow exactly one normal create-only request in the private synthetic
    # seed. Never permit unexpected Billee mutators anywhere in this helper.
    if secure and u.hostname==INVOICE and path in ('/billees/create','/billees/update','/billees/disable'):
        if not seed_active or owner is None or u.path!='/billees/create' or u.query or u.fragment:
            return 'unexpected-billee-command'
        if method=='OPTIONS':
            return 'allow'
        if method=='POST' and seed_requests['create']==0:
            seed_requests['create']+=1
            return 'allow'
        return 'unexpected-billee-command'
    if seed_active and secure and u.hostname==INVOICE and path=='/billees/get':
        if owner is None or u.path!='/billees/get' or u.query or u.fragment:
            return 'unexpected-seed-lookup'
        if method=='OPTIONS':
            return 'allow'
        if method=='POST' and seed_requests['create']==1 and seed_requests['lookup']==0:
            seed_requests['lookup']+=1
            return 'allow'
        return 'unexpected-seed-lookup'
    return 'allow'


def save_receipt(receipt,data):
    fd=os.open(receipt,os.O_WRONLY|os.O_CREAT|os.O_EXCL,0o600)
    with os.fdopen(fd,'w') as f: json.dump(data,f)

def main():
    parser=argparse.ArgumentParser(description="Explicitly create one synthetic TEST billee/invoice and edit it in the local Release browser; no notification. Requires exact TEST candidate and fresh private receipt path.")
    parser.add_argument('origin')
    parser.add_argument('--expected-server',required=True)
    parser.add_argument('--receipt',required=True,type=Path)
    add_browser_channel_argument(parser)
    args=parser.parse_args()
    origin=urlsplit(args.origin)
    if (origin.scheme not in ('http','https') or origin.hostname not in ('localhost','127.0.0.1')
        or origin.username or origin.password or origin.path not in ('','/') or origin.query or origin.fragment):
        raise RuntimeError('Only a loopback artifact is accepted')
    if args.receipt.exists() or len(args.expected_server)!=40 or any(c not in '0123456789abcdef' for c in args.expected_server):
        raise RuntimeError('Require fresh private receipt and exact full commit SHA')
    origin_url=args.origin.rstrip('/')
    expected_server=args.expected_server
    email='ivc-'+uuid.uuid4().hex+'@test.invalid'
    read_row(email, absent=True)
    with sync_playwright() as p:
        browser=p.chromium.launch(channel=args.browser_channel,headless=True)
        context=browser.new_context(viewport={'width':1600,'height':1800})
        bad=[]
        owner=None
        seed_active=False
        seed_requests={'create':0,'lookup':0}
        def guard(route):
            decision=seed_route_action(route.request.url,route.request.method,origin,owner,
                                       seed_active,seed_requests)
            if decision=='allow':
                route.continue_(); return
            bad.append(decision); route.abort()
        context.route('**/*',guard)
        page=context.new_page()
        page.goto(origin_url+'/login',timeout=120000)
        health=page.evaluate('''async api=>{const r=await fetch(api+'/health',{cache:'no-store',redirect:'error'});return await r.json()}''',API)
        assert health['status']=='ready' and health['commit']==expected_server
        page.locator('#email').fill(email)
        page.get_by_text('Remember this sign-in on this browser').click()
        with page.expect_response(lambda r:endpoint(r,IDENTITY,'/applications/'+APP+'/email-challenges') and r.request.method=='POST',timeout=90000) as challenge:
            page.get_by_role('button',name='Request code').click()
        assert challenge.value.status==202
        page.locator('#code').wait_for(timeout=90000)
        try: expected=challenge.value.json()['challengeId']
        except Exception: expected=None
        page.locator('#code').fill(read_code(email,expected))
        with page.expect_response(lambda r:endpoint(r,IDENTITY,'/auth') and r.request.method=='POST',timeout=90000) as verified:
            page.get_by_role('button',name='Sign in',exact=True).click()
        assert verified.value.status==200
        row=read_row(email)
        assert not row.get('RegistrationPending') and not row.get('TestEmailCode')
        owner=str(uuid.UUID(row['User']))
        page.get_by_role('heading',name='Register as a biller').wait_for(timeout=90000)
        page.locator('#business-name').fill('Synthetic Portal scoped acceptance')
        with page.expect_response(lambda r:endpoint(r,INVOICE,'/biller/registration') and r.request.method=='POST',timeout=90000) as registered:
            page.get_by_role('button',name='Register and sign in').click()
        assert registered.value.status==201
        page.get_by_role('heading',name='Billees').wait_for(timeout=90000)
        billee=str(uuid.uuid4())
        created=datetime.now(timezone.utc)
        created=created.replace(microsecond=(created.microsecond//1000)*1000)
        invoice=int((datetime(2100,1,1,tzinfo=timezone.utc)-created).total_seconds()*1000+0.5)
        marker='Synthetic scoped line '+uuid.uuid4().hex[:10]
        save_receipt(args.receipt,{'email':email,'owner':owner,'billee':billee,'invoice':invoice,'marker':marker,'candidate':expected_server})
        print('Synthetic account registered; creating exact owned fixture.',flush=True)
        seed_active=True
        try:
            result=page.evaluate(SEED_FIXTURE_SCRIPT,{'api':API,'app':APP,'owner':owner,'billee':billee,'invoice':invoice,'created':created.isoformat(),'marker':marker})
        finally:
            seed_active=False
        print(json.dumps({'fixture':result}),flush=True)
        assert result=={'create':200,'lookup':200,'issued':200} and seed_requests=={'create':1,'lookup':1} and not bad
        detail=API+'/invoices/get'
        responses=[]; saves=[]
        def response_seen(r):
            if r.url==detail and r.request.method=='POST':
                responses.append({'status':r.status,'own':owned_application_query(r,owner,invoice)})
            if endpoint(r,INVOICE,'/invoices') and r.request.method=='POST':
                b=json.loads(r.request.post_data)
                saves.append({'status':r.status,'own':b['billerID']==owner and b['invoiceID']==invoice and b['billeeID']==billee,
                              'noNotification':b['notifyBillee'] is False,'ids':[i['id'] for i in b['invoiceItems']],
                              'quantities':[i['quantity'] for i in b['invoiceItems']]})
        page.on('response',response_seen)
        page.goto(origin_url+'/invoices/'+str(invoice),timeout=120000)
        page.get_by_role('button',name='Save Invoice').wait_for(timeout=90000)
        # The control is a Fluent web component with a shadow input; identify it by
        # numeric value, not by positional assumptions; the first quantity is 1.
        expected=page.locator('fluent-number-field')
        fields=expected.evaluate_all("es=>es.map(e=>({value:e.value,child:e.shadowRoot?.querySelector('input')?.value}))")
        print(json.dumps({'ownedDetailStatuses':responses,'numberFieldCount':len(fields),'fixtureTotalsVisible': '34.68' in page.locator('body').inner_text()}),flush=True)
        # Shadow input properties can differ from rendered attributes. Use exact
        # synthetic values after confirming the numeric field metadata.
        index=next(i for i,f in enumerate(fields) if f['value']=='1' or f['child']=='1')
        inp=expected.nth(index).locator('input')
        inp.fill('3'); inp.press('Tab')
        with page.expect_response(lambda r:endpoint(r,INVOICE,'/invoices') and r.request.method=='POST',timeout=90000):
            page.get_by_role('button',name='Save Invoice').press('Enter')
        assert saves==[{'status':200,'own':True,'noNotification':True,'ids':[1,2],'quantities':[3,2]}]
        page.goto(origin_url+'/invoices/'+str(invoice),timeout=120000)
        page.get_by_role('button',name='Save Invoice').wait_for(timeout=90000)
        readback=page.evaluate('''async x=>{
            const r=await fetch(x.url,{method:'POST',headers:{Authorization:'Bearer '+localStorage.getItem('accessToken'),'Content-Type':'application/json'},
                body:JSON.stringify({invoiceId:x.invoice}),cache:'no-store',redirect:'error'});
            if(!r.ok)return {status:r.status};
            const value=await r.json(), d=value.details;
            if(d.summary.invoiceId!==x.invoice || d.summary.billeeId.toLowerCase()!==x.billee || d.lineStatus!=='Verified')
                throw new Error('Owned detail identity or lines did not verify');
            const lines=d.lines;
            return {status:r.status,ids:lines.map(x=>x.lineId),quantities:lines.map(x=>x.quantity),totals:lines.map(x=>x.lineTotalCents)};
        }''',{'url':detail,'invoice':invoice,'billee':billee})
        assert readback=={'status':200,'ids':[1,2],'quantities':[3,2],'totals':[3000,2468]}
        assert '54.68' in page.locator('body').inner_text()
        assert len(responses)>=2 and all(r=={'status':200,'own':True} for r in responses) and not bad
        health=page.evaluate('''async api=>{const r=await fetch(api+'/health',{cache:'no-store',redirect:'error'});return await r.json()}''',API)
        assert health['status']=='ready' and health['commit']==expected_server
        print(json.dumps({'browserChannel':args.browser_channel,'browser':browser.version,'ownedDetailStatuses':responses,'saves':saves,'readback':readback,'separateSyntheticSeedRequests':seed_requests,'noRuntimeDirectStorage':True,'exactHealthReady':True}),flush=True)
        context.close(); browser.close()

if __name__=='__main__':
    try: main()
    except Exception as ex:
        print('Scoped TEST fixture failed: '+type(ex).__name__,file=sys.stderr)
        raise SystemExit(1) from None
