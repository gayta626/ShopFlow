# ShopFlow

ShopFlow là website bán bàn phím cơ lắp sẵn, xây dựng trong quá trình học backend ASP.NET Core. Mỗi cấu hình bàn phím là một SKU có giá và tồn kho riêng. Website có giao diện Customer, Admin và chatbot tư vấn dựa trên catalog và chính sách cửa hàng.

## Tính năng và phạm vi

Trạng thái tài liệu: **06/12/2026**.

| Phần | Đã triển khai |
| --- | --- |
| Tài khoản | Đăng ký, đăng nhập JWT, cập nhật hồ sơ và phân quyền Customer/Admin |
| Catalog | Chi tiết, phân trang, tìm kiếm, lọc, sắp xếp và ảnh sản phẩm |
| Quản trị | Danh mục, sản phẩm, tồn kho, ngừng bán và upload/xóa ảnh |
| Mua hàng | Giỏ hàng, checkout, snapshot giá/tên/SKU, trừ kho trong transaction |
| Đơn hàng | Pending → Paid → Shipped → Completed; hủy theo quyền và hoàn kho |
| Chatbot | Tìm và so sánh sản phẩm, đọc chính sách, nguồn dữ liệu và quota |
| Vận hành | React/API chung container, PostgreSQL và ảnh trong volume riêng, script thử backup/restore, CI |

Thanh toán hiện là **mô phỏng**: Admin xác nhận Paid thủ công; chưa tích hợp cổng thanh toán hoặc giao hàng thật. Chatbot chỉ tư vấn, không đặt hàng, sửa kho hoặc đọc đơn hàng riêng. Reviews và báo cáo kinh doanh là phần mở rộng sau MVP.

## Công nghệ và kiến trúc

- ASP.NET Core / .NET 10; Entity Framework Core, Npgsql và PostgreSQL 17.
- JWT với hai role Customer và Admin.
- React, Vite; Gemini qua Google.GenAI; ImageSharp xử lý ảnh.
- Docker Compose; xUnit; GitHub Actions.

```mermaid
flowchart LR
    Browser[React trong trình duyệt] --> API[ASP.NET Core Controllers]
    API --> Service[Services]
    Service --> Repo[Repositories / DbContext]
    Repo --> DB[(PostgreSQL)]
    Service --> Images[Volume ảnh sản phẩm]
    Service --> AI[Gemini và công cụ chỉ đọc]
```

Các bảng chính: Users, Categories, Products, Carts, CartItems, Orders, OrderItems, ProductImages và ChatQuotas. Đơn hàng giữ snapshot để thay đổi catalog không làm đổi lịch sử mua hàng. RowVersion và Cart.Revision giúp phát hiện cập nhật đồng thời; checkout/hủy dùng transaction để giữ nhất quán đơn, kho và giỏ.

## Giao diện

Ảnh chụp ngày 06/12/2026 từ bản Docker với API/database thử thật, một SKU seed và ảnh minh họa upload bằng Admin seed. Đây là dữ liệu demo, không phải sản phẩm/giao dịch thực.

![Trang chủ ShopFlow](docs/images/home-desktop.png)

<details>
<summary>Catalog trên desktop và mobile</summary>

![Catalog desktop](docs/images/catalog-desktop.png)

<img src="docs/images/catalog-mobile.png" alt="Catalog trên màn hình rộng 390px" width="390" />

</details>

## Yêu cầu môi trường

Hướng dẫn dưới đây dùng **PowerShell**, chạy từ thư mục gốc repository, trừ nơi có lệnh `cd`.

- Git, Docker Desktop đang chạy Linux containers và Docker Compose.
- .NET SDK 10 và EF CLI 10.x để áp dụng migration trên máy.
- File license ImageSharp hợp lệ cho bước build Release hiện tại, đặt tại `src/ShopFlow.Api/sixlabors.lic`. Dockerfile yêu cầu file này qua build secret; file không nằm trong Git hoặc image publish.
- Node.js 24 nếu muốn build/chạy frontend riêng trên máy. Khi chạy bằng Docker, stage Node đã có trong Dockerfile.
- PowerShell 7.4 trở lên nếu chạy script `tools/Test-PhotoRestore.ps1`.
- DBeaver hoặc công cụ SQL tương đương để cấp role Admin cho demo local; Postman tùy chọn.

