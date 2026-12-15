using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using BudgetManager.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace BudgetManager.Infrastructure.Tests.Fixtures;

internal sealed class InterceptedQueries : DbCommandInterceptor
{
    private readonly Queue<DataTable> _results = new();

    public List<CapturedQuery> Calls { get; } = [];
    public int? AffectedRows { get; set; }

    public ApplicationDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(new SimulatedConnection(), contextOwnsConnection: true)
            .AddInterceptors(this)
            .AddInterceptors(interceptors)
            .Options;
        return new ApplicationDbContext(options, [], NullLogger<ApplicationDbContext>.Instance);
    }

    public void AddScalar<T>(T value)
    {
        var rows = new DataTable();
        rows.Columns.Add("Value", typeof(T));
        rows.Rows.Add(value);
        AddRows(rows);
    }

    public void AddRows(DataTable rows) => _results.Enqueue(rows);

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result) =>
        ReadResult(command);

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(ReadResult(command));

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(command);
        var affectedRows = AffectedRows ?? throw new InvalidOperationException(
            $"No result was configured for the intercepted command:\n{command.CommandText}");
        return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(affectedRows));
    }

    private InterceptionResult<DbDataReader> ReadResult(DbCommand command)
    {
        Capture(command);

        if (!_results.TryDequeue(out var rows))
            throw new InvalidOperationException($"No result was configured for the intercepted query:\n{command.CommandText}");

        return InterceptionResult<DbDataReader>.SuppressWithResult(rows.CreateDataReader());
    }

    private void Capture(DbCommand command)
    {
        var parameters = command.Parameters.Cast<DbParameter>()
            .ToDictionary(parameter => parameter.ParameterName, parameter => parameter.Value);
        Calls.Add(new CapturedQuery(command.CommandText, parameters, command.Transaction is not null));
    }

    public sealed record CapturedQuery(string Sql, IReadOnlyDictionary<string, object?> Parameters, bool IsInTransaction);

    private sealed class SimulatedConnection : DbConnection
    {
        private ConnectionState _state = ConnectionState.Closed;

        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "TestDatabase";
        public override string DataSource => "TestConnection";
        public override string ServerVersion => string.Empty;
        public override ConnectionState State => _state;

        public override void Open() => _state = ConnectionState.Open;
        public override void Close() => _state = ConnectionState.Closed;
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            throw new InvalidOperationException("Transaction creation must be intercepted.");

        protected override DbCommand CreateDbCommand() => new SimulatedCommand { Connection = this };
    }

    private sealed class SimulatedCommand : DbCommand
    {
        private readonly SqlCommand _sqlCommand = new();

        [AllowNull]
        public override string CommandText
        {
            get => _sqlCommand.CommandText;
            set => _sqlCommand.CommandText = value;
        }

        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; }
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection => _sqlCommand.Parameters;
        protected override DbParameter CreateDbParameter() => _sqlCommand.CreateParameter();

        public override int ExecuteNonQuery() => throw new InvalidOperationException("Command execution must be intercepted.");
        public override object? ExecuteScalar() => throw new InvalidOperationException("Command execution must be intercepted.");
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
            throw new InvalidOperationException("Command execution must be intercepted.");

        public override void Cancel() { }
        public override void Prepare() { }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _sqlCommand.Dispose();
            base.Dispose(disposing);
        }
    }
}
