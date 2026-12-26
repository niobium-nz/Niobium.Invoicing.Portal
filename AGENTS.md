# Portal repository delivery instructions

## Reviewed changes

The owner restored PR-only delivery on 26 December 2026 (Pacific/Auckland), then selected independent agent-driven review on behalf of `5he11` rather than native automatic Codex review as its required executor. This supersedes previous temporary direct-main/no-review allowances and previous native-only approval wording. GitHub protections and required checks remain unchanged.

- Make and preserve work on a feature branch; submit a pull request targeting `main`. Do not push directly to main, including documentation and configuration.
- Use the authorized implementation account (normally `niobium-nz`) and request `5he11` as reviewer. Verify the assignment. The implementation agent must explicitly hand the exact PR, current head/base, test evidence and open concerns to a genuinely separate review agent; a GitHub reviewer request is not the agent handoff.
- Use GPT-6.2 Astra with Ultra reasoning as the normal review-agent configuration. Record the actual model and reasoning effort in the PR's formal review, including any owner-authorized alternative rather than assuming a model or silent substitution. The independent reviewer inspects the actual diff, source context, scope, tests, security and unresolved findings. It must make its own decision and verify the genuine authorized `5he11` connection before submitting a formal current-head GitHub review.
- Monitor review submissions, threads, comments and any supplementary native Codex findings. Address concrete concerns, push corrections, and repeat verification and independent review of the new head. Native automatic review is not required as the review executor; existing native findings remain relevant if raised. A pending review, comment, reaction, private reviewer task or prior-head approval is not formal approval.
- Verify `Portal checks` succeeds on exact reviewed source, including locked public packages, Release build and controlled browser tests. Changed authentication or application access additionally needs the appropriate actual authorized TEST browser proof against the intended Invoicing service revision; a compiled harness isn't live proof.
- Merge and close only after the genuine independent `5he11` approval of the exact current head, successful required checks and resolved review concerns. If main or the PR changes, revalidate the tested merge content. Verify normal recorded merge and post-merge checks. No author self-approval, fabricated result or protection bypass; report actual unavailable reviewer connection/permission/model if it genuinely blocks completion.
- Keep useful WIP and a short handoff on the remote feature branch when paused; continue independent authorized work during external checks.

## Scope

The Portal is local-development-only, not a hosted website. Consume signed released Niobium packages and committed lockfiles. Preserve the shared Identity protocol and existing owned application boundary. Test using isolated synthetic/browser paths, never real business data or credential material in public reports.
