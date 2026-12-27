# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

- Build: `dotnet build ApiProject.sln`
- Run (Development, Swagger enabled): `dotnet run --project ApiProject --launch-profile https`
  - Serves https://localhost:7280 and http://localhost:5000. The launch URL is `home.html`, and Swagger is at `/swagger`.
- Test: `dotnet test ApiProject.Tests` (xUnit + Moq). Unit tests are in `ApiProject.Tests/UnitTests/` (`Controllers`, `Services`, `Repositories`, `Mapping`), and they mock `NespressoContext` with Moq.EntityFrameworkCore. Integration tests are in `ApiProject.Tests/IntegrationTests/`. They use `DatabaseFixture`, which creates and drops a separate `Nesspreso_Tests` database on the local SQL Server.
- Hook tests: `python .claude/hooks/test_protect_tests.py -v` (`python -m unittest <path>` fails, because `.claude` starts with a dot). Once the hook is registered, it blocks Claude from running this command, so only the user can run it.
- Run git and dotnet commands from the project root, without `cd` or `git -C`.
- There is no linter configuration.

## Architecture

ASP.NET Core 10 Web API with EF Core 10, split into layers. Dependencies point one way:

`ApiProject` → `ApiProject.Services` → `ApiProject.Repositories` → `ApiProject.Entities`
(`ApiProject.DTOs` is referenced only by `ApiProject`.)

### Layers
- **ApiProject (Web / presentation):** controllers, DI registration in `Program.cs`, the static frontend in `wwwroot`, and NLog configuration. Controllers receive and return DTOs only. They convert DTOs to entities and back through the injected AutoMapper `IMapper`. The maps are defined in `ApiProject/AutoMapper.cs`.
- **ApiProject.DTOs:** the API's input and output contracts. These are C# `record`s with DataAnnotations validation, and several records are grouped in one file per area (for example `DtoUser.cs` holds `UserDto`, `UserRequestDto` and `LoginDto`).
- **ApiProject.Services (business logic):** one `I*Service` interface and its implementation per resource. Services work with entities, apply business rules, and log through an injected `ILogger<T>`.
- **ApiProject.Repositories (data access):** one `I*Repository` interface and its implementation per resource, using EF Core through `NespressoContext` (SQL Server).
- **ApiProject.Entities:** the EF entity classes that map to the database tables.

### Notes
- **Database-first:** `NespressoContext` uses explicit Fluent API mappings to existing tables and columns (for example table `categories` and column `ID`). There are no EF migrations. Schema changes are made in the database, and then the DbContext and entities are updated to match.
- **Request flow:** Controller → `I*Service` → `I*Repository` → `NespressoContext`.
- **Async/await:** every operation that touches the database is async in all layers. The detailed rules are in `.claude/rules/asyncAwait.md`.
- **REST principles:** all endpoints follow REST. The detailed rules are in `.claude/rules/restApi.md`.
- **Clean code:** naming, constructor injection, nullability, logging templates, no magic values, and the `using` directives to keep. The detailed rules are in `.claude/rules/cleanCode.md`.
- **Adding a resource:** create the entity, the repository with its interface, the service with its interface, the DTO records, the maps in `AutoMapper.cs`, and the controller. Then register the repository and the service with `AddTransient` in `Program.cs`. DI registration there is manual.
- **Logging:** NLog (`ApiProject/nlog.config`) writes JSON logs to the hard-coded path `D:\ApiProject\logs\` and emails errors over Gmail SMTP.
- **Frontend:** plain HTML and JS (`home.html` for register and login, `update.html` for editing a user). They call `api/*` endpoints with relative `fetch` calls.
- **Database name:** the database is `Nesspreso` (spelled this way on purpose).
  Do not rename it, or change it in connection strings.
- **Known issue:** passwords are stored in plain text in `users.password`.
  Never display, log or copy password values.

## Claude Code setup

### MCP (`.mcp.json`)
- `dab`: Data API builder over stdio. Read-only access to `Category`, `Product`,
  `Order`, `OrderItem` and `User`.

### Permissions and protections
- Permissions are set in `.claude/settings.json`, and a PreToolUse hook
  (`.claude/hooks/protect_tests.py`) adds more checks. Both are managed by the user.
- If an action is denied, or the user rejects it, do not try to reach the same result
  another way (another command, a script, an interpreter, build files, the API, or the
  database). Explain what you wanted to do and why, and let the user decide.
- Never write to the database directly. Data changes go through the API, and only
  with the user's approval. Running the integration tests is fine; they use their
  own `Nesspreso_Tests` database.

### Tests
- Test files in `ApiProject.Tests/` that git tracks are locked. You may write new
  test files; they lock when the user commits them.
- When a test fails, fix the production code, not the test. If you think a test is
  wrong, tell the user and let them change it.
- Do not change how tests compile or run in any indirect way (global usings,
  assembly attributes, build files, test configuration).