using System.Data;
using System.Data.Common;
using Pbar6.Core.Problems;
using Pbar6.Sql.Access.Batching;
using Pbar6.Sql.Dialects;

namespace Pbar6.Sql.Access;

public sealed class SqlDatabase(DbProviderFactory provider, string connectionString, SqlDialect dialect, IStatementBatcher batcher)
{
    private const string SuddenCancel = "The database driver cancelled a statement that nobody wanted to cancel.";

    public SqlDialect Dialect => dialect;

    public Task<T> Query<T>(Func<SqlSession, Task<T>> work, CancellationToken cancellation) =>
        Connect(connection => work(CreateSession(connection, null, cancellation)), cancellation);

    public Task<T> QuerySnapshot<T>(Func<SqlSession, Task<T>> work, CancellationToken cancellation) =>
        Connect(async connection =>
        {
            await using var transaction = await connection.BeginTransactionAsync(dialect.SnapshotIsolation, cancellation);
            return await work(CreateSession(connection, transaction, cancellation));
        }, cancellation);

    public Task<T> Change<T>(Func<SqlSession, Task<T>> work, CancellationToken cancellation) =>
        Connect(async connection =>
        {
            await using var transaction = await connection.BeginTransactionAsync(cancellation);
            var result = await work(CreateSession(connection, transaction, cancellation));
            await transaction.CommitAsync(cancellation);
            return result;
        }, cancellation);

    public Task Change(Func<SqlSession, Task> work, CancellationToken cancellation) =>
        Change(async session => { await work(session); return true; }, cancellation);

    private SqlSession CreateSession(DbConnection connection, DbTransaction? transaction, CancellationToken cancellation) =>
        new(connection, transaction, dialect, batcher, dialect.CanCancelStatements ? cancellation : CancellationToken.None);

    private async Task<T> Connect<T>(Func<DbConnection, Task<T>> work, CancellationToken cancellation)
    {
        try
        {
            await using var connection = provider.CreateConnection()!;
            connection.ConnectionString = connectionString;
            try
            {
                await connection.OpenAsync(cancellation);
                return await work(connection);
            }
            finally
            {
                if (cancellation.IsCancellationRequested && connection.State == ConnectionState.Open) dialect.KeepOutOfPool(connection);
            }
        }
        catch (DbException problem) when (dialect.IsCancel(problem))
        {
            throw cancellation.IsCancellationRequested ? new OperationCanceledException(problem.Message, problem, cancellation) : new TransientProblemException(SuddenCancel, problem);
        }
        catch (DbException problem) when (dialect.IsTransient(problem))
        {
            throw new TransientProblemException(problem.Message, problem);
        }
        catch (OperationCanceledException problem) when (!cancellation.IsCancellationRequested)
        {
            throw new TransientProblemException(SuddenCancel, problem);
        }
    }
}
