// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#if COVERAGE
extern alias coverage;
#endif

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
#if !COVERAGE
using System.Data.Common;
#endif
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;
#if COVERAGE
// The coverage run compiles the provider model's source into a desktop assembly and runs this file against it.
using DbBatch = coverage::System.Data.Common.DbBatch;
using DbBatchCommand = coverage::System.Data.Common.DbBatchCommand;
using DbBatchCommandCollection = coverage::System.Data.Common.DbBatchCommandCollection;
using DbColumn = System.Data.Common.DbColumn;
using DbCommand = coverage::System.Data.Common.DbCommand;
using DbConnection = coverage::System.Data.Common.DbConnection;
using DbDataReader = coverage::System.Data.Common.DbDataReader;
using DbDataSource = coverage::System.Data.Common.DbDataSource;
using DbEnumerator = System.Data.Common.DbEnumerator;
using DbException = coverage::System.Data.Common.DbException;
using DbParameter = System.Data.Common.DbParameter;
using DbParameterCollection = System.Data.Common.DbParameterCollection;
using DbProviderFactory = coverage::System.Data.Common.DbProviderFactory;
using DbTransaction = coverage::System.Data.Common.DbTransaction;
using IDbColumnSchemaGenerator = coverage::System.Data.Common.IDbColumnSchemaGenerator;
#endif

namespace NetWasm.System.Data.Common.Tests;

// The provider model's .NET 6 and later members, which ADO.NET providers such as Npgsql build on: data sources and
// the connection-owning commands and batches they create, batches, savepoints, the asynchronous schema methods and
// DbException's transient and SQLSTATE members. A small in-memory provider below records what the base classes call.
public sealed class ProviderModelTests
{
#if NETWASM
    // The NetWasm SDK sets UseSystemResourceKeys, so the library reports its resource keys.
    private const string CommandMessage = "Command_NotSupportedOnDataSourceCommand";

    private const string BatchMessage = "Batch_NotSupportedOnDataSourceBatch";
#else
    private const string CommandMessage =
        "Connection and transaction access is not supported on commands created from DbDataSource.";

    private const string BatchMessage =
        "Connection and transaction access is not supported on batches created from DbDataSource.";
#endif

    // CommandBehavior.CloseConnection, which a data source's commands and batches add to every reader they open.
    private const int CloseConnection = 32;

    [Test]
    public async Task FactoryDataSourceOpensConnectionsAndRunsCommands()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");

        await Assert.That(source.ConnectionString).IsEqualTo("Data Source=memory");
        await Assert.That(new MemoryFactory(ledger).CanCreateDataSourceEnumerator).IsFalse();

        await using (var created = source.CreateConnection())
        {
            await Assert.That(created.State).IsEqualTo(ConnectionState.Closed);
            await Assert.That(created.ConnectionString).IsEqualTo("Data Source=memory");
        }

        await using (var connection = source.OpenConnection())
        {
            await Assert.That(connection.State).IsEqualTo(ConnectionState.Open);
            await Assert.That(connection.ConnectionString).IsEqualTo("Data Source=memory");
        }

        await using (var connection = await source.OpenConnectionAsync())
        {
            await Assert.That(connection.State).IsEqualTo(ConnectionState.Open);
        }

