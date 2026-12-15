using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Application.Common;
using EduCore.Contracts.Common;
using EduCore.Contracts.Learning;
using EduCore.Domain.Common;
using EduCore.Domain.Learning;
using EduCore.Domain.Platform;
using EduCore.Infrastructure.Options;
using FileOptions = EduCore.Infrastructure.Options.FileOptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EduCore.Infrastructure.Services;

public sealed class FileService(
    Persistence.EduCoreDbContext db,
    ITenantContextAccessor tenantContext,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    IObjectStorage storage,
    IOptions<FileOptions> options,
    IOptions<ProviderOptions> providerOptions,
    ISubscriptionService subscriptions,
    IClock clock) : IFileService
{
    public async Task<FileUploadTicketResponse> CreateUploadAsync(CreateFileUploadRequest request, CancellationToken cancellationToken)
    {
        await subscriptions.EnsureNewPaidOperationAllowedAsync(cancellationToken);
        if (!storage.IsConfigured)
        {
            throw new ProviderNotConfiguredException(storage.Name);
        }

        var fileName = Path.GetFileName(request.FileName);
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 300)
        {
            throw new DomainException("INVALID_FILE_NAME", "A valid file name is required.");
        }
        if (request.SizeBytes <= 0 || request.SizeBytes > options.Value.MaxUploadBytes)
        {
            throw new DomainException("INVALID_FILE_SIZE", $"File size must be between 1 and {options.Value.MaxUploadBytes} bytes.");
        }
        var contentType = NormalizeContentType(request.ContentType, fileName);
        if (!options.Value.AllowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
        {
            throw new DomainException("UNSUPPORTED_FILE_TYPE", "That content type is not allowed.");
        }
        var contentIsVideo = contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase);
        if (request.IsVideo != contentIsVideo)
        {
            throw new DomainException("FILE_KIND_MISMATCH", "The video flag must match the uploaded content type.");
        }
        if (contentIsVideo && request.GroupId is null)
        {
            throw new DomainException("VIDEO_GROUP_REQUIRED", "A group is required for a video asset.");
        }
        if (await TeacherScope.IsTeacherAsync(db, tenantContext, cancellationToken) && request.GroupId is null)
        {
            throw new DomainException("CONTENT_GROUP_REQUIRED", "Teacher content must belong to one of the teacher's assigned groups.");
        }
        if (request.GroupId is { } groupId)
        {
            await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, groupId, cancellationToken);
        }

        var tenantId = TenantScope.RequireTenant(tenantContext);
        var userId = TenantScope.RequireUser(tenantContext);
        var id = Guid.NewGuid();
        var safeName = string.Concat(fileName.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));
        var objectKey = $"tenants/{tenantId:N}/files/{id:N}/{safeName}";
        var now = clock.UtcNow;

        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        try
        {
            var file = new FileObject
            {
                Id = id,
                TenantId = tenantId,
                Bucket = providerOptions.Value.S3.Bucket,
                ObjectKey = objectKey,
                FileName = fileName,
                ContentType = contentType,
                SizeBytes = request.SizeBytes,
                GroupId = request.GroupId,
                Status = FileStatus.Pending,
                CreatedByUserId = userId,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.FileObjects.Add(file);

            if (contentIsVideo)
            {
                db.VideoAssets.Add(new VideoAsset
                {
                    TenantId = tenantId,
                    FileObjectId = file.Id,
                    GroupId = request.GroupId,
                    Title = Path.GetFileNameWithoutExtension(fileName),
                    Status = VideoStatus.Pending,
                    CreatedByUserId = userId,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }

            var ticket = await storage.CreateUploadUrlAsync(objectKey, contentType,
                TimeSpan.FromMinutes(providerOptions.Value.S3.UploadUrlMinutes), cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(tenantId, userId, AuditActorType.User, "file.upload_ticket.created", "FileObject", file.Id,
                null, new { file.FileName, file.SizeBytes, file.ContentType }, null, null, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new FileUploadTicketResponse(file.Id, ticket.Url, ticket.ExpiresAt, ticket.ObjectKey);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<FileObjectResponse> CompleteUploadAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await db.FileObjects.SingleOrDefaultAsync(x => x.Id == fileId, cancellationToken)
            ?? throw new DomainException("FILE_NOT_FOUND", "File not found.");
        await EnsureFileScopeAsync(file, cancellationToken);
        var isStudent = await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Student, cancellationToken);
        EnsureFileActorAllowed(file, requireCreator: true, allowFilesReadOnMutate: !isStudent);
        if (file.Status == FileStatus.Uploaded)
        {
            return ToResponse(file);
        }
        if (file.Status != FileStatus.Pending)
        {
            throw new DomainException("FILE_NOT_PENDING", "This file is not awaiting upload.");
        }

        var metadata = await storage.GetMetadataAsync(file.ObjectKey, cancellationToken)
            ?? throw new DomainException("FILE_NOT_UPLOADED", "The object was not found in storage. Upload it before completing.");
        if (metadata.SizeBytes <= 0)
        {
            throw new DomainException("FILE_EMPTY", "The uploaded object is empty.");
        }
        if (metadata.SizeBytes > options.Value.MaxUploadBytes)
        {
            throw new DomainException("FILE_TOO_LARGE", $"The uploaded object exceeds the {options.Value.MaxUploadBytes}-byte limit.");
        }
        var storedType = metadata.ContentType?.Trim();
        if (!string.IsNullOrWhiteSpace(storedType) &&
            !storedType.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase) &&
            !storedType.Equals("binary/octet-stream", StringComparison.OrdinalIgnoreCase) &&
            !storedType.Equals(file.ContentType, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("FILE_CONTENT_TYPE_MISMATCH", "The uploaded object's content type does not match its upload ticket.");
        }

        file.SizeBytes = metadata.SizeBytes;
        file.Checksum = metadata.ETag;
        file.Status = FileStatus.Uploaded;
        var video = await db.VideoAssets.SingleOrDefaultAsync(x => x.FileObjectId == file.Id, cancellationToken);
        if (video is not null)
        {
            video.Status = VideoStatus.Ready;
        }

        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(file.TenantId, tenantContext.UserId, AuditActorType.User, "file.uploaded", "FileObject", file.Id,
            null, new { file.SizeBytes, file.Checksum }, null, null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(file);
    }

    public async Task<FileObjectResponse> AcceptDirectUploadAsync(
        Guid fileId,
        Stream content,
        string? contentType,
        CancellationToken cancellationToken)
    {
        var file = await db.FileObjects.SingleOrDefaultAsync(x => x.Id == fileId, cancellationToken)
            ?? throw new DomainException("FILE_NOT_FOUND", "File not found.");
        await EnsureFileScopeAsync(file, cancellationToken);
        EnsureFileActorAllowed(file, requireCreator: true, allowFilesReadOnMutate: false);
        if (file.Status == FileStatus.Uploaded)
        {
            return ToResponse(file);
        }
        if (file.Status != FileStatus.Pending)
        {
            throw new DomainException("FILE_NOT_PENDING", "This file is not awaiting upload.");
        }

        _ = contentType;
        var maxBytes = options.Value.MaxUploadBytes;
        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long totalRead = 0;
        int bytesRead;
        while ((bytesRead = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            totalRead += bytesRead;
            if (totalRead > maxBytes)
            {
                throw new DomainException("FILE_TOO_LARGE", $"The uploaded object exceeds the {maxBytes}-byte limit.");
            }
            buffer.Write(chunk, 0, bytesRead);
        }
        if (buffer.Length <= 0)
        {
            throw new DomainException("FILE_EMPTY", "The uploaded object is empty.");
        }

        buffer.Position = 0;
        await storage.PutObjectAsync(file.ObjectKey, file.ContentType, buffer, cancellationToken);
        return await CompleteUploadAsync(fileId, cancellationToken);
    }

    public async Task AttachExtractedTextAsync(Guid fileId, string text, CancellationToken cancellationToken)
    {
        var file = await db.FileObjects.SingleOrDefaultAsync(x => x.Id == fileId, cancellationToken)
            ?? throw new DomainException("FILE_NOT_FOUND", "File not found.");
        await EnsureFileScopeAsync(file, cancellationToken);
        EnsureFileActorAllowed(file, requireCreator: true, allowFilesReadOnMutate: false);
        var clean = (text ?? "").Trim();
        if (clean.Length > 100_000)
        {
            clean = clean[..100_000];
        }

        file.ExtractedText = string.IsNullOrWhiteSpace(clean) ? null : clean;
        file.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<FileDownloadTicketResponse> CreateDownloadAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await db.FileObjects.AsNoTracking().SingleOrDefaultAsync(x => x.Id == fileId, cancellationToken)
            ?? throw new DomainException("FILE_NOT_FOUND", "File not found.");
        await EnsureFileScopeAsync(file, cancellationToken);
        EnsureFileActorAllowed(file, requireCreator: false);
        if (file.Status != FileStatus.Uploaded)
        {
            throw new DomainException("FILE_NOT_AVAILABLE", "This file has not been uploaded.");
        }

        var url = await storage.CreateDownloadUrlAsync(file.ObjectKey,
            TimeSpan.FromMinutes(providerOptions.Value.S3.DownloadUrlMinutes), cancellationToken);
        return new FileDownloadTicketResponse(url, clock.UtcNow.AddMinutes(providerOptions.Value.S3.DownloadUrlMinutes));
    }

    public async Task<IReadOnlyList<FileObjectResponse>> ListAsync(Guid? groupId, CancellationToken cancellationToken)
    {
        var query = db.FileObjects.AsNoTracking().Where(x => x.Status == FileStatus.Uploaded);
        if (groupId is { } id)
        {
            await TeacherScope.EnsureGroupAccessAsync(db, tenantContext, id, cancellationToken);
            query = query.Where(x => x.GroupId == id);
            if (await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Student, cancellationToken))
            {
                var userId = TenantScope.RequireUser(tenantContext);
                query = query.Where(x => x.CreatedByUserId == userId ||
                    !db.Students.Any(s => s.UserId == x.CreatedByUserId && s.UserId != userId));
            }
        }
        else if (await TeacherScope.IsTeacherAsync(db, tenantContext, cancellationToken))
        {
            query = query.Where(x => x.GroupId != null &&
                TeacherScope.Groups(db, tenantContext).Any(group => group.Id == x.GroupId));
        }
        else if (await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Student, cancellationToken))
        {
            var userId = TenantScope.RequireUser(tenantContext);
            query = query.Where(x => x.CreatedByUserId == userId ||
                (x.GroupId != null &&
                 TeacherScope.Groups(db, tenantContext).Any(group => group.Id == x.GroupId) &&
                 !db.Students.Any(s => s.UserId == x.CreatedByUserId && s.UserId != userId)));
        }

        var files = await query.OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync(cancellationToken);
        return files.Select(ToResponse).ToList();
    }

    private void EnsureFileActorAllowed(FileObject file, bool requireCreator, bool allowFilesReadOnMutate = false)
    {
        var userId = TenantScope.RequireUser(tenantContext);
        // Model B: creator always; FilesRead covers tenant peers for download
        // (and non-student complete); UsersManage remains a privileged fallback for owners
        // or custom grants that omit FilesRead.
        var canManageUsers = tenantContext.Permissions.Contains(PermissionNames.UsersManage);
        var canReadFiles = tenantContext.Permissions.Contains(PermissionNames.FilesRead);
        if (file.CreatedByUserId == userId)
        {
            return;
        }

        if (requireCreator)
        {
            if (canManageUsers || (allowFilesReadOnMutate && canReadFiles))
            {
                return;
            }

            throw new DomainException("FILE_ACCESS_DENIED",
                "Only the uploader, a files reader, or a tenant owner may complete this upload.");
        }

        if (canReadFiles || canManageUsers)
        {
            return;
        }

        throw new DomainException("FILE_ACCESS_DENIED",
            "Only the uploader or a principal with files.read may download this file.");
    }

    private async Task EnsureFileScopeAsync(FileObject file, CancellationToken cancellationToken)
    {
        if (await TeacherScope.IsTeacherAsync(db, tenantContext, cancellationToken))
        {
            if (file.GroupId is not { } groupId ||
                !await TeacherScope.Groups(db, tenantContext).AnyAsync(group => group.Id == groupId, cancellationToken))
            {
                throw new DomainException("FILE_NOT_FOUND", "File not found.");
            }
            return;
        }

        if (await TeacherScope.HasRoleAsync(db, tenantContext, MembershipRole.Student, cancellationToken))
        {
            var userId = TenantScope.RequireUser(tenantContext);
            if (file.CreatedByUserId == userId)
            {
                return;
            }

            var inStudentGroup = file.GroupId is { } groupId &&
                await TeacherScope.Groups(db, tenantContext).AnyAsync(group => group.Id == groupId, cancellationToken);
            var uploadedByPeerStudent = await db.Students.AsNoTracking()
                .AnyAsync(s => s.UserId == file.CreatedByUserId && s.UserId != userId, cancellationToken);
            if (!inStudentGroup || uploadedByPeerStudent)
            {
                throw new DomainException("FILE_NOT_FOUND", "File not found.");
            }
        }
    }

    private static FileObjectResponse ToResponse(FileObject file) =>
        new(file.Id, file.FileName, file.ContentType, file.SizeBytes, file.Status.ToString());

    private static string NormalizeContentType(string? contentType, string fileName)
    {
        var type = (contentType ?? "").Trim().ToLowerInvariant();
        if (type is not ("" or "application/octet-stream" or "binary/octet-stream"))
        {
            return type;
        }

        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".txt" => "text/plain",
            ".md" => "text/markdown",
            ".csv" => "text/csv",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            _ => string.IsNullOrWhiteSpace(type) ? "application/octet-stream" : type
        };
    }
}
