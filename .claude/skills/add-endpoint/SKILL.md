---
name: add-endpoint
description: Add a new endpoint to an existing controller in ApiProject, implementing each layer bottom-up (repository → service → DTOs → AutoMapper → controller). Use when the user asks to add an API endpoint, action or route to an existing resource (Users, Products, Categories, Orders).
argument-hint: "[resource] [HTTP method and what it does]"
---

# Add an endpoint

Add the endpoint described in `$ARGUMENTS` (or by the user) to an existing controller. Follow the rules in `.claude/rules/` (`restApi.md`, `cleanCode.md`, `asyncAwait.md`).

## 1. Clarify before writing code
Confirm with the user anything that is not clear:
- The resource and the controller (`ApiProject/Controllers/<Resource>sController.cs`).
- The HTTP method, the route, the request body or query parameters, the response DTO, and the status codes.

Stop and tell the user when:
- The resource has no controller yet. This skill covers only existing resources.
- The endpoint needs a new table or column. The project is database-first, so the user changes the database first, and then `NespressoContext` and the entities are updated.

## 2. Repository: `ApiProject.Repositories`
- Reuse an existing method when one fits.
- Otherwise add the method to `I<Resource>Repository` and implement it in `<Resource>Repository` with the EF Core async APIs on `NespressoContext`.

## 3. Service: `ApiProject.Services`
- Add the method to `I<Resource>Service` and implement it in `<Resource>Service`. Business rules go here, not in the controller.
- Log with message templates, after the database operation succeeds, so generated ids are real.

## 4. DTOs: `ApiProject.DTOs/Dto<Resource>.cs`
- Reuse an existing record when one fits. Otherwise add a `record` to the resource's file, with DataAnnotations validation on input records.

## 5. AutoMapper: `ApiProject/AutoMapper.cs`
- Add any missing `CreateMap` for the new DTOs.
- Map collections to `IEnumerable<TDto>`, not to a single DTO.

## 6. Controller
- Add the action, following `restApi.md` for the route, the HTTP method and the status codes.
- Return `ActionResult<TDto>` when the action returns data, and `IActionResult` when it does not.

## 7. Verify
- Run `dotnet build ApiProject.sln`. It must succeed with no new warnings.
- Tell the user how to try the endpoint in Swagger (`/swagger`, after `dotnet run --project ApiProject --launch-profile https`).

## 8. Report
List the files that changed in each layer, and the new route with its method and status codes.
