using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace W.EntityFrameworkCore.Dameng.Migrations.Internal;

internal sealed class DamengMigrationDatabaseLock(
    IRelationalCommand releaseLockCommand,
    RelationalCommandParameterObject relationalCommandParameters,
    IHistoryRepository historyRepository)
    : IMigrationsDatabaseLock
{
    // Two contexts can share one caller-owned ADO.NET connection and thus one server session.
    private static readonly ConditionalWeakTable<DbConnection, DamengMigrationDatabaseLock> Owners = new();
    private DbConnection? _owner;
    private bool _released;

    public IHistoryRepository HistoryRepository
        => historyRepository;

    internal static DamengMigrationDatabaseLock? FindOwner(DbConnection connection)
        => Owners.TryGetValue(connection, out var handle) ? handle : null;

    internal void TrackOwner()
    {
        _owner = relationalCommandParameters.Connection.DbConnection;
        if (_owner.State != ConnectionState.Open)
        {
            ForgetOwner();
            return;
        }

        Owners.Add(_owner, this);
        _owner.StateChange += OwnerStateChanged;
    }

    public void Dispose()
    {
        if (_released) return;
        // Failed acquisitions also use this command for best-effort cleanup.
        if (_owner is null || ReferenceEquals(_owner, relationalCommandParameters.Connection.DbConnection))
            releaseLockCommand.ExecuteScalar(relationalCommandParameters);
        else
            ReleaseBeforeClose();
        ForgetOwner();
    }

    public async ValueTask DisposeAsync()
    {
        if (_released) return;
        if (_owner is null || ReferenceEquals(_owner, relationalCommandParameters.Connection.DbConnection))
            await releaseLockCommand.ExecuteScalarAsync(relationalCommandParameters, CancellationToken.None).ConfigureAwait(false);
        else
            await ReleaseBeforeCloseAsync().ConfigureAwait(false);
        ForgetOwner();
    }

    // The EF connection is already closing. Executing a relational command here would open it
    // again and re-enter Close. Release on the physical session that acquired the lock instead.
    internal void ReleaseBeforeClose()
    {
        using var command = CreateOwnerReleaseCommand();
        CheckReleased(command.ExecuteScalar());
        ForgetOwner();
    }

    internal async Task ReleaseBeforeCloseAsync()
    {
        await using var command = CreateOwnerReleaseCommand();
        CheckReleased(await command.ExecuteScalarAsync(CancellationToken.None).ConfigureAwait(false));
        ForgetOwner();
    }

    private DbCommand CreateOwnerReleaseCommand()
    {
        var command = _owner!.CreateCommand();
        command.CommandText = releaseLockCommand.CommandText;
        if (relationalCommandParameters.Connection.CommandTimeout is int timeout)
            command.CommandTimeout = timeout;
        return command;
    }

    private static void CheckReleased(object? result)
    {
        if (result is null or DBNull || Convert.ToInt32(result, CultureInfo.InvariantCulture) != 0)
            throw new InvalidOperationException("Dameng did not confirm release of the session's migrations lock.");
    }

    private void OwnerStateChanged(object? sender, StateChangeEventArgs change)
    {
        if (change.CurrentState is ConnectionState.Closed or ConnectionState.Broken)
            ForgetOwner();
    }

    private void ForgetOwner()
    {
        _released = true;
        if (_owner is not null)
        {
            _owner.StateChange -= OwnerStateChanged;
            if (ReferenceEquals(FindOwner(_owner), this))
                Owners.Remove(_owner);
            _owner = null;
        }
    }
}
