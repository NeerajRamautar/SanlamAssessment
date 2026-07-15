## Run

```bash
dotnet restore
dotnet test
dotnet run --project src/Bank.Api/Bank.Api.csproj
```

Swagger uses the URL printed by `dotnet run` (the launch profile currently defines `http://localhost:5183/swagger`). The local profile is HTTP-only, so a trusted ASP.NET development HTTPS certificate is not required.

Example request:

```bash
curl -i http://localhost:5183/bank/withdraw \
  -H 'Content-Type: application/json' \
  -H 'Idempotency-Key: 03da0df8-e880-4d4d-b90a-c74075ea3011' \
  -d '{"accountId":1,"amount":100.00,"currency":"ZAR"}'
```

If startup reports `address already in use`, another API instance is already listening on the configured port. Stop the earlier terminal process with `Ctrl+C`, or select another port for one run:

```bash
dotnet run --project src/Bank.Api/Bank.Api.csproj --no-launch-profile --urls http://localhost:5184
```


