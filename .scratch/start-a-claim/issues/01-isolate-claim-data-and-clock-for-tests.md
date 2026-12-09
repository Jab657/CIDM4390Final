# 01: Isolate claim data and the clock for tests

**What to build:** A prefactor that makes the Claim flow testable without touching real data. The Claim store takes its data folder (the claims file and stored documents) from configuration, falling back to the app's own data folder as it does today. It reads "now" from a `TimeProvider` registered with the app (the system clock in production) instead of the system clock directly. The test host gives each test class its own throwaway data folder, deleted on dispose, and a fixed clock that tests can set. No visible behaviour changes for Users.

**Blocked by:** None (can start immediately)

**Status:** done

- [x] The Claim store's data folder is configurable, and the default location is unchanged when no setting is given
- [x] The Claim store gets the current time only from an injected `TimeProvider`, including the submission window and every timestamp it records
- [x] The app registers the system `TimeProvider` by default
- [x] The test host points the Claim store at a fresh temporary folder per test class and deletes it on dispose
- [x] The test host replaces the `TimeProvider` with a fixed clock that tests can set
- [x] All existing tests in the `tests/` project still pass
- [x] Running the test suite no longer creates or changes anything in the app's real data folder

Spec: `.scratch/start-a-claim/spec.md`
