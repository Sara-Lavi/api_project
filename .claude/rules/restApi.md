---
paths:
  - "ApiProject/Controllers/**/*.cs"
---

# REST API rules

All endpoints in `ApiProject/Controllers` follow REST principles.

## Routes
- Every controller has `[Route("api/[controller]")]` and `[ApiController]`. The controller name is a plural noun (`UsersController` → `api/Users`).
- Routes name resources, not actions: `api/Users/{id}`, not `api/Users/GetUser`. The HTTP method expresses the action.
- Filtering, search and paging on a collection use query parameters on the collection's `GET` (see `ProductsController.Get`), not new routes.
- The one existing exception is `POST api/Users/login`. Do not add other verb routes.

## HTTP methods
- `GET`: reads only and never changes state.
- `POST`: creates a resource.
- `PUT`: updates an existing resource identified by `{id}`.
- `DELETE`: removes a resource identified by `{id}`.

## Status codes
| Case | Code | Helper |
|---|---|---|
| Success with a body | 200 | `Ok(dto)` |
| Resource created | 201 | `CreatedAtAction(nameof(Get), new { id = ... }, dto)` |
| Success without a body (for example PUT, DELETE) | 204 | `NoContent()` |
| Invalid input | 400 | `BadRequest(message)` |
| Missing resource, or a failed login (wrong email or password) | 404 | `NotFound()` |

## Bodies
- Requests and responses use DTOs from `ApiProject.DTOs`, serialized as JSON. Never accept or return an EF entity.
- Actions return `ActionResult<TDto>` when they return data, and `IActionResult` when they don't.

## Stateless
- Each request carries everything it needs. Do not keep state in the server session between requests.
