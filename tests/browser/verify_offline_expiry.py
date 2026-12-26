#!/usr/bin/env python3
"""Offline browser fixture for expiry/renewal; all remote requests are intercepted."""
import base64
import json
import os
import time
import uuid
import sys
from datetime import datetime, timezone
from urllib.parse import urlsplit, parse_qs
from playwright.sync_api import sync_playwright

APP = '5477d2db-2bdb-4488-9742-df4ea7c18225'
SID = str(uuid.uuid4())
CHALLENGE = str(uuid.uuid4())
NOW = int(time.time())
IDENTITY = 'test.api.identity.niobium.co.nz'
INVOICE = 'test.api.invoicing.niobium.co.nz'
CLAIMS = {'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/sid': SID,
          'http://schemas.microsoft.com/ws/2008/06/identity/claims/groupsid': APP,
          'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'User'}


def jwt(audience, issuer, expiry, access=False, subject=SID):
    def enc(value): return base64.urlsafe_b64encode(json.dumps(value, separators=(',', ':')).encode()).decode().rstrip('=')
    payload = dict(CLAIMS, aud=audience, iss=issuer, exp=expiry, iat=NOW-10, nbf=NOW-10)
    payload['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/sid'] = subject
    if access:
        payload['NB-1://fixture.invalid/Billee/'+subject] = 'QUERY' # legacy grant deliberately ignored
        payload['NB-1://fixture.invalid/Invoice/'+subject] = 'QUERY'
    # Deliberately non-cryptographic synthetic token; only the isolated fixture sees it.
    return enc({'alg':'HS256','typ':'JWT'}) + '.' + enc(payload) + '.fixture'


def main():
    origin = urlsplit(sys.argv[1]); assert origin.hostname == '127.0.0.1'
    state = {'exchange': 0, 'queries': 0, 'bad': [], 'registered': False}
    headers = {'access-control-allow-origin': '*', 'access-control-allow-headers': '*',
               'access-control-allow-methods': 'GET, POST, OPTIONS',
               'access-control-expose-headers': 'Authorization', 'cache-control': 'no-store'}
    def route_fixture(route):
        r = route.request; u = urlsplit(r.url)
        if u.hostname == origin.hostname and u.port == origin.port:
            route.continue_(); return
        # Never let credentials leave the controlled test route.
        if r.method == 'OPTIONS':
            route.fulfill(status=204, headers=headers); return
        if u.hostname == IDENTITY and u.path == '/applications/'+APP+'/email-challenges' and r.method == 'POST':
            route.fulfill(status=202, headers=headers, json={'challengeId':CHALLENGE}); return
        if u.hostname == IDENTITY and u.path == '/auth' and r.method == 'POST':
            route.fulfill(status=200, headers={**headers,'Authorization':'Bearer '+jwt(APP,'niobium.platform',NOW+3600)}); return
        if u.hostname == INVOICE and u.path == '/token' and r.method == 'POST':
            state['exchange'] += 1
            form = parse_qs(r.post_data or '')
            if (form.get('resource') != ['https://'+INVOICE] or form.get('client_id') != ['niobium-invoicing-exchange-test']
                    or r.headers.get('x-invoicing-application') != APP):
                state['bad'].append('token form'); route.fulfill(status=400,headers=headers,json={'error':'invalid_target'}); return
            if not state['registered']:
                route.fulfill(status=400, headers=headers, json={'error':'registration_required'}); return
            expiry = NOW+10 if state['exchange']==2 else NOW+3600
            route.fulfill(status=200,headers=headers,json={'access_token':jwt('Niobium.Invoicing.Client.Test','Niobium.Invoicing.Server.Test',expiry,True),
                'issued_token_type':'urn:ietf:params:oauth:token-type:access_token','token_type':'Bearer','expires_in':max(1,expiry-NOW)}); return
        if u.hostname == INVOICE and u.path == '/biller/registration' and r.method == 'POST':
            state['registered']=True; route.fulfill(status=201,headers=headers,json={}); return
        if u.hostname == INVOICE and u.path in ('/billees/query','/invoices/query') and r.method == 'POST':
            if not r.headers.get('authorization','').startswith('Bearer '):
                state['bad'].append('missing application bearer'); route.abort(); return
            state['queries'] += 1
            body = {'billees': [], 'nextCursor': None} if u.path == '/billees/query' else {'invoices': [], 'continuation': None}
            route.fulfill(status=200,headers=headers,json=body); return
        state['bad'].append(r.method+':'+(u.hostname or 'unknown')+u.path.split('?')[0]); route.abort()
    with sync_playwright() as p:
        browser=p.chromium.launch(channel=os.environ.get('PLAYWRIGHT_CHANNEL', 'chrome'),headless=True)
        context=browser.new_context(); context.add_init_script("if(!sessionStorage.getItem('portal-fixture-seeded')){localStorage.setItem('idToken','legacy-dummy');localStorage.setItem('accessToken','legacy-dummy');localStorage.setItem('resourceTokens','legacy-dummy');sessionStorage.setItem('portal-fixture-seeded','1')}")
        # Seed once before the initial navigation, never on later reload.
        context.route('**/*',route_fixture); page=context.new_page(); page.on('console',lambda m: print('fixture-console-error:'+m.text[:400],flush=True) if m.type=='error' else None)
        page.goto(sys.argv[1]+'/login',timeout=120000)
        page.locator('#email').wait_for(timeout=120000)
        assert page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(k=>localStorage.getItem(k) !== 'legacy-dummy')")
        page.locator('#email').fill('offline@example.invalid')
        page.get_by_text('Remember this sign-in on this browser').click(); page.get_by_role('button',name='Request code').click()
        page.locator('#code').fill('12345678'); page.get_by_role('button',name='Sign in',exact=True).click()
        page.locator('#business-name').fill('Synthetic offline'); page.get_by_role('button',name='Register and sign in').click()
        try: page.get_by_role('heading',name='Billees').wait_for(timeout=15000)
        except Exception:
            print(json.dumps({'state':state,'body':page.locator('body').inner_text()[:500]}),flush=True); raise
        page.wait_for_timeout(1000)
        assert state['registered'] and state['exchange']==2 and state['queries']>0
        page.clock.install(time=datetime.fromtimestamp(NOW+400,tz=timezone.utc))
        before=state['exchange']; page.reload(timeout=120000)
        try: page.get_by_role('heading',name='Billees').wait_for(timeout=15000)
        except Exception:
            print(json.dumps({'state':state,'body':page.locator('body').inner_text()[:500]}),flush=True); raise
        page.wait_for_timeout(1000)
        assert state['exchange']>before and not state['bad']
        # Canonical directory route and visible navigation use Billee.
        assert page.get_by_role('link',name='Billees').get_attribute('href').endswith('billees')
        page.goto(sys.argv[1]+'/billees',timeout=120000)
        page.wait_for_url('**/billees',timeout=15000)
        page.get_by_role('heading',name='Billees').wait_for(timeout=15000)
        assert not state['bad']
        print(json.dumps({'application':'offline-only','expiryRenewal':True,'exchangeRequests':state['exchange'],'ownedApplicationQueries':state['queries']}))
        context.close(); browser.close()

if __name__=='__main__': main()
