using Microsoft.EntityFrameworkCore.Storage;
using ShopFlow.Api.Entities;

namespace ShopFlow.Api.Repositories;

public interface IChatQuotaRepository
{
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
    Task EnsureExistsAsync(int userId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<ChatQuota> GetForUpdateAsync(int userId, CancellationToken cancellationToken);
    Task SaveAsync(ChatQuota quota, CancellationToken cancellationToken);
}
