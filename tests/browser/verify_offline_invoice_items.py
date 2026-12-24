#!/usr/bin/env python3
"""Release detail browser regression. Every remote request is intercepted."""
import json
import os
import sys
import uuid
from datetime import datetime, timezone
from urllib.parse import urlsplit, parse_qs, unquote
from playwright.sync_api import sync_playwright
from verify_offline_expiry import APP, SID, CHALLENGE, NOW, IDENTITY, INVOICE, jwt

ANCHOR = int(datetime(2100, 1, 1, tzinfo=timezone.utc).timestamp()*1000)
CUSTOMER = str(uuid.uuid4())

def main():
    origin = urlsplit(sys.argv[1])
    assert origin.hostname == '127.0.0.1'
    state = {'bad': [], 'api': [], 'legacy': [], 'writes': []}
    headers = {'access-control-allow-origin':'*', 'access-control-allow-headers':'*',
               'access-control-allow-methods':'GET, POST, OPTIONS',
               'access-control-expose-headers':'Authorization', 'cache-control':'no-store'}
    identifiers = {kind: ANCHOR-(NOW-age)*1000 for kind,age in
                   [('legacy', 3600), ('scoped', 3601), ('denied',3602), ('unknown',3603), ('fresh',60)]}
    def kind_of(value):
        return next((kind for kind,id in identifiers.items() if str(id) in value), None)
    def invoice(kind):
        result = {'PartitionKey':SID, 'RowKey':str(identifiers[kind]), 'odata.etag':'W/"fixture"',
                  'BillerName':'Synthetic biller', 'BilleeName':'Synthetic customer',
                  'Tenant@odata.type':'Edm.Guid','Tenant':APP, 'Billee@odata.type':'Edm.Guid','Billee':CUSTOMER,'Culture':'en-NZ','TimeZone':'Pacific/Auckland',
                  'SubtotalCurrency':'NZD','TaxCurrency':'NZD','GrandTotalCurrency':'NZD',
                  'InvoiceCycle':0, 'PaymentInstructions':'Fixture payment', 'Terms':'Fixture terms'}
        if kind != 'legacy':
            result['IssuanceState'] = 'unrecognised-layout' if kind == 'unknown' else 'lifecycle-biller-lines-v1'
            result['LifecycleData'] = json.dumps({'Version':2, 'WriteID':uuid.uuid4().hex,
                 'HistoryRevision':str(uuid.uuid4()),'Preparation':3,'PaymentHistory':0,'Delivery':0})
        return result
    def line(kind, legacy=False):
        subject = kind+' fixture line'
        if legacy:
            return {'PartitionKey':str(identifiers[kind]),'RowKey':'2','Subject':subject,
                    'Description':'legacy description','UnitPriceCurrency':'NZD','UnitPriceCents':1234,
                    'Quantity':2,'LineTotalCurrency':'NZD','LineTotalCents':2468}
        return {'invoice':datetime.fromtimestamp((ANCHOR-identifiers[kind])/1000,timezone.utc).isoformat(),
                'id':2,'subject':subject,'description':'scoped description','unitPriceCurrency':'NZD',
                'unitPriceCents':1234,'quantity':2,'lineTotalCurrency':'NZD','lineTotalCents':2468}
    def route_fixture(route):
        r=route.request; u=urlsplit(r.url)
        if u.hostname == origin.hostname and u.port == origin.port:
            route.continue_(); return
        if r.method=='OPTIONS': route.fulfill(status=204,headers=headers); return
        if u.hostname==IDENTITY and u.path=='/applications/'+APP+'/email-challenges' and r.method=='POST':
            route.fulfill(status=202,headers=headers,json={'challengeId':CHALLENGE}); return
        if u.hostname==IDENTITY and u.path=='/auth' and r.method=='POST':
            route.fulfill(status=200,headers={**headers,'Authorization':'Bearer '+jwt(APP,'niobium.platform',NOW+3600)}); return
        if u.hostname==INVOICE and u.path=='/token' and r.method=='POST':
            route.fulfill(status=200,headers=headers,json={'access_token':jwt('Niobium.Invoicing.Client.Test','Niobium.Invoicing.Server.Test',NOW+3600,True),
                'issued_token_type':'urn:ietf:params:oauth:token-type:access_token','token_type':'Bearer','expires_in':3600}); return
        if u.hostname==INVOICE and u.path=='/rsas' and r.method=='GET':
            if 'InvoiceItem' in unquote(r.url):
                state['legacy'].append(kind_of(unquote(r.url)))
            route.fulfill(status=200,headers=headers,json={'signature':'sv=2023-08-03&sig=fixture','control':{'permission':1,'resource':'Invoice'},'expiry':NOW+3600}); return
        if u.hostname==INVOICE and u.path.endswith('/items') and r.method=='GET':
            kind=kind_of(u.path); state['api'].append(kind)
            assert u.path.startswith('/'+SID+'/invoices/') and r.headers.get('authorization','').startswith('Bearer ')
            route.fulfill(status=403 if kind=='denied' else 200,headers=headers,json={} if kind=='denied' else [line(kind)]); return
        if u.hostname=='fixture.invalid' and r.method=='GET':
            path = unquote(r.url); kind=kind_of(path)
            if 'InvoiceItem' in u.path:
                state['legacy'].append(kind); values=[line(kind, True)]
            elif 'Invoice' in u.path and kind: values=[invoice(kind)]
            else: values=[]
            if 'RowKey=' in unquote(u.path) and values: route.fulfill(status=200,headers=headers,json=values[0]); return
            route.fulfill(status=200,headers=headers,json={'value':values}); return
        if u.hostname==INVOICE and u.path=='/invoices' and r.method=='POST':
            state['writes'].append(json.loads(r.post_data)); route.fulfill(status=200,headers=headers,body=''); return
        state['bad'].append(r.method+':'+str(u.hostname)+u.path); route.abort()
    # Add only the legacy permission to the fixture token; server-side real grant still decides.
    # Use the standard fixture JWT builder and extend its synthetic claims.
    global jwt
    original=jwt
    import base64
    def jwt(*args):
        token=original(*args)
        if len(args)==4 and args[3]:
            head,body,signature=token.split('.')
            claims=json.loads(base64.urlsafe_b64decode(body+'='*(-len(body)%4)))
            claims['NB-1://fixture.invalid/InvoiceItem']='QUERY'
            body=base64.urlsafe_b64encode(json.dumps(claims).encode()).decode().rstrip('=')
            return '.'.join([head,body,signature])
        return token
    with sync_playwright() as p:
        browser=p.chromium.launch(channel=os.environ.get('PLAYWRIGHT_CHANNEL','chrome'),headless=True)
        context=browser.new_context(viewport={'width':1600,'height':1800})
        context.route('**/*',route_fixture)
        page=context.new_page(); page.on('console', lambda m: print(m.text[:1000],flush=True) if m.type=='error' else None)
        page.goto(sys.argv[1]+'/login',timeout=120000)
        page.locator('#email').fill('offline@example.invalid')
        page.get_by_text('Remember this sign-in on this browser').click()
        page.get_by_role('button',name='Request code').click()
        page.locator('#code').fill('12345678')
        page.get_by_role('button',name='Sign in',exact=True).click()
        page.get_by_role('heading',name='Customers').wait_for(timeout=20000)
        for kind in ('legacy','scoped','denied','unknown','fresh'):
            page.goto(sys.argv[1]+'/invoices/'+str(identifiers[kind]),timeout=120000)
            try:
                if kind in ('legacy','scoped'):
                    page.get_by_text(kind+' fixture line',exact=True).wait_for(timeout=20000)
                    assert page.get_by_text('Subtotal: NZD$24.68',exact=True).is_visible()
                    assert page.get_by_text('Fixture payment',exact=True).is_visible()
                    assert page.get_by_text('Fixture terms',exact=True).is_visible()
                    assert page.get_by_text('This invoice is outside the 30-minute editing window.').is_visible()
                    assert not page.get_by_role('button',name='Save Invoice').count()
                elif kind in ('denied','unknown'):
                    page.get_by_role('alert').wait_for(timeout=20000)
                    assert not page.get_by_role('button',name='Save Invoice').count()
                else:
                    page.get_by_role('button',name='Save Invoice').wait_for(timeout=20000)
                    page.get_by_role('button',name='Save Invoice').press('Enter')
                    page.wait_for_timeout(1500)
            except Exception:
                print(json.dumps({'kind':kind,'body':page.locator('body').inner_text()[:700],'state':state}),flush=True); raise
        assert state['api']==['scoped','denied','fresh']
        assert all(k=='legacy' for k in state['legacy'])
        assert not state['bad'] and len(state['writes'])==1
        saved=state['writes'][0]
        assert saved['invoiceID']==identifiers['fresh'] and saved['billerID']==SID and saved['notifyBillee'] is False
        assert len(saved['invoiceItems'])==1 and saved['invoiceItems'][0]['subject']=='fresh fixture line'
        assert saved['invoiceItems'][0]['quantity']==2 and saved['invoiceItems'][0]['unitPriceCents']==1234
        print(json.dumps({'checked':['legacy','scoped','denied','unknown','fresh'],'scopedApiRequests':state['api'],'legacyRequests':len(state['legacy']), 'writes':len(state['writes'])}))
        context.close(); browser.close()

if __name__=='__main__': main()
