using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Common;
using EduCore.Contracts.Subscriptions;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;
using FileOptions = EduCore.Infrastructure.Options.FileOptions;

namespace EduCore.Infrastructure.Tests;

[Collection(PostgresCollection.Name)]
public sealed class FilesReadAclTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => postgres.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Secretary_with_files_read_can_download_another_users_file()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var secretaryId = Guid.NewGuid();
        var fileId = await SeedUploadedFileAsync(tenantId, creatorId);

        var opened = await OpenTenantAsync(tenantId, secretaryId, [PermissionNames.FilesRead]);
        await using var db = opened.Db;
        var service = CreateFileService(db, opened.Context);

        var ticket = await service.CreateDownloadAsync(fileId, CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(ticket.DownloadUrl));
    }

    [Fact]
    public async Task Principal_without_files_read_cannot_download_another_users_file()
    {
        var tenantId = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var fileId = await SeedUploadedFileAsync(tenantId, creatorId);

        var opened = await OpenTenantAsync(tenantId, otherId, [PermissionNames.FilesUpload]);
        await using var db = opened.Db;
        var service = CreateFileService(db, opened.Context);

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => service.CreateDownloadAsync(fileId, CancellationToken.None));
        Assert.Equal("FILE_ACCESS_DENIED", exception.Code);
    }

    [Fact]
    public async Task Cross_tenant_download_is_rejected()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var creatorId = Guid.NewGuid();
        var readerId = Guid.NewGuid();
        var fileId = await SeedUploadedFileAsync(tenantA, creatorId);

        var opened = await OpenTenantAsync(tenantB, readerId, [PermissionNames.FilesRead]);
        await using var db = opened.Db;
        var service = CreateFileService(db, opened.Context);

        var exception = await Assert.ThrowsAsync<DomainException>(
            () => service.CreateDownloadAsync(fileId, CancellationToken.None));
        Assert.Equal("FILE_NOT_FOUND", exception.Code);
    }

    [Fact]
    public void Secretary_role_defaults_exclude_content_file_access()
    {
        Assert.DoesNotContain(PermissionNames.FilesRead, PermissionCatalog.ForRole(MembershipRole.Secretary));
        Assert.Contains(PermissionNames.FilesRead, PermissionCatalog.Tenant);
    }

    private async Task<Guid> SeedUploadedFileAsync(Guid tenantId, Guid creatorId)
    {
        await postgres.ExecuteAsync("""
            INSERT INTO tenancy.tenants
                (id,name,slug,type,status,time_zone_id,academic_year_start_month,
                 academic_year_start_day,created_at,updated_at)
            VALUES (@tenant,'Files ACL Tenant',@slug,'PrivateTeacher','Active','Africa/Cairo',9,1,now(),now())
            """, new
        {
            tenant = tenantId,
            slug = $"fa{tenantId:N}"[..12]
        });

        var fileId = Guid.NewGuid();
        await postgres.ExecuteAsync("""
            INSERT INTO platform.file_objects
                (id,bucket,object_key,file_name,content_type,size_bytes,status,created_by_user_id,
                 tenant_id,created_at,updated_at)
            VALUES (@id,'educore-private','tenant/files/notes.pdf','notes.pdf','application/pdf',1024,
                    'Uploaded',@creator,@tenant,now(),now())
            """, new
        {
            id = fileId,
            creator = creatorId,
            tenant = tenantId
        });
        return fileId;
    }

    private async Task<(EduCoreDbContext Db, TenantContext Context)> OpenTenantAsync(
        Guid tenantId,
        Guid userId,
        IReadOnlyCollection<string> permissions)
    {
        var context = new TenantContext();
        context.SetUser(userId, false);
        context.SetTenant(tenantId, 1, permissions);
        var db = postgres.CreateAppContext(context);
        await db.Database.OpenConnectionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_tenant_id', {0}, false)",
            tenantId.ToString());
        await db.Database.ExecuteSqlRawAsync("SELECT set_config('app.current_user_id', {0}, false)",
            userId.ToString());
        return (db, context);
    }

    private FileService CreateFileService(EduCoreDbContext db, TenantContext context) =>
        new(db, context, new AuditWriter(db, postgres.Clock), new EfUnitOfWork(db),
            new FakeObjectStorage(),
            Microsoft.Extensions.Options.Options.Create(new FileOptions()),
            Microsoft.Extensions.Options.Options.Create(new ProviderOptions
            {
                S3 = new S3Options { DownloadUrlMinutes = 10, UploadUrlMinutes = 15 }
            }),
            new AllowedSubscriptionService(),
            postgres.Clock);

    private sealed class FakeObjectStorage : IObjectStorage
    {
        public string Name => "fake-s3";
        public bool IsConfigured => true;

        public Task<ObjectUploadTicket> CreateUploadUrlAsync(string objectKey, string contentType, TimeSpan lifetime,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ObjectUploadTicket("https://upload.test/" + objectKey, objectKey, DateTimeOffset.UtcNow.Add(lifetime)));

        public Task<string> CreateDownloadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken) =>
            Task.FromResult("https://download.test/" + objectKey);

        public Task<ObjectMetadata?> GetMetadataAsync(string objectKey, CancellationToken cancellationToken) =>
            Task.FromResult<ObjectMetadata?>(new ObjectMetadata(1024, "application/pdf", "etag"));

        public Task<ObjectMetadata> PutObjectAsync(string objectKey, string contentType, Stream content,
            CancellationToken cancellationToken) =>
            Task.FromResult(new ObjectMetadata(content.Length, contentType, "etag"));

        public Task DeleteAsync(string objectKey, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class AllowedSubscriptionService : ISubscriptionService
    {
        public Task EnsureNewPaidOperationAllowedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStudentCapacityAsync(int additionalStudents, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task EnsureStaffCapacityAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<PlanResponse>> ListPlansAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlanResponse>>([]);
        public Task<SubscriptionResponse?> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult<SubscriptionResponse?>(null);
        public Task<SubscriptionResponse> ChangeForTenantAsync(Guid tenantId, ChangeSubscriptionRequest request,
            Guid actorUserId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<SubscriptionResponse> EvaluateCurrentTenantAsync(CancellationToken cancellationToken) =>
            throw new NotImplementedException();
    }
}
