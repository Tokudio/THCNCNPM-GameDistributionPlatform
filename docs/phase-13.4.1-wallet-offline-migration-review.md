# Phase 13.4.1 · Wallet Offline Migration Review

**OFFLINE MIGRATION SOURCE: READY FOR REVIEW.** Migration execution and SQL Server Live verification remain pending.

## Baseline and design-time safety

Branch `main` at `a220ba1688d517e678fe1a3fe30e127cac493ae9`. Preflight found 28 new and five modified Phase 13.3 source and documentation paths, plus two dirty tracked Copilot caches in `backend/.vs`. Staging was empty. Existing Phase 13.3 work and IDE caches were preserved.

Historical source migrations are `20261108032935_InitialCreate`, `20261114091110_AddUniqueIndexToNormalizedEmail` and `20261208081356_AddUserWishlists`. Review covered the Wallet entities, EF mappings, top-up transaction, receipt recovery, balance writer, feature gate and Order/Payment/Library mappings. No blocking source-to-schema mismatch was found. Checkout behavior and runtime feature configuration retain the Phase 13.3 scope.

The repository tool manifest pins `dotnet-ef 10.0.15`. The new WebApi design-time factory creates only `AppDbContext` with the SQL Server provider and a loopback placeholder. Its interceptors reject both sync and async connection opening. Verbose EF output confirmed factory discovery and selection. This bypassed runtime startup, seeding and Local Demo verification. Release tooling generated both migrations, six scripts and a snapshot drift check. There was no database connection or SQL execution. [EF Core design-time factory](https://learn.microsoft.com/en-us/ef/core/cli/dbcontext-creation)

## Migration order and source changes

1. `20261211004854_AddWalletFoundation` and its designer.
2. `20261211004923_EnforceSingleSucceededPaymentPerOrder` and its designer.

Other created files are `backend/src/GameDistributionPlatform.WebApi/Hosting/OfflineAppDbContextFactory.cs`, `backend/tests/GameDistributionPlatform.WebApi.Tests/Wallet/WalletMigrationTests.cs` and this document. Modified files are `PaymentConfiguration.cs`, `AppDbContextModelSnapshot.cs` and `AdminReportingTests.cs`. The snapshot adds Wallet mappings and the Payment index. EF `has-pending-model-changes` reported no pending model changes. Existing historical migration files are unchanged.

| Object | Schema audit |
| --- | --- |
| `dbo.Wallets` | Identity owner FK, unique owner and VND currency, nonnegative balance and sequence, valid status, `rowversion`, `datetime2` timestamps. |
| `dbo.WalletTopupRequests` | Wallet and nullable reviewer FKs, positive whole VND, decision and review metadata checks, alternate key `(WalletId, Id)`, owner and Admin query indexes. |
| `dbo.WalletTransactions` | Wallet, operation, payment and composite Top-up FKs. Unique Wallet sequence and operation. Filtered unique Top-up and Payment IDs when present. CHECK constraints enforce source, direction and balance arithmetic. |
| `dbo.WalletOperations` | Actor FK, unique actor/operation/key, `binary(32)` fingerprint, status and receipt versions checked. |
| `Payments` | `IX_Payments_OrderId_Succeeded` is unique on `OrderId`, filtered by `[Status] = 1` across all methods. Existing attempt and idempotency indexes remain in the snapshot. |

The four Wallet tables have 11 CHECK constraints, eight foreign keys with NO ACTION, 12 explicit indexes and primary keys. Reviewed FK creation order and composite target. New FKs add zero cascade edges. Money columns use `decimal(18,2)`, and the migrations add no seed or column defaults. The recommended 10,000 / 5,000,000 / 10,000,000 / 20,000,000 VND limits remain application configuration. Wallet remains off.

Up statements create the Wallet objects, create the Payment index and add their EF history rows. Down statements remove the new index or the four new tables and delete the corresponding history row only. Foundation Down would lose Wallet data once records exist. No legacy tables, columns, rows, statuses, grants or Wishlist data were changed by the generated operations.

## Offline SQL artifacts

Generated in ignored directory `artifacts/phase1341/`. These are review artifacts. The combined Up starts at Wishlist. The idempotent script is for comparison. None is an approved execution package.

| File | SHA-256 |
| --- | --- |
| `wallet-foundation-up.sql` | `35CACDDE4282134642723A065F662A2F8737FB649D8A2F1564C882FFCD432EC9` |
| `single-succeeded-payment-up.sql` | `C735A3D42A3E7FC2CBB7B36B6959A852285EDCBFEF18885BC215DF2B0CFAC79E` |
| `wishlist-to-wallet-up.sql` | `CE038556E141CBC7EA94F4C612B948F98EC2BCCCC7E11147DA48EA4284F715FA` |
| `wishlist-to-wallet-idempotent.sql` | `0A2F15AB40040C5F4638D552F5C16C3B69310173213D5A316C5360B490B6A884` |
| `single-succeeded-payment-down.sql` | `D2C47FB3A44D9341A47B51883871A8C5084CCC5D9BED13334129422DB12DEB4E` |
| `wallet-foundation-down.sql` | `AB67D8D9196A5BCACEBAEAFCC4B2C84AC24B3FE44FB11A767AE1C9DCABB78405` |

ScriptDom 170.128.0 from the local cache parsed all six files using `TSql160Parser`, with zero syntax errors. Migration operation tests verified the Up and Down allowlists, default values, FK actions, rowversion, fingerprint type, index predicate and snapshot drift. Model and SQL review checked index names and key sets, CHECK expressions, FK targets and bracketed identifiers. **REQUIRES SQL SERVER LIVE VERIFICATION:** actual DDL/SET behavior, old-schema compatibility, lock and transaction behavior, and post-apply schema fingerprint.

## Regression and fixture compatibility

Release build PASS. Infrastructure **162 PASS**, WebApi **247 PASS**, total **409 PASS**, zero failed or skipped in the offline filter. The filter excluded SQL Server Live tests. This includes Orders/Mock Payment, LocalDemoHosting, Wishlist, Wallet and new migration tests. `NU1900` persisted because the environment could not reach NuGet vulnerability metadata.

An existing Admin reporting test intentionally seeds two successful payments for a single order. It now explicitly represents a pre-index SQLite fixture, preserving its original data and report assertions. A separate test on the current SQLite schema verifies that changing a second attempt to Succeeded fails even when the method differs, with only the original success remaining. The migration model test uses ordinal sorting for identifier comparisons.

## Database, Demo and Git safety

No catalog was contacted, created, seeded, backed up, restored or modified. No schema command was executed. Published Demo `20261205T021516Z-d4cdcb37` matched all **127/127** hashes, with manifest SHA-256 `C82C78418AE05042954D461D654464B98FA632C55C1602F9352A089A0ECD100F`. Git staging remained empty. No commit, push, history changes or IDE cache edits were performed. `git diff --check` passed.

## Phase 13.4.2 prerequisites

`GameDistributionPlatform_WalletSandbox` is a proposed catalog. Obtain approval for server, catalog, file locations, credentials, recovery and exclusive window. Use isolated test accounts and catalog data with a complete migration chain. Keep Main, Testing, Demo and RestoreCheck outside this execution scope. The previously confirmed Wishlist and AUTO_CLOSE blockers on existing Testing were not re-probed.

Before applying anything, pin database identity, expected schema fingerprint, history through Wishlist, script hashes and authorized runtime account. Legacy `Payments`, `AspNetUsers` and migration history are unqualified in EF-generated SQL. Verify that the session resolves them to the expected `dbo` objects. Validate the SET requirements for filtered indexes on migration and application connections. In the approved exclusive window, check for any Order with more than one `Succeeded` Payment. Abort on duplicates and preserve all rows for review. The unique index is a final guard against a duplicate appearing during apply. [SQL Server CREATE INDEX and SET requirements](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-index-transact-sql)

For a future approved run, rehearse backup/restore, apply each reviewed phase separately, verify history and schema, then exercise Mock compatibility, rollback, receipt recovery and SQL Server concurrency on isolated data. Public Production and Wallet Checkout remain outside this approval.
