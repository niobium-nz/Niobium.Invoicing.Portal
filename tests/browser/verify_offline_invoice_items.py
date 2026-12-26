#!/usr/bin/env python3
"""Release browser regression over the owned application contract. All network is synthetic."""
import base64
import json
import os
import sys
import uuid
from datetime import datetime, timezone
from urllib.parse import urlsplit, parse_qs
from playwright.sync_api import Error, sync_playwright
from verify_offline_expiry import APP, SID, CHALLENGE, NOW, IDENTITY, INVOICE, jwt

ANCHOR = int(datetime(2100, 1, 1, tzinfo=timezone.utc).timestamp()*1000)
BILLEE = str(uuid.uuid4())
SECOND_BILLEE = str(uuid.uuid4())
SECOND_SID = str(uuid.uuid4())
SECOND_OWNER_BILLEE = str(uuid.uuid4())
SID_CLAIM = 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/sid'

def token_subject(token):
    part=token.split('.')[1]
    claims=json.loads(base64.urlsafe_b64decode(part+'='*((-len(part))%4)))
    subject=claims[SID_CLAIM]
    assert subject in (SID,SECOND_SID)
    return subject

def request_subject(request):
    auth=request.headers.get('authorization','')
    assert auth.startswith('Bearer ')
    return token_subject(auth.split(' ',1)[1])

