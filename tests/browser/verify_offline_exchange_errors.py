#!/usr/bin/env python3
"""Synthetic local Portal exchange outcomes. Never contacts any real Identity or Invoicing service."""
import json
import os
import sys
from urllib.parse import parse_qs, urlsplit
from playwright.sync_api import Error, sync_playwright
from verify_offline_expiry import APP, SID, EMAIL, CODE, NOW, IDENTITY, INVOICE, jwt, require_origin, AppLoginFixture

HEADERS = {"access-control-allow-origin":"*", "access-control-allow-headers":"*",
           "access-control-allow-methods":"GET, POST, OPTIONS",
           "access-control-expose-headers":"Authorization", "cache-control":"no-store"}

CASES = {
    "legacy_invalid_grant": (400, {"error":"invalid_grant"}, True),
    "rfc_invalid_subject": (400, {"error":"invalid_request","niobium_error_reason":"invalid_subject_token"}, True),
    "invalid_client": (400, {"error":"invalid_client"}, True),
    "invalid_target": (400, {"error":"invalid_target"}, True),
    "other_invalid_request": (400, {"error":"invalid_request"}, False),
    "service_unavailable": (503, {"error":"temporarily_unavailable"}, False),
}


def run_case(browser, base_url, case, status, payload, reset):
    origin = require_origin(["fixture",base_url])
    state = {"exchange":0, "registration":0, "unexpected":0}
    assertion = jwt(APP, "niobium.platform", NOW+3600)
    login = AppLoginFixture({EMAIL:SID}, HEADERS)

    def fixture(route):
        req = route.request
        url = urlsplit(req.url)
        if url.scheme == origin.scheme and url.hostname == origin.hostname and url.port == origin.port:
            route.continue_()
            return
        if url.scheme != "https" or url.hostname not in (IDENTITY, INVOICE) or url.port not in (None, 443):
            state["unexpected"] += 1
            route.abort()
            return
        if req.method == "OPTIONS":
            route.fulfill(status=204, headers=HEADERS)
            return
        if login.respond(route): return
        if url.hostname == INVOICE and url.path == "/token" and req.method == "POST":
            state["exchange"] += 1
            form = parse_qs(req.post_data or "")
            if (login.validations != 1 or form.get("subject_token") != [assertion] or form.get("resource") != ["https://"+INVOICE]
                    or form.get("client_id") != ["niobium-invoicing-exchange-test"]
                    or req.headers.get("x-invoicing-application") != APP):
                state["unexpected"] += 1
                route.fulfill(status=400, headers=HEADERS, json={"error":"invalid_target"})
                return
            if state["exchange"] == 1:
                route.fulfill(status=status, headers=HEADERS, json=payload)
            else:
                # A successful retry still requires explicit service registration;
                # do not manufacture a biller or complete an actual login.
                route.fulfill(status=400, headers=HEADERS, json={"error":"registration_required"})
            return
        if url.hostname == INVOICE and url.path == "/biller/registration":
            state["registration"] += 1
        else:
            state["unexpected"] += 1
        route.abort()

    context = browser.new_context(service_workers="block")
    context.route("**/*", fixture)
    try:
        page = context.new_page()
        page.goto(base_url+"/login", timeout=120000)
        page.locator("#email").wait_for(timeout=120000)
        page.locator("#email").fill(EMAIL)
        page.get_by_role("button", name="Request code", exact=True).click()
        page.locator("#code").fill(CODE)
        page.get_by_role("button", name="Sign in", exact=True).click()
        if reset:
            page.get_by_text("Sign-in could not be accepted. Start again.", exact=True).wait_for(timeout=15000)
            page.get_by_role("button", name="Request code", exact=True).wait_for(timeout=15000)
            assert not page.get_by_role("button", name="Retry sign in", exact=True).is_visible()
            assert state["exchange"] == 1
        else:
            page.get_by_text("Sign-in is temporarily unavailable. Retry without requesting another code.", exact=True).wait_for(timeout=15000)
            page.get_by_role("button", name="Retry sign in", exact=True).click()
            page.get_by_role("heading", name="Register as a biller").wait_for(timeout=15000)
            assert state["exchange"] == 2
        assert (login.deliveries, login.verifications, login.validations) == (1,1,1)
        assert state == {"exchange":1 if reset else 2, "registration":0, "unexpected":0}
        assert page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(k=>[null,'','{}'].includes(localStorage.getItem(k)))")
        print(json.dumps({"case":case,"result":"passed","freshSignInRequired":reset,
                          "exchangeAttempts":state["exchange"]}),flush=True)
    finally:
        context.close()


