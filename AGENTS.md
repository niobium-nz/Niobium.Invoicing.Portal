# Portal repository delivery instructions

## Reviewed changes

The repository owner restored the normal reviewed PR process on 26 December 2026. This supersedes any earlier temporary direct-main or no-review allowance.

- Make and preserve work on a feature branch; submit a pull request targeting `main`. Do not push directly to main, including for documentation or configuration changes.
- Use the authorized implementation account and request `5he11` as reviewer. Verify the reviewer assignment is recorded. The configured native Codex code and security review runs on behalf of `5he11`; a requested reviewer or pending check alone is not an approval.
- Monitor review submissions, threads and comments for the exact current head. Address findings, push corrections and recheck the current head. No open review issue or concern may be ignored. A private or author self-review does not replace the native review.
- Verify `Portal checks` succeeds on the exact reviewed source, including locked public packages, Release build and controlled browser tests. For changed authentication or application access behavior, also obtain the corresponding actual authorized TEST browser acceptance against the intended reviewed Invoicing service revision; do not treat a compiled browser harness as live proof.
- Merge and close the PR only after the native review has approved the exact current head on behalf of `5he11`, all required checks are successful and review concerns are resolved. If main or the PR changes, revalidate the tested merge content. Verify the recorded merge and post-merge checks. Report an actual external review or permission blocker; do not impersonate the reviewer, bypass protection or assume a missing approval.
- Keep useful WIP and a short handoff on the remote feature branch when paused. Continue independent authorized work while external checks run.

## Scope

The Portal is local-development-only; do not create a hosted Portal environment. Consume signed released Niobium packages and committed lockfiles. Preserve the shared Identity protocol and the existing owned application boundary. Test using the repository's isolated synthetic/browser paths, never real customer data or credential material in source or public workflow reports.
