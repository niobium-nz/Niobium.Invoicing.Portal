#!/usr/bin/env python3
"""Real TEST browser acceptance. No credentials, email codes or response bodies are persisted."""
import argparse
import base64
import json
import subprocess
import uuid
from urllib.parse import urlsplit, parse_qs
from playwright.sync_api import sync_playwright

APP = '5477d2db-2bdb-4488-9742-df4ea7c18225'
IDENTITY = 'test.api.identity.niobium.co.nz'
INVOICE = 'test.api.invoicing.niobium.co.nz'
TEST_TABLE = 'niobiuminvoicingstdtest.table.core.windows.net'


def read_row(email, absent=False):
    command = ['az', 'storage', 'entity', 'show', '--account-name', 'niobiumidentitystdtest',
               '--table-name', 'Login', '--partition-key', '60|' + APP, '--row-key', 'synthetic|' + email,
               '--auth-mode', 'login', '--select', 'Challenge', 'TestEmailCode', 'SentAt', 'RegistrationPending', 'User',
               '--output', 'json', '--only-show-errors']
    result = subprocess.run(command, capture_output=True, text=True, timeout=40)
    if absent:
        if result.returncode != 0 and 'ResourceNotFound' in result.stderr:
            return
        raise RuntimeError('A fresh synthetic TEST Login row must be absent and the existing reader effective.')
    if result.returncode != 0:
        raise RuntimeError('Unable to inspect the dedicated TEST Login row; check the existing reader permission.')
    return json.loads(result.stdout)


def read_code(email, expected, pending=True):
    row = read_row(email)
    code = row.get('TestEmailCode')
    challenge = uuid.UUID(row['Challenge'])
    if challenge.int == 0 or (expected is not None and challenge != uuid.UUID(expected)) or bool(row.get('RegistrationPending')) != pending or not isinstance(code, str) or len(code) != 8 or not code.isascii() or not code.isdigit():
        raise RuntimeError('Synthetic TEST verification row did not match this challenge.')
    return code


