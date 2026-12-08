# Testing Strategy và Regression

## Các lớp kiểm thử

| Nhóm | Mục tiêu và công cụ |
|---|---|
| Infrastructure | xUnit kiểm tra services, Identity, catalog, checkout, Ownership và ZIP storage. Tùy case dùng SQLite hoặc test doubles để kiểm tra hành vi. |
| WebApi Integration | `WebApplicationFactory<Program>` và TestServer gửi HTTP qua routing, model binding, middleware, JWT và controllers thật. Factory thay SQL Server bằng SQLite in-memory và giữ kết nối của fixture trong vòng đời test. |
| Angular Vitest | Chạy qua `ng test`. Kiểm tra UI, guard, routing, signals, session, HTTP requests và luồng Store, Checkout, Library, Admin. |
| SQL Server Live | Chạy riêng để xác minh transaction, SQL Server locking, concurrent checkout, unique constraints, retry và cleanup với provider thật. |
| Browser E2E | Chrome trên Local Published Release, Angular và Kestrel cùng HTTPS origin. Phase 11.4.2 kiểm tra Login, Store, Checkout, Free Claim, Library, ZIP, Admin và restart. |
| Security Regression | Kiểm tra JWT, dynamic roles, ownership isolation, ratelimit, safe logs, trusted forwarding, HTTP security headers, Mock Payment gate và ZIP restrictions. |
| Health Checks | Kiểm tra liveness tách khỏi DB, readiness read-only, timeout, lỗi provider không lộ details, không seed và không bị SPA fallback. |

[Infrastructure Tests](../backend/tests/GameDistributionPlatform.Infrastructure.Tests) · [WebApi Tests](../backend/tests/GameDistributionPlatform.WebApi.Tests) · [CustomWebApplicationFactory](../backend/tests/GameDistributionPlatform.WebApi.Tests/Fixtures/CustomWebApplicationFactory.cs) · [HealthEndpointTests](../backend/tests/GameDistributionPlatform.WebApi.Tests/Hosting/HealthEndpointTests.cs).

## Test commands

Dùng từ repo root. Đây là lệnh chạy lại khi có yêu cầu, không phải các tác vụ đã chạy trong Phase 11.6.

```powershell
dotnet restore backend/GameDistributionPlatform.sln
dotnet build backend/GameDistributionPlatform.sln -c Release --no-restore
dotnet test backend/GameDistributionPlatform.sln -c Release --no-build --filter 'Database!=SqlServer'
Set-Location frontend
npm ci
.\node_modules\.bin\tsc.cmd -p tsconfig.app.json --noEmit
.\node_modules\.bin\tsc.cmd -p tsconfig.spec.json --noEmit
npm run build -- --configuration production --source-map=false
node ../deploy/ci/check-browser-bundle.mjs dist/frontend/browser
npm test -- --watch=false
```

Job Backend tách Infrastructure và WebApi thành hai lệnh, xuất report tổng hợp từ TRX. Job Frontend dùng Node 22 và npm 11.21.1. [CI workflow](../.github/workflows/ci.yml) · [Phase 11.5](phase-11.5.md).

## SQL Server Live Suite và Data Safety

Fixture chỉ bật khi `GDP_SQLSERVER_LIVE_TESTS=1` và có trait `Database=SqlServer`. Fixture hiện giới hạn `GameDistributionPlatform_Test` trên instance local được chỉ định trong source, dùng Windows Authentication và Shared Memory. Chỉ chạy suite sau phê duyệt và preflight.

- Kiểm tra đúng instance/catalog, database ONLINE, schema dbo, migrations và schema metadata. Fixture yêu cầu 15 bảng nghiệp vụ/Identity trống, xác nhận model không có pending changes và giữ application lock cho suite.
- Scenario tạo accounts, games và các bản ghi giả lập. Cleanup dùng IDs do scenario sở hữu, sau đó fixture dọn roles/categories tự tạo và kiểm tra lại trạng thái trống. Kiểm tra schema fingerprint trước và sau là kiểm tra vận hành bổ sung đã dùng ở Phase 11.4.2 và Phase 11.5.
- Development, Demo và RestoreCheck nằm ngoài đích test ghi dữ liệu. Nếu preflight không đạt, rà soát catalog thay vì reset database.

[SqlServerFixture](../backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer/SqlServerFixture.cs) · [SQL Server Live Tests](../backend/tests/GameDistributionPlatform.WebApi.Tests/SqlServer) · [Chuẩn bị Testing](phase-10.5.md).

## Baseline và giới hạn

| Suite | Phase 11.5 |
|---|---:|
| Infrastructure | 119 |
| WebApi Integration | 197 |
| Angular Vitest | 124 |
| SQL Server Live | 15 |
| **Tổng** | **455** |

Đây là baseline đã báo cáo ở [Phase 11.5](phase-11.5.md). Phase 11.6 kiểm tra tài liệu tĩnh. Published Chrome E2E và restore rehearsal có bằng chứng ở [Phase 11.4](phase-11.4.md). Remote GitHub Actions **NOT EXECUTED**. Public ingress chưa kiểm chứng. Real Payment và Production Game Storage chưa triển khai.
