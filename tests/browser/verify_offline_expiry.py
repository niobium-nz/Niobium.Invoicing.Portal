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
CODE = "012345"
EMAIL = "offline@example.invalid"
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
    return enc({'alg':'HS256' if access else 'RS256','typ':'JWT'}) + '.' + enc(payload) + '.fixture'


def require_origin(argv):
    if not __debug__:
        raise RuntimeError('Run the offline fixture without Python optimization.')
    if len(argv) != 2:
        raise RuntimeError('Supply only the exact HTTP loopback fixture origin.')
    try:
        origin = urlsplit(argv[1])
        port = origin.port
    except ValueError:
        raise RuntimeError('Invalid HTTP loopback fixture origin.') from None
    if not port or argv[1] != f'http://127.0.0.1:{port}':
        raise RuntimeError('Require the exact HTTP loopback fixture origin.')
    return origin


class AppLoginFixture:
    """Exact typed protocol for intercepted synthetic mailboxes; never performs authentication."""
    def __init__(self, subjects, headers, failure=None):
        self.subjects = subjects
        self.headers = headers
        self.failure = failure
        self.pending = None
        self.assertion = None
        self.deliveries = self.verifications = self.validations = 0

    def respond(self, route):
        req = route.request
        url = urlsplit(req.url)
        if (url.scheme, url.hostname, url.path, url.query, req.method) != (
                'https', IDENTITY, f'/applications/{APP}/auth', '', 'POST') or url.port not in (None, 443):
            return False
        auth = req.all_headers().get('authorization')
        if auth is not None:
            assert self.assertion is not None and auth == 'Bearer '+self.assertion and not req.post_data
            self.validations += 1
            response_headers = self.headers
            status = 204
            if self.failure == 'validation_rejected':
                status = 401
            if self.failure == 'validation_no_store_missing':
                response_headers = {k:v for k,v in self.headers.items() if k != 'cache-control'}
            route.fulfill(status=status, headers=response_headers, body='')
            return True
        assert req.headers.get('content-type','').split(';')[0] == 'application/json'
        body = json.loads(req.post_data or '{}')
        assert set(body) == {'logins'} and len(body['logins']) == 1
        entry = body['logins'][0]
        email = entry.get('identity')
        assert email in self.subjects
        if entry == {'loginKind':'email','identity':email}:
            self.deliveries += 1
            self.pending = email
            self.assertion = None
            if self.failure == 'delivery_throttled':
                route.fulfill(status=429, headers=self.headers, body='')
            elif self.failure == 'delivery_malformed':
                route.fulfill(status=202, headers=self.headers, json={'method':'authenticator'})
            else:
                route.fulfill(status=202, headers=self.headers, json={'method':'email'})
        else:
            assert email == self.pending
            assert entry == {'loginKind':'email','identity':email,'credential':CODE}
            self.verifications += 1
            if self.failure in ('verification_rejected','verification_denied','verification_throttled'):
                route.fulfill(status={'verification_rejected':401,'verification_denied':403,'verification_throttled':429}[self.failure],
                              headers=self.headers, body='')
            elif self.failure == 'verification_malformed':
                route.fulfill(status=200, headers=self.headers, body='')
            else:
                self.assertion = jwt(APP, 'niobium.platform', NOW+3600, subject=self.subjects[email])
                route.fulfill(status=200, headers={**self.headers,'Authorization':'Bearer '+self.assertion}, body='')
        return True


