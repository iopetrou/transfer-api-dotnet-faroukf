# Banking Transfer API — Coding Exercise


You are given a working banking application with a hole in the middle of it. The domain, the
database and the error handling are done. The API contracts, the HTTP endpoints and the transfer
service are not — you write those.

Two endpoints, when you are finished:

```
POST /api/v1/transactions/transfer      move money between two accounts
GET  /api/v1/transactions/{id}          read one transaction
```

A transfer must move money **atomically** (both balances and the ledger row commit together or not
at all), **safely under concurrent requests**, and **idempotently** when a client retries with the
same `X-Idempotency-Key`.

---

## Start here

```bash
dotnet build      # succeeds as given
dotnet test       # 82 cases: 21 pass, 61 fail — those 61 are your work
dotnet run --project src/TransferApi.Api
```

<http://localhost:8081/health> answers straight away. **<http://localhost:8081/swagger> is how you
exercise the API by hand**, and it will not render until you have routed the two actions — see
[Trying it in Swagger](#trying-it-in-swagger) for the walkthrough and the eight scenarios to run.

Needs the .NET SDK pinned in `global.json`. The database is a SQLite file rebuilt and reseeded every
run — nothing to install.

Two things to know before you write anything:

1. **Every place you must write code is marked `TODO(candidate)`.** Search for it. There are four
   files and nothing outside them needs to change.
2. **The tests are part of the specification.** Where they are more precise than this document,
   they win. Read them before you start, and run them constantly.

---

# What you have

## Working already — do not change it

| | |
|---|---|
| `Domain/Account.cs` | Accounts. `Debit`/`Credit` maintain the never-negative balance invariant and throw `InsufficientFundsException` themselves. `IsActive`, and a `Version` concurrency token |
| `Domain/Transaction.cs` | The ledger row, and `Transaction.NewId()` to mint ids |
| `Domain/IdempotencyRecord.cs` | Idempotency key, request fingerprint, transaction id, timestamp |
| `Domain/Exceptions/` | One exception per business rule, each carrying its own error code and HTTP status |
| `Infrastructure/Persistence/` | `DbContext`, repositories, unit of work, money storage, locking behaviour |
| `Api/GlobalExceptionHandler.cs` | Catches anything thrown below it and produces the right status code and error body |
| `Api/ErrorResponseFactory.cs` | Builds every error body, including the field-level `details` map for validation failures |
| `Contracts/ErrorResponse.cs` | The error shape itself — complete, and documented below because your errors travel in it |
| `Contracts/MonetaryAmountAttribute.cs` | Amount validation you can apply: positive, at most 2 decimals, within an upper bound |
| `Contracts/UpperCaseJsonNamingPolicy.cs` | Makes enums serialise as `COMPLETED` / `FAILED` |
| `Services/ITransferService.cs` | The service contract you implement, and its `TransferOutcome(Transaction, bool WasReplayed)` result |
| `Program.cs` | DI, JSON options, Swagger, database startup. Your classes are already registered |
| `tests/` | 82 cases: validation, idempotency, concurrency, injected faults, wire format, domain |

JSON is configured globally as **camelCase properties, upper-case enum names, nulls omitted from
output**. Name your properties in PascalCase and leave the serialiser alone — no
`[JsonPropertyName]` attributes.

## The building blocks you call

All registered and tested. Use them instead of touching the `DbContext` directly.

| Call | What it does for you |
|---|---|
| `accounts.FindForUpdateAsync(ids, ct)` | Loads accounts **under a write lock** held until the surrounding transaction resolves |
| `accounts.FindAsync(id, ct)` | Plain read, no lock |
| `transactions.Add(t)` · `transactions.FindAsync(id, ct)` | The ledger |
| `idempotencyStore.Add(r)` · `idempotencyStore.FindAsync(key, ct)` | The idempotency table. The key is its primary key |
| `unitOfWork.BeginWriteTransactionAsync(ct)` | Opens a database transaction. Commit it explicitly; dispose it without committing and everything inside rolls back |
| `unitOfWork.SaveChangesAsync(ct)` | Flush |
| `unitOfWork.ForgetTrackedChanges()` | Discards every tracked entity and its original values |
| `timeProvider.GetUtcNow().UtcDateTime` | The clock. Use it — never `DateTime.UtcNow`, so time can be substituted in tests |
| `TransientFailure.IsConcurrencyConflict(ex)` | True when an exception is a lost concurrency race worth retrying |
| `logger` | Logging |

## The exception to throw for each rule

`GlobalExceptionHandler` turns each of these into the status code and body shown here.

| Rule you are enforcing | Throw | Client sees |
|---|---|---|
| Account does not exist | `new AccountNotFoundException(accountId)` | 404 `ACCOUNT_NOT_FOUND` |
| Account is `SUSPENDED` or `CLOSED` | `new AccountNotActiveException(accountId, status)` | 422 `ACCOUNT_NOT_ACTIVE` |
| Source and destination are the same | `new SameAccountTransferException(accountId)` | 422 `SAME_ACCOUNT_TRANSFER` |
| Balance below the amount | thrown for you by `Account.Debit` | 422 `INSUFFICIENT_FUNDS` |
| Request currency ≠ account currency | `CurrencyMismatchException.ForAccount(accountId, accountCurrency, requestedCurrency)` | 422 `CURRENCY_MISMATCH` |
| The two accounts hold different currencies | `CurrencyMismatchException.BetweenAccounts(fromId, fromCurrency, toId, toCurrency)` | 422 `CURRENCY_MISMATCH` |
| Idempotency key reused for a different body | `new IdempotencyConflictException(key, originalTransactionId)` | 409 `IDEMPOTENCY_KEY_CONFLICT` |
| Contention unresolved after N attempts | `new ConcurrentModificationException(attempts)` | 409 `CONCURRENT_MODIFICATION` |
| Unknown transaction id | `new TransactionNotFoundException(transactionId)` | 404 `TRANSACTION_NOT_FOUND` |

Same-account transfers are caught twice on purpose. Over HTTP, `TransferRequest.Validate()` rejects
them with a `400` before the service runs. The service is a contract of its own and can be called
without model validation, so it must refuse them too, with `SameAccountTransferException` (422).

## Accounts in the database

| Account | Balance | Currency | Status |
|---|---|---|---|
| ACC-001 | 5,000.00 | USD | ACTIVE |
| ACC-002 | 3,000.00 | USD | ACTIVE |
| ACC-003 | 10,000.00 | USD | ACTIVE |
| ACC-004 | 500.00 | USD | **SUSPENDED** |
| ACC-005 | 2,000.00 | USD | ACTIVE |
| ACC-006 | 4,000.00 | **EUR** | ACTIVE |

---

# What you must build

Four files, in this order — each one is needed by the next.

| | File | Your job |
|---|---|---|
| 1 | `Contracts/TransferRequest.cs` | Add validation; implement `RequireAmount()`, `ComputeFingerprint()`, `Validate()` |
| 2 | `Contracts/TransferResponse.cs` | Implement `From(Transaction)` |
| 3 | `Controllers/TransactionsController.cs` | Route and bind both actions; return the right status codes, headers and body |
| 4 | `Services/TransferService.cs` | The transfer: atomicity, locking, business rules, idempotency, retries, audit |

## 1. `TransferRequest`

The properties are declared with the types below. **You add the validation.**

| JSON field | C# type | Required | Rule |
|---|---|---|---|
| `fromAccountId` | `string` | yes | non-empty, at most 50 characters |
| `toAccountId` | `string` | yes | non-empty, at most 50 characters |
| `amount` | `decimal?` | yes | greater than zero, at most 2 decimal places, at most 1,000,000,000,000 |
| `currency` | `string` | yes | exactly three upper-case letters (ISO 4217) |
| `description` | `string?` | no | at most 255 characters |

`amount` is `decimal?` rather than `decimal` on purpose: a non-nullable amount would silently
default to `0` when the client omits the field, and a missing amount has to fail validation.

**Three members to implement:**

| Member | What it must do |
|---|---|
| `decimal RequireAmount()` | Return the non-null `Amount`, or throw if it is absent. Keep it a method — a property that can throw would be evaluated during model validation and turn a missing field into a 500 |
| `IEnumerable<ValidationResult> Validate(ValidationContext)` | Reject a transfer whose source and destination are the same account: exactly one result, a message containing `different accounts`, and both field names in `MemberNames` |
| `string ComputeFingerprint()` | A stable hash of the five fields, used to tell a genuine retry from a reused key. It is stored in a 64-character column |

`ComputeFingerprint()` must be:

- **deterministic** — the same request always produces the same fingerprint;
- **amount-normalised** — `100` and `100.00` produce the same fingerprint;
- **sensitive to every field** — changing any of the five changes the result;
- **able to tell a missing `description` from an empty one**;
- **unambiguous across fields** — no value in one field may be able to make two different requests
  hash alike.

## 2. `TransferResponse`

All eleven members are declared. **Implement `static TransferResponse From(Transaction transaction)`**
— `Domain/Transaction.cs` carries exactly the same eleven, so it is a 1:1 mapping and the compiler
will name anything you miss.

| JSON field | C# type | Notes |
|---|---|---|
| `transactionId` | `string` | e.g. `TXN-34375719c5c842c29e9ed4414534676d` |
| `fromAccountId` · `toAccountId` | `string` | |
| `amount` | `decimal` | |
| `currency` | `string` | |
| `description` | `string?` | echoes the request |
| `status` | `TransferStatus` | `COMPLETED` or `FAILED` |
| `timestamp` | `DateTime` | UTC |
| `fromAccountBalance` · `toAccountBalance` | `decimal` | balances **after** the transfer |
| `failureReason` | `string?` | why a `FAILED` transfer was rejected, **including the rejection's error code** (e.g. `INSUFFICIENT_FUNDS`); absent when completed |

## 3. `TransactionsController`

The class is set up — `[ApiController]`, the base route `api/v1/transactions`, the injected service,
and the two header-name constants. Both actions exist, and **neither is routed or implemented.**

| Action | Route it as | Returns |
|---|---|---|
| `Transfer` | `POST transfer` | **201** for a new transfer · **200** for an idempotent replay |
| `GetTransaction` | `GET {transactionId}` | **200** |

For `Transfer`:

- The body is a `TransferRequest`; the idempotency key arrives **in the header** named by the
  `IdempotencyKeyHeader` constant.
- Accept a key of 1–200 characters; a longer key is a `400 VALIDATION_ERROR`. Treat a
  whitespace-only header as no key at all.
- **201:** set a `Location` header pointing at the `GetTransaction` action for the new transaction.
- **200:** when `TransferOutcome.WasReplayed` is true, answer 200 — this request created nothing —
  and set `X-Idempotency-Replayed: true`.
- The OpenAPI document must list every status code the endpoint can return: 200, 201, 400, 404,
  409, 422 and 500.

For `GetTransaction`: return the transaction. An unknown id is the service's job to reject.

## 4. `TransferService`

The interface, the registration and all six dependencies are in place. Both methods throw. This is
the heart of the exercise.

### `GetTransactionAsync`

Read the transaction by id. Unknown id ⇒ `TransactionNotFoundException`.

### `TransferAsync` — the guarantees you must deliver

**Atomicity.** The debit, the credit and the ledger row commit together or not at all. No failure,
at any point, may leave one balance changed without the other.

**Correct under concurrency.** Any number of simultaneous transfers must leave every balance where
some serial order of them would have left it: no overdraft, no lost update, and no deadlock between
transfers running in opposite directions over the same accounts.

**Which error wins.** When more than one rule fails, report the first in this order: the two
accounts are the same, an account does not exist, an account is not active, a currency does not
match, the balance is too low.

**Idempotency — exactly once.**

- Same key, same body ⇒ the original transaction, `WasReplayed: true`, no money moved.
- Same key, different body ⇒ 409 `IDEMPOTENCY_KEY_CONFLICT`.
- Any number of concurrent retries of one key move the money exactly once.
- A rejected transfer moved no money, so it does not consume its key: the client can fix the request
  and retry with the same key.

**Bounded contention.** A transfer that loses a concurrency race is retried, but not
indefinitely. When it gives up, the client gets 409 `CONCURRENT_MODIFICATION`
(`ConcurrentModificationException(attempts)`), never a request that hangs.

**Audit rejected transfers.** A transfer rejected by a rule evaluated against existing accounts —
insufficient funds, inactive account, currency mismatch — is still recorded as a `FAILED`
transaction with a `FailureReason`, and the client still receives its 422. Failing to write the
audit row must never hide that business error.

**Also:** timestamps come from `timeProvider`; the balances on a ledger row are the balances once the
attempt resolved — after the transfer when it completed, unchanged when it failed.

---

# The wire contract

### Request

```http
POST /api/v1/transactions/transfer
Content-Type: application/json
X-Idempotency-Key: unique-key          # optional, 1-200 chars

{
  "fromAccountId": "ACC-001",
  "toAccountId":   "ACC-002",
  "amount":        1000.00,
  "currency":      "USD",
  "description":   "Payment"
}
```

### Success

```json
201 Created
Location: /api/v1/transactions/TXN-34375719c5c842c29e9ed4414534676d

{
  "transactionId": "TXN-34375719c5c842c29e9ed4414534676d",
  "fromAccountId": "ACC-001",
  "toAccountId": "ACC-002",
  "amount": 1000.00,
  "currency": "USD",
  "description": "Payment",
  "status": "COMPLETED",
  "timestamp": "2026-09-03T12:05:21.7644226Z",
  "fromAccountBalance": 4000.00,
  "toAccountBalance": 4000.00
}
```

`GET /api/v1/transactions/{id}` returns the same shape, for completed and failed transfers alike.

### Failure — one shape for every non-2xx

```json
{
  "timestamp": "2026-09-03T12:05:22.6531860Z",
  "status": 422,
  "error": "Unprocessable Entity",
  "code": "INSUFFICIENT_FUNDS",
  "message": "Account ACC-001 has insufficient funds: available 4000.00 USD, requested 999999.00 USD.",
  "path": "/api/v1/transactions/transfer",
  "traceId": "00-639a9f70b5675c424e51276a8e2abb8e-d9826e7029143923-00",
  "details": { "amount": ["amount must be greater than zero."] }
}
```

`details` appears on validation failures only. This body is built for you.

### Status codes

| Code | When |
|---|---|
| 201 | Transfer committed |
| 200 | Idempotency key replayed, or a `GET` |
| 400 | Malformed body, or failed validation |
| 404 | Unknown account or transaction |
| 409 | Key reused for a different body; contention unresolved |
| 422 | Well-formed, but rejected by a business rule |
| 500 | A bug |

400 versus 422 is "I cannot understand this request" versus "I understand it and it cannot be
satisfied". Your DTO constraints produce the 400s; your service produces the 422s.

---

## Trying it in Swagger

```bash
dotnet run --project src/TransferApi.Api
```

Then open **<http://localhost:8081/swagger>**. For each scenario below: expand the operation,
click **Try it out**, fill in the body and the header, click **Execute**, and read the response code,
body and headers in the panel that appears underneath.

> **At the start, Swagger cannot render.** The page loads, but the document fails with
> `Ambiguous HTTP method for action … Actions require an explicit HttpMethod binding`. Both actions
> exist without a verb, and Swagger will not guess. It renders once both actions are routed.

Swagger also reviews your work as you go:

- **`X-Idempotency-Key` must appear as a header field** on the POST form.
- **Each operation must list every status code it can return.** If 409 and 422 are missing from
  the POST, the contract is under-documented even though the endpoint behaves.

Balances change as you go, so run these in order. Restarting the app resets the six accounts.

### 1 · A successful transfer → `201`

`POST /api/v1/transactions/transfer`, with `X-Idempotency-Key` = `demo-A`:

```json
{
  "fromAccountId": "ACC-001",
  "toAccountId": "ACC-002",
  "amount": 1000.00,
  "currency": "USD",
  "description": "Payment"
}
```

Expect `201`, a `Location` response header, `"status": "COMPLETED"`, and balances of `4000.00` and
`4000.00`. **Copy the `transactionId`** — you need it in step 8.

### 2 · The same request again → `200`, not a second debit

Execute step 1 again, unchanged, key still `demo-A`. Expect `200`, the response header
`x-idempotency-replayed: true`, the **same `transactionId`**, and the same balances as step 1. If
`ACC-001` has dropped to `3000.00`, the money moved twice and your idempotency is broken.

### 3 · The same key for different money → `409`

Key still `demo-A`, but change the amount:

```json
{
  "fromAccountId": "ACC-001",
  "toAccountId": "ACC-002",
  "amount": 5.00,
  "currency": "USD"
}
```

Expect `409` and `"code": "IDEMPOTENCY_KEY_CONFLICT"`.

### 4 · More money than the account holds → `422`

Leave the key **empty** from here on:

```json
{
  "fromAccountId": "ACC-001",
  "toAccountId": "ACC-002",
  "amount": 999999.00,
  "currency": "USD"
}
```

Expect `422` and `"code": "INSUFFICIENT_FUNDS"`, and no change to either balance — re-run step 1's
`GET` to confirm the earlier transaction and its recorded balances are untouched. This attempt also
writes a `FAILED` audit row, but no endpoint lists transactions, so `TransferEndpointTests` is what
verifies that part.

### 5 · A suspended account → `422`

```json
{
  "fromAccountId": "ACC-004",
  "toAccountId": "ACC-001",
  "amount": 10.00,
  "currency": "USD"
}
```

Expect `422` and `"code": "ACCOUNT_NOT_ACTIVE"`.

### 6 · Mismatched currencies → `422`

```json
{
  "fromAccountId": "ACC-001",
  "toAccountId": "ACC-006",
  "amount": 10.00,
  "currency": "USD"
}
```

Expect `422` and `"code": "CURRENCY_MISMATCH"` — `ACC-006` holds EUR.

### 7 · Three validation failures at once → `400`

```json
{
  "fromAccountId": "ACC-001",
  "toAccountId": "ACC-001",
  "amount": 0,
  "currency": "usd"
}
```

Expect `400`, `"code": "VALIDATION_ERROR"`, and a `details` map naming **`amount`**, **`currency`**
and the same-account rule. This request must never reach your service.

### 8 · Read it back → `200`

`GET /api/v1/transactions/{transactionId}` with the id from step 1. Expect `200` and the same body
step 1 returned. Then try a made-up id such as `TXN-nope`: expect `404` and
`"code": "TRANSACTION_NOT_FOUND"`.

---

## Before you hand it in

- `dotnet build` — no errors and no warnings.
- `dotnet test` — all 82 cases green.
- Be ready to talk through your locking, your transaction boundary and your idempotency check.

### Configuration, if you need it

| Key | Default | Purpose |
|---|---|---|
| `Urls` | `http://localhost:8081` | Listen address |
| `Database:Path` | `App_Data/bankdb.sqlite` | SQLite file |
| `Database:InitializeOnStartup` | `true` | Create schema and seed |
| `Database:ResetOnStartup` | `true` in Development | Start from the six known accounts |

Good luck.
