---
paths:
  - "**/*.cs"
---

# Async/await rules

Every operation that touches the database is async in all layers.

- Repositories use the EF Core async APIs: `ToListAsync`, `FirstOrDefaultAsync`, `FindAsync`, `AddAsync`, `SaveChangesAsync`. Never call the synchronous versions (`ToList`, `FirstOrDefault`, `SaveChanges`) on a database query.
- Services and controllers that call them are `async`, return `Task` / `Task<T>`, and `await` every call.
- Method names end with `Async` (`GetByIdAsync`).
- Never block on async code: no `.Result`, `.Wait()` or `.GetAwaiter().GetResult()`.
- Never use `async void`.
- A method marked `async` must contain an `await` (compiler warning CS1998).
- Pure in-memory computation without database access, such as `PasswordService`, may stay synchronous.
