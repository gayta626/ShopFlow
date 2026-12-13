

using Microsoft.EntityFrameworkCore.Storage;
using ShopFlow.Api.Entities;

namespace ShopFlow.Api.Repositories;

public interface IPaymentRepository
{
    Task<IDbContextTransaction> BeginTransactionAsync();
    Task<Order?> GetOrderForPaymentUpdateAsync(int orderId, int userId);
    public Task<Order?> GetOrderForUserAsync(int orderId, int userId);

    public Task<Payment?> GetLatestForOrderAsync(int orderId);

    public Task<Payment?> GetByPaymentCodeAsync(long paymentCode);

    public void Add(Payment payment);

    public Task<int> SaveChangeAsync();

    public Task<Payment?> GetByPaymentCodeNoTrackingAsync(long paymentCode);
}
