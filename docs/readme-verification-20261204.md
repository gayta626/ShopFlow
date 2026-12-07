# Kiểm chứng README — 04/12/2026

## Phạm vi và môi trường

- Source xuất bằng `git archive HEAD` từ commit `9567658`, nhánh local `main`; chép README đang sửa vào bản thử. Không clone lại từ remote và không thay source production.
- Database PostgreSQL 17 trống, project Compose riêng, cổng loopback tự cấp và image riêng. Chỉ thay port mapping/tên image trong Compose của bản thử; cấu hình và JWT key thử sinh riêng, Gemini key trống.
- Dùng license local qua build secret như README. Các cache Docker/NuGet sẵn có vẫn được sử dụng. Không coi đây là máy hoàn toàn mới không cache.
- Lượt đạt cuối: project `shopflow-readme-1ed8d77b59`. Kết quả local ở `artifacts/shopflow-readme-1ed8d77b59/results.txt`; script kiểm chứng tạm ở `artifacts/Verify-Readme.ps1`, không tracked.

## Kết quả mới

| Bước | Kết quả |
| --- | --- |
| Restore solution và EF migration | Đạt; đủ 8 migration từ database trống |
| Build Docker API Release + React | Đạt; license được mount qua build secret. Lượt đầu thực thi publish/npm ci/Vite build, lượt cuối dùng cache |
| Seed hai lần | Lần đầu lưu 2 entity, lần sau không thay đổi; truy vấn SQL đúng 1 danh mục và 1 sản phẩm |
| GET health/catalog | HTTP thành công |
| GET `/` và `/login` | 200 với HTML; deep link trả trang SPA |
| Customer | Register 201, login thành công, `/api/auth/me` đúng Customer |
| Admin | Register 201, SQL cập nhật đúng 1 dòng, login mới trả Admin; GET `/api/admin/products` thành công |
| Dọn môi trường thử | Đã dọn container/network/volume của từng project thử và xóa bản sao `.env`/license |

## Lỗi phát hiện và xử lý

- SQL cấp Admin trong README ban đầu dùng UPPER nhưng AuthService lưu NormalizedEmail bằng ToLowerInvariant. Lượt thử trả UPDATE 0 và vẫn là Customer. Đã sửa README thành `LOWER(TRIM(...))`; lượt cuối UPDATE 1 và xác nhận Admin thành công. Không sửa logic backend.
- Lượt đầu script thử truyền SQL qua một wrapper PowerShell không chuyển stdin, nên không đọc được count. Sửa riêng script thử rồi chạy lại; không coi đây là lỗi sản phẩm.
- EF CLI 10.0.14 cảnh báo thấp hơn runtime 10.0.15; migration vẫn hoàn tất. Container seed in cảnh báo thiếu `libgssapi_krb5.so.2`, nhưng kết nối bằng mật khẩu, seed và HTTP đã thành công. Chưa điều tra hoặc thay dependency vì không chặn phạm vi thử này.
- npm ci có cảnh báo install scripts chưa được allow cho onnxruntime-node/protobufjs; Vite build vẫn thành công. Không kiểm chứng chức năng xóa nền ảnh trong lượt này.

## Giới hạn

Không chạy lại suite 189 test, browser UI, checkout/vòng đời đơn, upload ảnh, backup/restore hoặc Gemini thật. HTTP HTML không chứng minh React đã render hoặc thao tác UI đúng. Không sửa database/volume chính hoặc commit/push. Image thử và source artifacts còn local; container/network/volume thử đã dọn.
