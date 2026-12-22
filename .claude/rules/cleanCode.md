---
paths:
  - "**/*.cs"
---

# Clean code rules (C#)

## Naming
- PascalCase for types, methods and properties. camelCase for locals, parameters and private fields, with a `_` prefix for private fields (`_userService`).
- Names describe what the value is. No numeric suffixes or placeholders (`user_1` → `createdUser`), and a singular name for a single object (`User users` → `User user`).
- Interfaces start with `I`, and the file name matches the type name exactly (`ICategoryService` → `ICategoryService.cs`).

## Classes and methods
- Dependencies come in through constructor injection and are stored in `private readonly` fields. Never create services or repositories with `new`.
- Controllers stay thin: validate input, call a service, map, and return a result. Business rules belong in services, and data access belongs in repositories.
- Keep methods short and focused on one task. Prefer early returns over nested `if`/`else`.

## Nullability
- Nullable reference types are enabled. A value that can be null is declared with `?` (`Task<User?>`), and it is checked before use. Do not introduce new nullable warnings.

## Logging
- Use message templates, not string interpolation: `_logger.LogInformation("User logged in. UserId: {UserId}", user.Id)`, not `$"... {user.Id}"`.

## No magic values
- Settings that can change (thresholds, limits) come from `appsettings.json` through `IConfiguration`, as `PasswordStrength` does. Do not hard-code them.

## Tidiness
- Keep the default `using` directives that Visual Studio adds when it creates a file (`System`, `System.Collections.Generic`, `System.Linq`, `System.Text`, `System.Threading.Tasks`), even though `ImplicitUsings` makes them redundant. Remove any other `using` directive that the file does not use.
- Remove scaffolding comments such as `// For more information on enabling Web API...` and `// GET api/<UsersController>/5`. Write a comment only to explain *why*, not *what*.
- No commented-out code and no unused variables.
