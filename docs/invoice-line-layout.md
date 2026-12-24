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
