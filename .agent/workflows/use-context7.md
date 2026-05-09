---
description: Always check context7 for library documentation before implementing
---

# Use Context7 for Documentation

When working with external libraries, especially:
- Microsoft libraries (Graph SDK, Identity.Web, Blazor, ASP.NET Core)
- Azure SDKs
- Any unfamiliar or recently updated library

## Steps

1. **Resolve Library ID**
   - Use `mcp_context7_resolve-library-id` with the library name
   - Get the Context7-compatible library ID

2. **Query Documentation**
   - Use `mcp_context7_query-docs` with the resolved library ID
   - Ask specific questions about the API or feature being implemented

3. **Implement Following Retrieved Docs**
   - Use the latest documentation and code examples from Context7
   - This prevents using outdated APIs or deprecated patterns

## When to Use

- Before implementing any Graph API calls
- Before using authentication/authorization features
- When encountering build errors related to API changes
- When unsure about correct SDK usage patterns

## Example

```
// Finding Microsoft Graph documentation
mcp_context7_resolve-library-id(libraryName: "Microsoft Graph", query: "how to get current user")

// Then query specific docs
mcp_context7_query-docs(libraryId: "/microsoft/graph", query: "GET /me user profile")
```