def run_refusal(browser, base_url, failure):
    origin = require_origin(["fixture",base_url])
    other_email = "other@example.invalid"
    login = AppLoginFixture({EMAIL:SID,other_email:SID}, HEADERS, failure)
    unexpected = []
    def fixture(route):
        req = route.request
        url = urlsplit(req.url)
        if (url.scheme,url.hostname,url.port)==(origin.scheme,origin.hostname,origin.port):
            route.continue_()
            return
        if url.scheme == "https" and url.hostname in (IDENTITY,INVOICE) and url.port in (None,443):
            if req.method == "OPTIONS":
                route.fulfill(status=204,headers=HEADERS)
                return
            if login.respond(route):
                return
        unexpected.append((url.hostname,url.path,req.method))
        route.abort()
    context = browser.new_context(service_workers="block")
    context.route("**/*",fixture)
    try:
        page = context.new_page()
        page.goto(base_url+"/login",timeout=120000)
        page.locator("#email").fill(other_email,timeout=120000)
        page.get_by_text("Remember this sign-in on this browser").click()
        page.locator("#email").fill(EMAIL)
        assert not page.locator('input[type=checkbox]').is_checked()
        page.get_by_text("Remember this sign-in on this browser").click()
        page.get_by_role("button",name="Request code",exact=True).click()
        if failure.startswith("delivery_"):
            page.get_by_text("Please wait before requesting another code." if failure.endswith("throttled") else
                             "Unable to request a code. Check your email address and try again.",exact=True).wait_for(timeout=15000)
            assert not page.locator("#code").is_visible()
            assert (login.deliveries,login.verifications,login.validations)==(1,0,0)
            remember = page.locator('input[type=checkbox]')
            assert remember.is_checked()
            # Dispatch an unchanged value, then genuinely edit the mailbox.
            page.locator("#email").dispatch_event("input")
            assert remember.is_checked()
            page.locator("#email").fill(other_email)
            assert not remember.is_checked()
            login.failure = "verification_rejected"
            page.get_by_role("button",name="Request code",exact=True).click()
            page.locator("#code").fill(CODE)
            assert login.pending == other_email and not remember.is_checked()
            page.get_by_role("button",name="Sign in",exact=True).click()
            page.get_by_text("Verification failed. Check the code or request a new one.",exact=True).wait_for(timeout=15000)
            assert (login.deliveries,login.verifications,login.validations)==(2,1,0)
        else:
            assert page.locator("#email").is_disabled()
            assert page.locator('input[type=checkbox]').is_disabled()
            # The HTML maxlength is guidance; force overly long values through
            # the normal bound input to prove the component rejects them.
            page.locator("#code").evaluate("el => el.removeAttribute('maxlength')")
            for invalid in ("12345","１２３４５６","1234567","12345678"):
                page.locator("#code").fill(invalid)
                assert page.locator("#code").input_value()==invalid
                page.get_by_role("button",name="Sign in",exact=True).click()
                page.get_by_text("Enter the six-digit code.",exact=True).wait_for(timeout=15000)
                assert login.verifications==0
            page.locator("#code").fill(CODE)
            page.get_by_role("button",name="Sign in",exact=True).click()
            page.get_by_text("Verification failed. Check the code or request a new one.",exact=True).wait_for(timeout=15000)
            assert (login.deliveries,login.verifications,login.validations)==(1,1,int(failure.startswith("validation_")))
            assert page.locator("#code").input_value()==""
            page.get_by_role("button",name="Use another email or request a new code").click()
            page.get_by_role("button",name="Request code",exact=True).wait_for(timeout=15000)
            assert page.locator("#email").input_value()==""
            assert not page.locator('input[type=checkbox]').is_checked()
        assert not unexpected
        assert not page.get_by_role("heading",name="Register as a biller").is_visible()
        assert page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(k=>[null,'','{}'].includes(localStorage.getItem(k)))")
        print(json.dumps({"case":failure,"result":"passed","exchangeOrRegistration":0}),flush=True)
    finally:
        context.close()


