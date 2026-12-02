# ShopFlow — kiểm chứng tổng hợp buổi 28

Ngày chốt báo cáo: 02/12/2026 (Asia/Saigon). **Chưa nghiệm thu toàn bộ MVP.**

## Cập nhật sau sửa GAP-01/GAP-02

- Đã sửa giới hạn password8–128, không trim; thống nhất ProblemDetails cho validation/controller/auth/lỗi không body và exception handler. Giữ các mã nghiệp vụ và header Retry-After. Cả4test AcceptanceSpecGapTests đã pass, không thay kỳ vọng.
- Chạy `dotnet test ShopFlow.slnx --no-restore --logger "trx;LogFileName=problem-details-20261202.trx"`:185total,182pass,3fail,0skip,26giây. Có13case mới kiểm HTTP JWT/role/404/validation/JSON/password biên và handler500/400/413; thêm assertions hợp đồng409/429/503 vào test sẵn có.
- Ba failure do mã assertions mới đọc JSON response stream hai lần. Đã bỏ lần đọc trùng, giữ nguyên kỳ vọng code/status/body; không sửa production ở bước này. Chạy lại đúng3case bị ảnh hưởng với logger `problem-details-recheck-20261202.trx`:3/3pass,3giây. Đây là kết quả qua hai lượt, không phải một lượt full185pass. Hai lệnh test đều build thành công.
- PostgreSQL test5434 riêng và API loopback; không gọi Gemini thật, không chạy UI/React build hoặc rebuild container API chính trong lượt sửa. Frontend đã đọc đối chiếu, đang dùng status/code/Retry-After nên không cần đổi parser.
- GAP-01/GAP-02 đã được xử lý trong phạm vi kiểm chứng trên. Provider timeout HTTP504, race tạo Product mới và rate limit auth vẫn còn mở.

## Kết quả trước khi sửa — lịch sử

- `dotnet test ShopFlow.slnx --no-build --no-restore --logger "trx;LogFileName=acceptance-full-20261202.trx"`: **172 test, 168 pass, 4 fail, 0 skipped**, thời gian test 23 giây. API/test đã build thành công trước đó. Báo cáo gốc nằm trong `tests/ShopFlow.Tests/TestResults/` (không commit build artifacts).
- DB: PostgreSQL test riêng `localhost:5434/shopflow_test`; các nhóm PostgreSQL chạy tuần tự, cạnh tranh được tạo bên trong test. HTTP host loopback có JWT key riêng, ép Gemini key rỗng để không gọi provider thật. Fixture tạo dữ liệu riêng và dọn sau test.
- Đầu phiên Docker engine tắt; các lượt bị lỗi kết nối đã dừng, **không tính là lỗi nghiệp vụ**. Kết quả trên lấy sau khi `db-test` healthy.
- `npm run build`: pass, vẫn có cảnh báo Vite do ký tự `#` trong đường dẫn. Không chạy lại các script UI mock trong lượt này.
- 14 case bổ sung auth/catalog/chat/race danh mục đã pass ở lượt trước; tất cả được chạy lại trong suite 172. Bốn case spec mới không bị skip hay đổi kỳ vọng để làm xanh suite.

## Lỗi đã tái hiện trước khi sửa

| Mã | Hiện tượng | Kỳ vọng | Bằng chứng |
|---|---|---|---|
| GAP-01 | Register nhận mật khẩu 7 và 129 ký tự, trả 201 | Spec mục 5: 8–128 ký tự, ngoài khoảng trả 400 và không lưu | Hai case `AcceptanceSpecGapTests.Register_PasswordOutsideEightTo128Characters_IsRejected`; fixture user/cart được dọn |
| GAP-02 | Thiếu JWT trả 401 không có ProblemDetails; chat thiếu cấu hình trả 503 `application/json` | Spec mục 7: ProblemDetails, code ổn định và traceId | `UnauthorizedResponse_UsesProblemDetailsContract`, `UnavailableChat_UsesProblemDetailsContract` |

Ở đợt kiểm chứng ban đầu chưa sửa production nên có4test đỏ. Bản local sau sửa đã chạy đạt cả4case; xem kết quả cập nhật ở đầu báo cáo.

## Đối chiếu IT01–IT20

“Đạt” dưới đây chỉ cho phạm vi cụ thể của từng dòng; không suy diễn mọi tổ hợp dữ liệu đều đúng. Toàn bộ test được nhắc dưới đây đã có trong lượt suite 02/12, trừ bằng chứng UI/provider được ghi riêng.

