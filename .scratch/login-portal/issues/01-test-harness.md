# 01: Set up a test project for running the app in memory

**What to build:** A place for every later ticket to write tests that run the real app in memory. Add a solution file that includes the web project and a new xUnit tests project. The tests project provides a reusable in-memory app host (`WebApplicationFactory`) that points the app at a throwaway SQLite database, plus a test HTTP client that keeps cookies between requests. Prove it works with one simple test that requests the home page and gets a success response. See the Testing Decisions section of `.scratch/login-portal/spec.md`.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [x] A solution file includes the web project and the tests project, and building it builds both
- [x] The tests project uses xUnit and references the web project
- [x] A reusable in-memory app host is available to tests, using a throwaway SQLite database that is isolated per test run
- [x] Tests can get an HTTP client that keeps cookies between requests
- [x] A simple test that requests the home page passes
- [x] `dotnet test` from the repo root runs the suite green

## Comments

- Implemented in 3f4f0df and 6616d53. `AppFactory` (`tests/CIDM4390Final.Tests`) sets `ConnectionStrings:DefaultConnection` to a temp SQLite file (one per factory instance, `Pooling=False`, deleted on dispose); ticket 02 should read that key. `CreateCookieClient()` keeps cookies and does not follow redirects.
- For ticket 02: the factory leaves the environment as Development (the `WebApplicationFactory` default), so Development migrate-and-seed will run in tests too. Decide deliberately whether to keep that or use a separate test environment with its own seeding.
