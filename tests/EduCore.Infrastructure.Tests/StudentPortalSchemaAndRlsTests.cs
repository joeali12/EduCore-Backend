using Dapper;
using EduCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class StudentPortalSchemaAndRlsTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Student_portal_columns_and_submission_table_match_the_model()
    {
        Assert.Equal(80, await postgres.ReadAsync<int>("""
            SELECT character_maximum_length
            FROM information_schema.columns
            WHERE table_schema = 'academic' AND table_name = 'students' AND column_name = 'student_code'
            """));

        var studentColumns = await postgres.QueryAsync<string>("""
            SELECT column_name FROM information_schema.columns
            WHERE table_schema = 'academic' AND table_name = 'students'
              AND column_name IN ('user_id','phone','qr_payload','activation_token_hash','activation_expires_at')
            ORDER BY 1
            """);
        Assert.Equal(
            ["activation_expires_at", "activation_token_hash", "phone", "qr_payload", "user_id"],
            studentColumns.ToArray());

        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema = 'platform' AND table_name = 'file_objects' AND column_name = 'extracted_text'
            """));

        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM pg_indexes
            WHERE schemaname = 'academic'
              AND indexname = 'i_x_assignment_submissions_tenant_id_assignment_id_student_id'
            """));

        Assert.Equal(1L, await postgres.ReadAsync<long>("""
            SELECT count(*) FROM pg_constraint
            WHERE conname = 'a_k_group_assignments_tenant_id_id'
            """));
    }

    [Fact]
    public async Task Assignment_submissions_have_forced_rls_and_block_cross_tenant_write()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var studentA = Guid.NewGuid();
        var studentB = Guid.NewGuid();
        var groupA = Guid.NewGuid();
        var groupB = Guid.NewGuid();
        var assignmentA = Guid.NewGuid();
        var assignmentB = Guid.NewGuid();
        var submissionB = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,academic_year_start_day,created_at,updated_at)
            VALUES (@a,'A',@sa,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now),
                   (@b,'B',@sb,'PrivateTeacher','Active','Africa/Cairo',9,1,@now,@now);

            INSERT INTO academic.students
                (id,student_code,full_name,status,enrolled_at,tenant_id,created_at,updated_at)
            VALUES (@studentA,'STA','Student A','Active',CURRENT_DATE,@a,@now,@now),
                   (@studentB,'STB','Student B','Active',CURRENT_DATE,@b,@now,@now);

            INSERT INTO academic.groups
                (id,name,monthly_fee,status,academic_year,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@groupA,'GA',0,'Active','2026-2027',@user,@a,@now,@now),
                   (@groupB,'GB',0,'Active','2026-2027',@user,@b,@now,@now);

            INSERT INTO academic.group_assignments
                (id,group_id,title,created_by_user_id,tenant_id,created_at,updated_at)
            VALUES (@assignmentA,@groupA,'Homework A',@user,@a,@now,@now),
                   (@assignmentB,@groupB,'Homework B',@user,@b,@now,@now);

            INSERT INTO academic.assignment_submissions
                (id,assignment_id,student_id,notes,submitted_at,tenant_id,created_at,updated_at)
            VALUES (@submissionB,@assignmentB,@studentB,'from B',@now,@b,@now,@now);
            """, new
        {
            a = tenantA,
            b = tenantB,
            sa = $"a{tenantA:N}"[..9],
            sb = $"b{tenantB:N}"[..9],
            studentA,
            studentB,
            groupA,
            groupB,
            assignmentA,
            assignmentB,
            submissionB,
            user = Guid.NewGuid(),
            now
        });

        Assert.True(await postgres.ReadAsync<bool>("""
            SELECT c.relrowsecurity AND c.relforcerowsecurity
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'academic' AND c.relname = 'assignment_submissions'
            """));

        await using var connection = new NpgsqlConnection(postgres.AppConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.ExecuteAsync(
            "SELECT set_config('app.current_tenant_id', @tenant, true)",
            new { tenant = tenantA.ToString() },
            transaction);

        Assert.Equal(0L, await connection.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM academic.assignment_submissions WHERE id = @id",
            new { id = submissionB },
            transaction));

        var update = await connection.ExecuteAsync(
            "UPDATE academic.assignment_submissions SET notes = 'stolen' WHERE id = @id",
            new { id = submissionB },
            transaction);
        Assert.Equal(0, update);

        var delete = await connection.ExecuteAsync(
            "DELETE FROM academic.assignment_submissions WHERE id = @id",
            new { id = submissionB },
            transaction);
        Assert.Equal(0, delete);

        var rejected = await Assert.ThrowsAsync<PostgresException>(() => connection.ExecuteAsync("""
            INSERT INTO academic.assignment_submissions
                (id,assignment_id,student_id,notes,submitted_at,tenant_id,created_at,updated_at)
            VALUES (@id,@assignment,@student,'cross',now(),@tenant,now(),now())
            """, new
        {
            id = Guid.NewGuid(),
            assignment = assignmentB,
            student = studentB,
            tenant = tenantB
        }, transaction));
        Assert.Equal("42501", rejected.SqlState);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Query_filters_hide_other_tenants_assignment_submissions()
    {
        var first = await postgres.SeedPaymentAsync(10m, 10m);
        var context = new TenantContext();
        context.SetUser(Guid.NewGuid(), false);
        context.SetTenant(first.TenantId, 0, []);
        await using var scoped = postgres.CreateAppContext(context);
        await scoped.Database.OpenConnectionAsync();
        await scoped.Database.ExecuteSqlRawAsync(
            "SELECT set_config('app.current_tenant_id', {0}, false)", first.TenantId.ToString());

        Assert.Equal(0, await scoped.GroupAssignmentSubmissions.CountAsync());
        Assert.Null(await scoped.Students.Select(x => x.UserId).FirstOrDefaultAsync(x => x != null));
    }
}
