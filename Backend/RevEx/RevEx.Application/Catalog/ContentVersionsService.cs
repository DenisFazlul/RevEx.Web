using RevEx.Application.Abstractions.Persistence;
using RevEx.Application.Abstractions.Storage;
using RevEx.Domain.Contracts.ContentVersion;
using RevEx.Domain.Entities;
using RevEx.Domain.Identifiers;
using ContentEntity = RevEx.Domain.Entities.Content;
using System.Text.Json;

namespace RevEx.Application.Catalog;

using RevEx.Application.Content;

public sealed class ContentVersionsService(RevEx.Application.Abstractions.Identity.ICurrentUser currentUser,

    IContentRepository contentRepository,
    IContentVersionRepository versionRepository,
    IContentFileRepository fileRepository,
    IContentHistoryStore historyStore,
    IFileStorage fileStorage)
{
    public async Task<IReadOnlyCollection<VersionCheckResult>> CheckVersions(
        IReadOnlyCollection<VersionCheckRequest> requests,
        CancellationToken cancellationToken)
    {
        if (requests.Count > 10000)
        {
            throw new ContentOperationException(ContentFailure.Validation, "За один запрос можно проверить до 10000 семейств.");
        }

        var cids = requests.Select(item => Guid.TryParse(item.Cid, out var cid) ? cid : Guid.Empty)
            .Where(cid => cid != Guid.Empty).Distinct().ToArray();
        var vids = requests.Select(item => Guid.TryParse(item.Vid, out var vid) ? vid : Guid.Empty)
            .Where(vid => vid != Guid.Empty).Distinct().ToArray();
        var contents = await contentRepository.GetByCidsAsync(cids, cancellationToken);
        var versions = await versionRepository.GetForVersionCheckAsync(
            contents.Select(content => content.Id).ToArray(), vids, cancellationToken);
        var contentByCid = contents.ToDictionary(content => content.Cid);
        var versionByVid = versions.Where(version => version.Vid.HasValue)
            .ToDictionary(version => version.Vid!.Value);
        var latestReady = versions.Where(version => version.PublishStatus == PublishStatus.Ready
                && version.PublishedAt.HasValue && version.Vid.HasValue)
            .GroupBy(version => version.ContentId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(version => version.PublishedAt)
                .ThenByDescending(version => version.Id).First());
        var results = new List<VersionCheckResult>(requests.Count);
        foreach (var request in requests)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(request.Cid) || string.IsNullOrWhiteSpace(request.Vid))
            {
                results.Add(new VersionCheckResult(request.FamilyId, "Нет идентификаторов"));
                continue;
            }

            if (!Guid.TryParse(request.Cid, out var cid) || cid == Guid.Empty
                || !Guid.TryParse(request.Vid, out var vid) || vid == Guid.Empty)
            {
                results.Add(new VersionCheckResult(request.FamilyId, "Некорректные идентификаторы"));
                continue;
            }

            if (!versionByVid.TryGetValue(vid, out var version))
            {
                results.Add(new VersionCheckResult(request.FamilyId, "VID не известен"));
                continue;
            }

            if (!contentByCid.TryGetValue(cid, out var content))
            {
                results.Add(new VersionCheckResult(request.FamilyId, "CID не известен"));
                continue;
            }

            if (version.ContentId != content.Id)
            {
                results.Add(new VersionCheckResult(request.FamilyId, "Несоответствие CID и VID"));
                continue;
            }

            latestReady.TryGetValue(content.Id, out var candidate);
            var available = candidate != null && candidate.Id != version.Id
                && (version.PublishStatus == PublishStatus.Withdrawn
                    || (candidate.PublishedAt > version.PublishedAt));
            var status = version.PublishStatus switch
            {
                PublishStatus.Ready => available ? "Возможно обновление" : "Актуальная версия",
                PublishStatus.Withdrawn => "Неактуальная версия",
                PublishStatus.Draft => "Черновик",
                _ => version.PublishStatus.ToString()
            };
            results.Add(new VersionCheckResult(request.FamilyId, status,
                version.PublishStatus, version.PublishedAt,
                available ? candidate!.Vid : null,
                available ? candidate!.Name : null,
                available ? candidate!.PublishedAt : null));
        }

        return results;
    }

    private const long MaximumFileSizeBytes = 100 * 1024 * 1024;
    private static readonly IReadOnlyDictionary<string, string[]> AllowedExtensionsByRole =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["type-catalog"] = [".txt"],
            ["lookup-table"] = [".csv"]
        };

    public async Task<IReadOnlyCollection<ContentVersionDto>> GetAll(
        CancellationToken cancellationToken)
    {
        var entities = await versionRepository.GetAllAsync(cancellationToken);
        return entities.Select(Map).ToArray();
    }

    public async Task<ContentVersionDto> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var entity = await versionRepository.GetByIdAsync(id, cancellationToken);
        return entity is null ? throw new ContentOperationException(ContentFailure.NotFound) : Map(entity);
    }

    public async Task<ContentVersionDto> Create(
        CreateContentVersionDto request,
        CancellationToken cancellationToken)
    {
        if (request.Vid is Guid vid)
        {
            if (!Uuid7.IsValid(vid))
            {
                throw new ContentOperationException(ContentFailure.Validation, "VID must be a non-empty UUID v7.");
            }
        }

        var platform = ValidatePlatform(request.Platform);
        var publishStatus = ValidatePublishStatus(request.PublishStatus);
        var content = await contentRepository.GetByIdAsync(request.ContentId, cancellationToken);
        if (content is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound, $"Content with id {request.ContentId} was not found.");
        }

        if (request.Vid.HasValue)
        {
            if (!request.Cid.HasValue || !Uuid7.IsValid(request.Cid.Value))
            {
                throw new ContentOperationException(
                    ContentFailure.Validation,
                    "CID must be a non-empty UUID v7 when VID is supplied.");
            }

            if (request.Cid.Value != content.Cid)
            {
                throw new ContentOperationException(
                    ContentFailure.Conflict,
                    $"CID {request.Cid.Value:D} does not match content {content.Id}.");
            }

            var existing = await versionRepository.GetByVidAsync(request.Vid.Value, cancellationToken);
            if (existing is not null)
            {
                if (existing.ContentId == request.ContentId)
                {
                    return Map(existing);
                }

                throw new ContentOperationException(
                    ContentFailure.Conflict,
                    $"Version with VID {request.Vid.Value:D} already exists for another content item.");
            }
        }

        var entity = new ContentVersion
        {
            Vid = request.Vid,
            ContentId = content.Id,
            Content = content,
            Name = string.IsNullOrWhiteSpace(request.Name) ? "Новая версия" : request.Name.Trim(),
            Date = request.Date ?? DateTimeOffset.UtcNow,
            PublishStatus = publishStatus,
            PublishedAt = publishStatus == PublishStatus.Ready ? DateTimeOffset.UtcNow : null,
            Status = GetLegacyStatus(publishStatus),
            Platform = platform,
            Application = GetApplication(platform, request.Application),
            ApplicationVersion = request.ApplicationVersion.Trim()
        };

        await versionRepository.AddAsync(entity, cancellationToken);

        await historyStore.AddAsync(
            entity.ContentId,
            $"Версия создана. Название: {Quote(entity.Name)}; дата: {Quote(FormatDate(entity.Date))}; " +
            $"статус: {Quote(entity.PublishStatus.ToString())}; платформа: {Quote(entity.Platform.ToString())}; приложение: {Quote(entity.Application)}; " +
            $"версия приложения: {Quote(entity.ApplicationVersion)}.",
            currentUser.Author,
            cancellationToken);

        var result = Map(entity);
        return result;
    }

    public async Task<ContentVersionDto> AddFile(
        int id,
        VersionFileUpload request,
        CancellationToken cancellationToken)
    {
        return await AddFiles(id, [request], cancellationToken);
    }

    public async Task<ContentVersionDto> AddFiles(
        int id,
        IReadOnlyCollection<VersionFileUpload> requests,
        CancellationToken cancellationToken)
    {
        var version = await versionRepository.GetByIdAsync(id, cancellationToken);
        if (version is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound);
        }

        if (requests.Count == 0)
        {
            return Map(version);
        }

        var createdFiles = new List<ContentFile>(requests.Count);
        try
        {
            foreach (var request in requests)
            {
                var file = await AddFileToVersion(version, request, cancellationToken);
                if (!version.Files.Contains(file))
                {
                    version.Files.Add(file);
                }
                createdFiles.Add(file);
            }

            await versionRepository.UpdateAsync(version, cancellationToken);
        }
        catch
        {
            foreach (var file in createdFiles)
            {
                version.Files.Remove(file);
                await DeleteFileIgnoringMissing(file, CancellationToken.None);
            }

            throw;
        }

        foreach (var file in createdFiles)
        {
            await historyStore.AddAsync(
                version.ContentId,
                $"Файл версии {Quote(version.Name)} изменён: {Quote("не задано")} → {Quote(file.OriginalFileName)}; " +
                $"роль: {Quote(file.Role)}; размер: {file.SizeBytes} байт.",
                currentUser.Author,
                cancellationToken);
        }

        return Map(version);
    }

    private async Task<ContentFile> AddFileToVersion(
        ContentVersion version,
        VersionFileUpload request,
        CancellationToken cancellationToken)
    {
        Guid? cid = null;
        if (version.Platform == Platform.Revit && version.Vid.HasValue && string.Equals(request.Role.Trim(), "primary", StringComparison.OrdinalIgnoreCase))
        {
            var content = await contentRepository.GetByIdAsync(version.ContentId, cancellationToken);
            cid = content?.Cid;
        }

        var (role, originalFileName, extension, metadataJson) = ValidateUpload(request, version.Platform, cid, version.Vid);
        if (role == "primary" && version.Files.Any(item => item.Role == "primary"))
        {
            throw new ContentOperationException(ContentFailure.Conflict, "This content version already has a primary file.");
        }

        var file = new ContentFile
        {
            Url = "pending",
            OriginalFileName = originalFileName,
            Extension = extension,
            SizeBytes = request.Length,
            Role = role,
            MetadataJson = metadataJson,
            ContentVersionId = version.Id,
            ContentVersion = version
        };
        await fileRepository.AddAsync(file, cancellationToken);

        try
        {
            await using var stream = request.OpenReadStream();
            await fileStorage.SaveAsync(file.Id, stream, cancellationToken);

            file.Url = $"/api/content-files/{file.Id}/content";
            await fileRepository.UpdateAsync(file, cancellationToken);
        }
        catch
        {
            await DeleteFileIgnoringMissing(file, CancellationToken.None);
            throw;
        }

        return file;
    }

    internal static (string Role, string FileName, string Extension, string? MetadataJson) ValidateUpload(
        VersionFileUpload request, Platform platform, Guid? cid, Guid? vid)
    {
        if (request.Length == 0 || request.Length > MaximumFileSizeBytes)
        {
            throw new ContentOperationException(ContentFailure.BadRequest, "The uploaded file must be between 1 byte and 100 MB.");
        }

        var role = request.Role.Trim().ToLowerInvariant();
        var originalFileName = Path.GetFileName(request.FileName);
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(originalFileName) ||
            (role != "primary" && role != "attachment" &&
             (!AllowedExtensionsByRole.TryGetValue(role, out var allowedExtensions) ||
              !allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))))
        {
            throw new ContentOperationException(ContentFailure.BadRequest, "The file extension is not allowed for the selected file role.");
        }

        var metadataJson = ValidateMetadata(request.MetadataJson);
        if (role == "primary" && platform == Platform.Revit && vid is Guid versionId)
        {
            if (cid is null || extension != ".rfa" || metadataJson is null)
            {
                throw new ContentOperationException(ContentFailure.Validation, "A version with VID requires an RFA with CID and VID metadata.");
            }

            using var metadata = JsonDocument.Parse(metadataJson);
            if (!MatchesIdentifier(metadata.RootElement, "CID", cid.Value) ||
                !MatchesIdentifier(metadata.RootElement, "VID", versionId))
            {
                throw new ContentOperationException(ContentFailure.Conflict, "RFA metadata CID or VID does not match the catalog.");
            }
        }

        return (role, originalFileName, extension, metadataJson);
    }

    private async Task DeleteFileIgnoringMissing(
        ContentFile file,
        CancellationToken cancellationToken)
    {
        await fileStorage.DeleteAsync(file.Id, cancellationToken);
        var persistedFile = await fileRepository.GetByIdAsync(file.Id, cancellationToken);
        if (persistedFile is not null)
        {
            await fileRepository.DeleteAsync(persistedFile, cancellationToken);
        }
    }

    private static bool MatchesIdentifier(JsonElement metadata, string name, Guid expected)
    {
        foreach (var property in metadata.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) ||
                property.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var field in property.Value.EnumerateObject())
            {
                if (string.Equals(field.Name, "Value", StringComparison.OrdinalIgnoreCase) &&
                    field.Value.ValueKind == JsonValueKind.String &&
                    field.Value.TryGetGuid(out var identifier))
                {
                    return identifier == expected;
                }
            }
        }

        return false;
    }

    private static string? ValidateMetadata(string? json)
    {
        if (json is null)
        {
            return null;
        }

        if (json.Length > 8 * 1024 * 1024)
        {
            throw new ContentOperationException(ContentFailure.BadRequest, "File metadata exceeds 8 MiB.");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ContentOperationException(ContentFailure.BadRequest, "File metadata must be a JSON object.");
            }

            return document.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            throw new ContentOperationException(ContentFailure.BadRequest, "File metadata is not valid JSON.");
        }
    }

    public async Task DeleteFile(
        int id,
        int fileId,
        CancellationToken cancellationToken)
    {
        var version = await versionRepository.GetByIdAsync(id, cancellationToken);
        if (version is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound);
        }

        var file = version.Files.FirstOrDefault(item => item.Id == fileId);
        if (file is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound, $"File {fileId} is not attached to content version {id}.");
        }

        version.Files.Remove(file);
        await fileStorage.DeleteAsync(file.Id, cancellationToken);
        await fileRepository.DeleteAsync(file, cancellationToken);
        await versionRepository.UpdateAsync(version, cancellationToken);

        await historyStore.AddAsync(
            version.ContentId,
            $"Файл версии {Quote(version.Name)} изменён: {Quote(file.OriginalFileName)} → {Quote("удалён")}; " +
            $"роль: {Quote(file.Role)}; размер: {file.SizeBytes} байт.",
            currentUser.Author,
            cancellationToken);
        return;
    }

    public async Task Update(
        int id,
        UpdateContentVersionDto request,
        CancellationToken cancellationToken)
    {
        var platform = ValidatePlatform(request.Platform);
        var publishStatus = ValidatePublishStatus(request.PublishStatus);
        if (string.IsNullOrWhiteSpace(request.Name) || request.Date == default)
        {
            throw new ContentOperationException(ContentFailure.Validation, "Name and Date must be provided.");
        }

        var version = await versionRepository.GetByIdAsync(id, cancellationToken);
        if (version is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound);
        }

        var name = request.Name.Trim();
        var application = GetApplication(platform, request.Application);
        var applicationVersion = request.ApplicationVersion.Trim();
        var historyDescription = BuildUpdateHistoryDescription(
            version,
            name,
            request.Date,
            publishStatus,
            platform,
            application,
            applicationVersion);

        version.Name = name;
        version.Date = request.Date;
        if (version.PublishStatus != publishStatus && publishStatus == PublishStatus.Ready)
        {
            version.PublishedAt = DateTimeOffset.UtcNow;
        }

        version.PublishStatus = publishStatus;
        version.Status = GetLegacyStatus(publishStatus);
        version.Platform = platform;
        version.Application = application;
        version.ApplicationVersion = applicationVersion;
        await versionRepository.UpdateAsync(version, cancellationToken);

        if (historyDescription is not null)
        {
            await historyStore.AddAsync(
                version.ContentId,
                historyDescription,
                currentUser.Author,
                cancellationToken);
        }
        return;
    }

    public async Task Delete(int id, CancellationToken cancellationToken)
    {
        var version = await versionRepository.GetByIdAsync(id, cancellationToken);
        if (version is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound);
        }

        foreach (var file in version.Files.ToArray())
        {
            await fileStorage.DeleteAsync(file.Id, cancellationToken);
        }

        await versionRepository.DeleteAsync(version, cancellationToken);

        await historyStore.AddAsync(
            version.ContentId,
            $"Версия удалена. Название: {Quote(version.Name)}; дата: {Quote(FormatDate(version.Date))}; " +
            $"статус: {Quote(version.Status)}; платформа: {Quote(version.Platform.ToString())}; приложение: {Quote(version.Application)}; " +
            $"версия приложения: {Quote(version.ApplicationVersion)}; файлов: {version.Files.Count}.",
            currentUser.Author,
            cancellationToken);
        return;
    }

    private static string? BuildUpdateHistoryDescription(
        ContentVersion version,
        string name,
        DateTimeOffset date,
        PublishStatus publishStatus,
        Platform platform,
        string application,
        string applicationVersion)
    {
        var changes = new List<string>();
        AddChange(changes, "название", version.Name, name);

        if (version.Date != date)
        {
            changes.Add($"дата: {Quote(FormatDate(version.Date))} → {Quote(FormatDate(date))}");
        }

        AddChange(changes, "статус публикации", version.PublishStatus.ToString(), publishStatus.ToString());
        AddChange(changes, "платформа", version.Platform.ToString(), platform.ToString());
        AddChange(changes, "приложение", version.Application, application);
        AddChange(changes, "версия приложения", version.ApplicationVersion, applicationVersion);

        return changes.Count == 0
            ? null
            : $"Версия {Quote(version.Name)} изменена. {string.Join("; ", changes)}.";
    }

    private static void AddChange(ICollection<string> changes, string field, string oldValue, string newValue)
    {
        if (!string.Equals(oldValue, newValue, StringComparison.Ordinal))
        {
            changes.Add($"{field}: {Quote(oldValue)} → {Quote(newValue)}");
        }
    }

    private static string FormatDate(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("dd.MM.yyyy HH:mm:ss 'UTC'");

    private static string Quote(string value) => $"«{value}»";

    private static Platform ValidatePlatform(Platform? platform)
    {
        if (platform is null || !Enum.IsDefined(typeof(Platform), platform.Value))
        {
            throw new ContentOperationException(ContentFailure.Validation, "Укажите допустимую платформу версии контента.");
        }

        return platform.Value;
    }

    public async Task UpdatePublishStatus(
        int id, UpdatePublishStatusDto request, CancellationToken cancellationToken)
    {
        var status = ValidatePublishStatus(request.PublishStatus);
        var version = await versionRepository.GetByIdAsync(id, cancellationToken);
        if (version is null)
        {
            throw new ContentOperationException(ContentFailure.NotFound);
        }

        if (version.PublishStatus == status)
        {
            return;
        }

        var previousStatus = version.PublishStatus;
        if (status == PublishStatus.Ready)
        {
            version.PublishedAt = DateTimeOffset.UtcNow;
        }

        version.PublishStatus = status;
        version.Status = GetLegacyStatus(status);
        await versionRepository.UpdateAsync(version, cancellationToken);
        await historyStore.AddAsync(
            version.ContentId,
            $"Статус публикации версии {Quote(version.Name)} изменён: {Quote(previousStatus.ToString())} → {Quote(status.ToString())}.",
            currentUser.Author,
            cancellationToken);
    }

    private static PublishStatus ValidatePublishStatus(PublishStatus? status)
    {
        if (status is null || !Enum.IsDefined(typeof(PublishStatus), status.Value))
        {
            throw new ContentOperationException(ContentFailure.Validation, "Укажите допустимый статус публикации версии.");
        }

        return status.Value;
    }

    private static string GetLegacyStatus(PublishStatus status)
    {
        return status switch
        {
            PublishStatus.Ready => "published",
            PublishStatus.Withdrawn => "archived",
            _ => "draft"
        };
    }

    private static string GetApplication(Platform platform, string application)
    {
        return platform switch
        {
            Platform.Revit => "revit",
            Platform.AutoCad => "autocad",
            _ => application.Trim().ToLowerInvariant()
        };
    }

    private static ContentVersionDto Map(ContentVersion entity) =>
        new(
            entity.Id,
            entity.Vid,
            entity.ContentId,
            entity.Files.Select(file => file.Id).ToArray(),
            entity.Name,
            entity.Date,
            entity.Status,
            entity.PublishStatus,
            entity.Platform,
            entity.Application,
            entity.ApplicationVersion,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.PublishedAt);
}
