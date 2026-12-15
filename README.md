# Account Manager

An ASP.NET Core MVC app that imports accounts from a CSV file into SQL Server, then lets you list, search, view and edit them. Every import and edit is written to three log files: successes, errors, and contact changes.

## Features

- **CSV import** by upload, or with the bundled sample file (`Data/accounts.csv`). Rows are validated: a name is required and the email must be valid. Each row is then upserted by account name: new names are inserted, existing ones updated. A blank contact never erases an existing one.
- **Accounts list**, **Find** (by name) and **Details / Edit**, with email validation and a clear error when a rename would clash with another account
- **Logs** page showing the newest 100 lines of `success.log`, `error.log` and `upserted_contact.log`
- The database and `Account` table are created on first run

## Stack

.NET 8 · ASP.NET Core MVC · Entity Framework Core (SQL Server) · CsvHelper · Bootstrap 5 · xUnit (tests on SQLite in-memory)

## CSV format

```csv
Account Name,Email,Contact
Acme Corporation,contact@acmecorp.com,+1-555-010-1234
Blue Wave Tech,admin@bluewave.io,
```

## Run it

Requirements: .NET 8 SDK and SQL Server (Express or LocalDB is fine).

1. Set the connection string in `AccountManager/appsettings.json` (or with an environment variable, e.g. `ConnectionStrings__DefaultConnection`):

   ```json
   "DefaultConnection": "Server=localhost\\SQLEXPRESS;Database=AccountManagerDb;Trusted_Connection=True;TrustServerCertificate=True;"
   ```

2. Start the app:

   ```bash
   dotnet run --project AccountManager
   ```

Logs go to `AccountManager/Logs/` (configurable with `Logging:LogDirectory`; ignored by git).

## Tests

```bash
dotnet test
```
