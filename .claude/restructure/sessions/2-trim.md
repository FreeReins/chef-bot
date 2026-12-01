# Session 2: trim the boilerplate first

Goal: guard clauses and publish-then-commit pairs take one line each, everywhere, before any code moves. Later
sessions then move less code, and their splits are about responsibility, not size. No behaviour change: the same
exceptions with the same messages.

Measured at the start (ChefBot.Core): 125 `throw new RuleViolationException`, 27 `NotFoundException`,
12 `ConflictException` and 1 `NotAllowedException`, mostly as four-line `if (...) { throw ...; }` blocks (109 of them
in `ValidationEngine*.cs`). There are 62 `messages.PublishAsync` calls, nearly all followed by `CommitAsync`.

## Steps

1. **`Engines/Rule.cs`** (static, internal). It moves to `ChefBot.Engines` in session 4. Use the nullable-flow
   attributes so the compiler still knows what holds after a check:
   ```csharp
   public static void Require([DoesNotReturnIf(false)] bool condition, string message);  // RuleViolationException
   public static void Allowed([DoesNotReturnIf(false)] bool condition, string message);  // NotAllowedException
   public static void NoConflict([DoesNotReturnIf(true)] bool conflict, string message); // ConflictException
   public static T OrNotFound<T>([NotNull] this T? value, string message) where T : class;   // NotFoundException
   public static T OrNotFound<T>([NotNull] this T? value, string message) where T : struct;
   public static T OrRuleViolation<T>([NotNull] this T? value, string message) (class + struct)
   ```
   Read `condition` as "what must be true", so `Rule.Require(name is not "", "…")`. Flip conditions carefully, and
   keep each message exactly as it is (tests and the web page match on some).
2. **`ResourceAccess/Contracts/Services/MessageAccessExtensions.cs`**:
   `CommitAsync(this IMessageAccess messages, CancellationToken cancellationToken, params object[] events)`
   publishes each event in order, then commits. Replace every `PublishAsync…; CommitAsync` run with it. Keep a
   bare `PublishAsync` only where the publish is conditional or far from the commit. `FakeMessages` needs no change
   because the extension calls the interface.
3. Convert the call sites, one area at a time, running `scripts/check.sh` after each: `ValidationEngine*.cs` first
   (the biggest win), then managers, then the rest of Engines, then ResourceAccess. `if` blocks that do more than
   throw stay as they are.
4. **Tests:**
   - `RuleTests` covers each helper: it throws the right exception with the message, and passes the value through.
   - Add `Exceptions_are_thrown_through_Rule` to ArchitectureTests: scan `src/ChefBot.Core/**/*.cs` and fail on any
     `throw new (RuleViolation|NotFound|Conflict|NotAllowed)Exception` outside `Rule.cs`. That keeps one way to do it.
5. Update FileSizeTests' allow-list if a listed file dropped under its cap. Record the line counts before and after
   (`find src/ChefBot.Core -name '*.cs' -not -path '*/obj/*' | xargs cat | wc -l`) in STATUS.

Done when: `scripts/check.sh` is clean, the new architecture test passes, and STATUS has the before/after counts.