| ID | Kết quả và bằng chứng | Giới hạn còn lại |
|---|---|---|
| IT01 | HTTP register gửi `role=Admin` vẫn lưu Customer + một Cart; login đúng200/sai401; JWT thiếu/hỏng/hết hạn và sai role; password7/129 bị chặn,8/128 có khoảng trắng giữ nguyên; ProblemDetails đạt | Còn rate limit auth theo spec |
| IT02 | HTTP và service GET/cancel/complete đơn khác chủ trả 404; test đối chiếu trạng thái | Đạt phạm vi test |
| IT03 | HTTP 201/Location và GET lại; service kiểm snapshot/tổng/kho/giỏ/Revision; UI thật đơn34 hoàn tất | Đạt phạm vi test |
| IT04 | Nhiều món với một món thiếu kho/inactive: lỗi, không thay đổi đơn/kho/giỏ (`PurchaseRulesTests`) | Đạt phạm vi test |
| IT05 | 10 HTTP checkout: một201/chín409, một Order Pending, tồn0, giỏ thắng rỗng/chín giỏ giữ nguyên; thêm test service có gate10 | Gate HTTP chỉ đồng bộ điểm xuất phát client; gate service tái hiện race trước ghi |
| IT06 | Hủy/hủy có gate, DB hoàn kho đúng một lần (`CancelOrderIntegrationTests`) | Service+DB, không phải hai HTTP có gate |
| IT07 | Hủy/Paid: một commit, tồn theo bên thắng (`PurchaseConcurrencyTests`) | Service+DB |
| IT08 | Hai checkout cùng giỏ chỉ tạo một đơn | Service+DB |
| IT09 | Sửa giỏ/checkout không mất thay đổi đã commit | Service+DB |
| IT10 | PUT tồn bằng RowVersion cũ sau checkout bị từ chối, tồn không bị ghi đè | Service+DB |
| IT11 | Đổi tên/giá sau đặt giữ snapshot và tổng cũ | Service+DB |
| IT12 | Fault sau SaveChanges trước commit: checkout/cancel rollback toàn bộ | Service+DB, hook chỉ trong test |
| IT13 | Email race và category race có gate2; category unique được map lỗi nghiệp vụ. HTTP trùng email/category trả409. Product chuyển vào giữa kiểm tra và DELETE category: FK chặn, không mồ côi | Race trả exception nghiệp vụ kiểm ở service; HTTP trùng kiểm riêng. Đã chuẩn hóa ProblemDetails |
| IT14 | Filter trước paging, sort ổn định với giá bằng nhau, hết hàng/inactive; invalid query HTTP400; ownership query đúng | Đạt tập query đã test, không phải mọi tổ hợp |
| IT15 | Hủy sau khi Admin bổ sung kho lên1.000.000 vẫn hoàn đủ, gọi lặp không hoàn lần hai | Service+DB |
| IT16 | HTTP SKU trim/uppercase, trùng409, category thiếu400, enum/flags/tên trắng400, Location; filter thật; khóa cấu hình sau có đơn; category đổi có xác nhận và xóa bị chặn; race chuyển Product vào danh mục | Chưa có race **tạo Product mới** vào danh mục. Race chuyển cho phép thứ tự tuần tự hợp lệ rename trước move hoặc conflict, không yêu cầu luôn409 |
| IT17 | Snapshot SKU/tên/giá/số lượng/tổng giữ nguyên sau sửa catalog | Service+DB |
| IT18 | Fake provider → dispatcher thật → PostgreSQL → evidence → response builder; chỉ5 active/còn hàng đúng giá/layout/ngân sách; ID bịa fallback; thẻ/nguồn/version/link đối chiếu DB | Không phải GeminiService HTTP với fake SDK; test khác đã kiểm version thay đổi/inactive bằng fake lookup |
| IT19 | HTTP401/403/400; input sai không tiêu quota; thiếu key503 vẫn tiêu lượt;5lượt sau đó429 + Retry-After, DB count5; catalog200 và checkout201 khi AI unavailable. Hợp đồng ProblemDetails đã kiểm chứng | Chưa gây provider timeout để đo HTTP504; chưa tiêm lỗi mạng provider thật |
| IT20 | Fake model yêu cầu DeleteOrders sau search bị dispatcher chặn; history có injection không mở quyền; JSON/ID giả fallback; tool allowlist và giới hạn3; DB fixture không có đơn mới/kho không đổi | Không chứng minh model miễn nhiễm mọi prompt; injection trong description fixture không được search DTO đưa tới model, nên không coi đó là test model đọc description độc hại |

## Bằng chứng UI/provider đã có, không phải chạy mới

- 30/11–01/12: đơn demo34, Customer→Admin→Customer, **Pending→Paid→Shipped→Completed**; reload dữ liệu vẫn đúng, tổng3.200.000đ, giỏ rỗng, Product1/2 từ10 xuống9 và giữ9 sau Paid/Shipped/Completed. Đơn34 giữ trong DB demo để xem lại. Không thanh toán/vận chuyển thật.
- 30/11: 20/20 câu Gemini thật trên fixture DB test; smoke tiếp theo2/3 phát hiện mất điều kiện, sau guard3/3. Không coi20 câu đã chạy lại trên bản guard cuối. Xem `chatbot-evaluation.md` và `evaluations/chat-20261130-*.json`.

## Việc còn mở trước nghiệm thu

1. GAP-01/GAP-02 đã sửa và kiểm chứng như đầu báo cáo; không giao lại. Container API chính chưa được rebuild bằng bản local này.
2. Thiết lập test provider có thể điều khiển để kiểm chứng timeout HTTP504; hiện GeminiService tạo SDK trực tiếp, không tự sửa production chỉ để tiêm fake trong lượt này.
3. Bổ sung race tạo Product mới vào danh mục nếu giữ tiêu chí IT16 nguyên văn. Không gộp bằng chứng race chuyển Product thành race thêm mới.
4. Code `Program.cs` chưa có rate limiting auth theo spec; chưa load-test endpoint đăng ký/đăng nhập. Cấu hình JWT đang có sẵn `ExpirationMinutes=10080` (7ngày), được giữ nguyên khi đóng gói; testhost dùng10phút và test hết hạn riêng.
5. Sau khi xử lý lỗi và chốt các giới hạn mới kết thúc buổi28; backup/restore/CI buổi29 chưa được thực hiện trong lượt này.

## Phạm vi commit

Commit theo yêu cầu người dùng là mốc tiến độ: chatbot, ảnh/frontend từ các phiên trước, tools đánh giá, tests bổ sung và báo cáo này. Không phải release đã nghiệm thu. Không đưa `.env`, build output, model bundle sinh tự động, ảnh chụp UI hoặc trace trình duyệt vào commit.