        await Assert.That(ledger.ToString()).IsEqualTo("dispose,open,dispose,open,dispose");
    }

    [Test]
    public async Task DataSourceDisposesAConnectionThatFailsToOpen()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("fail-open");

        var error = Catch<InvalidOperationException>(() => source.OpenConnection());
        await Assert.That(error.Message).IsEqualTo("open failed");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open-failed,dispose");

        error = await CatchAsync<InvalidOperationException>(() => source.OpenConnectionAsync().AsTask());
        await Assert.That(error.Message).IsEqualTo("open failed");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open-failed,dispose");

        // A canceled open never reaches the provider's Open, and the connection is still disposed.
        await using var healthy = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");
        await CatchAsync<OperationCanceledException>(() => healthy.OpenConnectionAsync(Canceled()).AsTask());
        await Assert.That(ledger.TakeAll()).IsEqualTo("dispose");
    }

    [Test]
    public async Task DataSourceNeedsTheFactoryToCreateConnections()
    {
        // DbProviderFactory.CreateConnection returns null unless a provider overrides it.
        await using var source = new CommandOnlyFactory().CreateDataSource("Data Source=memory");

        var error = Catch<InvalidOperationException>(() => source.CreateConnection());
        await Assert.That(error.Message).IsEqualTo("DbProviderFactory returned a null connection");
    }

    [Test]
    public async Task DataSourceCommandsOpenAndCloseTheirConnectionAroundEachCall()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");
        await using var command = source.CreateCommand("SELECT 1");

        await Assert.That(command.CommandText).IsEqualTo("SELECT 1");
        await Assert.That(command.ExecuteScalar()).IsEqualTo("Data Source=memory|SELECT 1");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,scalar SELECT 1,close");
        await Assert.That(await command.ExecuteScalarAsync()).IsEqualTo("Data Source=memory|SELECT 1");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,scalar SELECT 1,close");
        await Assert.That(command.ExecuteNonQuery()).IsEqualTo(1);
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,non-query SELECT 1,close");
        await Assert.That(await command.ExecuteNonQueryAsync()).IsEqualTo(1);
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,non-query SELECT 1,close");

        // A command created without text takes it later.
        await using var later = source.CreateCommand();
        await Assert.That(later.CommandText).IsEqualTo(string.Empty);
        later.CommandText = "SELECT 2";
        await Assert.That(later.ExecuteScalar()).IsEqualTo("Data Source=memory|SELECT 2");
    }

    [Test]
    public async Task DataSourceCommandReadersCloseTheConnection()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");
        await using var command = source.CreateCommand("SELECT 1");

        using (var reader = command.ExecuteReader())
        {
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(reader.GetString(0)).IsEqualTo("SELECT 1");
            await Assert.That(ledger.TakeAll()).IsEqualTo("open,reader " + CloseConnection);
        }

        await Assert.That(ledger.TakeAll()).IsEqualTo("reader closed,close");

        await using (var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleRow))
        {
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(ledger.TakeAll()).IsEqualTo("open,reader " + (CloseConnection | 8));
        }

        await Assert.That(ledger.TakeAll()).IsEqualTo("reader closed,close");
    }

    [Test]
    public async Task DataSourceCommandFailuresCloseTheConnectionAndKeepTheError()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");
        await using var command = source.CreateCommand("fail");

        await Assert.That(Catch<InvalidOperationException>(() => command.ExecuteScalar()).Message).IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,close");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => command.ExecuteScalarAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,close");
        await Assert.That(Catch<InvalidOperationException>(() => command.ExecuteNonQuery()).Message).IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,close");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => command.ExecuteNonQueryAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,close");
        await Assert.That(Catch<InvalidOperationException>(() => command.ExecuteReader()).Message).IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,close");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => command.ExecuteReaderAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,close");
    }

    [Test]
    public async Task DataSourceCommandsIgnoreFailuresToClose()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("fail-close");
        await using var command = source.CreateCommand("SELECT 1");

        // The call completed, so a failure to close the connection afterwards is not reported.
        await Assert.That(command.ExecuteScalar()).IsEqualTo("fail-close|SELECT 1");
        await Assert.That(await command.ExecuteScalarAsync()).IsEqualTo("fail-close|SELECT 1");
        await Assert.That(command.ExecuteNonQuery()).IsEqualTo(1);
        await Assert.That(await command.ExecuteNonQueryAsync()).IsEqualTo(1);
        await Assert.That(ledger.TakeAll()).IsEqualTo(
            "open,scalar SELECT 1,close-failed,open,scalar SELECT 1,close-failed," +
            "open,non-query SELECT 1,close-failed,open,non-query SELECT 1,close-failed");

        // When the call fails too, its error is the one reported.
        command.CommandText = "fail";
        await Assert.That(Catch<InvalidOperationException>(() => command.ExecuteScalar()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => command.ExecuteScalarAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(Catch<InvalidOperationException>(() => command.ExecuteNonQuery()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => command.ExecuteNonQueryAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(Catch<InvalidOperationException>(() => command.ExecuteReader()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => command.ExecuteReaderAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo(
            "open,close-failed,open,close-failed,open,close-failed,open,close-failed,open,close-failed,open,close-failed");
    }

    [Test]
    public async Task DataSourceCommandsForwardToTheProviderCommand()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");
        await using var command = source.CreateCommand("SELECT 1");

        command.CommandTimeout = 7;
        command.CommandType = CommandType.StoredProcedure;
        command.DesignTimeVisible = true;
        command.UpdatedRowSource = UpdateRowSource.FirstReturnedRecord;
        await Assert.That(command.CommandTimeout).IsEqualTo(7);
        await Assert.That(command.CommandType).IsEqualTo(CommandType.StoredProcedure);
        await Assert.That(command.DesignTimeVisible).IsTrue();
        await Assert.That(command.UpdatedRowSource).IsEqualTo(UpdateRowSource.FirstReturnedRecord);
        // The provider's command reports what it was given, so the settings reached it.
        await Assert.That(command.ExecuteScalar()).IsEqualTo("Data Source=memory|SELECT 1");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,scalar SELECT 1 7 4,close");

        command.Cancel();
        await Assert.That(ledger.TakeAll()).IsEqualTo("cancel SELECT 1");
        await Assert.That(Catch<InvalidOperationException>(() => _ = command.Parameters).Message)
            .IsEqualTo("parameters of SELECT 1");
        await Assert.That(Catch<InvalidOperationException>(() => command.CreateParameter()).Message)
            .IsEqualTo("parameter for SELECT 1");
    }

    [Test]
    public async Task DataSourceCommandsHaveNoConnectionTransactionOrPreparation()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");
        await using var command = source.CreateCommand("SELECT 1");

        await Assert.That(Catch<NotSupportedException>(() => _ = command.Connection).Message).IsEqualTo(CommandMessage);
        await Assert.That(Catch<NotSupportedException>(() => command.Connection = null).Message).IsEqualTo(CommandMessage);
        await Assert.That(Catch<NotSupportedException>(() => _ = command.Transaction).Message).IsEqualTo(CommandMessage);
        await Assert.That(Catch<NotSupportedException>(() => command.Transaction = null).Message).IsEqualTo(CommandMessage);
        await Assert.That(Catch<NotSupportedException>(() => command.Prepare()).Message).IsEqualTo(CommandMessage);
        await Assert.That((await CatchAsync<NotSupportedException>(() => command.PrepareAsync())).Message)
            .IsEqualTo(CommandMessage);
        await Assert.That(ledger.ToString()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task DataSourceCommandsDisposeTheirConnection()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");

        source.CreateCommand("SELECT 1").Dispose();
        await Assert.That(ledger.TakeAll()).IsEqualTo("command disposed,dispose");

        await source.CreateCommand("SELECT 1").DisposeAsync();
        await Assert.That(ledger.TakeAll()).IsEqualTo("command disposed,dispose");
    }

    [Test]
    public async Task DataSourceBatchesOpenAndCloseTheirConnectionAroundEachCall()
    {
        var ledger = new Ledger();
        var factory = new MemoryFactory(ledger);
        await using var source = factory.CreateDataSource("Data Source=memory");
        await using var batch = source.CreateBatch();
        batch.BatchCommands.Add(factory.CreateBatchCommand("INSERT 1"));
        batch.BatchCommands.Add(factory.CreateBatchCommand("INSERT 2"));

        await Assert.That(batch.ExecuteNonQuery()).IsEqualTo(2);
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,batch non-query 2,close");
        await Assert.That(await batch.ExecuteNonQueryAsync()).IsEqualTo(2);
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,batch non-query 2,close");
        await Assert.That(batch.ExecuteScalar()).IsEqualTo("INSERT 1");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,batch scalar 2,close");
        await Assert.That(await batch.ExecuteScalarAsync()).IsEqualTo("INSERT 1");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,batch scalar 2,close");

        using (var reader = batch.ExecuteReader())
        {
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(reader.GetString(1)).IsEqualTo("INSERT 2");
        }

        await Assert.That(ledger.TakeAll()).IsEqualTo("open,batch reader " + CloseConnection + ",reader closed,close");

        await using (var reader = await batch.ExecuteReaderAsync())
        {
            await Assert.That(reader.FieldCount).IsEqualTo(2);
        }

        await Assert.That(ledger.TakeAll()).IsEqualTo("open,batch reader-async " + CloseConnection + ",reader closed,close");

        await using (var reader = await batch.ExecuteReaderAsync(CommandBehavior.SingleRow))
        {
            await Assert.That(reader.FieldCount).IsEqualTo(2);
        }

        await Assert.That(ledger.TakeAll()).IsEqualTo(
            "open,batch reader-async " + (CloseConnection | 8) + ",reader closed,close");
    }

    [Test]
    public async Task DataSourceBatchFailuresCloseTheConnectionAndKeepTheError()
    {
        var ledger = new Ledger();
        var factory = new MemoryFactory(ledger);
        await using var source = factory.CreateDataSource("Data Source=memory");
        await using var batch = source.CreateBatch();
        batch.BatchCommands.Add(factory.CreateBatchCommand("fail"));

        await Assert.That(Catch<InvalidOperationException>(() => batch.ExecuteScalar()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => batch.ExecuteScalarAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(Catch<InvalidOperationException>(() => batch.ExecuteNonQuery()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => batch.ExecuteNonQueryAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(Catch<InvalidOperationException>(() => batch.ExecuteReader()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => batch.ExecuteReaderAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,close,open,close,open,close,open,close,open,close,open,close");
    }

    [Test]
    public async Task DataSourceBatchesIgnoreFailuresToClose()
    {
        var ledger = new Ledger();
        var factory = new MemoryFactory(ledger);
        await using var source = factory.CreateDataSource("fail-close");
        await using var batch = source.CreateBatch();
        var command = factory.CreateBatchCommand("INSERT 1");
        batch.BatchCommands.Add(command);

        await Assert.That(batch.ExecuteScalar()).IsEqualTo("INSERT 1");
        await Assert.That(await batch.ExecuteScalarAsync()).IsEqualTo("INSERT 1");
        await Assert.That(batch.ExecuteNonQuery()).IsEqualTo(1);
        await Assert.That(await batch.ExecuteNonQueryAsync()).IsEqualTo(1);
        await Assert.That(ledger.TakeAll()).IsEqualTo(
            "open,batch scalar 1,close-failed,open,batch scalar 1,close-failed," +
            "open,batch non-query 1,close-failed,open,batch non-query 1,close-failed");

        command.CommandText = "fail";
        await Assert.That(Catch<InvalidOperationException>(() => batch.ExecuteScalar()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => batch.ExecuteScalarAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(Catch<InvalidOperationException>(() => batch.ExecuteNonQuery()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => batch.ExecuteNonQueryAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(Catch<InvalidOperationException>(() => batch.ExecuteReader()).Message).IsEqualTo("fail");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => batch.ExecuteReaderAsync())).Message)
            .IsEqualTo("fail");
        await Assert.That(ledger.TakeAll()).IsEqualTo(
            "open,close-failed,open,close-failed,open,close-failed,open,close-failed,open,close-failed,open,close-failed");
    }

    [Test]
    public async Task DataSourceBatchesForwardToTheProviderBatch()
    {
        var ledger = new Ledger();
        var factory = new MemoryFactory(ledger);
        await using var source = factory.CreateDataSource("Data Source=memory");
        await using var batch = source.CreateBatch();

        batch.Timeout = 9;
        await Assert.That(batch.Timeout).IsEqualTo(9);
        batch.BatchCommands.Add(factory.CreateBatchCommand("INSERT 1"));
        await Assert.That(batch.BatchCommands.Count).IsEqualTo(1);
        // The provider's batch reports its timeout and commands, so both reached it.
        await Assert.That(batch.ExecuteNonQuery()).IsEqualTo(1);
        await Assert.That(ledger.TakeAll()).IsEqualTo("open,batch non-query 1 timeout 9,close");

        batch.Cancel();
        await Assert.That(ledger.TakeAll()).IsEqualTo("batch cancel");

        // As upstream: a data source's batch does not create batch commands; the factory or provider does.
        Catch<NotImplementedException>(() => batch.CreateBatchCommand());
    }

    [Test]
    public async Task DataSourceBatchesHaveNoConnectionTransactionOrPreparation()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");
        await using var batch = source.CreateBatch();

        await Assert.That(Catch<NotSupportedException>(() => _ = batch.Connection).Message).IsEqualTo(BatchMessage);
        await Assert.That(Catch<NotSupportedException>(() => batch.Connection = null).Message).IsEqualTo(BatchMessage);
        await Assert.That(Catch<NotSupportedException>(() => _ = batch.Transaction).Message).IsEqualTo(BatchMessage);
        await Assert.That(Catch<NotSupportedException>(() => batch.Transaction = null).Message).IsEqualTo(BatchMessage);
        await Assert.That(Catch<NotSupportedException>(() => batch.Prepare()).Message).IsEqualTo(BatchMessage);
        await Assert.That((await CatchAsync<NotSupportedException>(() => batch.PrepareAsync())).Message)
            .IsEqualTo(BatchMessage);
        await Assert.That(ledger.ToString()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task DataSourceBatchesDisposeTheirConnection()
    {
        var ledger = new Ledger();
        await using var source = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");

        source.CreateBatch().Dispose();
        await Assert.That(ledger.TakeAll()).IsEqualTo("batch disposed,dispose");

        await source.CreateBatch().DisposeAsync();
        await Assert.That(ledger.TakeAll()).IsEqualTo("batch disposed,dispose");
    }

    [Test]
    public async Task DataSourceCallsHonorCancellation()
    {
        var ledger = new Ledger();
        var factory = new MemoryFactory(ledger);
        await using var source = factory.CreateDataSource("Data Source=memory");
        await using var command = source.CreateCommand("SELECT 1");
        await using var batch = source.CreateBatch();
        batch.BatchCommands.Add(factory.CreateBatchCommand("INSERT 1"));

        // A canceled call stops at opening the connection, before the provider runs anything.
        await CatchAsync<OperationCanceledException>(() => command.ExecuteScalarAsync(Canceled()));
        await CatchAsync<OperationCanceledException>(() => command.ExecuteNonQueryAsync(Canceled()));
        await CatchAsync<OperationCanceledException>(() => command.ExecuteReaderAsync(Canceled()));
        await CatchAsync<OperationCanceledException>(() => batch.ExecuteScalarAsync(Canceled()));
        await CatchAsync<OperationCanceledException>(() => batch.ExecuteNonQueryAsync(Canceled()));
        await CatchAsync<OperationCanceledException>(() => batch.ExecuteReaderAsync(Canceled()));
        await Assert.That(ledger.ToString()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task DataSourceDisposalRunsTheProviderHooks()
    {
        var ledger = new Ledger();

        new TrackingDataSource(ledger).Dispose();
        await Assert.That(ledger.TakeAll()).IsEqualTo("dispose True");

        await new TrackingDataSource(ledger).DisposeAsync();
        await Assert.That(ledger.TakeAll()).IsEqualTo("dispose-async-core,dispose False");

        // A data source built on the base class runs its own commands.
        await using var source = new TrackingDataSource(ledger);
        await using var command = source.CreateCommand("SELECT 1");
        await Assert.That(command.ExecuteScalar()).IsEqualTo("tracked|SELECT 1");

        // The factory's default data source has nothing of its own to release.
        var plain = new MemoryFactory(ledger).CreateDataSource("Data Source=memory");
        plain.Dispose();
        await plain.DisposeAsync();
    }

    [Test]
    public async Task BatchesAreOptionalForProviders()
    {
        var ledger = new Ledger();
        await using var connection = new MemoryConnection(ledger, supportsBatches: false);
        await Assert.That(connection.CanCreateBatch).IsFalse();
        Catch<NotSupportedException>(() => connection.CreateBatch());

        var factory = new CommandOnlyFactory();
        await Assert.That(factory.CanCreateBatch).IsFalse();
        Catch<NotSupportedException>(() => factory.CreateBatch());
        Catch<NotSupportedException>(() => factory.CreateBatchCommand());

        // Without batches, a data source has none to give either.
        await using var source = new MemoryFactory(ledger, supportsBatches: false).CreateDataSource("Data Source=memory");
        Catch<NotSupportedException>(() => source.CreateBatch());
    }

    [Test]
    public async Task ProviderBatchesRunThroughTheBaseClass()
    {
        var ledger = new Ledger();
        await using var connection = new MemoryConnection(ledger, supportsBatches: true);
        await Assert.That(connection.CanCreateBatch).IsTrue();
        connection.Open();
        ledger.TakeAll();

        await using var batch = connection.CreateBatch();
        await Assert.That(batch.Connection).IsSameReferenceAs(connection);
        var transaction = connection.BeginTransaction();
        batch.Transaction = transaction;
        await Assert.That(batch.Transaction).IsSameReferenceAs(transaction);
        batch.Connection = null;
        await Assert.That(batch.Connection).IsNull();
        batch.Connection = connection;

        var first = batch.CreateBatchCommand();
        first.CommandText = "INSERT 1";
        var second = batch.CreateBatchCommand();
        second.CommandText = "INSERT 2";
        batch.BatchCommands.Add(first);
        batch.BatchCommands.Add(second);
        await Assert.That(batch.BatchCommands[1]).IsSameReferenceAs(second);
        batch.BatchCommands[1] = first;
        await Assert.That(batch.BatchCommands[1]).IsSameReferenceAs(first);
        batch.BatchCommands[1] = second;

        var texts = new List<string>();
        foreach (var command in (IEnumerable)batch.BatchCommands)
        {
            texts.Add(((DbBatchCommand)command).CommandText);
        }

        await Assert.That(string.Join(",", texts)).IsEqualTo("INSERT 1,INSERT 2");

        using (var reader = batch.ExecuteReader())
        {
            await Assert.That(reader.FieldCount).IsEqualTo(2);
        }

        await using (var reader = await batch.ExecuteReaderAsync())
        {
            await Assert.That(reader.FieldCount).IsEqualTo(2);
        }

        await using (var reader = await batch.ExecuteReaderAsync(CommandBehavior.SingleRow))
        {
            await Assert.That(reader.FieldCount).IsEqualTo(2);
        }

        // Without CloseConnection the readers leave the connection open.
        await Assert.That(ledger.TakeAll()).IsEqualTo(
            "batch reader 0,reader closed,batch reader-async 0,reader closed,batch reader-async 8,reader closed");
        await Assert.That(connection.State).IsEqualTo(ConnectionState.Open);

        // Batch commands take no parameters unless the provider says so.
        await Assert.That(first.CanCreateParameter).IsFalse();
        Catch<NotSupportedException>(() => first.CreateParameter());
        await Assert.That(Catch<InvalidOperationException>(() => _ = first.Parameters).Message)
            .IsEqualTo("parameters of INSERT 1");
        await Assert.That(first.RecordsAffected).IsEqualTo(-1);
        await Assert.That(first.CommandType).IsEqualTo(CommandType.Text);

        batch.Dispose();
        await batch.DisposeAsync();
        await Assert.That(ledger.TakeAll()).IsEqualTo("batch disposed,batch disposed");
    }

    [Test]
    public async Task SavepointsDefaultToUnsupported()
    {
        var transaction = new MemoryTransaction(new Ledger(), savepoints: false);

        await Assert.That(transaction.SupportsSavepoints).IsFalse();
        Catch<NotSupportedException>(() => transaction.Save("a"));
        Catch<NotSupportedException>(() => transaction.Rollback("a"));
        // Releasing a savepoint is a no-op by default, for providers whose databases release them implicitly.
        transaction.Release("a");
        await CatchAsync<NotSupportedException>(() => transaction.SaveAsync("a"));
        await CatchAsync<NotSupportedException>(() => transaction.RollbackAsync("a"));
        await transaction.ReleaseAsync("a");
        await transaction.CommitAsync();
        await Assert.That(transaction.Committed).IsTrue();
    }

    [Test]
    public async Task SavepointAsyncMethodsRunTheProviderSavepoints()
    {
        var ledger = new Ledger();
        var transaction = new MemoryTransaction(ledger, savepoints: true);

        await Assert.That(transaction.SupportsSavepoints).IsTrue();
        await transaction.SaveAsync("a");
        await transaction.RollbackAsync("a");
        await transaction.ReleaseAsync("a");
        await Assert.That(ledger.TakeAll()).IsEqualTo("save a,rollback a,release a");

        // A provider's error comes back through the task.
        var save = transaction.SaveAsync("bad");
        await Assert.That(save.IsFaulted).IsTrue();
        await Assert.That((await CatchAsync<InvalidOperationException>(() => save)).Message).IsEqualTo("save bad");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => transaction.RollbackAsync("bad"))).Message)
            .IsEqualTo("rollback bad");
        await Assert.That((await CatchAsync<InvalidOperationException>(() => transaction.ReleaseAsync("bad"))).Message)
            .IsEqualTo("release bad");

        // A canceled token stops each call before it reaches the provider.
        var canceled = transaction.SaveAsync("a", Canceled());
        await Assert.That(canceled.IsCanceled).IsTrue();
        await CatchAsync<OperationCanceledException>(() => canceled);
        await CatchAsync<OperationCanceledException>(() => transaction.RollbackAsync("a", Canceled()));
        await CatchAsync<OperationCanceledException>(() => transaction.ReleaseAsync("a", Canceled()));
        await Assert.That(ledger.ToString()).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task GetSchemaAsyncRunsGetSchema()
    {
        var ledger = new Ledger();
        await using var schemaless = new MemoryConnection(ledger, supportsBatches: false);
        await CatchAsync<NotSupportedException>(() => schemaless.GetSchemaAsync());
        await CatchAsync<NotSupportedException>(() => schemaless.GetSchemaAsync("Tables"));
        await CatchAsync<NotSupportedException>(() => schemaless.GetSchemaAsync("Tables", new string?[] { "a" }));

        await using var connection = new SchemaConnection(ledger);
        await Assert.That((await connection.GetSchemaAsync()).TableName).IsEqualTo("MetaDataCollections");
        await Assert.That((await connection.GetSchemaAsync("Tables")).TableName).IsEqualTo("Tables");
        await Assert.That((await connection.GetSchemaAsync("Tables", new string?[] { "a", null })).TableName)
            .IsEqualTo("Tables 2");

        await Assert.That(connection.GetSchemaAsync(Canceled()).IsCanceled).IsTrue();
        await Assert.That(connection.GetSchemaAsync("Tables", Canceled()).IsCanceled).IsTrue();
        await Assert.That(connection.GetSchemaAsync("Tables", new string?[] { "a" }, Canceled()).IsCanceled).IsTrue();
        await CatchAsync<OperationCanceledException>(() => connection.GetSchemaAsync(Canceled()));
    }

    [Test]
    public async Task ReaderSchemaAsyncRunsTheSchemaMethods()
    {
        var ledger = new Ledger();
        await using var plain = new MemoryReader(ledger, new[] { "a" }, CommandBehavior.Default, null);
        // Without the provider's schema, both fail as their synchronous counterparts do.
        await CatchAsync<NotSupportedException>(() => plain.GetSchemaTableAsync());
        await CatchAsync<NotSupportedException>(() => plain.GetColumnSchemaAsync());

        await using var described = new SchemaReader(ledger);
        await Assert.That((await described.GetSchemaTableAsync())!.TableName).IsEqualTo("SchemaTable");
        var columns = await described.GetColumnSchemaAsync();
        await Assert.That(columns.Count).IsEqualTo(1);
        await Assert.That(columns[0].ColumnName).IsEqualTo("Id");

        await Assert.That(described.GetSchemaTableAsync(Canceled()).IsCanceled).IsTrue();
        await Assert.That(described.GetColumnSchemaAsync(Canceled()).IsCanceled).IsTrue();
    }

    [Test]
    public async Task DbExceptionReportsTransienceStateAndBatchCommand()
    {
        var plain = new MemoryException("plain", transient: false, sqlState: null, batchCommand: null);
        await Assert.That(plain.IsTransient).IsFalse();
        await Assert.That(plain.SqlState).IsNull();
        await Assert.That(plain.BatchCommand).IsNull();

        var command = new MemoryBatchCommand { CommandText = "INSERT 1" };
        var detailed = new MemoryException("retry", transient: true, sqlState: "40001", batchCommand: command);
        await Assert.That(detailed.IsTransient).IsTrue();
        await Assert.That(detailed.SqlState).IsEqualTo("40001");
        await Assert.That(detailed.BatchCommand).IsSameReferenceAs(command);

        // The base class's own defaults, which the provider above replaces.
        var defaults = new DefaultException("defaults");
        await Assert.That(defaults.IsTransient).IsFalse();
        await Assert.That(defaults.SqlState).IsNull();
        await Assert.That(defaults.BatchCommand).IsNull();
    }

    private static T Catch<T>(Action action)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T e)
        {
            return e;
        }

        throw new InvalidOperationException("The call did not throw.");
    }

    private static async Task<T> CatchAsync<T>(Func<Task> action)
        where T : Exception
    {
        try
        {
            await action();
        }
        catch (T e)
        {
            return e;
        }

        throw new InvalidOperationException("The call did not throw.");
    }

    private static CancellationToken Canceled() => new(canceled: true);

    // What the provider below was asked to do, in order.
    private sealed class Ledger
    {
        private readonly List<string> _events = new();

        public void Add(string entry) => _events.Add(entry);

        public string TakeAll()
        {
            var all = ToString();
            _events.Clear();
            return all;
        }

        public override string ToString() => string.Join(",", _events);
    }

    private sealed class MemoryException(string message, bool transient, string? sqlState, DbBatchCommand? batchCommand)
        : DbException(message)
    {
        public override bool IsTransient => transient;

        public override string? SqlState => sqlState;

        protected override DbBatchCommand? DbBatchCommand => batchCommand;
    }

    private sealed class DefaultException(string message) : DbException(message);

    // Creates connections and batch commands; it leaves the base class's CanCreateBatch, CreateBatch and
    // CreateDataSource alone.
    private sealed class MemoryFactory(Ledger ledger, bool supportsBatches = true) : DbProviderFactory
    {
        public override DbConnection CreateConnection() => new MemoryConnection(ledger, supportsBatches);

        public override DbCommand CreateCommand() => new MemoryCommand(ledger);

        public DbBatchCommand CreateBatchCommand(string text) => new MemoryBatchCommand { CommandText = text };
    }

    // Creates commands only, so its data sources have no connections.
    private sealed class CommandOnlyFactory : DbProviderFactory
    {
        public override DbCommand CreateCommand() => new MemoryCommand(new Ledger());
    }

    private sealed class TrackingDataSource(Ledger ledger) : DbDataSource
    {
        public override string ConnectionString => "tracked";

        protected override DbConnection CreateDbConnection() =>
            new MemoryConnection(ledger, supportsBatches: false) { ConnectionString = ConnectionString };

        protected override void Dispose(bool disposing)
        {
            ledger.Add("dispose " + disposing);
            base.Dispose(disposing);
        }

        protected override async ValueTask DisposeAsyncCore()
        {
            ledger.Add("dispose-async-core");
            await base.DisposeAsyncCore();
        }
    }

    private sealed class MemoryTransaction(Ledger ledger, bool savepoints) : DbTransaction
    {
        public bool Committed { get; private set; }

        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;

        // Without savepoints, the base class answers.
        public override bool SupportsSavepoints => savepoints || base.SupportsSavepoints;

        protected override DbConnection? DbConnection => null;

        public override void Commit() => Committed = true;

        public override void Rollback()
        {
        }

        public override void Save(string savepointName)
        {
            if (!savepoints)
            {
                base.Save(savepointName);
            }

            Record("save", savepointName);
        }

        public override void Rollback(string savepointName)
        {
            if (!savepoints)
            {
                base.Rollback(savepointName);
            }

            Record("rollback", savepointName);
        }

        public override void Release(string savepointName)
        {
            if (!savepoints)
            {
                base.Release(savepointName);
                return;
            }

            Record("release", savepointName);
        }

        private void Record(string action, string savepointName)
        {
            if (savepointName == "bad")
            {
                throw new InvalidOperationException(action + " " + savepointName);
            }

            ledger.Add(action + " " + savepointName);
        }
    }

    // A connection whose connection string can ask it to fail: "fail-open" fails Open, "fail-close" fails Close.
    private class MemoryConnection(Ledger ledger, bool supportsBatches) : DbConnection
    {
        private ConnectionState _state = ConnectionState.Closed;

        [AllowNull]
        public override string ConnectionString { get; set; } = string.Empty;

        public override string Database => "memory";

        public override string DataSource => "memory";

        public override string ServerVersion => "1.0";

        public override ConnectionState State => _state;

        // Without batches, the base class answers.
        public override bool CanCreateBatch => supportsBatches || base.CanCreateBatch;

        public override void ChangeDatabase(string databaseName)
        {
        }

        public override void Close()
        {
            if (ConnectionString.Contains("fail-close"))
            {
                ledger.Add("close-failed");
                throw new InvalidOperationException("close failed");
            }

            ledger.Add("close");
            _state = ConnectionState.Closed;
        }

        public override void Open()
        {
            if (ConnectionString.Contains("fail-open"))
            {
                ledger.Add("open-failed");
                throw new InvalidOperationException("open failed");
            }

            ledger.Add("open");
            _state = ConnectionState.Open;
        }

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            new MemoryTransaction(ledger, savepoints: false);

        protected override DbCommand CreateDbCommand() => new MemoryCommand(ledger) { Connection = this };

        protected override DbBatch CreateDbBatch() =>
            supportsBatches ? new MemoryBatch(ledger) { Connection = this } : base.CreateDbBatch();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ledger.Add("dispose");
                _state = ConnectionState.Closed;
            }

            base.Dispose(disposing);
        }
    }

    // A connection with the synchronous schema methods, which the asynchronous ones call.
    private sealed class SchemaConnection(Ledger ledger) : MemoryConnection(ledger, supportsBatches: false)
    {
        public override DataTable GetSchema() => new("MetaDataCollections");

        public override DataTable GetSchema(string collectionName) => new(collectionName);

        public override DataTable GetSchema(string collectionName, string?[] restrictionValues) =>
            new(collectionName + " " + restrictionValues.Length);
    }

    // A command that needs an open connection; the text "fail" makes it throw.
    private sealed class MemoryCommand(Ledger ledger) : DbCommand
    {
        private string _commandText = string.Empty;

        [AllowNull]
        public override string CommandText
        {
            get => _commandText;
            set => _commandText = value ?? string.Empty;
        }

        public override int CommandTimeout { get; set; }

        public override CommandType CommandType { get; set; } = CommandType.Text;

        public override bool DesignTimeVisible { get; set; }

        public override UpdateRowSource UpdatedRowSource { get; set; }

        protected override DbConnection? DbConnection { get; set; }

        protected override DbParameterCollection DbParameterCollection =>
            throw new InvalidOperationException("parameters of " + CommandText);

        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel() => ledger.Add("cancel " + CommandText);

        public override int ExecuteNonQuery()
        {
            Execute("non-query");
            return 1;
        }

        public override object? ExecuteScalar() => Execute("scalar").ConnectionString + "|" + CommandText;

        public override void Prepare()
        {
        }

        protected override DbParameter CreateDbParameter() =>
            throw new InvalidOperationException("parameter for " + CommandText);

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            var connection = Execute(null);
            ledger.Add("reader " + (int)behavior);
            return new MemoryReader(ledger, new[] { CommandText }, behavior, connection);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ledger.Add("command disposed");
            }

            base.Dispose(disposing);
        }

        private DbConnection Execute(string? kind)
        {
            if (DbConnection is not { State: ConnectionState.Open } connection)
            {
                throw new InvalidOperationException("The connection is not open.");
            }

            if (CommandText == "fail")
            {
                throw new InvalidOperationException("fail");
            }

            if (kind is not null)
            {
                var settings = CommandTimeout == 0 ? string.Empty : " " + CommandTimeout + " " + (int)CommandType;
                ledger.Add(kind + " " + CommandText + settings);
            }

            return connection;
        }
    }

    private sealed class MemoryBatchCommand : DbBatchCommand
    {
        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;

        public override CommandType CommandType { get; set; } = CommandType.Text;

        public override int RecordsAffected => -1;

        protected override DbParameterCollection DbParameterCollection =>
            throw new InvalidOperationException("parameters of " + CommandText);
    }

    private sealed class MemoryBatchCommandCollection : DbBatchCommandCollection
    {
        private readonly List<DbBatchCommand> _commands = new();

        public override int Count => _commands.Count;

        public override bool IsReadOnly => false;

        public override IEnumerator<DbBatchCommand> GetEnumerator() => _commands.GetEnumerator();

        public override void Add(DbBatchCommand item) => _commands.Add(item);

        public override void Clear() => _commands.Clear();

        public override bool Contains(DbBatchCommand item) => _commands.Contains(item);

        public override void CopyTo(DbBatchCommand[] array, int arrayIndex) => _commands.CopyTo(array, arrayIndex);

        public override bool Remove(DbBatchCommand item) => _commands.Remove(item);

        public override int IndexOf(DbBatchCommand item) => _commands.IndexOf(item);

        public override void Insert(int index, DbBatchCommand item) => _commands.Insert(index, item);

        public override void RemoveAt(int index) => _commands.RemoveAt(index);

        protected override DbBatchCommand GetBatchCommand(int index) => _commands[index];

        protected override void SetBatchCommand(int index, DbBatchCommand batchCommand) => _commands[index] = batchCommand;
    }

    // A batch that needs an open connection; a command with the text "fail" makes it throw.
    private sealed class MemoryBatch(Ledger ledger) : DbBatch
    {
        private readonly MemoryBatchCommandCollection _commands = new();

        public override int Timeout { get; set; }

        protected override DbBatchCommandCollection DbBatchCommands => _commands;

        protected override DbConnection? DbConnection { get; set; }

        protected override DbTransaction? DbTransaction { get; set; }

        public override int ExecuteNonQuery()
        {
            Execute("batch non-query");
            return _commands.Count;
        }

        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ExecuteNonQuery());

        public override object? ExecuteScalar()
        {
            Execute("batch scalar");
            return _commands[0].CommandText;
        }

        public override Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ExecuteScalar());

        public override void Prepare()
        {
        }

        public override Task PrepareAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public override void Cancel() => ledger.Add("batch cancel");

        public override void Dispose()
        {
            ledger.Add("batch disposed");
            base.Dispose();
        }

        protected override DbBatchCommand CreateDbBatchCommand() => new MemoryBatchCommand();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
            Read("batch reader", behavior);

        protected override Task<DbDataReader> ExecuteDbDataReaderAsync(
            CommandBehavior behavior,
            CancellationToken cancellationToken) =>
            Task.FromResult(Read("batch reader-async", behavior));

        private DbDataReader Read(string kind, CommandBehavior behavior)
        {
            var connection = Execute(null);
            ledger.Add(kind + " " + (int)behavior);
            var texts = new string[_commands.Count];
            for (var i = 0; i < texts.Length; i++)
            {
                texts[i] = _commands[i].CommandText;
            }

            return new MemoryReader(ledger, texts, behavior, connection);
        }

        private DbConnection Execute(string? kind)
        {
            if (DbConnection is not { State: ConnectionState.Open } connection)
            {
                throw new InvalidOperationException("The connection is not open.");
            }

            foreach (var command in _commands)
            {
                if (command.CommandText == "fail")
                {
                    throw new InvalidOperationException("fail");
                }
            }

            if (kind is not null)
            {
                ledger.Add(kind + " " + _commands.Count + (Timeout == 0 ? string.Empty : " timeout " + Timeout));
            }

            return connection;
        }
    }

    // One row of strings. Closing it closes the connection when it was opened with CommandBehavior.CloseConnection.
    private class MemoryReader(Ledger ledger, string[] row, CommandBehavior behavior, DbConnection? connection)
        : DbDataReader
    {
        private int _position = -1;
        private bool _closed;

        public override int Depth => 0;

        public override int FieldCount => row.Length;

        public override bool HasRows => row.Length > 0;

        public override bool IsClosed => _closed;

        public override int RecordsAffected => -1;

        public override object this[int ordinal] => GetValue(ordinal);

        public override object this[string name] => GetValue(GetOrdinal(name));

        public override void Close()
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            ledger.Add("reader closed");
            if ((behavior & CommandBehavior.CloseConnection) != 0)
            {
                connection!.Close();
            }
        }

        public override bool Read() => ++_position == 0;

        public override bool NextResult() => false;

        public override string GetString(int ordinal) => row[ordinal];

        public override object GetValue(int ordinal) => row[ordinal];

        public override int GetValues(object[] values)
        {
            Array.Copy(row, values, row.Length);
            return row.Length;
        }

        public override string GetName(int ordinal) => "c" + ordinal;

        public override int GetOrdinal(string name) => int.Parse(name.Substring(1));

        public override string GetDataTypeName(int ordinal) => "text";

        [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties)]
        public override Type GetFieldType(int ordinal) => typeof(string);

        public override bool IsDBNull(int ordinal) => false;

        public override IEnumerator GetEnumerator() => new DbEnumerator(this);

        public override bool GetBoolean(int ordinal) => throw new NotSupportedException();

        public override byte GetByte(int ordinal) => throw new NotSupportedException();

        public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) =>
            throw new NotSupportedException();

        public override char GetChar(int ordinal) => throw new NotSupportedException();

        public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) =>
            throw new NotSupportedException();

        public override DateTime GetDateTime(int ordinal) => throw new NotSupportedException();

        public override decimal GetDecimal(int ordinal) => throw new NotSupportedException();

        public override double GetDouble(int ordinal) => throw new NotSupportedException();

        public override float GetFloat(int ordinal) => throw new NotSupportedException();

        public override Guid GetGuid(int ordinal) => throw new NotSupportedException();

        public override short GetInt16(int ordinal) => throw new NotSupportedException();

        public override int GetInt32(int ordinal) => throw new NotSupportedException();

        public override long GetInt64(int ordinal) => throw new NotSupportedException();
    }

    // A reader that describes its columns, through the schema table and IDbColumnSchemaGenerator.
    private sealed class SchemaReader(Ledger ledger)
        : MemoryReader(ledger, new[] { "1" }, CommandBehavior.Default, null), IDbColumnSchemaGenerator
    {
        public override DataTable GetSchemaTable() => new("SchemaTable");

        public ReadOnlyCollection<DbColumn> GetColumnSchema() =>
            new(new List<DbColumn> { new MemoryColumn("Id") });
    }

    private sealed class MemoryColumn : DbColumn
    {
        public MemoryColumn(string name) => ColumnName = name;
    }
}