def endpoint(response, host, path):
    url = urlsplit(response.url)
    return url.hostname == host and url.path == path


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('origin', help='Loopback origin serving your isolated local Release artifact')
    parser.add_argument('--no-remember', action='store_true', help='Prove transient browser session retains no saved tokens or SAS')
    args = parser.parse_args()
    origin = urlsplit(args.origin)
    if (origin.scheme not in ('http', 'https') or origin.hostname not in ('localhost', '127.0.0.1')
            or origin.username is not None or origin.password is not None or origin.path not in ('', '/')
            or origin.query or origin.fragment):
        raise RuntimeError('Use only a loopback origin serving your isolated local Release artifact.')
    email = 'ivc-' + uuid.uuid4().hex + '@test.invalid'
    steps = []
    read_row(email, absent=True)
    with sync_playwright() as p:
        browser = p.chromium.launch(channel='chrome', headless=True)
        context = browser.new_context()
        # Permit only the chosen local origin and the three exact TEST HTTPS hosts.
        # A wrong-tier resource grant or unexpected external request is aborted before
        # credentials/queries can be sent there.
        prohibited = []
        def guard(route):
            u = urlsplit(route.request.url)
            local = (u.scheme, u.hostname, u.port) == (origin.scheme, origin.hostname, origin.port)
            test = u.scheme == 'https' and u.port in (None, 443) and u.hostname in (IDENTITY, INVOICE, TEST_TABLE)
            if local or test:
                route.continue_()
                return
            prohibited.append(u.hostname or 'unknown')
            route.abort()
        context.route('**/*', guard)
        page = context.new_page()
        exchanges = []
        resources = []
        table_reads = []
        owner = None
        def response_seen(response):
            if endpoint(response, INVOICE, '/token'):
                exchanges.append((response.request.method, response.status,
                                  response.headers.get('content-type', '').split(';')[0],
                                  response.request.headers.get('content-type', '').split(';')[0]))
            if endpoint(response, INVOICE, '/rsas'):
                resources.append(response.status)
            url = urlsplit(response.url)
            if url.hostname == TEST_TABLE and response.request.method == 'GET':
                # Do not retain SAS query secrets; record only the table name, status and owner-filter match.
                table_reads.append((url.path.split('/')[-1].split('(')[0], response.status,
                    owner is not None and owner.lower() in ' '.join(parse_qs(url.query).get('$filter', [])).lower()))
        page.on('response', response_seen)
        page.goto(args.origin.rstrip('/') + '/login', wait_until='domcontentloaded', timeout=120000)
        page.locator('#email').wait_for(timeout=120000)
        page.locator('#email').fill(email)
        if not args.no_remember:
            page.get_by_text('Remember this sign-in on this browser').click()
        with page.expect_response(lambda r: endpoint(r, IDENTITY, '/applications/' + APP + '/email-challenges') and r.request.method == 'POST', timeout=90000) as request:
            page.get_by_role('button', name='Request code').click()
        result = request.value
        print(json.dumps({'challengeHttpStatus': result.status}), flush=True)
        assert result.status == 202
        # Browser must independently parse the RFC response before rendering the OTP field.
        page.locator('#code').wait_for(timeout=90000)
        # Chromium may release the response body after WebAssembly consumes it.
        # A newly absent-before-request, exact synthetic row and subsequent
        # successful single-use redemption still bind the code to this challenge.
        try:
            expected = result.json()['challengeId']
        except Exception:
            expected = None
        code = read_code(email, expected)
        print('Exact synthetic challenge received.', flush=True)
        page.locator('#code').fill(code)
        print('Verification input filled.', flush=True)
        with page.expect_response(lambda r: endpoint(r, IDENTITY, '/auth') and r.request.method == 'POST', timeout=90000) as verified:
            page.get_by_role('button', name='Sign in', exact=True).click()
        del code
        print(json.dumps({'assertionHttpStatus': verified.value.status}), flush=True)
        assert verified.value.status == 200
        verified_row = read_row(email)
        assert not verified_row.get('RegistrationPending') and not verified_row.get('TestEmailCode') and uuid.UUID(verified_row['User']).int != 0
        owner = str(uuid.UUID(verified_row['User']))
        steps.append('verified-email')
        page.get_by_role('heading', name='Register as a biller').wait_for(timeout=90000)
        page.locator('#business-name').fill('Synthetic Portal acceptance')
        with page.expect_response(lambda r: endpoint(r, INVOICE, '/biller/registration') and r.request.method == 'POST', timeout=90000) as registered:
            page.get_by_role('button', name='Register and sign in').click()
        print(json.dumps({'registrationHttpStatus': registered.value.status}), flush=True)
        assert registered.value.status in (200, 201)
        page.wait_for_url('**/customers', timeout=90000)
        page.get_by_role('heading', name='Customers').wait_for(timeout=90000)
        steps.append('registered-and-authenticated')
        page.wait_for_timeout(3000)
        page.get_by_role('link', name='Invoices').click()
        page.get_by_role('heading', name='Invoices').wait_for(timeout=90000)
        page.wait_for_timeout(3000)
        page.get_by_role('link', name='Customers').click()
        page.get_by_role('heading', name='Customers').wait_for(timeout=90000)
        assert exchanges and all(x[0] == 'POST' and x[3] == 'application/x-www-form-urlencoded' for x in exchanges)
        assert any(x[1] == 200 and x[2] == 'application/json' for x in exchanges)
        assert not prohibited
        print(json.dumps({'exchangeMethodsAndStatuses': exchanges, 'resourceStatuses': resources}), flush=True)
        assert 200 in resources, 'No successful owned-resource SAS observed.'
        # Both read-only protected screens must query the verified subject partition.
        print(json.dumps({'tableReads': table_reads}), flush=True)
        assert any('Billee' in name and status == 200 and own for name,status,own in table_reads)
        assert any('Invoice' in name and status == 200 and own for name,status,own in table_reads)
        if args.no_remember:
            empty = page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(key => [null, '', '{}'].includes(localStorage.getItem(key)))")
            assert empty, 'Non-remembered session persisted credentials.'
            steps += ['owned-resource-sas', 'no-remember-cache-empty']
            print(json.dumps({'steps': steps, 'exchangeMethodsAndStatuses': exchanges, 'resourceStatuses': resources, 'tableReads': table_reads, 'browser': browser.version}))
            context.close(); browser.close()
            return
        # The old shared browser cache used the same keys. An absent cached access token
        # with retained verified Identity assertion exercises the shared refresh path.
        # The actual expired-token path is a separate acceptance case if lifetimes permit.
        page.evaluate("localStorage.removeItem('accessToken')")
        prior = len(exchanges)
        page.reload(wait_until='domcontentloaded', timeout=120000)
        page.get_by_role('heading', name='Customers').wait_for(timeout=90000)
        page.wait_for_timeout(3000)
        assert len(exchanges) > prior and exchanges[-1][0] == 'POST' and exchanges[-1][1] == 200
        steps.append('cached-assertion-renewal')
        # Only record lifetime metadata; advancing browser time alone would make the
        # server's fresh token look expired too. Use a real expiry test in a bounded
        # subsequent run if the deployed lifetime leaves enough time.
        def expiry(cache_key):
            jwt = page.evaluate("key => localStorage.getItem(key)", cache_key)
            part = jwt.split('.')[1]
            return json.loads(base64.urlsafe_b64decode(part + '=' * (-len(part) % 4)))['exp']
        access_expiry, assertion_expiry = expiry('accessToken'), expiry('idToken')
        expiry_gap_seconds = assertion_expiry - access_expiry
        # Returning registered biller: simulate a clean browser session on the same
        # synthetic address, verify a fresh code, no second registration and original subject.
        page.evaluate('localStorage.clear()')
        page.goto(args.origin.rstrip('/') + '/login?returnUrl=%2Finvoices', wait_until='domcontentloaded', timeout=120000)
        page.locator('#email').fill(email)
        with page.expect_response(lambda r: endpoint(r, IDENTITY, '/applications/' + APP + '/email-challenges') and r.request.method == 'POST', timeout=90000) as req:
            page.get_by_role('button', name='Request code').click()
        assert req.value.status == 202
        page.locator('#code').wait_for(timeout=90000)
        code = read_code(email, None, pending=False)
        page.locator('#code').fill(code)
        prior = len(exchanges)
        page.get_by_role('button', name='Sign in', exact=True).click()
        del code
        page.get_by_role('heading', name='Invoices').wait_for(timeout=90000)
        assert len(exchanges)==prior+1 and exchanges[-1][0]=='POST' and exchanges[-1][1]==200
        assert str(uuid.UUID(read_row(email)['User']))==owner
        steps.append('returning-biller-same-subject-no-registration')
        # There was never a deployed Portal; cache reopening and controlled local
        # expiry are testable here, not a prior public deployment upgrade.
        assert not prohibited
        steps.append('owned-resource-sas')
        print(json.dumps({'steps': steps, 'exchangeMethodsAndStatuses': exchanges, 'resourceStatuses': resources, 'tableReads': table_reads, 'browser': browser.version, 'accessAssertionExpiryGapSeconds': expiry_gap_seconds}))
        context.close()
        browser.close()


if __name__ == '__main__':
    try:
        main()
    except Exception as exception:
        # Classify rather than dump Playwright errors, which may include values or URLs.
        categories = [k for k in ('strict mode violation', 'not an input', 'Element is not enabled', 'Target page', 'Timeout', 'JSON', 'Navigation', 'Execution context', 'cannot be filled') if k.lower() in str(exception).lower()]
        raise SystemExit('Portal acceptance failed: ' + type(exception).__name__ + ' ' + ', '.join(categories)) from None