| Dịch vụ | Địa chỉ trên máy |
| --- | --- |
| Website và API trong Docker | http://localhost:8080 |
| PostgreSQL chính | localhost:5433 |
| PostgreSQL kiểm thử | localhost:5434 |
| Vite khi phát triển riêng | http://localhost:5173 |

## Chạy lần đầu sau khi clone

### 1. Lấy mã nguồn và tạo cấu hình

```powershell
git clone https://github.com/gayta626/ShopFlow.git ShopFlow
cd ShopFlow
```

Checkout nhánh/commit muốn chạy; các lệnh dùng code ở checkout hiện tại. Git không mang theo database, ảnh upload, `.env` hoặc license trên máy khác.

Sao chép cấu hình mẫu rồi mở `.env` để điền giá trị riêng (chỉ thực hiện khi chưa có `.env`):

```powershell
Copy-Item .env.example .env
```

Các biến chính trong `.env`:

```dotenv
POSTGRES_DB=shopflow
POSTGRES_USER=shopflow
POSTGRES_PASSWORD=THAY_BANG_MAT_KHAU_RIENG
JWT_KEY=THAY_BANG_KEY_BASE64
GEMINI_API_KEY=
SHOPFLOW_ENVIRONMENT=Production
SEED_ADMIN_EMAIL=
SEED_ADMIN_PASSWORD=
SEED_ADMIN_FULL_NAME=ShopFlow Admin
```

Thay hai placeholder trước khi chạy. Tạo JWT key ngẫu nhiên trên máy của bạn rồi chép kết quả vào `JWT_KEY`:

```powershell
$jwtBytes = New-Object byte[] 32
$jwtRng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$jwtRng.GetBytes($jwtBytes)
$jwtRng.Dispose()
[Convert]::ToBase64String($jwtBytes)
```

Key phải là Base64 hợp lệ, giải mã được ít nhất 32 byte. `.env` và `sixlabors.lic` đã được Git bỏ qua; không đưa mật khẩu/key/token vào tài liệu hoặc commit.

`GEMINI_API_KEY` có thể để trống để chạy catalog và mua hàng; chat khi đó trả 503. Muốn demo chatbot thật, đặt key riêng rồi tạo lại container API. Chỉ đặt thêm biến trong `.env` không tự truyền mọi cấu hình vào container: xem danh sách `environment` trong Compose.

### 2. Bật database

```powershell
docker compose -f Docker-compose.yaml up -d --wait db
```

Bước này tạo database nhưng chưa tạo bảng ứng dụng. EF/DBeaver trên máy dùng `localhost:5433`; API trong Compose dùng `db:5432`.

### 3. Áp dụng migration

```powershell
dotnet restore ShopFlow.slnx
dotnet tool list --global
```

Nếu chưa có EF CLI, cài công cụ dùng để áp dụng migration:

```powershell
dotnet tool install --global dotnet-ef --version "10.*"
```

Nếu đã cài, kiểm tra `dotnet ef --version`; chỉ cập nhật khi cần chuyển sang nhánh 10.x.

Trong **cùng terminal chạy EF**, đặt connection string với giá trị tương ứng trong `.env`:

```powershell
$env:ConnectionStrings__DefaultConnection = 'Host=localhost;Port=5433;Database="TEN_DB";Username="TEN_USER";Password="MAT_KHAU"'
dotnet ef database update --project src/ShopFlow.Api
dotnet ef migrations list --project src/ShopFlow.Api
```

Thay các placeholder và giữ đúng cú pháp PowerShell/Npgsql nếu giá trị có ký tự đặc biệt. EF không tự đọc `.env` của Compose. API không tự migrate; người clone áp dụng migration có sẵn, không tạo lại migration hoặc dùng EnsureCreated. Hướng dẫn CMD riêng: [migration-guide.md](docs/migration-guide.md).

### 4. Build, seed và chạy website

Đảm bảo file `src/ShopFlow.Api/sixlabors.lic` đã có, sau đó chạy:

```powershell
docker compose -f Docker-compose.yaml build api
docker compose -f Docker-compose.yaml run --rm api --seed
docker compose -f Docker-compose.yaml up -d api
docker compose -f Docker-compose.yaml ps
```

Seed tạo danh mục `75%` và SKU `DEMO75-BLK-LIN` nếu chưa có: giá 1.500.000đ, tồn ban đầu 10. Chạy lại không ghi đè giá/tồn đã có. Seed chưa tạo ảnh sản phẩm.

