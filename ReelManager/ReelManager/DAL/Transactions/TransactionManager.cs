using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Database;

namespace ReelManager.DAL.Transactions;

/// <summary>
/// Manages explicit Microsoft SQL Server transactions with deterministic disposal and rollback on failure.
/// </summary>
public sealed class TransactionManager : ITransactionManager
{
    private readonly IDbConnectionFactory _connectionFactory;

    public TransactionManager(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IDbTransactionScope> BeginAsync(IsolationLevel isolationLevel = IsolationLevel.ReadCommitted, CancellationToken ct = default)
    {
        var conn = await _connectionFactory.OpenConnectionAsync(ct);
        try
        {
            var tx = (SqlTransaction)await conn.BeginTransactionAsync(isolationLevel, ct);
            return new DbTransactionScope(conn, tx);
        }
        catch
        {
            await conn.DisposeAsync();
            throw;
        }
    }

    private sealed class DbTransactionScope : IDbTransactionScope
    {
        private bool _completed;
        private bool _disposed;

        public SqlConnection Connection { get; }
        public SqlTransaction Transaction { get; }

        public DbTransactionScope(SqlConnection connection, SqlTransaction transaction)
        {
            Connection = connection;
            Transaction = transaction;
        }

        public async Task CommitAsync(CancellationToken ct = default)
        {
            if (_completed) return;
            await Transaction.CommitAsync(ct);
            _completed = true;
        }

        public async Task RollbackAsync(CancellationToken ct = default)
        {
            if (_completed) return;
            await Transaction.RollbackAsync(ct);
            _completed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                if (!_completed)
                {
                    await Transaction.RollbackAsync();
                }
            }
            catch
            {
                // Suppress rollback error on already-closed connections
            }
            finally
            {
                await Transaction.DisposeAsync();
                await Connection.DisposeAsync();
            }
        }
    }
}
