# CatalogZip — repository instructions

## Start each task

- Read this file and any applicable directory-level instructions.
- Read `docs/product/STATUS.md` if present, the relevant milestone in `docs/product/IMPLEMENTATION_PLAN.md`, and the applicable requirements in `docs/product/SPEC.md`.
- Inspect the working tree and relevant code/tests. Treat STATUS as a handoff summary to verify, not proof that code works.
- If STATUS does not exist, create it from observed repository state. Do not invent completed work.
- Follow the user's current task scope. The default initial assignment is M0–M1; later milestones require a task that includes them.

## Requirements and scope

- `docs/product/SPEC.md` defines product behavior and acceptance criteria; `docs/product/IMPLEMENTATION_PLAN.md` defines delivery order. Current explicit user instructions take precedence; reconcile affected documentation when they change scope.
- Do not rewrite requirements to make an implementation appear correct. Report material conflicts and propose a resolution; continue independent work where possible.
- Resolve routine reversible implementation choices without repeatedly asking permission. Document meaningful assumptions and unresolved uncertainties.
- Complete the assigned milestone, including verification and run instructions. Do not stop at scaffolding or a plan when implementation was requested.
- Do not implement future milestones merely because they appear in the roadmap.
- No billing, Shopify OAuth, AI integrations, new platforms, microservices or orchestration unless explicitly included in the task.

## Implementation

- Use the stack and module boundaries in the plan; prefer the simplest design that satisfies the spec.
- Keep parsing, catalogue grouping, export planning and archive behavior testable independently of HTTP.
- Preserve unrelated user changes. Do not reset the checkout, remove unrelated files or initialize extra repositories/worktrees without a concrete need.
- Verify available SDKs and package compatibility. Do not invent dependency versions. Pin resolved dependencies and retain applicable lockfiles.
- Never weaken destination checks, limits, session ownership or cleanup merely to make a test pass.
- Local prototype behavior must not be described as production-ready without meeting the beta requirements.

## Verification

- Run meaningful checks appropriate to the changed behavior and the assigned milestone. Read actual project configuration for exact commands; do not assume a solution filename or nonexistent npm script.
- Include regression coverage for corrected logic where practical. Prefer deterministic synthetic fixtures and controlled HTTP transports over mandatory live CDN tests.
- Keep live download smoke tests explicit and opt-in; distinguish their results from offline acceptance tests.
- If a check cannot run, record the reason and the reproduction command. Never claim a build/test passed without executing it.
- An item is complete only when its behavior and milestone acceptance criteria are verified. Use `implemented; verification pending` when appropriate.

## Documentation maintenance

- Update `docs/product/STATUS.md` after a meaningful task, on milestone completion, and before handing work to another agent/session. Do not update it after every file edit.
- Keep STATUS concise, replacing stale current-state statements instead of accumulating a transcript.
- Required STATUS sections: current milestone/task; completed behavior; verification commands/results; known gaps/blockers; next concrete action.
- Reference relevant acceptance IDs from SPEC when useful. Distinguish planned checks from executed checks, and passing checks from partial/unverified outcomes.
- Never copy secrets, private CSV content, customer details or signed URLs into shared documentation.
- Update README when setup/run commands or externally visible behavior change.
- Update IMPLEMENTATION_PLAN only when execution order, task breakdown or milestone criteria actually change; routine progress belongs in STATUS.
- Update SPEC only for an explicitly requested requirement change or an agreed clarification. Do not edit it automatically after every implementation task.
- Record substantial architectural decisions in `docs/architecture/decisions/NNNN-short-title.md`: context, decision and consequences. Create the directory when the first real decision needs recording; do not document trivial choices.
- Update this AGENTS file only for durable workflow conventions or recurring mistakes, not temporary task status. Do not add unrelated restrictions or approval requirements.

## Private data and artifacts

- Keep `tests/fixtures/private/`, real merchant exports, downloaded images, generated archives, SQLite files, temporary data and credentials out of Git by default.
- Track synthetic fixtures, source code, migrations, lockfiles and project documentation, including AGENTS and STATUS.
- Do not ignore all CSV/image files: synthetic fixtures may legitimately belong in Git. Use targeted ignore rules.
- Do not log full source URLs with query strings, CSV bodies, session tokens or unnecessary catalogue data.
- Keep credentials in appropriate local secret/configuration mechanisms, never in source or examples.

## Collaboration and external actions

- One implementation agent is the default. Use delegation only when explicitly requested by the user or an applicable project instruction authorizes a specific task.
- If several agents are assigned, agree on file ownership; the lead agent owns shared STATUS updates. Reviewers report findings without editing implementation unless assigned to fix them.
- Perform local implementation and tests within the authorized scope. Public deployment, paid resource provisioning, release publication and outreach require an explicit instruction covering the action; do not infer authorization from a roadmap entry.
- Do not push branches or create commits unless requested or already authorized. Suggest a logical commit when useful.

## Task handoff

- Finish with a concise report: behavior changed, checks actually run, remaining risks/gaps, and next milestone/task.
- Include relevant paths. Ensure STATUS agrees with the report and repository state.
- Keep unfinished work and failed checks visible; never claim the entire product is complete when only a milestone is done.
