

using Microsoft.Extensions.Configuration.UserSecrets;
using ShopFlow.Api.Entities;

namespace ShopFlow.Api.Repositories;

public interface IPaymentRepository
{
    public Task<Order?> GetOrderForUserAsync(int orderId, int userId);

    public Task<Payment?> GetLatestForOrderAsync(int orderId);

    public Task<Payment?> GetByPaymentCodeAsync(long paymentCode);

    public void Add(Payment payment);

    public Task<int> SaveChangeAsync();
}