Để tạo Admin, trước khi chạy `--seed`, điền `SEED_ADMIN_EMAIL` bằng email riêng chưa đăng ký và `SEED_ADMIN_PASSWORD` bằng mật khẩu riêng 8–128 ký tự; tên dài 2–100 ký tự. Để cả email và mật khẩu trống nếu chỉ cần catalog. Không có mật khẩu Admin mặc định.

Admin mới được lưu với password hash và một Cart. Chạy seed lại giữ nguyên mật khẩu/tên của Admin đã có. Email thuộc Customer sẽ làm lệnh dừng, không tự nâng quyền. Seed chỉ chạy khi có đối số `--seed`, không chạy lúc API khởi động bình thường. Sau khi tạo thành công, xóa email/mật khẩu seed khỏi `.env` rồi chạy `up -d api` để container phục vụ web không giữ cấu hình bootstrap này. Khi seed bằng `dotnet run` trên host, dùng các biến `SeedAdmin__Email`, `SeedAdmin__Password`, `SeedAdmin__FullName`; EF/host không tự đọc `.env` Compose.

Mở [ShopFlow](http://localhost:8080). Có thể kiểm tra API bằng:

```powershell
Invoke-RestMethod http://localhost:8080/health/db
Invoke-RestMethod http://localhost:8080/api/products
```

Health check chỉ chứng minh kết nối DB. Catalog trả dữ liệu mới chứng minh truy vấn tương ứng hoạt động; hai bước này không thay thế kiểm thử nghiệp vụ.

## Tài khoản và kịch bản demo

Đăng ký một tài khoản Customer qua giao diện để mua hàng; dùng Admin đã tạo qua seed để quản trị. Password đăng ký dài 8–128 ký tự. Không có tài khoản/mật khẩu mặc định.

### Cấp Admin thủ công trên database demo local (tùy chọn)

Nếu đã dùng seed Admin thì bỏ qua phần này. Đây là lựa chọn dành cho tài khoản demo đã đăng ký trước đó.

Kết nối bằng DBeaver tới `localhost:5433`, dùng thông tin riêng trong `.env`. Thay email dưới đây bằng đúng tài khoản đã đăng ký:

```sql
UPDATE "Users"
SET "Role" = 'Admin'
WHERE "NormalizedEmail" = LOWER(TRIM('THAY_BANG_EMAIL_DEMO'));
```

Kiểm tra đúng một dòng được cập nhật, commit nếu công cụ dùng transaction thủ công, rồi đăng xuất/đăng nhập lại. Token cũ không tự đổi role. Đây là cách chuẩn bị demo local, chưa phải quy trình quản lý quyền cho triển khai công khai. Admin không thay thế Customer khi mua hàng hoặc dùng chat.

### Luồng trình diễn

1. Admin tạo/thêm sản phẩm có tồn kho, upload ảnh; có thể dùng SKU seed sẵn.
2. Customer xem catalog, lọc sản phẩm, thêm giỏ và checkout với thông tin giả phục vụ demo.
3. Kiểm tra đơn Pending, giỏ đã rỗng và tồn giảm theo số lượng đặt.
4. Admin xác nhận Paid, sau đó chuyển Shipped. Customer chủ đơn bấm “Đã nhận hàng” để chuyển Completed.
5. Tạo đơn khác để demo hủy: Customer hủy Pending; Admin hủy Pending/Paid. Kiểm tra hoàn kho, không dùng đơn Completed cho bài hủy.
6. Customer hỏi chatbot về giá/layout/kết nối; đối chiếu thẻ sản phẩm và nguồn với catalog. Cần key Gemini và quota còn đủ.

Giao diện giữ phiên đăng nhập trong bộ nhớ; tải lại toàn trang có thể cần đăng nhập lại. Dùng điều hướng trong ứng dụng khi trình diễn. Có thể dùng hai phiên trình duyệt riêng cho Customer và Admin.

## API chính

Base URL: `http://localhost:8080`. Request JSON dùng `Content-Type: application/json`; endpoint có quyền dùng `Authorization: Bearer <accessToken>` từ response login.

| Method | Đường dẫn | Quyền |
| --- | --- | --- |
| GET | `/health/db` | Public |
| POST | `/api/auth/register`, `/api/auth/login` | Public |
| GET, PUT | `/api/auth/me` | Đã đăng nhập |
| GET | `/api/auth/admin-check` | Admin |
| GET | `/api/categories`, `/api/products`, `/api/products/{id}` | Public |
| GET | `/api/products/{productId}/images` | Public |
| GET | `/api/store-policies/{topic}` | Public |
| GET, POST | `/api/admin/categories` | Admin |
| GET, PUT, DELETE | `/api/admin/categories/{id}` | Admin |
| GET, POST | `/api/admin/products` | Admin |
| GET, PUT, DELETE | `/api/admin/products/{id}` | Admin |
| GET, POST | `/api/admin/products/{productId}/images` | Admin |
| DELETE | `/api/admin/products/{productId}/images/{imageId}` | Admin |
| GET, POST | `/api/cart/items` | Customer |
| PUT, DELETE | `/api/cart/items/{productId}` | Customer |
| POST | `/api/orders` | Customer |
| GET | `/api/orders/me`, `/api/orders/{id}` | Customer chủ đơn |
| POST | `/api/orders/{id}/cancel`, `/api/orders/{id}/complete` | Customer chủ đơn |
| GET | `/api/admin/orders`, `/api/admin/orders/{id}` | Admin |
| PUT | `/api/admin/orders/{id}/status` | Admin |
| POST | `/api/chat` | Customer |

Upload ảnh dùng multipart/form-data. Xem DTO/controller trong mã nguồn để biết đầy đủ body. Trong Development, Swagger UI ở `/swagger`, đọc OpenAPI JSON tại `/openapi/v1.json`. Để bật local, đặt `SHOPFLOW_ENVIRONMENT=Development` trong `.env` rồi chạy `docker compose up -d --build api`.

Để thử endpoint cần đăng nhập trên Swagger: gọi `POST /api/auth/login`, sao chép `accessToken`, bấm **Authorize**, dán token (không thêm chữ `Bearer`) rồi xác nhận và đóng hộp thoại. Swagger tự gửi header Bearer cho endpoint được đánh dấu yêu cầu xác thực. Login/Register/catalog vẫn public; role và quyền sở hữu do backend kiểm tra. Khi đổi tài khoản, bấm Authorize → Logout rồi nhập token mới. Token không được cấu hình lưu bền qua reload. Request tạo/sửa/xóa trên Swagger tác động database như Postman.

Catalog nhận `q`, `categoryId`, `minPrice`, `maxPrice`, `switchType`, `connectivity`, `sort`, `page`, `size`:

```http
GET /api/products?switchType=Linear&connectivity=Wired&maxPrice=2000000&sort=priceAsc&page=1&size=20
```

- Mặc định page=1, size=20; size tối đa 100. Sort: newest, priceAsc, priceDesc, nameAsc.
- `q` tìm chuỗi trong Name/Sku; truy vấn catalog thường phân biệt hoa/thường theo cấu hình PostgreSQL hiện tại, không có tìm kiếm bỏ dấu. Không đồng nhất với công cụ tìm kiếm chatbot.
- Connectivity chọn Wired, Bluetooth hoặc Wireless2_4G; sản phẩm nhiều kết nối khớp khi có cờ được chọn.
- Public chỉ hiện sản phẩm active; hết hàng vẫn có thể xuất hiện. DELETE sản phẩm là ngừng bán.
- PUT sản phẩm nhận RowVersion từ GET Admin. Phiên bản cũ trả 409; stock là số tồn mới, không phải lượng cộng thêm. Cấu hình SKU đã có OrderItem bị khóa theo quy tắc nghiệp vụ.
- Danh mục có sản phẩm cần `confirmRename=true` khi đổi tên; không được xóa danh mục còn sản phẩm.

Lỗi API dùng ProblemDetails với code và traceId. Auth giới hạn 10 request/phút/IP cho login và register dùng chung. JWT hiện cấu hình **10080 phút (7 ngày)** trong appsettings.json; đây là cấu hình demo hiện có.

## Chatbot

Ứng dụng chạy Gemini thật khi có key; không có chế độ fake bật bằng biến môi trường để dùng thay provider trên website. Test dùng fake và fixture riêng.

Chatbot chỉ được gọi các công cụ đọc đã cho phép, trả thẻ sản phẩm/nguồn và thời điểm dữ liệu. Giá/tồn có thể thay đổi sau lúc trả lời. Câu hỏi tiếp giữ bộ lọc trong phiên; khả năng hiểu ngôn ngữ vẫn phụ thuộc model.

Quota mỗi Customer: 5 request trong cửa sổ một phút và 30 request được chấp nhận mỗi ngày UTC. Counter lưu trong PostgreSQL, giữ qua restart; provider lỗi sau khi nhận lượt vẫn tính quota. Hết quota trả 429 kèm Retry-After; thiếu cấu hình/provider lỗi trả 503, timeout trả 504. Không tự retry yêu cầu tốn phí.

Chi tiết đánh giá và các lần gọi provider thật: [chatbot-evaluation.md](docs/chatbot-evaluation.md).

## Build, kiểm thử và CI

Chạy backend với PostgreSQL test riêng:

```powershell
docker compose -f Docker-compose.yaml up -d --wait db-test
dotnet restore ShopFlow.slnx
dotnet build ShopFlow.slnx --configuration Debug --no-restore
dotnet test ShopFlow.slnx --configuration Debug --no-build
```

Test dùng `localhost:5434/shopflow_test`, tự áp dụng migration và tạo/dọn fixture. Không trỏ test vào database chính. Suite có unit, PostgreSQL integration và HTTP; không chỉ riêng lớp RegisterIntegrationTests cần DB. Một test rate limit chờ cửa sổ một phút thật nên suite có thể mất vài phút. Test mặc định không gọi Gemini thật.

Build frontend trên máy:

```powershell
cd web
npm ci
npm run build
cd ..
```

Để phát triển giao diện, bật API ở 8080 rồi chạy `npm run dev` trong `web`; Vite ở 5173 proxy `/api` và ảnh về API. Thay đổi frontend trên máy không tự cập nhật bản trong container.

[Workflow CI](.github/workflows/ci.yml) chạy khi push, pull request hoặc chạy tay: backend Debug trên .NET 10/PostgreSQL 17; frontend Node 24/npm ci/build. CI này không chạy browser UI hoặc build image Release.

Bằng chứng đã ghi nhận, không phải kết quả chạy mới khi cập nhật README:

- 06/12: build backend 0 warning/error; suite mới **196/196 pass, 0 skip**, gồm 7 test seed Admin. Docker Release/React build đạt; môi trường trống xác nhận seed hai lần, Admin đăng nhập và upload ảnh. Ảnh giao diện thật đã được chụp và xem lại; xem [bàn giao 06/12](docs/handoff-20261206.md).
- 04/12: suite local **189/189 pass**, build backend và frontend đạt; [GitHub Actions run](https://github.com/gayta626/ShopFlow/actions/runs/47264925657) thành công theo bàn giao.
- 10 HTTP checkout cạnh tranh một sản phẩm tồn 1: một 201, chín 409; đúng một đơn và tồn cuối 0. Điểm xuất phát HTTP đồng bộ ở client; các race tại ranh giới lưu được kiểm tra riêng qua service.
- UI thật đã kiểm chứng vòng đời đơn Pending → Paid → Shipped → Completed; UI429 được kiểm tra bằng mock.
- Backup/restore đã kiểm tra database và hash một ảnh thử; không khẳng định đã đối chiếu hash tất cả ảnh.

Ngày 04/12, quy trình thiết lập được chạy lại trên bản xuất sạch từ commit `9567658` với database/volume riêng: restore, 8 migration, Docker build, seed hai lần, HTTP homepage/login/catalog, đăng ký/đăng nhập và cấp Admin đều đạt sau khi sửa SQL chuẩn hóa email trong README. Bản thử đổi cổng và tên image/project để tránh ảnh hưởng môi trường chính; có dùng cache Docker/NuGet và license local. Đây không phải thử clone từ GitHub trên máy hoàn toàn mới hoặc kiểm thử UI bằng trình duyệt. Xem [báo cáo kiểm chứng README](docs/readme-verification-20261204.md).

Xem [báo cáo IT01–IT20](docs/acceptance-report-20261202.md) và [notes mới nhất](notes.md) để phân biệt lịch sử với trạng thái hiện tại.

## Backup, cập nhật và vận hành local

Database lưu trong volume `postgres-data`, file ảnh trong `product-images`. Khi chuyển máy cần giữ cả dump DB và thư mục ảnh tương ứng; chỉ clone Git hoặc chỉ backup DB sẽ thiếu dữ liệu.

Có script thử backup/restore trên bản sao:

```powershell
pwsh -File tools/Test-PhotoRestore.ps1
```

Chạy từ gốc repo, cần API/image hiện tại, database đã migrate và có sản phẩm active. Script tạm dừng API chính lúc lấy backup rồi bật lại; tạo môi trường thử riêng, thêm fixture vào bản sao và kiểm tra ảnh qua HTTP/hash. Kết quả lưu ở `../ShopFlow-Backups/photo-check-<id>/`: `main` là backup dữ liệu chính, `demo` có fixture kiểm thử. Script không phải công cụ khôi phục đè DB chính; đọc [mã script](tools/Test-PhotoRestore.ps1) trước khi chạy.

Khi nhận code mới, pull nhánh đang làm việc; nếu có migration mới, backup trước và áp dụng migration theo phần trên. Sau đó:

```powershell
docker compose -f Docker-compose.yaml up -d --build api
```

Pull không tự cập nhật container. Không cần seed lại trừ khi muốn bổ sung dữ liệu mẫu còn thiếu.

```powershell
docker compose -f Docker-compose.yaml logs --tail 100 api
docker compose -f Docker-compose.yaml logs --tail 100 db
docker compose -f Docker-compose.yaml stop
```

`stop` hoặc `down` không kèm `-v` giữ named volume. **Không dùng `down -v` khi cần giữ dữ liệu.** Đổi POSTGRES_PASSWORD trong `.env` không tự đổi mật khẩu database đã khởi tạo.

| Triệu chứng | Cách kiểm tra |
| --- | --- |
| Compose báo thiếu biến | `.env` ở gốc repo, đủ POSTGRES_DB/USER/PASSWORD và JWT_KEY |
| Build thiếu license | File `src/ShopFlow.Api/sixlabors.lic` tồn tại và hợp lệ cho cấu hình build |
| EF không kết nối DB | DB healthy, localhost:5433, connection string trong cùng terminal |
| API thiếu bảng | Áp dụng migration; Compose không tự tạo schema |
| Web/API vẫn cũ | Rebuild và tạo lại container API |
| 401 / 403 | Đăng nhập lại / kiểm tra đúng role; Admin không có quyền Customer |
| 409 | Đọc code lỗi; tải lại RowVersion, tồn kho hoặc trạng thái trước khi thử tiếp |
| 429 | Đọc Retry-After và chờ; không gửi lặp liên tục |
| Chat 503 / 504 | Kiểm tra key/provider / timeout; catalog và mua hàng vẫn độc lập với chat |
| Không có giao diện `/swagger` | Kiểm tra SHOPFLOW_ENVIRONMENT=Development và rebuild container API; UI chỉ được bật trong Development |
| Vite cảnh báo đường dẫn có `#` | Đã gặp trên đường dẫn C# ở Windows; các build đã ghi nhận vẫn thành công |

Hướng dẫn này phục vụ demo local. Triển khai công khai còn cần cấu hình HTTPS, secret và vận hành phù hợp; chưa có bằng chứng triển khai production.

## Cấu trúc và tài liệu

```text
src/ShopFlow.Api/
  Controllers/       HTTP endpoints và quyền
  Dtos/              Request/response
  Entities/          Entity và enum
  Services/          Nghiệp vụ, ảnh và chatbot
  Repositories/      Truy cập dữ liệu
  Infrastructure/    Xử lý lỗi dùng chung
  Data/              DbContext và seed
  Migrations/        Lịch sử schema
web/                 React/Vite
tests/ShopFlow.Tests/ Unit, integration, HTTP tests
tools/               Đánh giá chatbot và thử restore
docs/                Spec, kế hoạch và bằng chứng
.github/workflows/   CI
Dockerfile
Docker-compose.yaml
```

- [Spec nghiệp vụ](docs/superpowers/specs/2026-10-30-shopflow-design.md): thiết kế mục tiêu, gồm cả backlog chưa triển khai.
- [Tiến độ và bàn giao](notes.md), [kế hoạch học](docs/learning-plan.json).
- [Báo cáo kiểm chứng](docs/acceptance-report-20261202.md), [đánh giá chatbot](docs/chatbot-evaluation.md).
- [Migration bằng CMD](docs/migration-guide.md), [checklist Docker dùng chung](docs/docker-checklist.md).

PersonalProgress là ứng dụng theo dõi học tập riêng, không cần để chạy ShopFlow và không thuộc Compose này.
