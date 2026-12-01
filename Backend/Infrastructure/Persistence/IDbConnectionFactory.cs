using System.Data;

namespace Infrastructure.Persistence;

/// <summary>Creates open MySQL connections for Dapper repositories.</summary>
public interface IDbConnectionFactory
{
    Task<IDbConnection> OpenConnectionAsync(CancellationToken ct = default);
}