def main():
    origin = urlsplit(sys.argv[1]); assert origin.hostname == '127.0.0.1'
    state = {'bad': [], 'details': [], 'directory':[], 'writes': [], 'loginSid':SID,
             'draftId':None, 'oldDraftReads':[], 'profileReads':[], 'holdFirst':False, 'secondOwnerPages':0}
    held=[]
    headers = {'access-control-allow-origin':'*','access-control-allow-headers':'*',
               'access-control-allow-methods':'GET, POST, OPTIONS',
               'access-control-expose-headers':'Authorization','cache-control':'no-store'}
    identifiers = {kind:ANCHOR-(NOW-age)*1000 for kind,age in
                   [('legacy',3600),('scoped',3601),('denied',3602),('unknown',3603),('fresh',60)]}
    by_id = {value:key for key,value in identifiers.items()}
    def card(id,name):
        return {'billeeId':id,'name':name,'businessID':None,'addressLine1':'Fixture address','email':None,'currency':'NZD','disabled':False}
    def invoice(kind):
        issued = datetime.fromtimestamp((ANCHOR-identifiers[kind])/1000,timezone.utc).isoformat()
        summary={'invoiceId':identifiers[kind],'issuedAt':issued,'billeeId':BILLEE,'billeeName':'Synthetic billee','currency':'NZD',
                 'subtotalCents':2468,'taxCents':0,'grandTotalCents':2468,'preparation':3,'cancelled':False}
        address={'addressLine1':'Fixture address'}
        lines=None if kind=='unknown' else [{'lineId':2,'subject':kind+' fixture line','description':'Fixture description',
              'unitPriceCurrency':'NZD','unitPriceCents':1234,'quantity':2,'lineTotalCurrency':'NZD','lineTotalCents':2468}]
        if kind=='legacy':
            # Historical display follows the saved total, not a recalculation.
            summary['subtotalCents']=2500; summary['grandTotalCents']=2500
            lines[0]['lineTotalCents']=2500
        details={'summary':summary,'billerName':'Synthetic biller','billerAddress':address,'billeeAddress':address,
                 'billingCycle':0,'taxRatePercentile':0,'terms':'Fixture terms','paymentInstructions':'Fixture payment',
                 'lineStatus':'Unverified' if kind=='unknown' else 'Verified','lines':lines}
        return {'details':details,'culture':'en-NZ','timeZone':'Pacific/Auckland','subtotalCurrency':'NZD',
                'taxCurrency':'NZD','settledCents':0,'particulars':'Fixture','taxKind':None}
    def route_fixture(route):
        r=route.request; u=urlsplit(r.url)
        if u.hostname==origin.hostname and u.port==origin.port: route.continue_(); return
        if r.method=='OPTIONS': route.fulfill(status=204,headers=headers); return
        if u.hostname==IDENTITY and u.path=='/applications/'+APP+'/email-challenges' and r.method=='POST':
            email=json.loads(r.post_data or '{}')['email']
            assert email in ('offline@example.invalid','second@example.invalid')
            state['loginSid']=SID if email=='offline@example.invalid' else SECOND_SID
            route.fulfill(status=202,headers=headers,json={'challengeId':CHALLENGE}); return
        if u.hostname==IDENTITY and u.path=='/auth' and r.method=='POST':
            route.fulfill(status=200,headers={**headers,'Authorization':'Bearer '+jwt(APP,'niobium.platform',NOW+3600,subject=state['loginSid'])}); return
        if u.hostname==INVOICE and u.path=='/token' and r.method=='POST':
            assertion=parse_qs(r.post_data or '')['subject_token'][0]
            owner=token_subject(assertion)
            route.fulfill(status=200,headers=headers,json={'access_token':jwt('Niobium.Invoicing.Client.Test','Niobium.Invoicing.Server.Test',NOW+3600,True,subject=owner),
                'issued_token_type':'urn:ietf:params:oauth:token-type:access_token','token_type':'Bearer','expires_in':3600}); return
        if u.hostname==IDENTITY and u.path==f'/profile/{APP}/{SID}' and r.method=='GET':
            assert token_subject(r.headers.get('authorization','').split(' ',1)[1])==SID
            state['profileReads'].append(SID)
            route.fulfill(status=200,headers=headers,json={'partitionKey':APP,'rowKey':SID,'businessName':'First synthetic biller',
                'paymentInstructions':'First owner draft instructions','currency':'NZD','culture':'en-NZ','timeZone':'Pacific/Auckland'}); return
        if u.hostname==INVOICE and u.path=='/billees/get' and r.method=='POST':
            assert request_subject(r)==SID
            body=json.loads(r.post_data or '{}'); assert body=={'billeeId':BILLEE}
            route.fulfill(status=200,headers=headers,json={'billeeId':BILLEE,'version':'fixture-directory-version','disabledAt':None,
                'details':{'name':'First synthetic billee','currency':'NZD','culture':'en-NZ','timeZone':'Pacific/Auckland','addressLine1':'Fixture address'}}); return
        if u.hostname==INVOICE and u.path=='/billees/query' and r.method=='POST':
            owner=request_subject(r)
            body=json.loads(r.post_data or '{}'); assert 'billerId' not in body and 'tenant' not in body
            cursor=body.get('cursor')
            if owner==SECOND_SID:
                state['secondOwnerPages']+=1
                assert cursor is None
                route.fulfill(status=200,headers=headers,json={'billees':[card(SECOND_OWNER_BILLEE,'Other owner only')],'nextCursor':None}); return
            state['directory'].append(cursor)
            if state['holdFirst']:
                state['holdFirst']=False; held.append(route); return
            route.fulfill(status=200,headers=headers,json={'billees':[card(BILLEE,'First synthetic billee')] if cursor is None
                else [card(SECOND_BILLEE,'Second synthetic billee')],'nextCursor':'fixture-page-2' if cursor is None else None}); return
        if u.hostname==INVOICE and u.path=='/invoices/query' and r.method=='POST':
            assert r.headers.get('authorization','').startswith('Bearer ')
            route.fulfill(status=200,headers=headers,json={'invoices':[],'continuation':None}); return
        if u.hostname==INVOICE and u.path=='/invoices/get' and r.method=='POST':
            body=json.loads(r.post_data or '{}'); assert set(body)=={'invoiceId'}
            owner=request_subject(r)
            if state['draftId'] and body['invoiceId']==state['draftId']:
                state['oldDraftReads'].append(owner)
                route.fulfill(status=404,headers=headers,json={}); return
            assert owner==SID
            kind=by_id[body['invoiceId']]; state['details'].append(kind)
            route.fulfill(status=403 if kind=='denied' else 200,headers=headers,json={} if kind=='denied' else invoice(kind)); return
        if u.hostname==INVOICE and u.path=='/invoices' and r.method=='POST':
            state['writes'].append(json.loads(r.post_data)); route.fulfill(status=200,headers=headers,body=''); return
        # Any direct Table or resource-grant fallback is an explicit test failure.
        state['bad'].append(r.method+':'+str(u.hostname)+u.path); route.abort()
    with sync_playwright() as p:
        browser=p.chromium.launch(channel=os.environ.get('PLAYWRIGHT_CHANNEL','chrome'),headless=True)
        context=browser.new_context(viewport={'width':1600,'height':1800})
        context.route('**/*',route_fixture)
        page=context.new_page(); page.on('console',lambda m: print(m.text[:600],flush=True) if m.type=='error' else None)
        page.goto(sys.argv[1]+'/login',timeout=120000)
        page.locator('#email').fill('offline@example.invalid')
        page.get_by_text('Remember this sign-in on this browser').click()
        page.get_by_role('button',name='Request code').click()
        page.locator('#code').fill('12345678')
        page.get_by_role('button',name='Sign in',exact=True).click()
        page.get_by_role('heading',name='Billees').wait_for(timeout=20000)
        page.get_by_text('First synthetic billee',exact=True).wait_for(timeout=20000)
        page.get_by_role('button',name='Load more').click()
        page.get_by_text('Second synthetic billee',exact=True).wait_for(timeout=20000)
        assert page.get_by_text('First synthetic billee',exact=True).is_visible()
        assert state['directory']==[None,'fixture-page-2']
        for kind in ('legacy','scoped','denied','unknown','fresh'):
            page.goto(sys.argv[1]+'/invoices/'+str(identifiers[kind]),timeout=120000)
            try:
                if kind in ('legacy','scoped'):
                    page.get_by_text(kind+' fixture line',exact=True).wait_for(timeout=20000)
                    total='25.00' if kind=='legacy' else '24.68'
                    assert page.get_by_text('Subtotal: NZD$'+total,exact=True).is_visible()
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
                print(json.dumps({'kind':kind,'body':page.locator('body').inner_text()[:600],'state':state}),flush=True); raise
        assert state['details']==['legacy','scoped','denied','unknown','fresh']
        assert not state['bad'] and len(state['writes'])==1
        saved=state['writes'][0]
        assert saved['invoiceID']==identifiers['fresh'] and saved['billerID']==SID and saved['notifyBillee'] is False
        assert len(saved['invoiceItems'])==1 and saved['invoiceItems'][0]['subject']=='fresh fixture line'
        assert saved['invoiceItems'][0]['quantity']==2 and saved['invoiceItems'][0]['unitPriceCents']==1234

        # Keep the same WASM application instance during actual shared Login
        # transitions; do not reset storage, reload or introduce test-only auth.
        def navigate(path):
            page.evaluate("path => Blazor.navigateTo(path)",path)
        instance_marker=str(uuid.uuid4())
        page.evaluate("marker => window.__offlinePortalFixtureInstance=marker",instance_marker)
        def switch_account(email,logout_first=False):
            navigate('/login?returnUrl=%2Fbillees')
            page.get_by_role('heading',name='Sign in to Invoicing').wait_for(timeout=20000)
            page.locator('#email').fill(email)
            page.get_by_role('button',name='Request code').click()
            if logout_first:
                page.get_by_role('button',name='Use another email or request a new code').click()
                page.locator('#email').fill(email)
                page.get_by_role('button',name='Request code').click()
            page.locator('#code').fill('12345678')
            page.get_by_role('button',name='Sign in',exact=True).click()
            page.get_by_role('heading',name='Billees').wait_for(timeout=20000)
            assert page.evaluate("() => window.__offlinePortalFixtureInstance")==instance_marker

        navigate('/billees')
        page.get_by_text('First synthetic billee',exact=True).wait_for(timeout=20000)
        page.get_by_role('button',name='Issue Invoice').first.click()
        page.get_by_role('button',name='Save Invoice').wait_for(timeout=20000)
        state['draftId']=int(urlsplit(page.url).path.rsplit('/',1)[-1])
        assert state['profileReads']==[SID] and len(state['writes'])==1
        switch_account('second@example.invalid')
        page.get_by_text('Other owner only',exact=True).wait_for(timeout=20000)
        assert not page.get_by_text('First synthetic billee',exact=True).count()
        navigate('/invoices/'+str(state['draftId']))
        page.get_by_role('alert').wait_for(timeout=20000)
        assert not page.get_by_role('button',name='Save Invoice').count()
        switch_account('offline@example.invalid',logout_first=True)
        page.get_by_text('First synthetic billee',exact=True).wait_for(timeout=20000)
        navigate('/invoices/'+str(state['draftId']))
        page.get_by_role('alert').wait_for(timeout=20000)
        assert not page.get_by_role('button',name='Save Invoice').count()
        assert state['oldDraftReads']==[SECOND_SID,SID]

        # A first-owner query held across the account transition is never
        # shown to the second owner, even if its response arrives late.
        state['holdFirst']=True
        navigate('/billees')
        for _ in range(40):
            if held: break
            page.wait_for_timeout(100)
        assert held
        switch_account('second@example.invalid')
        page.get_by_text('Other owner only',exact=True).wait_for(timeout=20000)
        try:
            held.pop().fulfill(status=200,headers=headers,json={'billees':[card(BILLEE,'Delayed first-owner record')],'nextCursor':None})
        except Error:
            # Navigation may have cancelled the obsolete request instead.
            pass
        page.wait_for_timeout(650)
        assert page.get_by_text('Other owner only',exact=True).is_visible()
        assert not page.get_by_text('Delayed first-owner record',exact=True).count()
        assert not page.get_by_text('First synthetic billee',exact=True).count()
        assert state['secondOwnerPages']>=2 and not state['bad'] and len(state['writes'])==1
        print(json.dumps({'checked':['legacy','scoped','denied','unknown','fresh'],'ownedDetailRequests':state['details'],
              'directoryPages':state['directory'],'directTableRequests':0,'writes':len(state['writes']),
              'directAccountTransitions':True,'discardedOldDraftAcrossOwners':True,'delayedOldPageDiscarded':True}))
        context.close(); browser.close()

if __name__=='__main__':main()
