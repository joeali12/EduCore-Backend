using Npgsql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class IdentityLeastPrivilegeTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Educore_app_cannot_delete_identity_users()
    {
        var userId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@id,'h01.user@example.test','h01.user@example.test','hash','H01',
                    'Active',true,0,now(),now())
            """, new { id = userId });

        var exception = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using var connection = new NpgsqlConnection(postgres.AppConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "DELETE FROM identity.users WHERE id = @id", connection);
            command.Parameters.AddWithValue("id", userId);
            await command.ExecuteNonQueryAsync();
        });

        Assert.Equal("42501", exception.SqlState);
        Assert.Equal(1, await postgres.ReadAsync<int>(
            "SELECT count(*) FROM identity.users WHERE id=@id", new { id = userId }));
    }

    [Fact]
    public async Task Educore_app_cannot_delete_identity_sessions()
    {
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@user,'h01.session@example.test','h01.session@example.test','hash','H01',
                    'Active',true,0,now(),now());
            INSERT INTO identity.sessions
                (id,user_id,token_hash,permissions_version,last_seen_at,expires_at,idle_expires_at,
                 created_at,updated_at)
            VALUES (@session,@user,'token-hash',0,now(),now() + interval '1 hour',
                    now() + interval '30 minutes',now(),now())
            """, new { user = userId, session = sessionId });

        var exception = await Assert.ThrowsAsync<PostgresException>(async () =>
        {
            await using var connection = new NpgsqlConnection(postgres.AppConnectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "DELETE FROM identity.sessions WHERE id = @id", connection);
            command.Parameters.AddWithValue("id", sessionId);
            await command.ExecuteNonQueryAsync();
        });

        Assert.Equal("42501", exception.SqlState);
        Assert.Equal(1, await postgres.ReadAsync<int>(
            "SELECT count(*) FROM identity.sessions WHERE id=@id", new { id = sessionId }));
    }

    [Fact]
    public async Task Educore_app_can_purge_expired_sessions_only_via_security_definer()
    {
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO identity.users
                (id,email,normalized_email,password_hash,full_name,status,email_confirmed,
                 failed_login_count,created_at,updated_at)
            VALUES (@user,'h01.purge@example.test','h01.purge@example.test','hash','H01',
                    'Active',true,0,now(),now());
            INSERT INTO identity.sessions
                (id,user_id,token_hash,permissions_version,last_seen_at,expires_at,idle_expires_at,
                 created_at,updated_at)
            VALUES (@session,@user,'purge-hash',0,now()-interval '40 days',
                    now()-interval '40 days',now()-interval '40 days',
                    now()-interval '40 days',now()-interval '40 days')
            """, new { user = userId, session = sessionId });

        await using (var connection = new NpgsqlConnection(postgres.AppConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "SELECT identity.purge_expired_sessions(1000)", connection);
            var deleted = Convert.ToInt32(await command.ExecuteScalarAsync());
            Assert.True(deleted >= 1);
        }

        Assert.Equal(0, await postgres.ReadAsync<int>(
            "SELECT count(*) FROM identity.sessions WHERE id=@id", new { id = sessionId }));
    }
}
