# Read-only stock MCP server

Endpoint: `/mcp` on the same host and port as the API. Uses the official MCP C# SDK and Streamable HTTP, with stateless per-request authentication.

Authenticate using `Authorization: Bearer <accessToken>`, obtained from the existing `/api/auth/login` endpoint. Use `/api/auth/refresh` when the session expires. This is the YourPrepared account token, not an LLM provider API key. Browser cookies alone do not authenticate MCP requests. OAuth discovery/registration is not implemented; use an MCP client that supports an explicit Authorization header.

The server currently exposes one tool, `list_stock`:

- Optional `search`: literal, case-insensitive product-name search (up to 100 characters).
- Optional `location`: exact location name (up to 100 characters).
- `offset`: starts at zero.
- `limit`: defaults to 50, maximum 100.

Results contain `householdId`, `items`, `offset`, and `nextOffset`. Items include remaining quantity, unit, product name/ID, category, location and best-before date. Depleted lots are excluded. Continue with `nextOffset` to read more results. Quantities measured in different units must not be added together.

The account identity comes from the validated bearer session. Tool arguments cannot select another account or household. This release has one stash/household per installation; only its members may read that stash. An authenticated account outside the household receives a tool error. The tool has no stock write operations and exposes no arbitrary database queries, account records or provider credentials.

The MCP server provides tools for an MCP client or an agent host. Running `ollama serve` does not by itself connect Ollama to these tools. A model/tool orchestration loop is a separate integration; the settings connection test currently generates a greeting and a storage tip, without reading or sending household stock.
