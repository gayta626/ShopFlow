using System.Text.Json;
using Google.GenAI.Types;

namespace ShopFlow.Api.Services;

public static class ChatToolDefinitions
{
    public static List<Tool> Create() =>
    [
        new Tool
        {
            FunctionDeclarations =
            [
                new FunctionDeclaration
                {
                    Name = "SearchKeyboards",
                    Description = "Tìm tối đa 5 bàn phím active còn hàng, giá tăng dần. Giá VND. Không tự đoán categoryId; query dùng từ khóa tên hoặc thương hiệu.",
                    ParametersJsonSchema = JsonSerializer.Deserialize<object>("""
                    {"type":"object","properties":{
                      "resetFilters":{"type":"boolean","description":"true cho tìm kiếm mới hoặc bỏ điều kiện cũ; false cho hỏi tiếp. Trường bỏ trống giữ giá trị cũ khi false."},
                      "query":{"type":"string","maxLength":100,"description":"Chỉ tên riêng/SKU/thương hiệu; bỏ trống nếu không có. Không truyền cả câu hỏi, ngân sách hoặc từ chung bàn phím."},
                      "categoryId":{"type":"integer","minimum":1},
                      "layout":{"type":"string","maxLength":100,"description":"Tên layout khách yêu cầu, ví dụ75% hoặc Full-size; không đoán categoryId"},
                      "minPrice":{"type":"number","minimum":0},
                      "maxPrice":{"type":"number","minimum":0},
                      "switchType":{"type":"integer","enum":[0,1,2,3],"description":"0 Unknown, 1 Linear, 2 Tactile, 3 Clicky"},
                      "connectivity":{"type":"integer","enum":[1,2,3,4,5,6,7],"description":"Bitmask yêu cầu đủ chế độ:1 Wired,2 Bluetooth,4 Wireless2_4G;3 Wired+Bluetooth;7 tất cả"}
                    },"additionalProperties":false}
                    """)
                },
                new FunctionDeclaration
                {
                    Name = "GetKeyboardDetails",
                    Description = "Đọc chi tiết bàn phím theo ID từ kết quả tìm kiếm hoặc người dùng cung cấp. Thiếu/inactive trả null; có thể xem sản phẩm hết hàng.",
                    ParametersJsonSchema = JsonSerializer.Deserialize<object>("""
                    {"type":"object","properties":{"productId":{"type":"integer","minimum":1}},"required":["productId"],"additionalProperties":false}
                    """)
                },
                new FunctionDeclaration
                {
                    Name = "GetStorePolicy",
                    Description = "Đọc chính sách chính thức: giao hàng, hủy đơn hoặc thanh toán.",
                    ParametersJsonSchema = JsonSerializer.Deserialize<object>("""
                    {"type":"object","properties":{"topic":{"type":"string","enum":["shipping","cancellation","payment"]}},"required":["topic"],"additionalProperties":false}
                    """)
                }
            ]
        }
    ];
}
