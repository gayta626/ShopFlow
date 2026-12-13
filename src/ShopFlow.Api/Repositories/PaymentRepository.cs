
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopFlow.Api.Data;
using ShopFlow.Api.Entities;
using ShopFlow.Api.Exceptions;

namespace ShopFlow.Api.Repositories;

public class PaymentRepository : IPaymentRepository
{
    private readonly ShopFlowDbContext _db;

    public PaymentRepository(ShopFlowDbContext db)
    {
        _db = db;
    }

    public Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginTransactionAsync() =>
        _db.Database.BeginTransactionAsync();

    public Task<Order?> GetOrderForPaymentUpdateAsync(int orderId, int userId) =>
        _db.Orders.FromSqlInterpolated(
            $"""SELECT o.*, o.xmin FROM "Orders" AS o WHERE o."Id" = {orderId} AND o."UserId" = {userId} FOR UPDATE""")
            .AsNoTracking().SingleOrDefaultAsync();

    public async Task<Order?> GetOrderForUserAsync(int orderId, int userId)
    {
        var order = await _db.Orders.Where(order => order.Id == orderId)
            .Include(order => order.User)
            .Where(order => order.UserId == userId)
            .FirstOrDefaultAsync();

        if (order == null) return null;

        return order;
    }

    public async Task<Payment?> GetLatestForOrderAsync(int orderId)
    {
        var payment = await _db.Payments.OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.Id)
            .Where(p => p.OrderId == orderId)
            .FirstOrDefaultAsync();

        if (payment == null) return null;

        return payment;
    }

    public async Task<Payment?> GetByPaymentCodeAsync(long PaymentCode)
    {
        var payment = await _db.Payments.Where(p => p.PaymentCode == PaymentCode)
            .Include(p => p.Order)
            .FirstOrDefaultAsync();

        if (payment == null) return null;

        return payment;
    }

    public void Add(Payment payment)
    {
        _db.Add(payment);
    }

    public async Task<int> SaveChangeAsync()
    {
        try
        {
            return await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException postgres &&
            postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
            postgres.ConstraintName == "IX_Payments_OneActivePerOrder"
        )
        {
            throw new OrderRuleException(
                "PAYMENT_PROCESSING",
                "Đơn hàng đang có một lần thanh toán được xử lý."
            );
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException postgres &&
            postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
            postgres.ConstraintName == "IX_Payments_PaymentCode")
        {
            throw new OrderRuleException(
                "PAYMENT_CODE_CONFLICT",
                "Mã thanh toán bị trùng. Vui lòng thử lại.");
        }
    }

    public async Task<Payment?> GetByPaymentCodeNoTrackingAsync(long paymentCode)
    {
        var payment = await _db.Payments.AsNoTracking()
            .Include(p => p.Order)
            .Where(p => p.PaymentCode == paymentCode)
            .FirstOrDefaultAsync();

        if (payment == null) return null;
        return payment;
    }
}
