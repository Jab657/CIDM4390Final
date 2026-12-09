# Cookie authentication with a single Role per User, not ASP.NET Core Identity

Every User has exactly one Role (or none yet), and that Role alone decides which Portal they may enter. We authenticate with plain ASP.NET Core cookie authentication against our own `User` table, which stores the Role as a single nullable column, and verify passwords with the framework's `PasswordHasher<T>`. ASP.NET Core Identity was rejected because its roles are many-to-many, so "exactly one Role" would have to be enforced on top of it, and its scaffolding (UI, stores, tables) is far larger than login-and-route-by-Role needs.

## Consequences

- Features Identity gives for free are ours to build if they are ever wanted: lockout after failed logins, self-registration, password reset, email confirmation and two-factor login. All are out of scope for PBI #3.
- Moving to Identity later means migrating the `User` table and its password hashes. `PasswordHasher<T>` produces the same hash format Identity uses, so existing passwords would carry over.
