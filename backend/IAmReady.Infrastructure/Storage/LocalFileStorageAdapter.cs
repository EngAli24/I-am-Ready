using System.Text;
using IAmReady.Application.Common.Interfaces;
using IAmReady.Application.Common.Options;
using IAmReady.Domain.Common;
using Microsoft.Extensions.Options;

namespace IAmReady.Infrastructure.Storage;

public sealed class LocalFileStorageAdapter : ILocalFileStorageAdapter
{
    private static readonly Dictionary<string, string> CanonicalMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp",
        [".zip"] = "application/zip",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".doc"] = "application/msword",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".txt"] = "text/plain; charset=utf-8",
        [".md"] = "text/markdown; charset=utf-8",
        [".cs"] = "text/plain; charset=utf-8",
        [".ts"] = "text/plain; charset=utf-8",
        [".tsx"] = "text/plain; charset=utf-8",
        [".js"] = "text/plain; charset=utf-8",
        [".jsx"] = "text/plain; charset=utf-8",
        [".py"] = "text/plain; charset=utf-8",
        [".java"] = "text/plain; charset=utf-8",
        [".cpp"] = "text/plain; charset=utf-8",
        [".c"] = "text/plain; charset=utf-8",
        [".h"] = "text/plain; charset=utf-8"
    };

    private static readonly HashSet<string> TextOrCodeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".cs", ".ts", ".tsx", ".js", ".jsx", ".py", ".java", ".cpp", ".c", ".h"
    };

    private readonly string _rootPath;
    private readonly string _rootPathWithSep;

    public LocalFileStorageAdapter(IOptions<StorageOptions> options)
    {
        var configured = string.IsNullOrWhiteSpace(options.Value.RootPath) ? "storage" : options.Value.RootPath;
        _rootPath = Path.IsPathRooted(configured)
            ? Path.GetFullPath(configured)
            : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), configured));
        _rootPath = _rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        _rootPathWithSep = _rootPath + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<StoredFileResult> SaveFileAsync(
        Stream content,
        string originalFileName,
        string subFolder,
        IReadOnlyCollection<string> allowedExtensions,
        long maxBytes,
        string? declaredContentType = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(originalFileName))
            throw new DomainValidationException("File name is required.");

        if (originalFileName.Contains('\0') || originalFileName.Contains('%'))
            throw new DomainValidationException("Invalid characters in file name.");

        var sanitizedName = Path.GetFileName(originalFileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(sanitizedName))
            throw new DomainValidationException("File name is required.");

        var ext = Path.GetExtension(sanitizedName).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext) || !allowedExtensions.Contains(ext))
            throw new DomainValidationException($"File extension '{ext}' is not allowed.");

        var resolvedMime = CanonicalMimeTypes.GetValueOrDefault(ext, "application/octet-stream");
        ValidateDeclaredMimeCompatibility(ext, resolvedMime, declaredContentType);

        var safeSegments = ValidateRelativeSegments(subFolder, isValidationError: true);
        if (safeSegments.Length == 0)
            throw new DomainValidationException("Invalid storage folder.");

        var folderFull = Path.GetFullPath(Path.Combine([_rootPath, .. safeSegments]));
        if (!IsWithinBoundary(_rootPathWithSep, folderFull))
            throw new DomainValidationException("Invalid storage folder.");
        Directory.CreateDirectory(folderFull);

        var storedFileName = $"{Guid.NewGuid():N}{ext}";
        var destinationPath = Path.GetFullPath(Path.Combine(folderFull, storedFileName));
        var folderBoundary = folderFull.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!IsWithinBoundary(folderBoundary, destinationPath))
            throw new DomainValidationException("Invalid storage path.");

        long totalBytes = 0;
        var buffer = new byte[81920];
        var headerBytes = new List<byte>(4096);

        try
        {
            await using (var fs = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                int read;
                while ((read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
                {
                    totalBytes += read;
                    if (totalBytes > maxBytes)
                    {
                        throw new DomainValidationException($"File exceeds maximum allowed size of {maxBytes / (1024 * 1024.0):F1} MB.");
                    }

                    if (headerBytes.Count < 4096)
                    {
                        var take = Math.Min(4096 - headerBytes.Count, read);
                        for (var i = 0; i < take; i++) headerBytes.Add(buffer[i]);
                    }

                    await fs.WriteAsync(buffer.AsMemory(0, read), ct);
                }
            }

            if (totalBytes == 0)
                throw new DomainValidationException("Uploaded file cannot be empty.");

            ValidateSignatureAndPayload(ext, headerBytes.ToArray());

            var storageKey = $"{string.Join('/', safeSegments)}/{storedFileName}";
            return new StoredFileResult(storageKey, sanitizedName, totalBytes, resolvedMime);
        }
        catch
        {
            if (File.Exists(destinationPath))
            {
                try { File.Delete(destinationPath); } catch { /* ignore cleanup error */ }
            }
            throw;
        }
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
            throw new NotFoundException("Requested file was not found.");

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task DeleteIfExistsAsync(string storageKey, CancellationToken ct = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        if (File.Exists(fullPath))
            File.Delete(fullPath);
        return Task.CompletedTask;
    }

    private string ResolveSafePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            throw new NotFoundException("File key is empty.");

        var safeSegments = ValidateRelativeSegments(storageKey, isValidationError: false);
        if (safeSegments.Length == 0)
            throw new ForbiddenException("Invalid storage reference.");

        var candidate = Path.GetFullPath(Path.Combine([_rootPath, .. safeSegments]));
        if (!IsWithinBoundary(_rootPathWithSep, candidate))
            throw new ForbiddenException("Invalid storage reference.");

        return candidate;
    }

    private static string[] ValidateRelativeSegments(string rawPath, bool isValidationError)
    {
        Exception Reject(string message) =>
            isValidationError ? new DomainValidationException(message) : new ForbiddenException(message);

        if (rawPath.Contains('\0'))
            throw Reject("Invalid storage reference.");

        // Reject any URL-encoded traversal or obfuscation attempts (single or double-encoded)
        var unescaped = rawPath;
        for (var i = 0; i < 3; i++)
        {
            if (unescaped.Contains('%'))
            {
                var next = Uri.UnescapeDataString(unescaped);
                if (next.Contains("..", StringComparison.Ordinal) ||
                    next.IndexOfAny(['\\', '/', ':']) >= 0 && unescaped != rawPath ||
                    unescaped.Contains("%2e", StringComparison.OrdinalIgnoreCase) ||
                    unescaped.Contains("%2f", StringComparison.OrdinalIgnoreCase) ||
                    unescaped.Contains("%5c", StringComparison.OrdinalIgnoreCase))
                {
                    throw Reject("Invalid encoded path characters.");
                }
                unescaped = next;
            }
        }

        if (Path.IsPathRooted(rawPath) ||
            rawPath.StartsWith('/') ||
            rawPath.StartsWith('\\') ||
            rawPath.Contains(':'))
        {
            throw Reject("Absolute or rooted paths are not allowed.");
        }

        var parts = rawPath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            throw Reject("Invalid storage reference.");

        foreach (var part in parts)
        {
            if (part is "." or ".." || part.Contains("..", StringComparison.Ordinal))
                throw Reject("Path traversal is not permitted.");
        }

        return parts;
    }

    private static bool IsWithinBoundary(string parentDirWithSep, string candidateFullPath)
    {
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (!candidateFullPath.StartsWith(parentDirWithSep, comparison))
            return false;

        var parentNoTrailing = parentDirWithSep.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rel = Path.GetRelativePath(parentNoTrailing, candidateFullPath);
        return !string.IsNullOrEmpty(rel) &&
               rel != "." &&
               !Path.IsPathRooted(rel) &&
               !rel.StartsWith("..", StringComparison.Ordinal);
    }

    private static void ValidateDeclaredMimeCompatibility(string ext, string expectedMime, string? declaredContentType)
    {
        if (string.IsNullOrWhiteSpace(declaredContentType))
            return;

        var declared = declaredContentType.Split(';')[0].Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(declared) || declared == "application/octet-stream")
            return;

        if (declared is "application/x-msdownload" or "application/x-dosexec" or "application/x-executable"
            or "text/html" or "application/xhtml+xml" or "image/svg+xml" or "text/javascript" or "application/javascript")
        {
            if (ext is not (".js" or ".jsx") || declared is not ("text/javascript" or "application/javascript"))
                throw new DomainValidationException($"Content type '{declared}' is not allowed for uploaded files.");
        }

        var expectedBase = expectedMime.Split(';')[0].Trim().ToLowerInvariant();
        if (ext == ".pdf" && declared != "application/pdf")
            throw new DomainValidationException("Uploaded file MIME type does not match '.pdf'.");
        if (ext == ".png" && declared != "image/png")
            throw new DomainValidationException("Uploaded file MIME type does not match '.png'.");
        if (ext is ".jpg" or ".jpeg" && declared is not ("image/jpeg" or "image/jpg"))
            throw new DomainValidationException("Uploaded file MIME type does not match JPEG image.");
        if (ext == ".webp" && declared != "image/webp")
            throw new DomainValidationException("Uploaded file MIME type does not match '.webp'.");
        if (ext is ".zip" or ".docx" or ".pptx" && (declared.StartsWith("text/", StringComparison.Ordinal) || declared.StartsWith("image/", StringComparison.Ordinal)))
            throw new DomainValidationException($"Uploaded MIME type '{declared}' does not match '{ext}'.");
        if (TextOrCodeExtensions.Contains(ext) &&
            !declared.StartsWith("text/", StringComparison.Ordinal) &&
            declared != expectedBase &&
            declared is not ("application/json" or "application/xml" or "application/typescript" or "application/javascript"))
        {
            throw new DomainValidationException($"Uploaded MIME type '{declared}' does not match '{ext}'.");
        }
    }

    private static void ValidateSignatureAndPayload(string ext, byte[] header)
    {
        // Block Windows PE (MZ), ELF, Mach-O executables disguised under any extension
        if (header.Length >= 2 && header[0] == 0x4D && header[1] == 0x5A)
            throw new DomainValidationException("Executable binaries are not allowed.");
        if (header.Length >= 4 && header[0] == 0x7F && header[1] == 0x45 && header[2] == 0x4C && header[3] == 0x46)
            throw new DomainValidationException("Executable ELF binaries are not allowed.");
        if (header.Length >= 4 &&
            ((header[0] == 0xFE && header[1] == 0xED && header[2] == 0xFA) ||
             (header[0] == 0xCF && header[1] == 0xFA && header[2] == 0xED)))
        {
            throw new DomainValidationException("Executable binaries are not allowed.");
        }

        switch (ext)
        {
            case ".pdf":
                if (header.Length < 4 || header[0] != 0x25 || header[1] != 0x50 || header[2] != 0x44 || header[3] != 0x46)
                    throw new DomainValidationException("Invalid PDF file signature.");
                break;
            case ".png":
                if (header.Length < 8 || header[0] != 0x89 || header[1] != 0x50 || header[2] != 0x4E || header[3] != 0x47 ||
                    header[4] != 0x0D || header[5] != 0x0A || header[6] != 0x1A || header[7] != 0x0A)
                    throw new DomainValidationException("Invalid PNG file signature.");
                break;
            case ".jpg" or ".jpeg":
                if (header.Length < 3 || header[0] != 0xFF || header[1] != 0xD8 || header[2] != 0xFF)
                    throw new DomainValidationException("Invalid JPEG file signature.");
                break;
            case ".webp":
                if (header.Length < 12 ||
                    header[0] != 'R' || header[1] != 'I' || header[2] != 'F' || header[3] != 'F' ||
                    header[8] != 'W' || header[9] != 'E' || header[10] != 'B' || header[11] != 'P')
                    throw new DomainValidationException("Invalid WEBP file signature.");
                break;
            case ".zip" or ".docx" or ".pptx":
                if (header.Length < 4 || header[0] != 0x50 || header[1] != 0x4B)
                    throw new DomainValidationException($"Invalid {ext.TrimStart('.').ToUpperInvariant()} archive signature.");
                break;
            case ".doc" or ".ppt":
                if (header.Length < 8 || header[0] != 0xD0 || header[1] != 0xCF || header[2] != 0x11 || header[3] != 0xE0)
                    throw new DomainValidationException($"Invalid {ext.TrimStart('.').ToUpperInvariant()} document signature.");
                break;
        }

        if (TextOrCodeExtensions.Contains(ext))
        {
            if (Array.IndexOf(header, (byte)0) >= 0)
                throw new DomainValidationException("Binary null bytes are not allowed in text or source code files.");

            var headText = Encoding.UTF8.GetString(header).ToLowerInvariant();
            if (headText.Contains("<svg", StringComparison.Ordinal) ||
                headText.Contains("<script", StringComparison.Ordinal) ||
                headText.Contains("<!doctype html", StringComparison.Ordinal) ||
                headText.Contains("<html", StringComparison.Ordinal))
            {
                throw new DomainValidationException("Active HTML/SVG script payloads are not permitted.");
            }
        }
    }
}
