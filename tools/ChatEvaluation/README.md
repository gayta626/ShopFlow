# Chạy đánh giá chatbot

Công cụ gọi Gemini thật, ProductsService/dispatcher/response builder thật và PostgreSQL **test** tại localhost:5434/shopflow_test. Không dùng database cửa hàng. Không thêm package ngoài dependency dự án API hiện có.

Chạy từ thư mục ShopFlow trong PowerShell:

```powershell
docker compose up -d db-test
./tools/ChatEvaluation/run.ps1
```

Chỉ chạy lại chuỗi giá → Bluetooth → thu hẹp giá:

```powershell
./tools/ChatEvaluation/run.ps1 -Smoke
```

- Key lấy từ biến môi trường process hoặc `.env` local, không in/ghi vào báo cáo. `GEMINI_MODEL` tùy chọn; mặc định gemini-3.5-flash-lite. Script khôi phục biến key cũ khi kết thúc.
- Mỗi lượt tạo user và sản phẩm fixture trong DB test; không phải tài khoản dùng đăng nhập. Dùng ChatQuotaService thật5/phút30/ngày, chờ13giây giữa các câu, không retry khi provider lỗi hoặc hết quota. Lượt20 câu mất khoảng5–7phút, có thể tốn quota/chi phí provider.
- `finally` chỉ dọn các ID fixture do chính lượt chạy tạo. Không xóa/reset dữ liệu khác. Nếu kill process ngoài cơ chế hủy bình thường, fixture có thể còn; không chạy xóa toàn DB để dọn.
- Báo cáo JSON ở docs/evaluations gồm câu hỏi/lịch sử demo, response, tiêu chí pass, model, hash GeminiService.cs, trace và độ trễ. Không chứa key hoặc JWT.
-20 câu chính dùng tên thương hiệu fixture để không lẫn dữ liệu test khác. Smoke dùng nguyên văn câu generic đã từng lỗi; nên chạy trên DB test không có sản phẩm lạ. Báo cáo thất bại phải được giữ, không thay bằng kết quả mới.
- Đây là kiểm tra provider + service + database, **không** tự kiểm chứng HTTP middleware, phân quyền JWT hay tương tác trình duyệt. Kiểm tra UI mock nằm ở web/check-chat.cjs và web/check-chat-widget.cjs. HTTP401 phải kiểm tra qua API đang chạy.
- Không coi pass trên fixture là bảo đảm mọi cách diễn đạt tự nhiên đều đúng. Dùng báo cáo để hồi quy khi đổi model/prompt/code.
