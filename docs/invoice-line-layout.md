# Invoice line layout compatibility

Related: Portal #3, Invoicing #120.

The persisted invoice checkpoint is authoritative. The shared Contracts 2.0.113
`GetItemLayout()` chooses either the existing legacy InvoiceItem table query
or the authenticated service GET `/{issuer}/invoices/{invoice}/items` for scoped
lines. The latter returns the same logical InvoiceItem contract, not the physical
owner-partitioned storage row. Unknown checkpoints and failed reads never select
the other layout, and the detail page does not expose editing when lines failed
to load. The legacy read path/permissions remain unchanged.

The existing POST /invoices is unchanged, including NotifyBillee=false. The
server's 30-minute maximum invoice age remains authoritative; older invoices
are displayed read-only, and the UI checks age again before editing/saving.
No new hosting or PROD configuration is introduced.

Offline Release browser regression: five controlled cases (legacy, scoped,
403, unsupported checkpoint, and fresh scoped), own fixture API bearer, no
fallback, historical details/totals, and one intercepted normal Save request
preserving the logical line. The fixture never transmits its synthetic requests
outside the loopback/intercepted browser. Real TEST acceptance remains pending
on deployment of the matching service candidate and synthetic fixtures.

For an explicitly authorized synthetic TEST acceptance, serve the matching local
Release then run:

```sh
python tests/browser/verify_test_scoped_items.py http://127.0.0.1:48727 \
  --expected-server <reviewed-exact-test-commit> \
  --receipt /private/local/path/fresh-synthetic-fixture.json
```

This is not part of unattended CI: it creates one synthetic biller/customer and
invoice via the normal TEST auth/owned Billee SAS and invoice API, edits using the
actual browser detail, and verifies the readback. It does not send a notification.
The private 0600 receipt records identifiers for separately authorized fixture
reconciliation (never tokens or codes); it is not automatically deleted or
committed. Execute only when the candidate publisher has succeeded, and never
point this script at another environment or real customer.
