# Invoice line layout compatibility

Related: Portal #3 (historical layout introduction), Portal #5 and Invoicing
#167 (server-owned application queries).

Current Portal access does not select a physical invoice item layout. Published
Invoicing Contracts 2.0.136 supplies the channel-neutral owned query DTOs.
The ordinary application-bearer `POST /invoices/get` returns a verified
committed logical snapshot for either historical legacy or scoped invoice
lines. The server derives the biller and group; the Portal does not request
raw storage signatures, query a Table, inspect legacy checkpoint internals, or
fall back to another source. Unknown or unverified lines and failed reads
cannot open an editable invoice.

The existing POST /invoices is unchanged, including NotifyBillee=false. The
server's 30-minute maximum invoice age remains authoritative; older invoices
display read-only. The local editor also checks age immediately before
editing/saving. No new hosting or PROD configuration is introduced.

Normal PR checks serve the actual local Release browser artifact and intercept
all network through the synthetic fixture. Current coverage includes both
committed layouts, same-owner navigation and local draft line preservation,
ownership errors, explicit unresolved-draft reconciliation and no unsafe
automatic POST retries. See [current authentication verification](authentication-verification.md)
for the exact shared package graph, acceptance process and historical receipts.
Earlier direct Table legacy and scoped logical GET tests were valid for that
historical version only, not acceptance of today's browser API.

The optional real TEST helper described in authentication-verification.md
uses normal owned Billee create and exact lookup for its separate synthetic
seed, then the existing notify-false invoice and owned POST query endpoint.
The source requires the accepted deployed command service and rejects Table/SAS
throughout. It remains subject to exact scoped authorization;
it is not a prerequisite for an operator to manually reproduce ordinary PR
acceptance. Do not run it against real invoice/Billee records or other tiers.