def run_journey(remember):
    origin = require_origin(sys.argv)
    state = {'exchange': 0, 'queries': 0, 'bad': [], 'registered': False}
    query_paths = set()
    expected_access_token = None
    headers = {'access-control-allow-origin': '*', 'access-control-allow-headers': '*',
               'access-control-allow-methods': 'GET, POST, OPTIONS',
               'access-control-expose-headers': 'Authorization', 'cache-control': 'no-store'}
    login = AppLoginFixture({EMAIL:SID}, headers)
    def route_fixture(route):
        nonlocal expected_access_token
        r = route.request; u = urlsplit(r.url)
        if (u.scheme, u.hostname, u.port) == (origin.scheme, origin.hostname, origin.port):
            route.continue_(); return
        # Never let credentials leave the controlled test route.
        if u.scheme != 'https' or u.hostname not in (IDENTITY, INVOICE) or u.port not in (None, 443):
            state['bad'].append('unexpected endpoint'); route.abort(); return
        if r.method == 'OPTIONS':
            route.fulfill(status=204, headers=headers); return
        if login.respond(route): return
        if u.hostname == INVOICE and u.path == '/token' and r.method == 'POST':
            state['exchange'] += 1
            form = parse_qs(r.post_data or '')
            if (form.get('subject_token') != [login.assertion] or login.validations != 1 or form.get('resource') != ['https://'+INVOICE] or form.get('client_id') != ['niobium-invoicing-exchange-test']
                    or r.headers.get('x-invoicing-application') != APP):
                state['bad'].append('token form'); route.fulfill(status=400,headers=headers,json={'error':'invalid_target'}); return
            if not state['registered']:
                route.fulfill(status=400, headers=headers, json={'error':'registration_required'}); return
            expiry = NOW+10 if remember and state['exchange']==2 else NOW+3600
            expected_access_token = jwt('Niobium.Invoicing.Client.Test','Niobium.Invoicing.Server.Test',expiry,True)
            route.fulfill(status=200,headers=headers,json={'access_token':expected_access_token,
                'issued_token_type':'urn:ietf:params:oauth:token-type:access_token','token_type':'Bearer','expires_in':max(1,expiry-NOW)}); return
        if u.hostname == INVOICE and u.path == '/biller/registration' and r.method == 'POST':
            assert r.headers.get('authorization') == 'Bearer '+login.assertion and login.validations == 1
            state['registered']=True; route.fulfill(status=201,headers=headers,json={}); return
        if u.hostname == INVOICE and u.path in ('/billees/query','/invoices/query') and r.method == 'POST':
            if expected_access_token is None or r.all_headers().get('authorization') != 'Bearer '+expected_access_token:
                state['bad'].append('wrong or missing synthetic application bearer'); route.abort(); return
            state['queries'] += 1
            query_paths.add(u.path)
            body = {'billees': [], 'nextCursor': None} if u.path == '/billees/query' else {'invoices': [], 'continuation': None}
            route.fulfill(status=200,headers=headers,json=body); return
        state['bad'].append(r.method+':'+(u.hostname or 'unknown')+u.path.split('?')[0]); route.abort()
    with sync_playwright() as p:
        browser=p.chromium.launch(channel=os.environ.get('PLAYWRIGHT_CHANNEL', 'chrome'),headless=True)
        context=browser.new_context(service_workers='block')
        if remember:
            context.add_init_script("if(!sessionStorage.getItem('portal-fixture-seeded')){localStorage.setItem('idToken','legacy-dummy');localStorage.setItem('accessToken','legacy-dummy');localStorage.setItem('resourceTokens','legacy-dummy');sessionStorage.setItem('portal-fixture-seeded','1')}")
        # Seed once before the initial navigation, never on later reload.
        context.route('**/*',route_fixture); page=context.new_page(); page.on('console',lambda m: print('fixture-console-error:'+m.text[:400],flush=True) if m.type=='error' else None)
        page.goto(sys.argv[1]+'/login',timeout=120000)
        page.locator('#email').wait_for(timeout=120000)
        assert page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(k=>localStorage.getItem(k) !== 'legacy-dummy')")
        page.locator('#email').fill('offline@example.invalid')
        if remember:
            page.get_by_text('Remember this sign-in on this browser').click()
        page.get_by_role('button',name='Request code').click()
        page.locator('#code').fill(CODE); page.get_by_role('button',name='Sign in',exact=True).click()
        page.locator('#business-name').fill('Synthetic offline'); page.get_by_role('button',name='Register and sign in').click()
        try: page.get_by_role('heading',name='Billees').wait_for(timeout=15000)
        except Exception:
            print(json.dumps({'state':state,'body':page.locator('body').inner_text()[:500]}),flush=True); raise
        page.wait_for_timeout(1000)
        assert state['registered'] and state['exchange']==2 and state['queries']>0
        assert (login.deliveries, login.verifications, login.validations) == (1,1,1)
        if not remember:
            # Successful non-remembered login and actual rendered owned
            # screens must work in-memory without writing any shared cache.
            with page.expect_response(lambda r: urlsplit(r.url).hostname == INVOICE and urlsplit(r.url).path == '/invoices/query' and r.request.method == 'POST' and r.status == 200, timeout=15000):
                page.get_by_role('link',name='Invoices').click()
            page.get_by_role('heading',name='Invoices').wait_for(timeout=15000)
            assert query_paths == {'/billees/query', '/invoices/query'} and not state['bad']
            assert page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(k=>[null,'','{}'].includes(localStorage.getItem(k)))")
            prior_exchange, prior_queries = state['exchange'], state['queries']
            page.reload(timeout=120000)
            page.locator('#email').wait_for(timeout=15000)
            assert state['exchange']==prior_exchange and state['queries']==prior_queries and not state['bad']
            assert page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(k=>[null,'','{}'].includes(localStorage.getItem(k)))")
            print(json.dumps({'application':'offline-only','nonRememberedOwnedQueries':True,'reloadRequiresSignIn':True,'ownedApplicationQueries':state['queries']}))
            context.close(); browser.close()
            return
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

def main():
    run_journey(True)
    run_journey(False)

if __name__=='__main__': main()
