#!/usr/bin/env python3
"""Synthetic local Portal exchange outcomes. Never contacts any real Identity or Invoicing service."""
import base64
import json
import os
import sys
from urllib.parse import parse_qs, urlsplit
from playwright.sync_api import sync_playwright
from verify_offline_expiry import APP, CHALLENGE, NOW, IDENTITY, INVOICE, jwt

EMAIL = "offline@example.invalid"
CODE = "12345678"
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
    origin = urlsplit(base_url)
    assert origin.scheme == "http" and origin.hostname == "127.0.0.1" and origin.port
    state = {"challenge":0, "assertion":0, "exchange":0, "registration":0, "unexpected":0}
    assertion = jwt(APP, "niobium.platform", NOW+3600)
    expected_auth = "Basic " + base64.b64encode(f"{APP}|{EMAIL}:EMAIL:{CHALLENGE.replace('-', '')}:{CODE}".encode("ascii")).decode("ascii")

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
        if url.hostname == IDENTITY and url.path == f"/applications/{APP}/email-challenges" and req.method == "POST":
            state["challenge"] += 1
            if json.loads(req.post_data or "{}") != {"email":EMAIL}:
                state["unexpected"] += 1
                route.fulfill(status=400, headers=HEADERS, json={"error":"invalid_request"})
                return
            route.fulfill(status=202, headers=HEADERS, json={"challengeId":CHALLENGE})
            return
        if url.hostname == IDENTITY and url.path == "/auth" and req.method == "POST":
            state["assertion"] += 1
            if req.all_headers().get("authorization") != expected_auth:
                state["unexpected"] += 1
                route.fulfill(status=401, headers=HEADERS)
                return
            route.fulfill(status=200, headers=HEADERS|{"Authorization":"Bearer "+assertion})
            return
        if url.hostname == INVOICE and url.path == "/token" and req.method == "POST":
            state["exchange"] += 1
            form = parse_qs(req.post_data or "")
            if (form.get("subject_token") != [assertion] or form.get("resource") != ["https://"+INVOICE]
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
        assert state == {"challenge":1, "assertion":1, "exchange":1 if reset else 2, "registration":0, "unexpected":0}
        assert page.evaluate("() => ['idToken','accessToken','resourceTokens'].every(k=>[null,'','{}'].includes(localStorage.getItem(k)))")
        print(json.dumps({"case":case,"result":"passed","freshSignInRequired":reset,
                          "exchangeAttempts":state["exchange"]}),flush=True)
    finally:
        context.close()


def main():
    assert len(sys.argv) == 2
    url = sys.argv[1].rstrip("/")
    with sync_playwright() as p:
        browser = p.chromium.launch(channel=os.environ.get("PLAYWRIGHT_CHANNEL","chrome"),headless=True)
        try:
            for case, (status,payload,reset) in CASES.items():
                run_case(browser,url,case,status,payload,reset)
        finally:
            browser.close()


if __name__ == "__main__":
    main()