def run_departure(browser, base_url, phase):
    origin = require_origin(["fixture",base_url])
    login = AppLoginFixture({EMAIL:SID}, HEADERS)
    held = []
    state = {"exchange":0,"registration":0,"unexpected":0}
    def fixture(route):
        req = route.request
        url = urlsplit(req.url)
        if (url.scheme,url.hostname,url.port)==(origin.scheme,origin.hostname,origin.port):
            route.continue_()
            return
        if url.scheme != "https" or url.hostname not in (IDENTITY,INVOICE) or url.port not in (None,443):
            state["unexpected"]+=1
            route.abort()
            return
        if req.method=="OPTIONS":
            route.fulfill(status=204,headers=HEADERS)
            return
        expected_entry = {"loginKind":"email","identity":EMAIL}
        if phase=="verification":
            expected_entry["credential"]=CODE
        if (phase in ("delivery","verification") and url.hostname==IDENTITY and url.path==f"/applications/{APP}/auth"
                and req.method=="POST" and req.post_data and json.loads(req.post_data).get("logins")==[expected_entry]):
            held.append(route)
            return
        if login.respond(route):
            return
        if url.hostname==INVOICE and url.path=="/token" and req.method=="POST":
            state["exchange"]+=1
            assert login.validations==1
            assert parse_qs(req.post_data or "").get("subject_token")==[login.assertion]
            if phase=="exchange":
                held.append(route)
            else:
                route.fulfill(status=400,headers=HEADERS,json={"error":"registration_required"})
            return
        if url.hostname==INVOICE and url.path=="/biller/registration" and req.method=="POST" and phase=="registration":
            state["registration"]+=1
            assert req.headers.get("authorization")=="Bearer "+login.assertion
            held.append(route)
            return
        state["unexpected"]+=1
        route.abort()
    context=browser.new_context(service_workers="block")
    context.route("**/*",fixture)
    try:
        page=context.new_page()
        page.goto(base_url+"/login",timeout=120000)
        page.locator("#email").fill(EMAIL,timeout=120000)
        page.get_by_text("Remember this sign-in on this browser").click()
        page.get_by_role("button",name="Request code",exact=True).click()
        if phase!="delivery":
            page.locator("#code").fill(CODE)
            page.get_by_role("button",name="Sign in",exact=True).click()
        if phase=="registration":
            page.locator("#business-name").fill("Synthetic departure")
            page.get_by_role("button",name="Register and sign in").click()
        for _ in range(150):
            if held:
                break
            page.wait_for_timeout(100)
        assert len(held)==1
        # Same-WASM departure disposes only the Login component. The attempted
        # response must not publish a session, exchange further, or navigate.
        page.evaluate("() => Blazor.navigateTo('/offline-fixture-departed')")
        page.wait_for_url("**/offline-fixture-departed",timeout=15000)
        page.get_by_text("Sorry, there's nothing at this address.",exact=True).wait_for(timeout=15000)
        route=held.pop()
        try:
            if phase in ("delivery","verification"):
                login.respond(route)
            elif phase=="exchange":
                route.fulfill(status=200,headers=HEADERS,json={
                    "access_token":jwt("Niobium.Invoicing.Client.Test","Niobium.Invoicing.Server.Test",NOW+3600,True),
                    "issued_token_type":"urn:ietf:params:oauth:token-type:access_token","token_type":"Bearer","expires_in":3600})
            else:
                route.fulfill(status=201,headers=HEADERS,json={})
        except Error:
            # Browser AbortController may already have canceled this request.
            pass
        page.wait_for_timeout(500)
        assert urlsplit(page.url).path=="/offline-fixture-departed"
        assert state=={"exchange":int(phase in ("exchange","registration")),"registration":int(phase=="registration"),"unexpected":0}
        assert page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(k=>[null,'','{}'].includes(localStorage.getItem(k)))")
        page.evaluate("() => Blazor.navigateTo('/billees')")
        page.locator("#email").wait_for(timeout=15000)
        assert page.locator("#email").input_value()==""
        assert not page.locator('input[type=checkbox]').is_checked()
        assert not page.locator("#code").is_visible()
        print(json.dumps({"case":"departed_"+phase,"result":"passed","sessionPublished":False}),flush=True)
    finally:
        context.close()


def main():
    require_origin(sys.argv)
    url = sys.argv[1]
    with sync_playwright() as p:
        browser = p.chromium.launch(channel=os.environ.get("PLAYWRIGHT_CHANNEL","chrome"),headless=True)
        try:
            for case, (status,payload,reset) in CASES.items():
                run_case(browser,url,case,status,payload,reset)
            for failure in ("delivery_throttled","delivery_malformed","verification_rejected","verification_denied",
                            "verification_throttled","verification_malformed","validation_rejected","validation_no_store_missing"):
                run_refusal(browser,url,failure)
            for phase in ("delivery","verification","exchange","registration"):
                run_departure(browser,url,phase)
        finally:
            browser.close()


if __name__ == "__main__":
    main()
