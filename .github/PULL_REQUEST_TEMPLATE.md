## Task Reference
- **Task ID:** `Tx.y`
- **Issue:** Closes #

## Summary of Changes
<!-- Describe what this PR implements or fixes concisely -->

## Files Changed & Ownership Check
- [ ] All modified files belong to my task's **"You own"** scope (plus own tests/docs)
- [ ] Cross-task dependencies use shared BLL interfaces (`Part 5.4`) and `// TODO(Tx.y)` markers

## Definition of Done (Part 13.4)
- [ ] Builds with zero warnings (`dotnet build`)
- [ ] All unit/integration tests pass (`dotnet test`)
- [ ] Formatting clean (`dotnet format`)
- [ ] Architecture rules (Parts 10 & 13) followed: no `DbContext` in Controllers/Views, no business rules in Controllers/Views, no `.Result`/`.Wait()`
- [ ] `[Authorize(Roles = ...)]`, `[ValidateAntiForgeryToken]` on POSTs, and record-level ownership checks (`BR-07`) applied
- [ ] Arabic (`.ar.resx`) and English (`.en.resx`) resource strings added; RTL/LTR checked *(if UI changed)*
- [ ] Audit log / notification hooks wired where required (`Parts 4.8–4.9`)
- [ ] `HANDOFF` comment block updated at the top of main classes
- [ ] Happy path and at least one failure path tested
- [ ] No secrets, credentials, or `wwwroot/uploads/` files committed

## How to Test
1. 
2. 
