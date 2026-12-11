# Accounts

Owns first-run setup, signing in, passwords and lockout, inviting and removing people, the security settings, and
API tokens.

Manager: `AccountManager`. Engines: `SecurityEngine` (hashing, tokens, links), `AccountValidationEngine`.

- Invites are optional: a household of one is complete, and nothing may depend on how many people it has.
- Managers don't check roles; admin-only endpoints use `[Authorize(Policy = Sessions.AdminPolicy)]` in ChefBot.Api.
- Secrets (passwords, tokens, invite links) are stored only as hashes.
- Publishes: `KitchenOpened`, `MemberJoined`, `SecuritySettingsChanged`. Handles nothing.

Tests: `tests/ChefBot.Core.Tests/Accounts/`, run with `scripts/check.sh Accounts`.
