using System.Text;
using IAmReady.Application.Common.Options;
using IAmReady.Domain.Common;
using IAmReady.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace IAmReady.Tests.Security;

public class FileStorageSecurityTests : IDisposable
{
    private readonly string _baseTemp;
    private readonly string _storageRoot;
    private readonly string _siblingDir;
    private readonly LocalFileStorageAdapter _adapter;

    public FileStorageSecurityTests()
    {
        _baseTemp = Path.Combine(Path.GetTempPath(), $"iamready_sec_{Guid.NewGuid():N}");
        _storageRoot = Path.Combine(_baseTemp, "storage");
        _siblingDir = Path.Combine(_baseTemp, "storage-evil");
        Directory.CreateDirectory(_siblingDir);
        File.WriteAllText(Path.Combine(_siblingDir, "secret.txt"), "TOP_SECRET");

        _adapter = new LocalFileStorageAdapter(Options.Create(new StorageOptions
        {
            RootPath = _storageRoot,
            MaxMaterialSizeBytes = 1024 * 1024,
            MaxPhotoSizeBytes = 512 * 1024,
            MaxSubmissionFileSizeBytes = 512 * 1024
        }));
    }

    public void Dispose()
    {
        if (Directory.Exists(_baseTemp))
            Directory.Delete(_baseTemp, recursive: true);
    }

    [Fact]
    public async Task NormalUploadAndDownload_GeneratesSafeUuidKeyAndPreservesContent()
    {
        var pdfBytes = "%PDF-1.7\n%Valid sample PDF content"u8.ToArray();
        await using var ms = new MemoryStream(pdfBytes);

        var result = await _adapter.SaveFileAsync(
            ms,
            "../../evil/lecture-notes.pdf",
            "materials",
            [".pdf"],
            1024 * 1024,
            "application/pdf");

        Assert.StartsWith("materials/", result.StorageKey);
        Assert.EndsWith(".pdf", result.StorageKey);
        Assert.DoesNotContain("..", result.StorageKey);
        Assert.DoesNotContain(_storageRoot, result.StorageKey);
        Assert.Equal("lecture-notes.pdf", result.SanitizedFileName);
        Assert.Equal("application/pdf", result.ResolvedContentType);

        await using var download = await _adapter.OpenReadAsync(result.StorageKey);
        using var reader = new StreamReader(download, Encoding.UTF8);
        var content = await reader.ReadToEndAsync();
        Assert.Contains("%PDF-1.7", content);
    }

    [Fact]
    public async Task NestedSubfolderUploadAndDownload_SucceedsSafely()
    {
        var txtBytes = "export const hello = 'world';"u8.ToArray();
        await using var ms = new MemoryStream(txtBytes);

        var result = await _adapter.SaveFileAsync(
            ms,
            "solution.ts",
            "submissions/2026/cs301",
            [".ts"],
            1024 * 1024,
            "text/plain");

        Assert.StartsWith("submissions/2026/cs301/", result.StorageKey);
        await using var stream = await _adapter.OpenReadAsync(result.StorageKey);
        Assert.True(stream.Length > 0);
    }

    [Theory]
    [InlineData("../storage-evil/secret.txt")]
    [InlineData("materials/../../storage-evil/secret.txt")]
    [InlineData("..%2fstorage-evil%2fsecret.txt")]
    [InlineData("%2e%2e/%2e%2e/Windows/win.ini")]
    [InlineData("..%252fstorage-evil/secret.txt")]
    [InlineData(@"C:\Windows\System32\drivers\etc\hosts")]
    [InlineData("/etc/passwd")]
    [InlineData("\\\\server\\share\\file.txt")]
    [InlineData("materials/file.pdf\0.txt")]
    public async Task OpenReadAsync_RejectsTraversalAndInjectionPaths(string maliciousKey)
    {
        var ex = await Assert.ThrowsAsync<ForbiddenException>(() => _adapter.OpenReadAsync(maliciousKey));
        Assert.DoesNotContain(_storageRoot, ex.Message);
        Assert.DoesNotContain(_baseTemp, ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task OpenReadAsync_RejectsInvalidEmptyIdentifiers(string invalidKey)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _adapter.OpenReadAsync(invalidKey));
    }

    [Fact]
    public async Task OpenReadAsync_MissingFile_ThrowsNotFoundWithoutPhysicalPath()
    {
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => _adapter.OpenReadAsync("materials/does-not-exist.pdf"));
        Assert.DoesNotContain(_storageRoot, ex.Message);
    }

    [Fact]
    public async Task SaveFileAsync_RejectsSiblingTraversalSubfolder()
    {
        var bytes = "%PDF-1.4\nhello"u8.ToArray();
        await using var ms = new MemoryStream(bytes);
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _adapter.SaveFileAsync(ms, "notes.pdf", "../storage-evil", [".pdf"], 1024 * 1024, "application/pdf"));
    }

    [Fact]
    public async Task SaveFileAsync_RejectsTruncatedOrFakePdfSignatureAndDisguisedExecutable()
    {
        // Truncated 2-byte fake PDF
        await using var truncated = new MemoryStream([0x25, 0x50]);
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _adapter.SaveFileAsync(truncated, "fake.pdf", "materials", [".pdf"], 1024 * 1024, "application/pdf"));

        // MZ executable disguised as .pdf
        await using var exeDisguised = new MemoryStream([0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00]);
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _adapter.SaveFileAsync(exeDisguised, "payload.pdf", "materials", [".pdf"], 1024 * 1024, "application/pdf"));

        // Unsupported MIME claiming .pdf
        await using var validPdf = new MemoryStream("%PDF-1.4\nok"u8.ToArray());
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _adapter.SaveFileAsync(validPdf, "doc.pdf", "materials", [".pdf"], 1024 * 1024, "application/x-msdownload"));
    }

    [Fact]
    public async Task SaveFileAsync_RejectsSvgScriptPayloadInTextOrImageUpload()
    {
        await using var svgPayload = new MemoryStream("<svg onload=\"alert(1)\"></svg>"u8.ToArray());
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _adapter.SaveFileAsync(svgPayload, "notes.txt", "materials", [".txt"], 1024 * 1024, "text/plain"));
    }
}
